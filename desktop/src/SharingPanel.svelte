<script lang="ts">
  import { onMount } from 'svelte';
  import { sharing, visit } from './sharing.svelte';
  import type { Selection } from './browse.svelte';
  import './sharing.css';

  type Pin = { accountId: string; accessId: string; revision: number };
  type Row = { pin: Pin; status: string; platform: string };
  type Snapshot = { website: boolean; sendReport: boolean; accounts: Row[] };
  type Result = { status: string; retryAfterSeconds?: number };
  let { appId, selection }: { appId: number; selection: Selection } = $props();

  const statuses: Record<string,string> = {
    not_required: 'Tidak Diperlukan Kode Steam Guard Untuk Mengakses Akun Ini.',
    required: 'Verifikasi diperlukan. Gunakan aplikasi resmi saat masuk.',
    expired: 'Kode kedaluwarsa. Minta kode baru saat masuk.',
    unavailable: 'Verifikasi belum tersedia. Coba lagi nanti.'
  };
  let data = $state<Snapshot>();
  let message = $state('');
  let busy = $state(false);
  let stale = $state(false);
  let dialog: HTMLDialogElement;
  let selected = $state<Row>();
  let note = $state('');
  let reason = $state('credentials_invalid');
  let outcome = $state('');
  let done = $state(false);
  let requestId = '';
  let disposed = false;

  function failure(error: unknown) {
    stale = (error as {code?:string})?.code === 'stale_selection';
    return stale ? 'Pilihan akun berubah. Kembali dan pilih lagi.' : 'Akun belum dapat dimuat. Coba lagi nanti.';
  }
  function target() { return {appId, selection: {...selection}}; }
  async function load() {
    message = '';
    busy = true;
    try {
      const result = await sharing<Snapshot>('snapshot',target());
      if (!disposed) data = result;
    } catch (error) {
      if (!disposed) message = failure(error);
    } finally { busy = false; }
  }
  async function check(row: Row) {
    if (busy || stale) return;
    busy = true;
    message = '';
    try {
      const result = await sharing<Result>('status', {...target(), pin: {...row.pin}});
      if (!disposed) row.status = result.status;
    } catch (error) {
      if (!disposed) message = failure(error);
    } finally { busy = false; }
  }
  function open(row: Row) {
    selected = row;
    reason = 'credentials_invalid';
    note = outcome = '';
    requestId = crypto.randomUUID();
    done = false;
    dialog.showModal();
  }
  async function submit() {
    if (!selected || busy || stale || done) return;
    busy = true;
    outcome = data?.sendReport ? 'Mengirim laporan…' : 'Menyimpan laporan…';
    try {
      const result = await sharing<Result>('report', {...target(),pin:{...selected.pin},
        confirmed:true,report:{requestId,reason,note:note.trim()}});
      if (disposed) return;
      done = true;
      outcome = result.status === 'saved' ? 'Laporan tersimpan di perangkat ini.'
        : result.status === 'delivered' ? 'Laporan terkirim.'
        : 'Batas laporan tercapai. Coba lagi dalam ' + Math.ceil((result.retryAfterSeconds ?? 300)/60) + ' menit.';
    } catch (error) {
      if (disposed) return;
      const errorText = failure(error);
      outcome = stale ? errorText : 'Laporan belum terkonfirmasi. Periksa kembali nanti.';
      done = true;
    } finally { busy = false; }
  }
  onMount(() => {
    void load();
    return () => { disposed = true; dialog.close(); };
  });
</script>

<section class="sharing-panel" aria-label="Akun Steam Sharing" aria-busy={busy}>
  <div class="sharing-heading">
    <h2>Steam Sharing</h2>
    <button class="rules" onclick={() => visit.reread = true}>Aturan Penggunaan</button>
  </div>
  {#if data}
    {#each data.accounts as row, i (row.pin.accountId)}
      <div class="sharing-row">
        <div>
          <span class="eyebrow">{i ? 'Launcher tertaut' : data.website ? 'Akun website' : 'Akun lokal'}</span>
          <h3>{row.platform} · {row.pin.accountId.slice(0,8)}</h3>
          <p class="guard-status" role="status">{statuses[row.status] ?? statuses.unavailable}</p>
        </div>
        <div class="sharing-actions">
          {#if row.status !== 'not_required'}
            <button class="back-button" disabled={busy || stale} onclick={() => check(row)}>Periksa status</button>
          {/if}
          <button class="back-button" disabled={busy || stale} onclick={() => open(row)}>Laporkan Masalah</button>
        </div>
      </div>
    {/each}
  {:else if busy}<p role="status">Memuat akun…</p>{/if}
  {#if message}
    <p role="alert">{message}</p>
    {#if !stale && !data}<button class="back-button" onclick={load}>Coba lagi</button>{/if}
  {/if}
</section>
<dialog class="sharing-report" bind:this={dialog} aria-labelledby="report-title" oncancel={e => {if (busy) e.preventDefault();}}>
  <h2 id="report-title">Laporkan Masalah</h2>
  <p>{selected?.platform} · {selected?.pin.accountId.slice(0,8)}</p>
  {#if !done}
    <label>Kendala
      <select bind:value={reason} disabled={busy}>
        <option value="credentials_invalid">Tidak bisa masuk</option>
        <option value="guard_code_failed">Verifikasi gagal</option>
        <option value="locked">Akun terkunci</option>
        <option value="banned">Akun diblokir</option>
        <option value="password_changed">Sandi berubah</option>
        <option value="slow_response">Respons lambat</option>
        <option value="other">Kendala lain</option>
      </select>
    </label>
    <label>Catatan (opsional)
      <textarea disabled={busy} maxlength="2000" bind:value={note} placeholder="Jangan sertakan sandi atau kode verifikasi."></textarea>
    </label>
    {#if !data?.sendReport}<p>Laporan ini disimpan di perangkat ini.</p>
    {:else}<p>Referensi akun, kendala dan catatan akan dikirim ke pengelola.</p>{/if}
  {/if}
  {#if outcome}<p role="status">{outcome}</p>{/if}
  <div class="sharing-actions">
    <button class="back-button" disabled={busy} onclick={() => dialog.close()}>{done ? 'Selesai' : 'Batal'}</button>
    {#if !done}<button class="primary-button" disabled={busy} onclick={submit}>{data?.sendReport ? 'Kirim Laporan' : 'Simpan Laporan'}</button>{/if}
  </div>
</dialog>
