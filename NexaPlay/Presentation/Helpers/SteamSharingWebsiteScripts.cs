namespace NexaPlay.Presentation.Helpers;

internal static class SteamSharingWebsiteScripts
{
    public static string CreateEmbed(bool accountOnly, bool guideOnly, string? helpTopic) =>
        Embed.Replace("const layout = 'standard';", $"const layout = '{(helpTopic is not null ? "help-dialog" : guideOnly ? "guide" : accountOnly ? "account" : "standard")}';", StringComparison.Ordinal)
            .Replace("const helpTopic = null;", $"const helpTopic = {System.Text.Json.JsonSerializer.Serialize(helpTopic)};", StringComparison.Ordinal);

    public const string Embed = """
        (() => {
          if (location.origin !== 'https://sharing.nexaplayid.store') return;
          const match = location.pathname.match(/^\/steam-sharing\/(\d+)\/?$/);
          if (!match) return;
          const appId = Number(match[1]);
          const layout = 'standard';
          const helpTopic = null;
          const guideOnly = layout === 'guide';
          const helpPopup = layout === 'help-dialog';
          const fitContent = !helpPopup;
          const send = (kind, data = {}) => window.chrome.webview.postMessage({ kind, appId, ...data });
          let outerBefore = true, outerCanReturn = false, pendingDelta = 0, pendingFrame = 0;
          let contained = fitContent, viewportHeight = innerHeight;
          window.chrome.webview.addEventListener('message', event => {
            const data = event.data;
            if (data?.kind !== 'sharing-host-scroll' || data.appId !== appId) return;
            outerBefore = !!data.beforePanel; outerCanReturn = !!data.canReturn;
            if (Number.isFinite(data.viewportHeight)) viewportHeight = data.viewportHeight;
            const activeDialog = fitContent && document.querySelector('dialog[open]');
            if (activeDialog && Number.isFinite(data.dialogTop)) {
              activeDialog.style.top = `${data.dialogTop}px`;
              activeDialog.style.maxHeight = `${Math.max(100, viewportHeight - 44)}px`;
            }
          });
          function forwardBoundary(delta) {
            pendingDelta = Math.max(-1200, Math.min(1200, pendingDelta + delta));
            if (!pendingFrame) pendingFrame = requestAnimationFrame(() => {
              pendingFrame = 0;
              if (pendingDelta) send('sharing-scroll', { delta: pendingDelta });
              pendingDelta = 0;
            });
          }
          function shouldForward(delta) {
            if (contained) return delta !== 0;
            return delta > 0 ? outerBefore : delta < 0 && outerCanReturn &&
              (document.scrollingElement?.scrollTop || 0) <= 1;
          }
          function setup() {
            const root = document.querySelector('#app');
            if (!root) return;
            // CSSOM updates work with the site's nonce-based style-src policy.
            for (const el of [document.documentElement, document.body]) {
              Object.assign(el.style, { margin: '0', padding: '0', minHeight: '0', height: 'auto',
                backgroundColor: helpPopup ? 'transparent' : '#080808', scrollBehavior: 'auto' });
            }
            Object.assign(document.documentElement.style, { overflowY: 'auto', overscrollBehaviorY: 'contain', scrollbarWidth: 'none' });
            document.body.style.overflow = 'visible';
            Object.assign(root.style, { padding: '0', margin: '0', maxWidth: 'none', width: '100%', minHeight: '0' });
            let ready = false, failed = false;
            let adaptedGrid, accountObserver, sizeObserver, sizeFrame = 0, previousHeight = 0;
            const helpDialog = document.querySelector('#help-dialog');
            let helpItems = [];
            function renameHeading(card, title) {
              const heading = card?.querySelector('.section-title');
              const label = heading && [...heading.childNodes].find(node => node.nodeType === 3 && node.textContent.trim());
              if (label) label.textContent = title;
            }
            function arrangeDenuvo(grid) {
              if (adaptedGrid === grid) return;
              const left = grid.querySelector('.left-column'), right = grid.querySelector('.right-column');
              const account = left?.querySelector('#account-column'), help = left?.querySelector('.help-card');
              const guide = right?.querySelector('.guide-card');
              if (!left || !right || (guideOnly ? !guide : !account)) return;
              adaptedGrid = grid;
              Object.assign(grid.style, { gridTemplateColumns: 'minmax(0, 1fr)', marginTop: '0' });
              if (guideOnly) {
                renameHeading(guide, 'Cara Main Menggunakan Akun Sharing Langsung');
                for (const item of right.children) {
                  if (item !== guide) item.style.display = 'none';
                }
                helpItems = Array.from(help?.querySelectorAll('button[data-help]') ?? [], button => ({
                  slug: button.dataset.help, title: (button.querySelector('span')?.textContent ?? button.textContent).trim()
                }));
                left.style.display = 'none';
                watchHeight(grid);
                return;
              }

              right.style.display = 'none';
              if (help) help.style.display = 'none';
              function updateAccountCard() {
                const card = account.querySelector('.card');
                if (!card || card.querySelector('.nexa-account-note')) return;
                renameHeading(card, 'Informasi Akun');
                const notice = document.createElement('div');
                notice.className = 'nexa-account-note';
                Object.assign(notice.style, { margin: '0 0 14px', paddingBottom: '12px', borderBottom: '1px solid var(--line)' });
                const heading = document.createElement('strong');
                heading.textContent = 'Mohon Dibaca Sampai Tuntas';
                const note = document.createElement('p');
                note.textContent = 'Catatan: Ikuti video tutorial atau Panduan Teks di bawah. Lihat Cara Main di samping dan Kendala Game di atas jika perlu bantuan.';
                Object.assign(note.style, { margin: '6px 0 0', lineHeight: '1.55' });
                notice.append(heading, note);
                const title = card.querySelector('.section-title');
                if (title) title.after(notice);
                else card.prepend(notice);
              }
              accountObserver?.disconnect();
              accountObserver = new MutationObserver(updateAccountCard);
              accountObserver.observe(account, { childList: true });
              updateAccountCard();
              watchHeight(grid);
            }
            function openHelpPopup(grid) {
              const card = grid.querySelector('.help-card');
              const buttons = Array.from(card?.querySelectorAll('button[data-help]') ?? []);
              const button = (helpTopic && buttons.find(candidate => candidate.dataset.help === helpTopic)) || card?.querySelector('.all-help');
              if (!button || !helpDialog) { send('sharing-error'); return; }
              // This viewport contains only the original dialog. The app provides the backdrop around it.
              document.documentElement.style.overflow = 'hidden';
              Object.assign(helpDialog.style, { inset: '0 auto auto 0', margin: '0',
                width: '100%', maxWidth: '100%', maxHeight: '100dvh', overflowY: 'auto' });
              helpDialog.addEventListener('close', () => send('sharing-help-closed'));
              button.click();
              if (!helpDialog.open) { send('sharing-error'); return; }
              // Keep the site's modal and handlers. Hide the surrounding page once the modal is open.
              root.style.display = 'none';
              const header = helpDialog.querySelector('.modal-header'), body = helpDialog.querySelector('.modal-body');
              const title = helpDialog.querySelector('#help-title');
              if (header && body) {
                let previousHeight = 0;
                const measureDialog = () => {
                  if (title?.textContent?.startsWith('Memuat panduan')) return;
                  const height = Math.ceil(header.getBoundingClientRect().height + body.getBoundingClientRect().height + 2);
                  if (height === previousHeight || height <= 2) return;
                  previousHeight = height;
                  send('sharing-help-size', { height });
                };
                const observer = new ResizeObserver(measureDialog);
                observer.observe(header);
                observer.observe(body);
                measureDialog();
              }
            }
            function watchHeight(grid) {
              sizeObserver?.disconnect();
              const measure = () => {
                if (sizeFrame) return;
                sizeFrame = requestAnimationFrame(() => {
                  sizeFrame = 0;
                  const height = Math.ceil(grid?.getBoundingClientRect().height || 0);
                  if (height <= 0 || height === previousHeight) return;
                  previousHeight = height;
                  contained = height <= 16000;
                  document.documentElement.style.overflowY = contained ? 'hidden' : 'auto';
                  send('sharing-height', { height: Math.min(16000, height) });
                });
              };
              sizeObserver = new ResizeObserver(measure);
              sizeObserver.observe(grid);
              measure();
            }
            function inspect() {
              const header = root.querySelector('.hero');
              if (header) header.style.display = 'none';
              const footer = root.querySelector('.page-footer');
              if (footer) footer.style.display = 'none';
              for (const img of root.querySelectorAll('img')) {
                img.decoding = 'async';
                if (!img.getAttribute('loading')) img.loading = 'lazy';
              }
              const grid = root.querySelector('.main-grid');
              if (grid && (guideOnly || layout === 'account')) arrangeDenuvo(grid);
              else if (grid && fitContent && adaptedGrid !== grid) { adaptedGrid = grid; watchHeight(grid); }
              if (grid && !ready) {
                ready = true;
                if (helpPopup) openHelpPopup(grid);
                if (!helpPopup || helpDialog?.open) send('sharing-ready', { denuvoLayoutApplied: grid === adaptedGrid, helpItems });
              }
              if (!ready && !failed && root.getAttribute('aria-busy') === 'false' && root.querySelector('h1')) {
                failed = true; send('sharing-error');
              }
            }
            new MutationObserver(inspect).observe(root, { childList: true });
            for (const dialog of helpPopup ? [] : document.querySelectorAll('dialog')) {
              dialog.style.maxHeight = 'calc(100dvh - 40px)';
              dialog.style.overflowY = 'auto';
              if (fitContent) {
                Object.assign(dialog.style, { top: '18px', bottom: 'auto', margin: '0 auto' });
              }
              new MutationObserver(() => {
                if (!helpPopup && (dialog.open || fitContent)) send('sharing-dialog', { open: dialog.open });
              })
                .observe(dialog, { attributes: true, attributeFilter: ['open'] });
            }
            const modalOpen = () => !!document.querySelector('dialog[open]');
            document.addEventListener('wheel', event => {
              if (event.ctrlKey || modalOpen()) return;
              const multiplier = event.deltaMode === 1 ? 20 : event.deltaMode === 2 ? viewportHeight : 1;
              const delta = event.deltaY * multiplier;
              if (!shouldForward(delta)) return;
              event.preventDefault(); forwardBoundary(delta);
            }, { passive: false });
            document.addEventListener('keydown', event => {
              if (modalOpen() || /^(INPUT|TEXTAREA|SELECT)$/.test(event.target.tagName)) return;
              const delta = event.key === 'PageDown' ? viewportHeight * .85 : event.key === 'PageUp' ? -viewportHeight * .85 : 0;
              if (delta && shouldForward(delta)) { event.preventDefault(); forwardBoundary(delta); }
            });
            inspect();
          }
          if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', setup, { once: true });
          else setup();
        })();
        """;
}
