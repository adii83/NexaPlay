/* Desktop v1: frozen website theme and shared account UI; independent controller. */
(() => {
  'use strict';
  const appid = Number(location.pathname.match(/^\/app\/v1\/steam-sharing\/(\d+)$/)?.[1]);
  const base = `/api/app/v1/steam-sharing/${appid}`;
  const options = new URLSearchParams(location.search);
  const panel = options.get('panel') || 'full';
  const pinnedAccountId = options.get('account');
  const root = document.querySelector('#desktop-app');
  const lifetime = new AbortController(), requests = new Set(), states = new Map();
  const timers = new Set();
  const webview = window.chrome?.webview;
  const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const icon = name => `<svg class="icon" aria-hidden="true"><use href="#i-${name}"/></svg>`;
  let game, selectedId = options.get('access'), generation = 0, disposed = false;
  let helpItems = [], guideHtml = null, reportTarget = null, reportController, helpController, helpSeq=0;
  let resizeFrame = 0, scrollFrame = 0, pendingDelta = 0, lastHeight = 0;
  let hostState = null, lastHelpHeight = 0;
  const selected = () => game?.accesses.find(a => a.access_id === selectedId);
  const accountFor = id => selected()?.accounts.find(a => a.account_id === id);
  function cardAccounts() {
    const rows=selected()?.accounts || [];
    const primary=pinnedAccountId?rows.find(a=>a.account_id===pinnedAccountId):rows.find(a=>a.platform==='steam') || rows[0];
    return primary?[primary,...rows.filter(a=>a!==primary&&a.platform!=='steam')]:[];
  }
  const send = (kind, data = {}) => {
    if (!disposed && webview?.postMessage) webview.postMessage({protocol:'nexaplay-sharing',version:1,appid,kind,...data});
  };

  async function api(path = '', body, signal) {
    const controller = new AbortController(); requests.add(controller);
    const cancel = () => controller.abort();
    signal?.addEventListener('abort', cancel, {once:true});
    let timedOut = false;
    const timeout = setTimeout(() => {timedOut = true; controller.abort();}, body===undefined?(path==='/instructions'?25000:12000):45000);
    try {
      const response = await fetch(base + path, {method:body === undefined ? 'GET':'POST',
        headers:body === undefined ? {}:{'Content-Type':'application/json'},
        body:body === undefined ? undefined:JSON.stringify(body),
        signal:controller.signal, credentials:'same-origin', cache:'no-store'});
      let data;
      try {data=await response.json();} catch {throw new Error('Layanan belum dapat dihubungi. Silakan coba lagi.');}
      if (!response.ok) {
        const error = new Error(data.error || 'Permintaan belum berhasil. Coba lagi.');
        error.code = data.error_code; throw error;
      }
      if (data.api_version !== 1) throw new Error('Versi layanan belum sesuai dengan halaman aplikasi.');
      return data;
    } catch (error) {
      if (timedOut) throw new Error('Permintaan terlalu lama. Silakan coba lagi.');
      throw error;
    } finally {
      clearTimeout(timeout); requests.delete(controller); signal?.removeEventListener('abort', cancel);
    }
  }

  function toast(message) {
    const target = document.querySelector('#desktop-toast'); target.textContent = message;
    target.classList.add('visible');
    const timer = setTimeout(() => {target.classList.remove('visible'); timers.delete(timer);},2200);
    timers.add(timer);
  }
  async function copy(text) {
    try {await navigator.clipboard.writeText(text); toast('Berhasil disalin.');}
    catch {toast('Pilih teks akun, lalu salin melalui keyboard atau menu perangkat.');}
  }
  function cancelRequests() {for (const controller of requests) controller.abort();}
  function clearCodes() {
    for (const state of states.values()) {state.controller?.abort();clearTimeout(state.poll);}
    states.clear();
  }
  function stateFor(account) {
    if (!states.has(account.account_id)) states.set(account.account_id, {
      method:account.platform==='steam'?account.code.methods[0] || '':account.code.methods.length>1?null:account.code.methods[0] || '',code:'',notice:'',expires:0,received:0,age:0,loading:false,error:'',pending:false,seq:0,poll:0,tries:0,auto:false,
    });
    return states.get(account.account_id);
  }
  function codeMarkup(account) {return NexaSharingUi.code(account,stateFor(account));}
  function renderCode(account, restoreFocus=false) {
    const target=document.querySelector(`[data-code-panel="${account.account_id}"]`);
    if(target)target.innerHTML=codeMarkup(account);
    if(restoreFocus)target?.querySelector(`[data-method="${stateFor(account).method}"]`)?.focus();
  }
  function render() {
    root.dataset.panel=panel;
    const accounts=cardAccounts();
    root.innerHTML=`<header class="desktop-toolbar"><h1>${esc(game.name)}</h1></header><div class="main-grid">${panel==='guide'?'':`<aside class="left-column" aria-label="Panduan bantuan, akun, dan kode verifikasi"><section class="card help-card"><div class="help-top"><h2 class="section-title">${icon('life')}Ada kendala? Cek ini dulu</h2><button class="all-help" type="button" data-help="">Semua panduan ${icon('arrow')}</button></div><div class="help-grid">${helpItems.map(h=>`<button type="button" class="help-link" data-help="${esc(h.slug)}">${icon('file')}<span>${esc(h.title)}</span></button>`).join('')}</div></section>${NexaSharingUi.accounts(accounts,stateFor)}</aside>`}${panel==='accounts'?'':`<section class="right-column" aria-label="Panduan penggunaan"><section class="card guide-card"><h2 class="section-title">${icon('book')}Cara Main</h2><div class="rich" id="desktop-guide">${guideHtml===null?'<p role="status">Memuat panduanâ€¦</p>':guideHtml}</div></section></section>`}</div>`;
    root.setAttribute('aria-busy','false');
    send('ready',{accessId:selectedId,accountId:accounts[0]?.account_id || null,panel,helpItems});measure();
    if(guideHtml===null&&panel!=='accounts')loadGuide(generation);
    bindImages(root);
  }
  function bindImages(target) {
    target.querySelectorAll('.rich img, img.guide-image').forEach(img => {
      img.loading='lazy';img.decoding='async';
      if (!img.closest('.guide-image-button')) {
        const button=document.createElement('button');button.type='button';button.className='guide-image-button';button.setAttribute('aria-label',`Perbesar ${img.alt || 'gambar panduan'}`);img.before(button);button.append(img);
      }
      img.addEventListener('error',()=>{const p=document.createElement('p');p.textContent='Gambar panduan belum dapat dimuat.';img.replaceWith(p);},{once:true,signal:lifetime.signal});
    });
  }
  async function loadGuide(seq) {
    try {const data=await api('/instructions');if(disposed||seq!==generation)return;guideHtml=data.html;}
    catch(error){if(disposed||seq!==generation||error.name==='AbortError')return;guideHtml='<p>Panduan belum dapat dimuat. Silakan muat ulang.</p>';}
    if (!disposed && seq===generation) {
      const target=document.querySelector('#desktop-guide');if(target){target.innerHTML=guideHtml;bindImages(root);}
    }
  }
  async function load() {
    const seq=++generation;cancelRequests();clearCodes();root.setAttribute('aria-busy','true');
    try {
      const [data,help]=await Promise.all([api(),api('/help').catch(()=>({items:[]}))]);
      if(disposed||seq!==generation)return;
      game=data;helpItems=help.items;for(const a of game.accesses.flatMap(a=>a.accounts)){a.slot=a.account_id;a.totp_available=a.code.methods.includes('totp');}
      if (selectedId && !game.accesses.some(a=>a.access_id===selectedId)) throw new Error('Akses yang dipilih sudah tidak tersedia. Buka kembali kartu akun yang sesuai.');
      if (!selectedId) selectedId=game.default_access_id;
      if(pinnedAccountId&&!accountFor(pinnedAccountId))throw new Error('Akun pada kartu ini berubah atau sudah tidak tersedia. Muat ulang daftar kartu.');
      render();
    } catch(error) {
      if(disposed||seq!==generation||error.name==='AbortError')return;
      root.setAttribute('aria-busy','false');root.innerHTML=`<section class="card"><h1>Akses belum tersedia</h1><p role="alert">${esc(error.message)}</p><button type="button" class="button primary" data-reload>Coba Lagi</button></section>`;
      send('error',{reason:'load_failed'});
    }
  }
  async function generate(account, automatic=false) {
    const access=selected(),state=stateFor(account);if(state.loading||!state.method)return;
    if(!automatic){state.tries=0;state.auto=true;}clearTimeout(state.poll);
    const seq=++state.seq,epoch=generation,method=state.method;
    state.controller=new AbortController();state.loading=true;state.error='';state.pending=false;state.code='';state.notice='';renderCode(account);
    try {
      const data=await api(`/accesses/${access.access_id}/accounts/${account.account_id}/code`,{revision:account.revision,method},state.controller.signal);
      if(disposed||epoch!==generation||seq!==state.seq)return;
      if(data.account_id!==account.account_id||data.access_id!==access.access_id||data.revision!==account.revision)throw new Error('Pilihan akun berubah. Muat ulang daftar akun.');
      if(data.status==='not_required'&&account.platform==='steam'&&account.code.required===false){
        if(typeof data.message!=='string'||!data.message)throw new Error('Hasil akun tidak valid. Muat ulang kartu akun.');
        state.notice=data.message;state.auto=false;return;
      }
      state.pending=!!data.pending;state.code=data.code || '';state.received=Date.now();state.age=data.age_seconds ?? null;state.expires=Date.now()+(data.remaining||0)*1000;
    } catch(error) {
      if(disposed||epoch!==generation||seq!==state.seq||error.name==='AbortError')return;
      state.error=error.message;
    } finally {
      if(!disposed&&epoch===generation&&seq===state.seq){
        state.loading=false;
        if(state.pending&&state.auto){
          if(state.tries++<6)state.poll=setTimeout(()=>{if(!disposed&&epoch===generation&&seq===state.seq)generate(account,true);},10000);
          else{state.pending=false;state.auto=false;state.error='Belum ada kode yang masuk. Minta kode saat login Steam, lalu coba lagi.';}
        }
        renderCode(account);tick();
      }
    }
  }
  function tick() {
    if(disposed)return;
    for(const account of cardAccounts()) {
      const state=states.get(account.account_id);if(!state?.code)continue;
      const target=document.querySelector(`[data-code-panel="${account.account_id}"]`);
      if(state.method==='totp') {
        const left=Math.max(0,Math.ceil((state.expires-Date.now())/1000));
        if(!left){state.code='';renderCode(account);if(state.auto&&!state.loading)generate(account,true);continue;}
        const label=target?.querySelector('.countdown-label'),remaining=target?.querySelector('.remaining'),arc=target?.querySelector('.arc');
        if(label)label.textContent=`${left}s`;if(remaining)remaining.textContent=left;if(arc)arc.setAttribute('stroke-dashoffset',String(175.93*(1-Math.min(left/30,1))));
      } else {
        const age=target?.querySelector('.email-age');if(age&&state.age!==null){const elapsed=Math.max(0,Math.floor(state.age+(Date.now()-state.received)/1000));age.textContent=elapsed>=300?'Kode ini sudah lama. Ambil kode terbaru jika ditolak.':`Diterima ${elapsed<60?elapsed+' detik':Math.floor(elapsed/60)+' menit'} lalu \u00b7 klik kode untuk salin`;}
      }
    }
  }
  async function help(slug='') {
    const dialog=document.querySelector('#desktop-help'),title=document.querySelector('#desktop-help-title'),body=document.querySelector('#desktop-help-body');
    const seq=generation,request=++helpSeq;helpController?.abort();helpController=new AbortController();title.textContent=slug?'Memuat panduanâ€¦':'Semua Panduan';body.textContent='Memuat bantuanâ€¦';if(!dialog.open)dialog.showModal();
    if(!slug){body.innerHTML=`<div class="help-grid">${helpItems.map(h=>`<button type="button" class="help-link" data-help="${esc(h.slug)}">${esc(h.title)}</button>`).join('')}</div>`;return;}
    try {const data=await api('/help/'+encodeURIComponent(slug),undefined,helpController.signal);if(disposed||seq!==generation||request!==helpSeq||!dialog.open)return;title.textContent=data.title;body.innerHTML=data.html;bindImages(body);positionDialog(dialog);}
    catch(error){if(!disposed&&seq===generation&&request===helpSeq&&dialog.open&&error.name!=='AbortError'){body.textContent=error.message;positionDialog(dialog);}}
  }
  function openReport(account) {
    if(hostState?.reportInHost&&!hostState.reportOnly){send('report-request',{accountId:account.account_id});return;}
    reportTarget={accessId:selectedId,accountId:account.account_id,revision:account.revision,generation};
    document.querySelector('#desktop-report-form').reset();document.querySelector('#desktop-report-message').textContent='';
    document.querySelector('#desktop-report-account').textContent=`${account.platform_label} \u00b7 ${account.username}`;
    document.querySelector('#desktop-report-send').disabled=false;document.querySelector('#desktop-report-send').textContent='Kirim Laporan';document.querySelector('#desktop-report').showModal();
  }
  document.addEventListener('click',event=>{
    const button=event.target.closest('button');
    const helpLink=event.target.closest('a[href^="#help/"]');if(helpLink){event.preventDefault();help(helpLink.hash.slice(6));return;}
    const reportLink=event.target.closest('a[href="#report"]');if(reportLink){event.preventDefault();const a=cardAccounts()[0];if(a)openReport(a);return;}
    const image=event.target.closest('.rich img,.guide-image-button')?.closest('.guide-image-button')?.querySelector('img');if(image){document.querySelector('#desktop-media-image').src=image.src;document.querySelector('#desktop-media').showModal();return;}
    if(!button)return;
    if(button.hasAttribute('data-reload'))load();
    else if(button.hasAttribute('data-help'))help(button.dataset.help);
    else if(button.matches('[data-method][data-slot]')){const a=accountFor(button.dataset.slot);if(!a||!a.code.methods.includes(button.dataset.method))return;const state=stateFor(a);state.controller?.abort();clearTimeout(state.poll);state.seq++;Object.assign(state,{loading:false,code:'',notice:'',error:'',pending:false,auto:false,method:button.dataset.method});renderCode(a,true);}
    else if(button.matches('.generate-code[data-slot]')){const a=accountFor(button.dataset.slot);if(a)generate(a);}
    else if(button.dataset.codeAccount){const a=accountFor(button.dataset.codeAccount);if(a)generate(a);}
    else if(button.dataset.copyAccount){const a=accountFor(button.dataset.copyAccount);if(a)copy(a[button.dataset.field]);}
    else if(button.dataset.copyCode){const s=states.get(button.dataset.copyCode);if(s?.code)copy(s.code);}
    else if(button.dataset.reveal){const input=document.getElementById(button.dataset.reveal),visible=input.type==='password';input.type=visible?'text':'password';button.setAttribute('aria-pressed',String(visible));button.setAttribute('aria-label',visible?'Sembunyikan password':'Tampilkan password');button.innerHTML=icon(visible?'eye-off':'eye');}
    else if(button.dataset.reportAccount){const a=accountFor(button.dataset.reportAccount);if(a)openReport(a);}
  },{signal:lifetime.signal});
  document.querySelector('#desktop-report-form').addEventListener('submit',async event=>{
    event.preventDefault();if(!reportTarget||reportTarget.generation!==generation)return;
    const target=reportTarget,button=document.querySelector('#desktop-report-send'),message=document.querySelector('#desktop-report-message');
    if(target.completed){document.querySelector('#desktop-report').close();return;}
    if(button.disabled)return;button.disabled=true;button.textContent='Mengirim...';message.textContent='Mengirim laporanâ€¦';reportController=new AbortController();
    try {const data=await api(`/accesses/${target.accessId}/accounts/${target.accountId}/report`,{revision:target.revision,reason:document.querySelector('#desktop-reason').value,note:document.querySelector('#desktop-note').value},reportController.signal);
      if(!disposed&&target.generation===generation&&reportTarget===target){message.textContent=data.message;target.completed=true;button.disabled=false;button.textContent='Selesai';positionDialog(document.querySelector('#desktop-report'));}
    }catch(error){if(!disposed&&target.generation===generation&&reportTarget===target&&error.name!=='AbortError'){message.textContent=error.message;button.disabled=false;button.textContent='Coba Lagi';positionDialog(document.querySelector('#desktop-report'));}}
  },{signal:lifetime.signal});

  function positionDialog(dialog) {
    if(!hostState?.viewport)return;
    const {top,height}=hostState.viewport;
    if((hostState.helpOnly&&dialog.id==='desktop-help')||(hostState.reportOnly&&dialog.id==='desktop-report')){
      Object.assign(dialog.style,{position:'absolute',margin:'0',top:'0px',maxHeight:`${height}px`});
      const naturalHeight=Math.max(80,Math.min(4000,Math.ceil(dialog.scrollHeight)+2));
      if(lastHelpHeight!==naturalHeight){lastHelpHeight=naturalHeight;send('dialog-size',{id:dialog.id,height:naturalHeight});}
      return;
    }
    Object.assign(dialog.style,{position:'absolute',margin:'0 auto',top:`${scrollY+top+Math.max(12,(height-Math.min(dialog.scrollHeight,height-32))/2)}px`,maxHeight:`${Math.max(80,height-32)}px`});
  }
  for(const dialog of document.querySelectorAll('dialog')) {
    const observer=new MutationObserver(()=>{send('dialog-state',{id:dialog.id,open:dialog.open});if(dialog.open)positionDialog(dialog);});
    observer.observe(dialog,{attributes:true,attributeFilter:['open']});
    lifetime.signal.addEventListener('abort',()=>observer.disconnect(),{once:true});
    dialog.addEventListener('close',()=>{if(dialog.id==='desktop-report'){reportController?.abort();reportTarget=null;}if(dialog.id==='desktop-help'){helpSeq++;helpController?.abort();}},{signal:lifetime.signal});
    if(!('closedBy' in HTMLDialogElement.prototype)&&dialog.getAttribute('closedby')==='any'){
      const outside=e=>{const r=dialog.getBoundingClientRect();return e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom;};
      let downOutside=false;dialog.addEventListener('pointerdown',e=>{downOutside=outside(e);},{signal:lifetime.signal});
      dialog.addEventListener('pointerup',e=>{if(downOutside&&outside(e))dialog.close();},{signal:lifetime.signal});
    }
  }
  function measure() {
    if(resizeFrame||disposed)return;
    resizeFrame=requestAnimationFrame(()=>{resizeFrame=0;const height=Math.min(16000,Math.ceil(root.getBoundingClientRect().height));if(height!==lastHeight){lastHeight=height;send('size',{height});}});
  }
  const resizeObserver=new ResizeObserver(measure);resizeObserver.observe(root);
  const helpResizeObserver=new ResizeObserver(()=>{for(const dialog of document.querySelectorAll('#desktop-help[open],#desktop-report[open]'))positionDialog(dialog);});
  helpResizeObserver.observe(document.querySelector('#desktop-help'));
  helpResizeObserver.observe(document.querySelector('#desktop-report'));
  function forward(delta) {
    pendingDelta=Math.max(-1200,Math.min(1200,pendingDelta+delta));
    if(!scrollFrame)scrollFrame=requestAnimationFrame(()=>{scrollFrame=0;if(pendingDelta)send('scroll-boundary',{delta:pendingDelta});pendingDelta=0;});
  }
  function shouldForward(delta) {
    if(!hostState||document.querySelector('dialog[open]'))return false;
    const documentScroll=document.scrollingElement;
    const atBottom=documentScroll && documentScroll.scrollTop+documentScroll.clientHeight>=documentScroll.scrollHeight-1;
    return hostState.scrollMode==='content'||(delta>0?(hostState.beforePanel||(hostState.canContinue&&atBottom)):delta<0&&hostState.canReturn&&(documentScroll?.scrollTop||0)<=1);
  }
  document.addEventListener('wheel',event=>{if(event.ctrlKey||!event.cancelable||!shouldForward(event.deltaY))return;event.preventDefault();forward(event.deltaY);},{passive:false,signal:lifetime.signal});
  document.addEventListener('keydown',event=>{
    if(event.ctrlKey||event.altKey||event.metaKey||event.target.closest('input,select,textarea,button,a,[contenteditable="true"]'))return;
    const distance=hostState?.viewport?.height || innerHeight;
    const delta={PageDown:distance*.9,PageUp:-distance*.9,ArrowDown:40,ArrowUp:-40,' ':distance*(event.shiftKey?-.9:.9)}[event.key];
    if(delta&&shouldForward(delta)){event.preventDefault();forward(delta);}
  },{signal:lifetime.signal});
  const receive=event=>{
    const data=event.data;if(data?.protocol!=='nexaplay-sharing'||data.version!==1||data.appid!==appid)return;
    if(data.kind==='dispose'){dispose();return;}
    if(data.kind==='host-state'&&['document','content'].includes(data.scrollMode)){
      root.dataset.embedded=String(data.embedded===true);
      
      root.dataset.helpInHost=String(data.helpInHost===true);
      document.body.dataset.helpOnly=String(data.helpOnly===true);
      document.body.dataset.reportOnly=String(data.reportOnly===true);
      document.documentElement.dataset.scrollMode=data.scrollMode;
      hostState={scrollMode:data.scrollMode,beforePanel:data.beforePanel===true,canReturn:data.canReturn===true,canContinue:data.canContinue===true,helpOnly:data.helpOnly===true,reportOnly:data.reportOnly===true,reportInHost:data.reportInHost===true};
      if(Number.isFinite(data.viewport?.top)&&Number.isFinite(data.viewport?.height))hostState.viewport={top:Math.max(0,Math.min(16000,data.viewport.top)),height:Math.max(80,Math.min(8000,data.viewport.height))};
      for(const d of document.querySelectorAll('dialog[open]'))positionDialog(d);
    }
    if(data.kind==='help-request'&&(data.slug===''||helpItems.some(h=>h.slug===data.slug)))help(data.slug);
    if(data.kind==='report-request'&&hostState?.reportOnly){const account=cardAccounts().find(a=>a.account_id===data.accountId);if(account)openReport(account);}
  };
  webview?.addEventListener?.('message',receive);
  function dispose() {
    if(disposed)return;send('disposed');disposed=true;++generation;cancelRequests();clearCodes();
    lifetime.abort();for(const dialog of document.querySelectorAll('dialog[open]'))dialog.close();resizeObserver.disconnect();helpResizeObserver.disconnect();clearInterval(clock);for(const timer of timers)clearTimeout(timer);
    cancelAnimationFrame(resizeFrame);cancelAnimationFrame(scrollFrame);webview?.removeEventListener?.('message',receive);root.inert=true;
  }
  const clock=setInterval(tick,1000);
  window.addEventListener('pagehide',dispose,{once:true});
  window.addEventListener('pageshow',event=>{if(event.persisted&&disposed)location.reload();});
  load();
})();
