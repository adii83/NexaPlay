// Test fixture only. This directory is never part of the normal frontendDist.
const remote = location.hostname === '127.0.0.1';
document.getElementById('origin').textContent = remote ? 'Panel remote sintetis (loopback).' : 'Asset lokal aplikasi.';
const output = document.getElementById('results');
const button = document.getElementById('run');
const finish = document.getElementById('finish');
const site = {app:42, account:'site-b', revision:2};
const local = {app:42, account:'local-a', revision:1};
const visit = (op, generation, account = site) =>
  window.__TAURI_INTERNALS__.invoke('fixture_sharing', {query:{op, generation, ...account}});
let generation = 0;
async function refused(promise, code) {
  try { await promise; return false; } catch (error) { return error === code; }
}
button.addEventListener('click', async () => {
  button.disabled = true;
  const lines = [];
  let failures = 0;
  const valid = { request: { schemaVersion: 1 } };
  const tests = remote ? [
    ['remote-status-denied', 'shell_status', valid, false],
    ['remote-file-denied', 'fixture_file_operation', {}, false],
    ['remote-steam-denied', 'fixture_steam_operation', {}, false],
    ['remote-sharing-denied', 'fixture_sharing', {query:{op:'read', generation:1, ...local}}, false],
    ['remote-origin-spoof-denied', 'shell_status', { ...valid, origin: 'http://tauri.localhost/', label: 'main' }, false],
  ] : [
    ['local-status-dto', 'shell_status', valid, true],
    ['local-missing-envelope', 'shell_status', {}, false, 'invalid_payload'],
    ['local-extra-argument', 'shell_status', { ...valid, path: 'C:/Steam' }, false, 'invalid_payload'],
    ['local-extra-field', 'shell_status', { request: { schemaVersion: 1, operation: 'file' } }, false, 'invalid_payload'],
    ['local-version', 'shell_status', { request: { schemaVersion: 2 } }, false, 'unsupported_schema'],
    ['local-type', 'shell_status', { request: { schemaVersion: '1' } }, false, 'invalid_payload'],
    ['local-oversize', 'shell_status', { padding: 'x'.repeat(1025) }, false, 'payload_too_large'],
    ['local-binary', 'shell_status', new Uint8Array([1, 2]), false, 'invalid_payload'],
    ['local-file-denied', 'fixture_file_operation', {}, false],
    ['local-steam-denied', 'fixture_steam_operation', {}, false],
    ['local-unregistered-file-denied', 'read_file', {}, false],
  ];
  if (typeof window.__TAURI_INTERNALS__?.invoke !== 'function') {
    output.textContent = 'FAIL: Native invoke bridge absent; no denial proof.';
    return;
  }
  for (const [name, command, payload, shouldResolve, errorCode] of tests) {
    let passed = false;
    try {
      const result = await window.__TAURI_INTERNALS__.invoke(command, payload);
      passed = shouldResolve && result.schemaVersion === 1 && result.profile === 'migration' && result.mode === 'fixture'
        && Object.keys(result).sort().join(',') === 'mode,profile,schemaVersion,version';
    } catch (error) {
      // Known canaries must be rejected by ACL, not pass merely because a
      // handler is missing. Only the deliberately unregistered command uses that path.
      const denial = typeof error === 'string' && (command === 'read_file' ? error.includes('not found') : error.includes('not allowed'));
      passed = !shouldResolve && (errorCode ? error?.code === errorCode : denial);
    }
    if (!passed) failures++;
    lines.push(`${passed ? 'PASS' : 'FAIL'} ${name}`);
    output.textContent = lines.join('\n');
  }
  function check(label, ok) {
    if (!ok) failures++;
    lines.push((ok ? 'PASS ' : 'FAIL ') + label);
  }
  try {
    if (remote) {
      check('website-exact-account', location.pathname === '/fixture/42/site-b/r2');
      // The local page verifies both denials in native on_navigation.
      location.assign('/fixture/42/other/r2');
      setTimeout(() => location.assign('http://tauri.localhost/index.html'), 250);
    } else {
      check('local-bundle', location.origin === 'http://tauri.localhost');
      const opened = await visit('open', generation);
      generation = opened.generation;
      check('website-selection', opened.route === 'website' && opened.account === site.account);
      const result = await visit('read', generation, local);
      check('native-same-app', result.route === 'native' && result.account === local.account);
      check('stale-revision', await refused(visit('read', generation, {...local,revision:2}), 'identity'));
      check('wrong-game', await refused(visit('read', generation, {...site,app:43}), 'identity'));
      check('late-callback', await refused(visit('read', generation - 1), 'stale'));
      finish.hidden = false;
    }
  } catch { check('panel-bridge', false); }
  output.textContent = lines.join('\n') + `\n${failures ? 'FAILED' : 'PASSED'} ${lines.length} cases`;
});
finish.addEventListener('click', async () => {
  try {
    const status = await visit('read', generation);
    if (status.denied !== 3) {
      output.textContent += '\nWaiting for navigation tests';
      return;
    }
    await visit('close', generation);
    if (!await refused(visit('read', generation), 'inactive')) throw Error();
    output.textContent += '\nPASS navigation and disposal ' + generation;
    finish.hidden = true;
    button.disabled = false;
  } catch { output.textContent += '\nFAIL disposal'; }
});
