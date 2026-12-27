"""Validate the self-contained migration roadmap and its repository references."""
import json
import re
from html.parser import HTMLParser
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ROADMAP = ROOT / 'docs/ai/reference/rust-migration-roadmap.html'


class RoadmapParser(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=False)
        self.collecting = False
        self.data = []
        self.ids = []
        self.links = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if 'id' in attrs:
            self.ids.append(attrs['id'])
        if tag == 'script' and attrs.get('id') == 'roadmap-data':
            self.collecting = True
        if tag == 'a' and 'href' in attrs:
            self.links.append(attrs['href'])

    def handle_data(self, data):
        if self.collecting:
            self.data.append(data)

    def handle_endtag(self, tag):
        if tag == 'script':
            self.collecting = False


def require(condition, message):
    if not condition:
        raise ValueError(message)


def interface_members(path):
    members = []
    for line in path.read_text(encoding='utf-8-sig').splitlines():
        line = line.strip()
        if line.startswith(('using ', 'namespace ', 'public interface ', '//')) or line in ('{', '}', ''):
            continue
        members.append(line)
    return members


def main():
    text = ROADMAP.read_text(encoding='utf-8')
    parser = RoadmapParser()
    parser.feed(text)
    data = json.loads(''.join(parser.data))
    require(data['schemaVersion'] == 1, 'Unsupported schemaVersion')
    require(re.fullmatch(r'\d+\.\d+\.\d+', data['version']), 'Version must be X.Y.Z')
    require(re.fullmatch(r'\d{4}-\d{2}-\d{2}', data['updated']), 'Updated date must be YYYY-MM-DD')
    require(data['history'][0]['version'] == data['version'], 'Latest history and version differ')
    require(data['history'][0]['date'] == data['updated'], 'Latest history and updated date differ')
    require(len(parser.ids) == len(set(parser.ids)), 'Duplicate static HTML id')
    phases = {p['id']: p for p in data['phases']}
    tasks = [t for p in data['phases'] for t in p['tasks']]
    ids = [t['id'] for t in tasks] + list(phases) + [f['id'] for f in data['features']]
    require(len(ids) == len(set(ids)), 'Duplicate phase/task/feature id')
    require(not set(ids).intersection(parser.ids), 'Data id collides with static HTML id')
    refs = set()
    for index, phase in enumerate(data['phases']):
        require(phase['id'] == f'P{index:02}', 'Phase order must match stable IDs')
        require(phase['tasks'] and phase['gate'] and phase['outcome'], f'Incomplete phase {phase["id"]}')
        for dep in phase['depends']:
            require(dep in phases and list(phases).index(dep) < index, f'Invalid/cyclic dependency {dep}')
        for task in phase['tasks']:
            require(task['id'].startswith(phase['id'] + '-'), 'Task assigned to wrong phase')
            require(task['status'] in {'todo', 'doing', 'blocked', 'done'}, 'Invalid task status')
            require(task['title'] and task['accept'], f'Missing acceptance: {task["id"]}')
            if task['status'] == 'done':
                require(task['evidence'], f'Done task lacks evidence: {task["id"]}')
            if task['status'] in {'doing', 'done'}:
                for dep in phase['depends']:
                    require(all(t['status'] == 'done' for t in phases[dep]['tasks']),
                            f'{task["id"]} started before gate {dep} completed')
            refs.update(task['evidence'])
        refs.update(phase['refs'])
    inventory = {c['name']: c for c in data['contracts']}
    require(len(inventory) == len(data['contracts']), 'Duplicate interface')
    actual = {p.stem: p for p in (ROOT / 'NexaPlay/Contracts').rglob('*.cs')}
    require(set(inventory) == set(actual), f'Interface coverage differs: {set(inventory) ^ set(actual)}')
    features = {f['id']: f for f in data['features']}
    for name, contract in inventory.items():
        require(contract['members'] == interface_members(actual[name]), f'Outdated members: {name}')
        require(contract['source'] == actual[name].relative_to(ROOT).as_posix(), f'Wrong source: {name}')
        expected = sorted(f['id'] for f in data['features'] if name in f['contracts'])
        require(expected and sorted(contract['features']) == expected, f'Unmapped interface: {name}')
        refs.add(contract['source'])
    for feature in features.values():
        require(feature['phases'] and feature['checks'] and feature['invariant'], f'Incomplete feature {feature["id"]}')
        require(set(feature['phases']) <= set(phases), f'Unknown phase in {feature["id"]}')
        require(set(feature['contracts']) <= set(inventory), f'Unknown contract in {feature["id"]}')
        refs.update(feature['sources'])
    for ref in refs:
        target = (ROOT / ref).resolve()
        require(target.is_relative_to(ROOT) and target.exists(), f'Missing/outside reference: {ref}')
        require(ref not in {'NexaPlay/Infrastructure/Services/SteamGuardService.cs',
                            'NexaPlay/Infrastructure/Services/TelegramAccountReportService.cs',
                            'NexaPlay/Core/Constants/SteamSharingWebsiteSettings.cs'},
                f'Private implementation reference: {ref}')
    for link in parser.links:
        if not link.startswith(('#', 'https:', 'http:')):
            require((ROADMAP.parent / link.split('#')[0]).resolve().exists(), f'Broken HTML link: {link}')
    require(not re.search(r'<(?:script|link)\b[^>]*(?:src|href)=["\']https?://', text), 'External runtime dependency')
    done = sum(t['status'] == 'done' for t in tasks)
    print(f'Roadmap {data["version"]}: {len(phases)} phases, {len(tasks)} tasks ({done} done), '
          f'{len(features)} features, {len(inventory)} interfaces, {len(refs)} references OK')


if __name__ == '__main__':
    main()
