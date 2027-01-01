<script lang="ts">
  import { invoke, isTauri } from '@tauri-apps/api/core';
  import { tick, untrack } from 'svelte';

  import { catalog, refreshSources, todaySeed, type Target } from './browse.svelte';
  let { active, open }: { active: boolean; open: (item: Target) => void } = $props();

  type GameCard = {
    appId: number;
    name: string;
    genre: string[];
    priceNormalized: number;
    priceDisplay: string;
    libraryCapsule: string | null;
    premium: boolean;
    protection: boolean;
    hasDenuvo: boolean;
    requiresThirdParty: boolean;
  };

  type CatalogPage = { items: GameCard[]; totalCount: number; catalogVersion: number };

  const genres = [
    'Indie', 'Action', 'Casual', 'Adventure', 'RPG', 'Strategy', 'Sports', 'Racing',
    'Massively Multiplayer', 'Design & Illustration', 'Web Publishing', 'Utilities', 'Education',
    'Game Development', 'Simulation', 'Violent', 'Video Production', 'Audio Production',
    'Software Training', 'Gore', 'Movie', 'Photo Editing', 'Sexual Content', 'Nudity', 'Episodic',
    'Tutorial', 'Documentary', 'Accounting'
  ];
  function aliases(genre: string) {
    if (genre === 'Massively Multiplayer') return [genre, 'MMO', 'MMORPG'];
    if (genre === 'RPG') return [genre, 'Role-Playing'];
    return ['Sports','Racing','Simulation','Indie','Adventure','Action','Strategy','Casual'].includes(genre)
      ? [genre, genre + ' Game'] : [genre];
  }
  let panel: HTMLElement;
  let width = $state(0);
  const capacity = $derived(width ? Math.max(3, Math.min(6, Math.floor((width + 16) / 184))) * 10 : 0);
  let pageSize = $state(0);
  let search = $state('');
  let tier = $state('all');
  let protection = $state('all');
  let selected = $state<string[]>([]);
  let expanded = $state(false);
  let currentPage = $state(1);
  let totalCount = $state(0);
  let items = $state<GameCard[]>([]);
  let busy = $state(false);
  let error = $state('');
  let generation = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let next: CatalogPage | undefined;
  let revision = -1;
  let posters: HTMLImageElement[] = [];

  function requestCover(id: number) {
    const width = devicePixelRatio > 1.5 ? 400 : devicePixelRatio > 1 ? 300 : 200;
    return invoke<ArrayBuffer>('games_cover', {request: {schemaVersion: 1, appId: id, width}});
  }

  function cover(node: HTMLImageElement, card: GameCard) {
    const source = card.libraryCapsule;
    if (!source) return;
    if (!isTauri() || !source.startsWith('https://')) {
      node.src = source;
      return;
    }
    let disposed = false;
    const observer = new IntersectionObserver(entries => {
      if (!entries.some(entry => entry.isIntersecting)) return;
      observer.disconnect();
      void requestCover(card.appId).then(bytes => {
        if (disposed) return;
        const reader = new FileReader();
        reader.onload = () => { if (!disposed) node.src = String(reader.result); };
        reader.readAsDataURL(new Blob([bytes], {type: 'image/png'}));
      }).catch(() => { if (!disposed) node.src = source; });
    }, {rootMargin: '200px'});
    observer.observe(node);
    return () => { disposed = true; observer.disconnect(); };
  }

  let browseDate = 0;
  let interrupted = false;
  const totalPages = $derived(Math.max(1, Math.ceil(totalCount / (pageSize || 1))));
  const searchTooShort = $derived(search.trim().length > 0 && search.trim().length < 3 && !/^[+-]?\d+$/.test(search.trim()));
  const filters = $derived(selected.length + Number(tier !== 'all') + Number(protection !== 'all'));

  function previewItems(): GameCard[] {
    return [
      { appId: 10, name: 'Counter-Strike', genre: ['Action'], priceNormalized: 69999, priceDisplay: 'Rp 69.999', libraryCapsule: null, premium: false, protection: false, hasDenuvo: false, requiresThirdParty: false },
      { appId: 20, name: 'Team Fortress Classic', genre: ['Action'], priceNormalized: 47499, priceDisplay: 'Rp 47.499', libraryCapsule: null, premium: false, protection: false, hasDenuvo: false, requiresThirdParty: false },
    ];
  }

  function invalidate() {
    clearTimeout(timer);
    generation++;
    next = undefined;
    for (const poster of posters) poster.removeAttribute('src');
    posters = [];
  }

  function fetchPage(page: number): Promise<CatalogPage> {
    if (!isTauri()) {
      const rows = previewItems().filter(item => (!search || item.name.toLowerCase().includes(search.trim().toLowerCase())
        || String(item.appId) === search.trim()) && (tier === 'all' || item.premium === (tier === 'premium'))
        && (protection === 'all' || item.protection === (protection === 'protected'))
        && (!selected.length || selected.some(g => item.genre.includes(g))));
      return Promise.resolve({items: rows, totalCount: rows.length, catalogVersion: 0});
    }
    return invoke<CatalogPage>('games_query', {
      request: {
        schemaVersion: 1,
        search: search.trim(),
        premium: tier === 'all' ? null : tier === 'premium',
        protection: protection === 'all' ? null : protection === 'protected',
        genres: selected.flatMap(aliases),
        applyDefaultPriceFloor: !search.trim(),
        offset: (page - 1) * pageSize,
        limit: pageSize,
        orderSeed: browseDate,
      }
    });
  }

  async function prefetch(page: number, request: number) {
    try {
      const result = await fetchPage(page);
      if (request !== generation || !active) return;
      next = result;
      for (const card of result.items.slice(0, 4)) {
        if (!card.libraryCapsule) continue;
        if (isTauri() && card.libraryCapsule.startsWith('https://')) {
          void requestCover(card.appId).catch(() => {});
          continue;
        }
        const image = new Image();
        image.fetchPriority = 'low';
        image.src = card.libraryCapsule;
        posters.push(image);
      }
    } catch {
      // A foreground request will retry if the user advances.
    }
  }

  async function load(page: number, paging = false) {
    const cached = paging && page === currentPage + 1 ? next : undefined;
    invalidate();
    if (!active || !pageSize) return;
    const request = generation;
    error = '';
    if (searchTooShort) {
      items = [];
      totalCount = 0;
      currentPage = 1;
      busy = false;
      return;
    }
    busy = true;
    try {
      let result = cached ?? await fetchPage(page);
      if (request !== generation) return;
      const last = Math.max(1, Math.ceil(result.totalCount / pageSize));
      if (page > last) {
        page = last;
        result = await fetchPage(page);
        if (request !== generation) return;
      }
      items = result.items;
      totalCount = result.totalCount;
      currentPage = page;
      void tick().then(refreshSources);
      if (paging) {
        await tick();
        if (request !== generation) return;
        panel.closest('main')?.scrollTo(0, 0);
        panel.querySelector<HTMLElement>('.game-card')?.focus({preventScroll: true});
      }
      if (page < totalPages) timer = setTimeout(() => void prefetch(page + 1, request), 200);
    } catch {
      if (request === generation) {
        items = [];
        totalCount = 0;
        error = 'Games belum dapat dimuat. Coba lagi.';
      }
    } finally {
      if (request === generation) busy = false;
    }
  }

  function apply() {
    currentPage = 1;
    void load(1);
  }

  function debounce(value: string) {
    invalidate();
    search = value;
    if (searchTooShort) return apply();
    busy = true;
    timer = setTimeout(apply, 220);
  }

  function reset() {
    search = '';
    selected = [];
    tier = protection = 'all';
    apply();
  }

  $effect(() => {
    if (!active || !capacity) return;
    const size = capacity;
    const currentRevision = catalog.revision;
    untrack(() => {
      const date = todaySeed();
      if (date !== browseDate) currentPage = 1;
      const reload = revision !== currentRevision || interrupted || date !== browseDate || size !== pageSize;
      revision = currentRevision;
      browseDate = date;
      pageSize = size;
      if (reload) void load(currentPage);
    });
    return () => {
      interrupted = busy;
      invalidate();
    };
  });
</script>

<section class="games-panel" aria-labelledby="page-title" bind:this={panel} bind:clientWidth={width}>
  <form class="games-toolbar" onsubmit={event => { event.preventDefault(); apply(); }}>
    <button class="back-button" type="button" aria-expanded={expanded} aria-controls="filters" onclick={() => expanded = !expanded}>
      <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><path d="M3 4h18v3l-7 7v6l-4 1v-7L3 7z"/></svg>
      Filter{filters ? ' (' + filters + ')' : ''}
    </button>
    <label class="search-field">
      <input value={search} oninput={event => debounce(event.currentTarget.value)} type="search" maxlength="128"
        placeholder="Nama game atau AppID" aria-label="Cari game" aria-describedby="search-hint" />
    </label>
    <button class="back-button" type="submit" aria-label="Cari">
      <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><circle cx="10" cy="10" r="7"/><path d="m15 15 6 6"/></svg>
    </button>
    <div id="filters" hidden={!expanded}>
      <div class="games-options">
        <label>Tingkat
          <select bind:value={tier} onchange={() => void tick().then(apply)}>
            <option value="all">Semua</option><option value="standard">Standard</option><option value="premium">Premium</option>
          </select>
        </label>
        <label>Proteksi
          <select bind:value={protection} onchange={() => void tick().then(apply)}>
            <option value="all">Semua</option><option value="protected">Denuvo</option><option value="plain">Tanpa Denuvo</option>
          </select>
        </label>
        <button class="back-button" type="button" onclick={reset}>Atur ulang</button>
      </div>
      <fieldset><legend>Genre</legend>
        {#each genres as genre}
          <label><input type="checkbox" bind:group={selected} value={genre} onchange={() => void tick().then(apply)} /> {genre}</label>
        {/each}
      </fieldset>
    </div>
    <p id="search-hint" class="filter-hint" role="status">
      {searchTooShort ? 'Masukkan minimal 3 karakter atau AppID.' : busy ? 'Memuat Games…' : totalCount.toLocaleString('id-ID') + ' game'}
    </p>
  </form>
  {#if error}
    <div class="games-message" role="alert"><p>{error}</p><button class="primary-button" type="button" onclick={() => load(currentPage)}>Coba lagi</button></div>
  {:else if !busy && items.length === 0 && !searchTooShort}
    <div class="games-message"><h2>Game tidak ditemukan</h2><p class="secondary">Ubah pencarian atau filter untuk melihat hasil lain.</p></div>
  {:else}
    <div class="games-grid" aria-busy={busy}>
      {#each items as item (item.appId)}
        <button type="button" class="game-card" onclick={() => open(item)} aria-label={item.name + ', AppID ' + item.appId}>
          <div class="game-art">
            <span aria-hidden="true">{item.name.slice(0, 1)}</span>
            {#if item.libraryCapsule}
              {#key item.libraryCapsule}
                <img {@attach node => cover(node, item)} alt="" width="200" height="300" loading="lazy" decoding="async"
                  onerror={event => event.currentTarget.setAttribute('hidden', '')} />
              {/key}
            {/if}
            <span class="badge">{item.premium ? 'Premium' : 'Standard'}</span>
            {#if item.protection}<span class="badge protected">Denuvo</span>{/if}
          </div>
          <div class="game-card-body">
            <h2 title={item.name}>{item.name}</h2>
            <p class="game-meta">AppID {item.appId} · {item.priceDisplay}</p>
          </div>
        </button>
      {/each}
    </div>
  {/if}
  {#if totalPages > 1}
    <form class="games-pager" aria-label="Halaman Games" onsubmit={event => {
      event.preventDefault();
      const field = event.currentTarget.elements.namedItem('page') as HTMLInputElement;
      if (!busy) void load(field.valueAsNumber, true);
    }}>
      <button class="back-button" type="button" onclick={() => load(currentPage - 1, true)} disabled={busy || currentPage <= 1}>Sebelumnya</button>
      <label>Halaman {#key currentPage}<input name="page" value={currentPage} type="number" min="1" max={totalPages} required />{/key} dari {totalPages}</label>
      <button class="back-button" type="button" onclick={() => load(currentPage + 1, true)} disabled={busy || currentPage >= totalPages}>Berikutnya</button>
    </form>
  {/if}
</section>
