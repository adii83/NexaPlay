"""Create an isolated, credential-free C# baseline snapshot; never alter shipping source."""
import hashlib
import json
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / '.private/p00-20261209'
SOURCE = OUT / 'source'
PRIVATE = ['NexaPlay/Infrastructure/Services/SteamGuardService.cs',
           'NexaPlay/Infrastructure/Services/TelegramAccountReportService.cs',
           'NexaPlay/Core/Constants/SteamSharingWebsiteSettings.cs']


def replace(path, before, after):
    text = path.read_text(encoding='utf-8-sig')
    if text.count(before) != 1:
        raise ValueError(f'Baseline patch no longer matches: {path.name}: {before[:50]}')
    path.write_text(text.replace(before, after), encoding='utf-8')


paths = subprocess.run(['git', 'ls-files', '-z', '--', 'NexaPlay'], cwd=ROOT,
                       capture_output=True, check=True).stdout.decode('utf-8').split('\0')
manifest = []
for name in paths:
    src = ROOT / name
    if not name or name in PRIVATE or not src.is_file():
        continue
    dest = SOURCE / name
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, dest)
    manifest.append(dict(path=name, sha256=hashlib.sha256(src.read_bytes()).hexdigest()))
for name in PRIVATE:
    shutil.copyfile(ROOT / (name + '.example'), SOURCE / name)
seed = ROOT / 'NexaPlay/data/catalog/catalog_seed.sqlite'
(SOURCE / seed.relative_to(ROOT)).parent.mkdir(parents=True, exist_ok=True)
shutil.copyfile(seed, SOURCE / seed.relative_to(ROOT))
testing = SOURCE / 'NexaPlay/Testing'
testing.mkdir(exist_ok=True)
shutil.copyfile(Path(__file__).with_name('UiFixture.cs'), testing / 'UiFixture.cs')
replace(SOURCE / 'NexaPlay/Core/Constants/AppConstants.cs', 'AppDataFolder = "NexaPlay"', 'AppDataFolder = "NexaPlayP00Baseline"')
replace(SOURCE / 'NexaPlay/App.xaml.cs', 'services.AddTransient<MainWindow>();', 'services.AddTransient<MainWindow>();\n        NexaPlay.Testing.P00Fixture.Configure(services);')
replace(SOURCE / 'NexaPlay/App.xaml.cs', 'AppendCrashLog("InitException", ex.ToString());', 'AppendCrashLog("InitException", ex.ToString());\n            File.WriteAllText(Path.Combine(NexaPlay.Testing.P00Fixture.Root, "init-error.txt"), ex.ToString());')
replace(SOURCE / 'NexaPlay/MainWindow.xaml.cs', 'await hideOverlayTcs.Task;', 'await hideOverlayTcs.Task;\n        NexaPlay.Testing.P00Fixture.Ready(this, _homeViewModel.PopularGames.Count);')
replace(SOURCE / 'NexaPlay/Presentation/ViewModels/BypassGameDetailViewModel.cs', '"https://img.youtube.com/vi/lkETeFanN7c/maxresdefault.jpg"', 'new Uri(NexaPlay.Testing.P00Fixture.Poster).AbsoluteUri')
(OUT / 'source-manifest.json').write_text(json.dumps(dict(
    head=subprocess.run(['git', 'rev-parse', 'HEAD'], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip(),
    files=manifest, seed_sha256=hashlib.sha256(seed.read_bytes()).hexdigest(),
    profile='C# Release offline fixture; not normal production startup',
    fixture_sha256=hashlib.sha256(Path(__file__).with_name('UiFixture.cs').read_bytes()).hexdigest(),
    patches=['AppDataFolder', 'fixture-only service composition', 'two-render ready marker', 'private init-error diagnostic', 'local initial tutorial thumbnail']), indent=2), encoding='utf-8')
print(f'Prepared {len(manifest)} public files + sanitized templates + seed in {SOURCE}')
