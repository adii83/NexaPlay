<script lang="ts">
  import { tick, untrack } from 'svelte';
  import CatalogCard from './CatalogCard.svelte';
  import { browse, catalog, refreshSources, GameOperationFeedback, type Target, type Home } from './browse.svelte';
  let { active, open, games }: { active: boolean; open: (item: Target) => void; games: () => void } = $props();
  let data = $state<Home>();
  let width = $state(0);
  let error = $state(false);
  let busy = $state(false);
  let version = 0;
  let loaded = -1;
  const hero = $derived(data?.recent.find(c => c.poster || c.libraryCapsule) ?? data?.recent[0]);
  const batch = $derived(Math.max(1, Math.min(6, Math.floor((width + 16) / 184))) * 8);

  async function load(more = false) {
    const current = ++version;
    const revision = catalog.revision;
    const offset = more ? data?.popular.length ?? 0 : 0;
    busy = true;
    error = false;
    try {
      const result = await browse<Home>({kind: 'home', offset, limit: batch});
      if (version !== current || catalog.revision !== revision) return;
      if (more && data) result.popular = [...data.popular, ...result.popular];
      data = result;
      loaded = revision;
      await tick();
      if (version !== current) return;
      catalog.rendered = true;
      void refreshSources();
      if (!more && result.recent.length) {
        const art = await browse<Record<string,string>>({kind:'recentArt'}).catch(() => null);
        if (art && current === version && catalog.revision === revision && data) {
          for (const row of data.recent) if (art[row.appId]) row.poster = art[row.appId];
        }
      }
    } catch {
      if (current === version) error = true;
    } finally {
      if (current === version) busy = false;
    }
  }

  $effect(() => {
    if (!active || !width) return;
    const revision = catalog.revision;
    untrack(() => { if (revision !== loaded) void load(); });
    return () => { version++; busy = false; };
  });
</script>

<section class="home-panel" bind:clientWidth={width} aria-label="Pilihan game">
  {#if hero}
    <button class="hero" type="button" onclick={() => open(hero!)}>
      {#if hero.poster || hero.libraryCapsule}
        {#key hero.poster || hero.libraryCapsule}
          <img src={hero.poster || hero.libraryCapsule || ''} alt="" onerror={e => e.currentTarget.setAttribute('hidden', '')} />
        {/key}
      {/if}
      <span class="hero-copy">
        <span class="eyebrow">Pilihan terbaru</span>
        <strong>{hero.name}</strong>
        <span class="hero-link">Lihat detail →</span>
      </span>
    </button>
  {:else if data && data.total === 0}
    <div class="hero"><div class="hero-copy">
      <span class="eyebrow">NexaPlay</span>
      <strong>Temukan game favoritmu</strong>
      <button type="button" class="hero-link" onclick={games}>Jelajahi Games →</button>
    </div></div>
  {/if}
  {#if data?.recent.length}
    <h2>Recent</h2>
    <div class="recent-strip">
      {#each data.recent as card}<CatalogCard {card} {open} />{/each}
    </div>
  {/if}
  {#if data?.popular.length}
    <div class="section-label"><h2>Popular</h2><button class="back-button" onclick={games}>Semua game →</button></div>
    <div class="games-grid popular">{#each data.popular as card}<CatalogCard {card} {open} />{/each}</div>
    {#if data.popular.length < data.total}
      <button class="primary-button" disabled={busy} onclick={() => load(true)}>Tampilkan lebih banyak</button>
    {/if}
  {/if}
  {#if busy}<p role="status">Memuat game…</p>{/if}
  {#if error}<div role="alert">{GameOperationFeedback.LoadFailed} <button class="back-button" onclick={() => load()}>Coba lagi</button></div>{/if}
</section>
