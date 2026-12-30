<script lang="ts">
  import { onDestroy } from 'svelte';
  import { operation, perform, cancelOperation, gameJob, runPackage, leavePackage } from './operations.svelte';
  let {game}: {game?:{appId:number; installed:boolean}}=$props();
  let dialog = $state<HTMLDialogElement>();
  let removing = $state(false);
  let active = true;
  onDestroy(() => {
    active = false;
    if (game) leavePackage(game.appId);
  });
  async function checkOnline(id:number) {
    const result = await runPackage(id,'check');
    if (!active || (result !== 'available' && result !== 'present')) return;
    removing = result === 'present';
    dialog?.showModal();
  }
</script>

<div class="operations" aria-label="Operasi Steam uji">
  <span>Simulasi Steam</span>
  {#if game}
    <button class="back-button" disabled={operation.busy}
      onclick={() => game && perform({kind:game.installed?'remove':'add',id:game.appId})}>
      {game.installed?'Remove Game':'Add Game'}
    </button>
    <button class="back-button" disabled={operation.busy} onclick={() => game && checkOnline(game.appId)}>Online-Fix</button>
    <dialog bind:this={dialog} aria-labelledby="online-title">
      <h2 id="online-title">{removing ? 'Hapus Online-Fix?' : 'Terapkan Online-Fix?'}</h2>
      <p>{removing ? 'Pulihkan file game dari cadangan yang tersedia.' : 'Simpan cadangan sebelum menerapkan perubahan pada game.'}</p>
      <form method="dialog" class="routes">
        <button class="back-button">Batal</button>
        <button class="primary-button" onclick={() => game && runPackage(game.appId,removing?'remove':'apply')}>{removing?'Hapus':'Terapkan'}</button>
      </form>
    </dialog>
  {/if}
  <button class="back-button" disabled={operation.busy} onclick={() => perform({kind:'restart'})}>Restart Steam</button>
  {#if operation.busy}
    {#if gameJob.id && gameJob.percent}
      <progress aria-label="Progres Online-Fix" max="100" value={gameJob.percent}></progress>
    {/if}
    <button class="back-button" onclick={cancelOperation}>Batalkan</button>
  {/if}
  {#if operation.message}
    <span role={operation.failed?'alert':'status'}>{operation.message}</span>
  {:else if operation.status?.pending}
    <span>Restart Steam untuk menerapkan perubahan.</span>
  {/if}
</div>
