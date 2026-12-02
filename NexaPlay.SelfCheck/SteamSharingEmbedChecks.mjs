import { readFileSync } from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';

const source = readFileSync(new URL('../NexaPlay/Presentation/Helpers/SteamSharingWebsiteScripts.cs', import.meta.url), 'utf8');
const script = source.match(/public const string Embed = """\r?\n([\s\S]*?)\r?\n\s*""";/)[1];
function create(origin = 'https://sharing.nexaplayid.store', fixture = null) {
  const messages = [], frames = [], events = new Map();
  let receive, dialog = false;
  const image = { getAttribute: () => null };
  const root = { style: {}, querySelector: selector => selector === '.main-grid' ? fixture?.grid ?? {getBoundingClientRect:()=>({height:1080})} : null,
    querySelectorAll: () => [image], getAttribute: () => 'false' };
  const document = {
    readyState: 'complete', scrollingElement: { scrollTop: 0, scrollHeight: 900, clientHeight: 800 }, documentElement: { style: {} }, body: { style: {} },
    createElement: tag => fixture?.element(tag) ?? {},
    querySelectorAll: () => [],
    querySelector: selector => selector === '#app' ? root :
      selector === '#help-dialog' ? fixture?.helpDialog ?? null : dialog || fixture?.helpDialog?.open ? {} : null,
    addEventListener: (name, callback) => events.set(name, callback)
  };
  const window = { chrome: { webview: { postMessage: value => messages.push(value),
    addEventListener: (_, callback) => receive = callback } } };
  const adapted = fixture ? script.replace("const layout = 'standard';", `const layout = '${fixture.mode ?? 'account'}';`)
    .replace('const helpTopic = null;', `const helpTopic = ${JSON.stringify(fixture.helpTopic ?? null)};`) : script;
  vm.runInNewContext(adapted, { location: { origin, pathname: '/steam-sharing/3751950' },
    document, window, innerHeight: 800, MutationObserver: class { observe() {} },
    ResizeObserver: class { observe() {} disconnect() {} },
    requestAnimationFrame: callback => (frames.push(callback), frames.length) });
  return {
    messages, image, document, setDialog: value => dialog = value,
    host: (beforePanel, canReturn, appId = 3751950, canAdvance = false) => receive({ data: { kind: 'sharing-host-scroll', appId, beforePanel, canReturn, canAdvance } }),
    wheel(deltaY, extra = {}) {
      const event = { deltaY, deltaMode: 0, ctrlKey: false, cancelled: false,
        preventDefault() { this.cancelled = true; }, ...extra };
      events.get('wheel')(event); return event.cancelled;
    },
    flush: () => { while (frames.length) frames.shift()(); }
  };
}
const app = create();
assert.equal(app.messages[0].kind, 'sharing-ready');
assert.equal(app.image.loading, 'lazy');
assert.equal(app.image.decoding, 'async');
app.flush();app.messages.length = 0;
app.host(false, true);
for (let index = 0; index < 100; index++) assert.equal(app.wheel(40), true);
app.flush();
assert.equal(app.messages.length, 1, 'full-page wheel input must batch to one native scroll message');
app.messages.length = 0;
app.host(true, true);
assert.equal(app.wheel(30), true);
assert.equal(app.wheel(45), true);
assert.equal(app.messages.length, 0);
app.flush();
assert.equal(app.messages.length, 1, 'boundary input must batch to one message per animation frame');
assert.equal(app.messages[0].delta, 75);
app.messages.length = 0;
assert.equal(app.wheel(60, { ctrlKey: true }), false);
app.setDialog(true);
assert.equal(app.wheel(60), false, 'dialog scrolling must stay in the browser');
app.setDialog(false);
app.host(false, true);
app.document.scrollingElement.scrollTop = 100;
assert.equal(app.wheel(-60), true, 'full pages keep using native scrolling even if Chromium has a previous offset');
app.flush();app.messages.length = 0;
app.document.scrollingElement.scrollTop = 0;
assert.equal(app.wheel(-60), true);
app.flush();
assert.equal(app.messages[0].delta, -60, 'scrolling up at document start must return to native header');
app.host(false, false);
app.host(true, true, 999);
assert.equal(app.wheel(60), true, 'full-page scrolling remains native at its boundaries');
assert.equal(create('https://untrusted.example').messages.length, 0);
function element(tag, children = [], selectors = {}) {
  return { tag, children, style: {}, querySelector: selector => selectors[selector] ?? null, getBoundingClientRect: () => ({ height: 1080 }),
    append: (...items) => children.push(...items) };
}
function card(title) {
  const label = { nodeType: 3, textContent: title };
  const heading = { childNodes: [{ nodeType: 1 }, label], after: value => heading.inserted = value };
  return { label, heading, ...element('section', [], { '.section-title': heading }) };
}
const accountCard = card('Kredensial Login'), help = card('Ada kendala?'), guide = card('Cara Main');
help.querySelectorAll = () => [{ dataset: { help: 'kendala-login' }, textContent: 'Kendala Login', querySelector: () => null }];
const account = element('div', [accountCard], { '.card': accountCard });
const left = element('div', [help, account], { '#account-column': account, '.help-card': help });
const requirements = element('section');
const right = element('div', [guide, requirements], { '.guide-card': guide });
const grid = element('div', [left, right], { '.left-column': left, '.right-column': right });
const accountOnly = create(undefined, { grid, element });
assert.equal(accountOnly.messages[0].denuvoLayoutApplied, true);
assert.equal(accountCard.label.textContent, 'Informasi Akun');
assert.equal(accountCard.heading.inserted.children[0].textContent, 'Mohon Dibaca Sampai Tuntas');
assert.equal(left.children.length, 2, 'video and text are rendered by the shared app layout');
assert.equal(help.style.display, 'none', 'the app supplies the help card');
assert.equal(right.style.display, 'none', 'the account panel omits the right-hand guide');
assert.equal(account.style.display, undefined, 'website account actions remain in their original panel');
accountOnly.flush();
assert.equal(accountOnly.messages.find(item => item.kind === 'sharing-height').height, 1080);
assert.equal(accountOnly.document.documentElement.style.overflowY, 'hidden');
const guideOnly = create(undefined, { grid, element, mode: 'guide' });
assert.equal(guideOnly.messages[0].denuvoLayoutApplied, true);
assert.equal(left.style.display, 'none', 'native guide must not show website account controls');
assert.equal(grid.style.gridTemplateColumns, 'minmax(0, 1fr)');
assert.equal(guide.label.textContent, 'Cara Main Menggunakan Akun Sharing Langsung');
assert.equal(requirements.style.display, 'none');
assert.equal(guideOnly.messages[0].helpItems[0].slug, 'kendala-login');
assert.equal(guideOnly.messages[0].helpItems[0].title, 'Kendala Login');
guideOnly.host(false, true);
assert.equal(guideOnly.wheel(40), true, 'the native scrollbar handles wheel input over the guide');

const helpDialog = {
  style: {}, open: false,
  querySelector: selector => ({ getBoundingClientRect: () => ({ height: selector === '.modal-header' ? 48 : 172 }) }),
  addEventListener: (name, handler) => { helpDialog[name] = handler; }
};
let selectedTopic;
const openTopic = slug => { selectedTopic = slug; helpDialog.open = true; };
const helpPopup = element('section', [], { '.all-help': { click: () => openTopic('all') } });
helpPopup.querySelectorAll = () => [{ dataset: { help: 'kendala-login' }, click: () => openTopic('kendala-login') }];
const popupFixture = { grid: element('div', [], { '.help-card': helpPopup }), mode: 'help-dialog', helpDialog };
const popup = create(undefined, { ...popupFixture, helpTopic: 'kendala-login' });
assert.equal(selectedTopic, 'kendala-login');
assert.equal(popup.messages.find(item => item.kind === 'sharing-help-size').height, 222);
assert.equal(popup.messages.at(-1).kind, 'sharing-ready');
assert.equal(popup.document.body.style.backgroundColor, 'transparent');
assert.equal(helpDialog.style.maxWidth, '100%', 'the browser surface ends at the dialog edge');
assert.equal(helpDialog.style.maxHeight, '100dvh', 'the article scrolls inside the available modal height');
assert.equal(popup.wheel(40), false, 'scroll input over the popup stays inside the article');
helpDialog.close();
assert.equal(popup.messages.at(-1).kind, 'sharing-help-closed');
helpDialog.open = false;
assert.equal(create(undefined, { ...popupFixture, helpTopic: '' }).messages.at(-1).kind, 'sharing-ready');
assert.equal(selectedTopic, 'all');
console.log('Steam Sharing embed checks passed: host scrolling, frame batching, help popups, zoom and origin/App ID scope.');
