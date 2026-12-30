<script lang="ts">
  import { onDestroy } from 'svelte';
  import type { Selection } from './browse.svelte';
  import { operation, gameJob, cancelOperation, leavePackage, runPackage } from './operations.svelte';

  let { id, selection }: { id: number; selection: Selection } = $props();
  let dialog: HTMLDialogElement;
  onDestroy(() => leavePackage(id));
</script>

<div class="operations" aria-label="Bypass game uji">
  <span>Simulasi Steam</span>
  <button class="back-button" disabled={operation.busy} onclick={() => dialog.showModal()}>Mulai Bypass</button>
  <dialog bind:this={dialog} aria-labelledby="bypass-title">
    <h2 id="bypass-title">Terapkan Bypass?</h2>
    <p>File game dapat diganti. Tutup game sebelum melanjutkan.</p>
    <form method="dialog" class="routes">
      <button class="back-button">Batal</button>
      <button class="primary-button" onclick={() => runPackage(id, selection)}>Lanjutkan</button>
    </form>
  </dialog>
  {#if gameJob.id === id}
    {#if operation.busy}
      <progress aria-label="Progres Bypass" max="100" value={gameJob.percent}></progress>
      <button class="back-button" onclick={cancelOperation}>Batalkan</button>
    {/if}
    {#if operation.message}
      <span role={operation.failed ? 'alert' : 'status'}>{operation.message}</span>
    {/if}
  {/if}
</div>
