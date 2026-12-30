<script lang="ts">
  import OperationControls from './OperationControls.svelte';
  import { tick, untrack } from 'svelte';
  import CatalogCard from './CatalogCard.svelte';
  import { browse, catalog, categories, refreshSources, todaySeed, GameOperationFeedback, type Listing, type Target } from './browse.svelte';
  import { tabs, visit } from './sharing.svelte';

  let { kind, active, open }: { kind: 'library' | 'bypass' | 'sharing'; active: boolean; open: (target: Target) => void } = $props();
  let search = $state('');
  let category = $state(untrack(() => kind === 'sharing' ? 'steam-sharing' : 'all'));
  let standard = $state(true);
  let premium = $state(true);
  let data = $state<Listing>();
  let error = $state(false);
  let busy = $state(false);
  let panel: HTMLElement;
  let width = $state(0);
  const limit = $derived(kind === 'library' ? 10 : Math.max(1, Math.min(6, Math.floor((width + 16) / 184))) * 10);
  let version = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let loaded = '';
  let pending = 1;
  function select(value: string) {
    if (category === value) return;
    if (kind === 'sharing') visit.category = value;
    if (kind === 'bypass') visit.bypass = value.startsWith('steam-');
    category = value;
    pending = 1;
    data = undefined;
    loaded = '';
  }
  function key(revision = catalog.revision, capacity = limit) { return [revision, capacity, todaySeed(), search, category, standard, premium].join('|'); }

  async function load(page = 1, paging = false) {
    clearTimeout(timer);
    pending = page;
    const current = ++version;
    const requested = key();
    busy = true;
    error = false;
    try {
      const request = {kind: kind === 'sharing' ? 'bypass' : kind, search: search.trim(), page};
      const result = await browse<Listing>(kind === 'library' ? request : {
        ...request, category, standard, premium, limit, day: todaySeed()
      });
      if (current !== version || requested !== key()) return;
      loaded = requested;
      data = result;
      await tick();
      if (current !== version) return;
      void refreshSources();
      if (paging) {
        panel.closest('main')?.scrollTo(0, 0);
        panel.querySelector<HTMLElement>('.game-card')?.focus({preventScroll: true});
      }
    } catch {
      if (current === version) error = true;
    } finally {
      if (current === version) busy = false;
    }
  }

  function debounce() {
    clearTimeout(timer);
    pending = 1;
    version++;
    busy = true;
    timer = setTimeout(() => void load(), 220);
  }

  $effect(() => {
    if (!active || !width) return;
    if (kind === 'sharing' && category !== visit.category) select(visit.category);
    const selected = category;
    const revision = catalog.revision;
    const capacity = limit;
    untrack(() => {
      if (selected && (kind === 'library' || loaded !== key(revision, capacity))) void load(pending);
    });
    return () => { clearTimeout(timer); version++; busy = false; };
  });
</script>

<section bind:this={panel} bind:clientWidth={width} class="collection" inert={!active} aria-label={kind === 'library' ? 'Koleksi' : 'Pilihan Bypass'}>
  {#if kind === 'library'}<OperationControls />{/if}
  {#if kind === 'sharing'}
    <div class="sharing-tabs">
      {#each tabs as [id, label]}
        <button aria-pressed={category === id} onclick={() => select(id)}>{label}</button>
      {/each}
      <button class="rules" onclick={() => visit.reread = true}>Aturan Penggunaan</button>
    </div>
  {/if}
  <form class="games-toolbar" onsubmit={e => {e.preventDefault(); void load();}}>
    {#if kind !== 'library'}
      <select aria-label="Kategori" class={{'compact-select':kind === 'sharing'}} value={category} onchange={e => select(e.currentTarget.value)}>
        {#each categories.filter(([id]) => kind !== 'sharing' || id.startsWith('steam-sharing')) as [id, label]}<option value={id}>{label}</option>{/each}
      </select>
    {/if}
    <label class="search-field">
      <input type="search" aria-label="Cari di koleksi" placeholder="Nama game atau AppID" maxlength="128" bind:value={search} oninput={debounce} />
    </label>
    <button class="back-button" type="submit">Cari</button>
    {#if kind === 'bypass' && !category.startsWith('steam-')}
      <div class="tiers">
        <label><input type="checkbox" bind:checked={standard} onchange={() => tick().then(() => load())} /> Standard</label>
        <label><input type="checkbox" bind:checked={premium} onchange={() => tick().then(() => load())} /> Premium</label>
      </div>
    {/if}
    <p class="filter-hint" role="status">
      {#if busy}Memuat game…
      {:else if data}{data.total} game{data.fixed !== undefined ? ' · ' + data.fixed + ' fix aktif di Library' : ''}{/if}
    </p>
  </form>
  {#if error}
    <div role="alert">{GameOperationFeedback.LoadFailed} <button class="back-button" onclick={() => load(pending)}>Coba lagi</button></div>
  {:else if data?.items.length}
    <div class="games-grid">{#each data.items as card}<CatalogCard {card} {open} />{/each}</div>
    {#if data.pages > 1}
      <div class="games-pager">
        <button class="back-button" disabled={busy || data.page === 1} onclick={() => load(data!.page - 1, true)}>Sebelumnya</button>
        <span>Halaman {data.page} dari {data.pages}</span>
        <button class="back-button" disabled={busy || data.page === data.pages} onclick={() => load(data!.page + 1, true)}>Berikutnya</button>
      </div>
    {/if}
  {:else if !busy}
    <div class="games-message">{kind === 'library' && !search ? 'Library masih kosong.' : 'Game tidak ditemukan.'}</div>
  {/if}
</section>
