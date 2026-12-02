/* Frozen website account UI. Shared by VPS and the native JSON adapter. */
(() => { 'use strict';
const esc = value => String(value ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const icon = name => `<svg class="icon" aria-hidden="true"><use href="#i-${name}"/></svg>`;
const spinner='<span class="spinner" aria-hidden="true"></span>';
function credentialField(account, password = false) {
  const label = `${password ? 'Password' : 'Username'} ${account.platform_label}`;
  const value = password ? account.password : account.username;
  return `<div class="field"><div class="field-copy"><label class="field-label" for="field-${account.slot}-${password ? 'password':'username'}">${esc(label)}</label>
    <input id="field-${account.slot}-${password ? 'password':'username'}" aria-label="${esc(label)}" value="${esc(value)}" type="${password ? 'password':'text'}" readonly spellcheck="false" autocomplete="off"></div>
    <div class="field-actions">${password ? `<button class="icon-button toggle-password" type="button" data-reveal="field-${account.slot}-password" aria-label="Tampilkan password ${esc(account.platform_label)}" aria-pressed="false">${icon('eye')}</button>`:''}
    <button class="icon-button copy-button" type="button" data-copy-account="${account.slot}" data-field="${password ? 'password':'username'}" aria-label="Salin ${esc(label)}">${icon('copy')}</button></div></div>`;
}


function methodOption(account, method, state) {
  const email = method === 'email', often = account.platform === 'rockstar' ? email : !email;
  const label = email ? 'Kode yang dikirim ke email' : 'Kode dari aplikasi authenticator';
  const subtitle = email ? `Di layar ${account.platform_label} tertulis "We sent a code to your email" / "Enter the code we emailed to you"` : `Di layar ${account.platform_label} tertulis "Enter the code from your authenticator app"`;
  return `<div><button type="button" class="method-option" data-method="${method}" data-slot="${account.slot}" role="radio" aria-checked="${state.method===method}"><span class="method-symbol">${icon(email?'mail':'mobile')}</span><span class="method-copy"><span class="method-title">${label}${often?'<span class="method-chip">Paling sering</span>':''}</span><span class="method-subtitle">${esc(subtitle)}</span></span><span class="radio-dot" aria-hidden="true"></span></button>${state.method===method?methodBody(account,state):''}</div>`;
}


function codeResult(account,state) {
  const remaining = Math.max(0,Math.ceil((state.expires-Date.now())/1000));
  const age = state.age + Math.floor((Date.now()-state.received)/1000);
  return `<div class="code-result"><button class="code-copy" type="button" data-copy-code="${account.slot}" aria-label="Salin kode ${esc(account.platform_label)}"><span class="code-value">${esc(state.code)}</span>${icon('copy')}</button>
    ${state.method==='email' ? `<p class="code-caption email-age" data-slot="${account.slot}">${state.age===null?'Kode dari email · klik kode untuk salin':age>=300?'Kode ini sudah lama. Ambil kode terbaru jika ditolak.':`Diterima ${age<60?age+' detik':Math.floor(age/60)+' menit'} lalu · klik kode untuk salin`}</p>`:
    `<div class="countdown-row"><div class="countdown" data-slot="${account.slot}"><svg viewBox="0 0 64 64" aria-hidden="true"><circle cx="32" cy="32" r="28"/><circle class="arc" cx="32" cy="32" r="28" stroke-dasharray="175.93" stroke-dashoffset="${175.93*(1-Math.min(remaining/30,1))}"/></svg><span class="countdown-label">${remaining}s</span></div><div><p>Kedaluwarsa dalam <span class="remaining" data-slot="${account.slot}">${remaining}</span> detik</p><small>Otomatis diperbarui saat kedaluwarsa</small></div></div>`}
    <button class="button text generate-code" type="button" data-slot="${account.slot}" ${state.loading?'disabled':''}>${state.loading?spinner:icon('refresh')}${state.method==='email'?'Ambil Kode Terbaru':'Buat Kode Baru'}</button></div>`;
}


function methodBody(account,state) {
  const email = state.method==='email';
  const error = state.error ? `<p class="feedback error" role="alert">${esc(state.error)}</p>`:'';
  const pending = state.pending ? `<p class="feedback pending" role="status">Belum ada email kode yang masuk. Biasanya emailnya nyampe 10–60 detik setelah ${esc(account.platform_label)} minta kode. Kami cek otomatis tiap 10 detik — tunggu bentar ya.</p>`:'';
  const steps = email && !state.code ? `<ol class="email-steps"><li>Login dulu di launcher ${esc(account.platform_label)} pakai email &amp; password di atas.</li><li>Tunggu sampai ${esc(account.platform_label)} minta kode — emailnya baru dikirim setelah itu.</li><li>Tekan tombol di bawah buat ambil kodenya.</li></ol>`:'';
  return `<div class="method-body">${steps}${error}${pending}${state.code?codeResult(account,state):`
    ${email?'':'<p class="muted">Kode ini ganti tiap 30 detik. Pakai kode yang lagi tampil, jangan yang udah lewat.</p>'}
    <button type="button" class="button primary generate-code" data-slot="${account.slot}" ${state.loading||state.pending?'disabled':''}>${state.loading||state.pending?spinner:icon(email?'mail':'mobile')}${state.loading?'Mengambil…':state.pending?'Nunggu email masuk…':email?'Ambil Kode dari Email':'Tampilkan Kode Authenticator'}</button>`}
    <p class="alternate">${email?`${esc(account.platform_label)}-nya minta kode dari aplikasi authenticator?`:`Kode ini ditolak ${esc(account.platform_label)}? Berarti yang diminta kode email.`} ${account.totp_available||!email?`<button type="button" data-method="${email?'totp':'email'}" data-slot="${account.slot}">${email?'Pakai kode authenticator':'Ambil kode dari email'}</button>`:''}</p></div>`;
}


function code(account,state) {
  if(!account.code.available)return '<p class="feedback" role="status">Kode akun ini belum tersedia melalui sumber akun ini.</p>';
  if(account.platform==='steam'&&account.code.required===false&&state.notice)return `<div class="steam-empty"><div class="shield-orb">${icon('shield')}</div><p class="feedback" role="status">${esc(state.notice)}</p></div>`;
  if(account.platform==='steam')return `${state.error?`<p class="feedback error" role="alert">${esc(state.error)}</p>`:''}${state.pending?'<p class="feedback pending" role="status">Belum ada email kode yang masuk. Minta kode saat login Steam, lalu coba lagi.</p>':''}${state.code?codeResult(account,state):`<div class="steam-empty"><div class="shield-orb">${icon('shield')}</div><h3>Butuh kode steam guard?</h3><p>Saat Steam meminta kode verifikasi waktu login, klik tombol di bawah untuk langsung generate.</p><button type="button" class="button primary generate-code" data-slot="${account.slot}" ${state.loading?'disabled':''}>${state.loading?spinner:icon('shield')}${state.loading?'Menghasilkan…':'Buat Kode Steam Guard'}</button></div>`}`;
  const methods=account.platform==='rockstar'?['email','totp']:['totp','email'];
  return `<p class="method-question">${esc(account.platform_label)} minta kode verifikasi?</p><p class="method-hint">${account.totp_available?'Lihat tulisan di layar '+esc(account.platform_label)+', terus pilih yang cocok:':'Akun ini pakai verifikasi lewat email — kodenya kami ambilkan di bawah.'}</p>${account.totp_available?`<div class="method-stack" role="radiogroup" aria-label="Jenis kode verifikasi ${esc(account.platform_label)}">${methods.filter(m=>account.code.methods.includes(m)).map(m=>methodOption(account,m,state)).join('')}</div>`:methodBody(account,state)}`;
}
function credentials(a) { return credentialField(a)+credentialField(a,true); }
function report(a) {return `<div class="report-row"><p>Akun bermasalah? Laporkan untuk pemantauan kondisi akun.</p><button class="button small report-button" type="button" data-report-account="${a.account_id}">${icon('flag')}Laporkan Masalah</button></div>`;}
function accounts(rows,stateFor) {
 if(!rows.length)return `<section class="card credentials-card"><h2 class="section-title">${icon('key')}Kredensial Login</h2><div class="empty-access"><p>Akses game ini belum tersedia.</p><p class="muted">Silakan coba lagi nanti.</p></div></section>`;
 const [primary,...linked]=rows;
 const panel=a=>`<div class="code-content" data-code-panel="${a.account_id}">${code(a,stateFor(a))}</div>`;
 return `<section class="card credentials-card"><h2 class="section-title">${icon('key')}Kredensial Login</h2>${credentials(primary)}${report(primary)}</section><section class="card code-card"><h2 class="section-title">${icon('shield')}${primary.platform==='steam'?'Kode Steam Guard':`Kode Verifikasi ${esc(primary.platform_label)}`}</h2>${panel(primary)}</section>${linked.map(a=>`<section class="card linked-card"><h2 class="section-title">${icon('game')}Login ${esc(a.platform_label)}</h2><p class="linked-description">Game ini butuh login ${esc(a.platform_label)} juga. Pakai info di bawah saat launcher ${esc(a.platform_label)} minta masuk.</p>${credentials(a)}${report(a)}<hr class="linked-divider"><h3 class="section-title">${icon('shield')}Kode Verifikasi ${esc(a.platform_label)}</h3>${panel(a)}</section>`).join('')}`;
}
globalThis.NexaSharingUi=Object.freeze({code,accounts});
})();
