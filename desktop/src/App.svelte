<script lang="ts">
  import { onMount, tick, untrack } from 'svelte';
  import { perform, resetOperations } from './operations.svelte';
  import SharingNotice from './SharingNotice.svelte';
  import { tabs, visit } from './sharing.svelte';
  import LicenseGate from './LicenseGate.svelte';
  import SettingsPanel from './SettingsPanel.svelte';
  import { access } from './account.svelte';
  import { catalog, resetCatalogSession } from './browse.svelte';
  import { pages, pageFromHash, navigationDepth, navigationState, type PageId } from './navigation';
  import GamesPanel from './GamesPanel.svelte';

  import HomePanel from './HomePanel.svelte';
  import CollectionPanel from './CollectionPanel.svelte';
  import DetailPanel from './DetailPanel.svelte';
  import type { Target } from './browse.svelte';

  let updateDialog = $state<HTMLDialogElement>();
  let updateShown = false;
  let current = $state<PageId>('home');
  let visited = $state<Partial<Record<PageId, boolean>>>({});
  let detail = $state<Target>();
  const positions = new Map<number, { top: number; focus?: WeakRef<Element> }>();
  let transition = 0;
  let depth = $state(0);
  let heading = $state<HTMLHeadingElement>();
  let content = $state<HTMLElement>();
  const page = $derived(pages.find(item => item.id === current) ?? pages[0]);
  $effect(() => {
    if (access.plan) untrack(() => { void perform({kind:'startup'}); });
  });

  async function showPage(id: PageId, nextDepth: number, target?: Target, restore = false, initial = false) {
    const serial = ++transition;
    if (!initial && content) positions.set(depth, {top: content.scrollTop, focus: document.activeElement ? new WeakRef(document.activeElement) : undefined});
    current = id;
    visited[id] = true;
    detail = target;
    depth = nextDepth;
    document.title = (target ? 'Detail game' : page.label) + ' | NexaPlay Migration';
    await tick();
    if (serial !== transition || initial || !content) return;
    const saved = restore ? positions.get(depth) : undefined;
    content.scrollTop = saved?.top ?? 0;
    const focus = saved?.focus?.deref();
    if (focus instanceof HTMLElement && content.contains(focus) && focus.offsetWidth) {
      focus.focus({preventScroll: true});
    } else heading?.focus({preventScroll: true});
  }

  const inSharing = $derived(current === 'sharing' || (current === 'bypass' && visit.bypass) || !!detail?.category?.startsWith('steam-'));
  $effect(() => {
    if (!access.plan || !inSharing) {
      visit.accepted = false;
      visit.reread = false;
    }
  });

  function go(id: PageId, target?: Target) {
    if (id === current && !detail && !target) return;
    const nextDepth = depth + 1;
    const selected = target ? {appId: target.appId, category: target.category, selection: target.selection ? {...target.selection} : undefined} : undefined;
    history.pushState({...navigationState(nextDepth), selected}, '', '#' + id);
    void showPage(id, nextDepth, selected);
  }

  function open(item: Target) { go(current, item); }

  function navigate(event: MouseEvent, id: PageId) {
    event.preventDefault();
    go(id);
  }

  function back() {
    if (depth > 0) history.back();
  }

  function skipToContent(event: MouseEvent) {
    event.preventDefault();
    heading?.focus();
  }

  function unlocked() {
    const id = pageFromHash(location.hash);
    history.replaceState(navigationState(0), '', '#' + id);
    void showPage(id, 0, undefined, false, true);
  }

  function locked() {
    transition++;
    visited = {};
    visit.bypass = false;
    visit.category = tabs[0][0];
    detail = undefined;
    depth = 0;
    positions.clear();
    access.plan = undefined;
    access.update = undefined;
    resetCatalogSession();
    resetOperations();
    history.replaceState(navigationState(0), '', '#home');
  }

  $effect(() => {
    if (access.plan && access.update && current === 'home' && !detail && catalog.rendered && updateDialog && !updateShown) {
      updateShown = true;
      updateDialog.showModal();
    }
  });

  onMount(() => {
    history.scrollRestoration = 'manual';
    function onPopState() {
      if (!access.plan) return;
      const id = pageFromHash(location.hash);
      const restoredDepth = navigationDepth(history.state);
      void showPage(id, restoredDepth, restoredDepth ? history.state?.selected : undefined, true);
    }
    function keyboard(event: KeyboardEvent) {
      if (event.altKey && event.key === 'ArrowLeft' && depth > 0) {
        event.preventDefault();
        back();
      }
    }
    function onHashChange() {
      if (!access.plan) return;
      if (location.hash === `#${current}`) return;
      const id = pageFromHash(location.hash);
      history.replaceState(navigationState(0), '', `#${id}`);
      void showPage(id, 0);
    }
    window.addEventListener('keydown', keyboard);
    window.addEventListener('popstate', onPopState);
    window.addEventListener('hashchange', onHashChange);
    return () => {
      window.removeEventListener('keydown', keyboard);
      window.removeEventListener('popstate', onPopState);
      window.removeEventListener('hashchange', onHashChange);
    };
  });
</script>

{#if !access.plan}
  <LicenseGate {unlocked} />
{:else}
{#if inSharing && (!visit.accepted || visit.reread)}
  <SharingNotice cancel={() => depth ? history.back() : go('home')} />
{/if}
<dialog bind:this={updateDialog} aria-labelledby="update-title">
  <h2 id="update-title">Update tersedia</h2>
  <p>NexaPlay {access.update} tersedia. Lihat informasi versi di Settings.</p>
  <form method="dialog">
    <button class="back-button">Nanti</button>
    <button class="primary-button" onclick={() => go('settings')}>Lihat versi</button>
  </form>
</dialog>
<a class="skip-link" href="#page-title" onclick={skipToContent}>Lewati navigasi</a>
<div class={["shell", {compact: access.compact}]}>
  <aside class="sidebar">
    <a class="brand" href="#home" onclick={event => navigate(event, 'home')} aria-label="NexaPlay Home">
      <img src="/logo.png" alt="" width="24" height="24" />
      <span class="brand-label">NexaPlay</span>
    </a>
    <nav aria-label="Utama">
      <ul>
        {#each pages as item}
          <li class={{ settings: item.id === 'settings' }}>
            <a href={`#${item.id}`} onclick={event => navigate(event, item.id)}
              aria-current={current === item.id ? 'page' : undefined}
              aria-label={item.label} title={item.label}>
              <svg aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d={item.icon} /></svg>
              <span class="nav-label">{item.label}</span>
            </a>
            {#if item.id === 'sharing' && current === 'sharing' && visit.accepted}
              <div class="sharing-submenu">
                {#each tabs as [id, label]}
                  <button aria-pressed={visit.category === id} onclick={() => {visit.category = id; go('sharing');}}>{label}</button>
                {/each}
              </div>
            {/if}
          </li>
        {/each}
      </ul>
    </nav>
    <div class="sidebar-footer"><span class="version-label">Migration</span><span class="test-mark" aria-label="Versi uji">Uji</span></div>
  </aside>
  <div class="workspace">
    <header class="topbar">
      <button class="back-button" type="button" onclick={back} disabled={depth === 0}>
        <svg aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="m12 5-7 7 7 7M5 12h14" /></svg>
        <span>Kembali</span>
      </button>
      <span class="profile-label">Profil pengujian · {access.plan}</span>
    </header>
    <main aria-label="Konten halaman" bind:this={content}>
      <div class="page-content">
        <h1 id="page-title" bind:this={heading} tabindex="-1">{detail ? (detail.category?.startsWith('steam-') ? 'Detail Steam Sharing' : detail.selection ? 'Detail Bypass' : 'Detail game') : page.label}</h1>
        {#if detail && (!inSharing || visit.accepted)}
          {#key detail}<DetailPanel target={detail} {open} {back} />{/key}
        {/if}
        {#if visited.home}
          <div hidden={current !== 'home' || !!detail}>
            <HomePanel active={current === 'home' && !detail} {open} games={() => go('games')} />
          </div>
        {/if}
        {#if visited.games}
          <div hidden={current !== 'games' || !!detail}>
            <GamesPanel active={current === 'games' && !detail} {open} />
          </div>
        {/if}
        {#each ['library', 'bypass', 'sharing'] as kind}
          {#if (kind === 'library' || kind === 'bypass' || kind === 'sharing') && visited[kind]}
            <div hidden={current !== kind || !!detail}>
              <CollectionPanel {kind} active={current === kind && !detail && (!inSharing || visit.accepted)} {open} />
            </div>
          {/if}
        {/each}
        {#if !detail && current === 'settings'}
          <SettingsPanel {locked} />
        {/if}
      </div>
    </main>
  </div>
</div>
{/if}
