<script lang="ts">
  import { onMount } from 'svelte';
  import { sharing, visit } from './sharing.svelte';
  let { cancel }: {cancel: () => void} = $props();
  let dialog: HTMLDialogElement;
  let read = $state(false);
  let remember = $state(false);
  let saving = $state(false);
  let failed = $state(false);
  let disposed = false;
  function dismiss() {
    if (saving) return;
    if (visit.reread) visit.reread = false;
    else cancel();
  }
  async function accept() {
    if (!read || saving) return;
    saving = true;
    if (remember) {
      try { await sharing('remember', {confirmed:true}); }
      catch { failed = true; saving = false; return; }
    }
    if (!disposed) visit.accepted = true;
  }
  onMount(() => {
    if (visit.reread) dialog.showModal();
    else void sharing<{show:boolean}>('notice').catch(() => ({show:true})).then(result => {
      if (disposed) return;
      if (result.show) dialog.showModal();
      else visit.accepted = true;
    });
    return () => { disposed = true; dialog.close(); };
  });
</script>

<dialog class="sharing-notice" aria-labelledby="sharing-notice-title" bind:this={dialog}
  oncancel={e => {e.preventDefault(); dismiss();}}>
  <span class="eyebrow">Steam Sharing</span>
  <h2 id="sharing-notice-title">Aturan Penggunaan</h2>
  <ul>
    <li>Gunakan hanya akun yang diizinkan pemiliknya.</li>
    <li>Jangan mengubah sandi, email, atau pengaturan keamanan.</li>
    <li>Jaga kerahasiaan akun. Jangan membagikan data masuk atau kode verifikasi.</li>
  </ul>
  {#if !visit.reread}
    <label><input type="checkbox" bind:checked={read} /> Saya sudah membaca dan menyetujui aturan</label>
    <label><input type="checkbox" bind:checked={remember} /> Jangan tampilkan pengingat selama 2 hari</label>
    {#if failed}<p role="alert">Pilihan belum tersimpan. Coba lagi.</p>{/if}
  {/if}
  <div class="sharing-actions">
    <button class="back-button" disabled={saving} onclick={dismiss}>{visit.reread ? 'Tutup' : 'Kembali'}</button>
    {#if !visit.reread}<button class="primary-button" disabled={!read || saving} onclick={accept}>Lanjutkan</button>{/if}
  </div>
</dialog>