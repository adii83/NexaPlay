<script lang="ts">
  import { onMount } from 'svelte';
  import { access, account, type Snapshot } from './account.svelte';
  import { catalog } from './browse.svelte';
  import { operation, perform } from './operations.svelte';
  import OperationControls from './OperationControls.svelte';

  let { locked }: { locked: () => void } = $props();
  let data = $state<Snapshot>();
  let busy = $state(false);
  let error = $state(false);
  let message = $state('');
  let confirm = $state<'clearData'|'deactivate'>('deactivate');
  let dialog: HTMLDialogElement;
  const switches = ['master', 'games', 'cloud'] as const;
  const actions = {
    loadGames: ['Memuat game…', 'Daftar game sudah diperbarui.'],
    clearCache: ['Menyiapkan ruang…', 'Ruang penyimpanan sudah dibersihkan.'],
    clearData: ['Mengatur ulang aplikasi…', ''],
    deactivate: ['Menonaktifkan lisensi…', ''],
    compact: ['Menyimpan pilihan…', 'Pilihan tersimpan.']
  };
  async function checkUpdate() {
    if (busy) return;
    busy = true;
    error = false;
    message = 'Memeriksa pembaruan…';
    try {
      data = await account<Snapshot>('checkUpdate');
      error = data.updateFailed;
      message = error ? 'Pembaruan belum dapat diperiksa. Coba lagi nanti.' :
        data.latest ? 'Versi ' + data.latest + ' tersedia.' : 'Versi sudah terbaru.';
    } catch {
      error = true;
      message = 'Pembaruan belum dapat diperiksa. Coba lagi nanti.';
    } finally { busy = false; }
  }
  async function read() {
    try {
      data = await account<Snapshot>('settings');
      access.compact = data.compact;
    } catch {
      error = true;
      message = 'Pengaturan belum dapat dimuat. Coba lagi.';
    }
  }
  async function run(kind: keyof typeof actions) {
    if (busy) return;
    busy = true;
    error = false;
    message = actions[kind][0];
    try {
      const exit = kind === 'clearData' || kind === 'deactivate';
      await account(kind, exit ? {confirmed: true} : kind === 'compact' ? {enabled: !access.compact} : {});
      if (exit) { locked(); return; }
      message = actions[kind][1];
      await read();
    } catch {
      error = true;
      message = kind === 'loadGames' ? 'Daftar game belum dapat diperbarui. Coba lagi nanti.' : 'Perubahan belum selesai. Coba lagi.';
    } finally {
      if (kind === 'loadGames' || kind === 'clearData') catalog.revision++;
      busy = false;
    }
  }
  function ask(kind: typeof confirm) {
    confirm = kind;
    dialog.showModal();
  }
  onMount(() => { void read(); });
</script>

<section class="preferences" aria-label="Pengaturan">
  <section>
    <h2>Lisensi</h2>
    <div class="setting-row">
      <div><strong>{access.plan}</strong><p>Aktif di perangkat ini{access.development ? ' · Pengembangan' : ''}</p></div>
      <button class="back-button" disabled={busy} onclick={() => ask('deactivate')}>Nonaktifkan</button>
    </div>
  </section>
  <section>
    <h2>Daftar game</h2>
    <div class="setting-row">
      <div><strong>Katalog {data?.catalogVersion ?? ''}</strong><p>Muat daftar game terbaru.</p></div>
      <button class="back-button" disabled={busy} onclick={() => run('loadGames')}>Load Games</button>
    </div>
    <label class="setting-row">
      <strong>Tampilan ringkas</strong>
      <input type="checkbox" checked={access.compact} disabled={busy || !data} onchange={() => run('compact')} />
    </label>
  </section>
  <section>
    <h2>NexaPlay Plugin · Uji</h2>
    {#each switches as setting, i}
      <label class="setting-row">
        <strong>{['Plugin','Steam Games','Steam Cloud Fix'][i]}</strong>
        <input type="checkbox" checked={operation.status?.[setting] ?? false}
          disabled={busy || operation.busy || !operation.status?.available || (i > 0 && !operation.status?.master)}
          onchange={e => { const enabled=e.currentTarget.checked; e.currentTarget.checked=!enabled; void perform({kind:setting,enabled}); }} />
      </label>
    {/each}
    <div class="setting-row">
      <span>{operation.status?.version ? 'Versi '+operation.status.version : 'Paket uji belum siap'}</span>
      <button class="back-button" disabled={busy || operation.busy} onclick={() => perform({kind:'health'})}>Cek Kesehatan</button>
    </div>
    <OperationControls />
  </section>
  <section>
    <h2>Penyimpanan</h2>
    <div class="setting-row">
      <div><strong>File sementara</strong><p>Hapus gambar dan informasi tambahan yang tersimpan.</p></div>
      <button class="back-button" disabled={busy} onclick={() => run('clearCache')}>Clear Cache</button>
    </div>
    <div class="setting-row">
      <div><strong>Atur ulang aplikasi</strong><p>Hapus lisensi lokal, pengaturan dan data game aplikasi.</p></div>
      <button class="back-button warning" disabled={busy} onclick={() => ask('clearData')}>Clear Data</button>
    </div>
  </section>
  <section>
    <h2>Sistem</h2>
    {#if data}
      <dl>
        <dt>NexaPlay</dt><dd>{data.version}</dd>
        <dt>Pembaruan</dt><dd>{data.latest ? 'Versi ' + data.latest + ' tersedia' : data.checked ? 'Versi sudah terbaru' : 'Belum ada informasi'}</dd>
        <dt>Platform</dt><dd>{data.os} · {data.arch}</dd>
        <dt>WebView2</dt><dd>{data.webview ?? 'Tidak tersedia'}</dd>
        <dt>Steam uji</dt><dd>{data.steam ? 'Terdeteksi' : 'Tidak terdeteksi'} · {data.manifests} game</dd>
      </dl>
      {#if data.latest}
        {#if data.mandatory}<p>Pembaruan penting</p>{/if}
        {#if data.publishedAt}<time datetime={data.publishedAt}>{new Date(data.publishedAt).toLocaleDateString('id-ID')}</time>{/if}
        {#if data.notes?.length}<ul>{#each data.notes as note}<li>{note}</li>{/each}</ul>{/if}
      {/if}
      <button class="back-button" disabled={busy || operation.busy} onclick={checkUpdate}>Periksa pembaruan</button>
    {:else if error}<button class="back-button" onclick={read}>Coba lagi</button>
    {:else}<p>Memuat pengaturan…</p>{/if}
  </section>
  {#if message}<div class="notice" role={error ? 'alert' : 'status'}>{message}</div>{/if}
</section>
<dialog bind:this={dialog} aria-labelledby="confirm-title">
  <h2 id="confirm-title">{confirm === 'clearData' ? 'Atur ulang aplikasi?' : 'Nonaktifkan lisensi?'}</h2>
  <p>{confirm === 'clearData' ? 'Lisensi lokal, pengaturan, katalog tambahan dan file sementara akan dihapus. Game dan plugin tetap tersimpan.' : 'Untuk masuk lagi, aktifkan kembali lisensi pada perangkat ini.'}</p>
  <form method="dialog">
    <button class="back-button">Batal</button>
    <button class="primary-button" onclick={() => run(confirm)}>{confirm === 'clearData' ? 'Atur ulang' : 'Nonaktifkan lisensi'}</button>
  </form>
</dialog>
