<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { invoke, isTauri } from '@tauri-apps/api/core';
  import { access, account, guidance, type Session, type Snapshot } from './account.svelte';

  let { unlocked }: { unlocked: () => void } = $props();
  let busy = $state(true);
  let startup = $state(true);
  let entry = $state(false);
  let key = $state('');
  let message = $state('');
  let input = $state<HTMLInputElement>();
  let verifying = $state(false);
  let submitted = false;

  async function check(activate = false) {
    if (submitted) return;
    submitted = true;
    busy = true;
    startup = !activate;
    message = '';
    try {
      if (!isTauri()) throw new Error();
      const shell = await invoke<{ schemaVersion: number; profile: string; mode: string }>('shell_status', {request:{schemaVersion:1}});
      if (shell.schemaVersion !== 1 || shell.profile !== 'migration' || shell.mode !== 'fixture') throw new Error();
      verifying = true;
      const response = await (activate ? account<Session>('activate', { key }) : account<Session>('startup'));
      verifying = false;
      access.development = response.development;
      if (response.status === 'valid' && response.plan) {
        key = '';
        const info = await account<Snapshot>('settings').catch(() => null);
        access.compact = info?.compact ?? false;
        access.update = info?.latest ?? undefined;
        access.plan = response.plan;
        unlocked();
        return;
      }
      entry = !response.development && (activate || ['unknown','invalid','banned','reset','notFound'].includes(response.status));
      message = guidance[response.status] ?? 'Aktivasi gagal. Coba lagi.';
    } catch {
      message = 'Aplikasi belum siap. Coba lagi.';
    } finally {
      busy = verifying = submitted = false;
      await tick();
      input?.focus();
    }
  }

  async function cancel() {
    verifying = false;
    await account('cancel').catch(() => {});
  }
  onMount(() => { void check(); });
</script>

<main class="license-gate">
  <section class="license-box" aria-labelledby="license-title">
    <div class="license-brand"><img src="/logo.png" width="36" height="36" alt="" /> NexaPlay</div>
    <h1 id="license-title">{busy ? (startup ? 'Memeriksa lisensi' : 'Mengaktifkan lisensi') : entry ? 'Aktivasi lisensi' : 'Verifikasi lisensi'}</h1>
    {#if busy}
      <progress aria-label="Memeriksa lisensi"></progress>
      {#if verifying}<button class="back-button" onclick={cancel}>Batalkan</button>{/if}
    {:else}
      {#if message}<p role="alert">{message}</p>{/if}
      {#if entry}
        <form onsubmit={e => { e.preventDefault(); void check(true); }}>
          <label for="license-key">Kunci lisensi</label>
          <input id="license-key" bind:this={input} type="password" bind:value={key} autocomplete="off" maxlength="256" spellcheck="false" required />
          <button class="primary-button" disabled={!key.trim()}>Aktifkan</button>
        </form>
      {:else}
        <button class="primary-button" onclick={() => check()}>Coba lagi</button>
        {#if !access.development}
          <button class="back-button" onclick={() => {entry = true; message = '';}}>Masukkan kunci baru</button>
        {/if}
      {/if}
    {/if}
  </section>
</main>
