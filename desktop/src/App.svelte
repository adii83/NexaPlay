<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { invoke, isTauri } from '@tauri-apps/api/core';
  import { pages, pageFromHash, navigationDepth, navigationState, type PageId } from './navigation';

  type ShellStatus = { schemaVersion: 1; profile: 'migration'; mode: 'fixture'; version: string };
  let status = $state('Menyiapkan aplikasi…');
  let failed = $state(false);
  let busy = $state(false);
  let current = $state<PageId>('home');
  let depth = $state(0);
  let heading: HTMLHeadingElement;
  let content: HTMLElement;
  const page = $derived(pages.find(item => item.id === current) ?? pages[0]);

  async function showPage(id: PageId, nextDepth: number, focus = true) {
    current = id;
    depth = nextDepth;
    document.title = `${page.label} | NexaPlay Migration`;
    await tick();
    if (focus) {
      content.scrollTop = 0;
      heading.focus({ preventScroll: true });
    }
  }

  function navigate(event: MouseEvent, id: PageId) {
    event.preventDefault();
    if (id === current) return;
    const nextDepth = depth + 1;
    history.pushState(navigationState(nextDepth), '', `#${id}`);
    void showPage(id, nextDepth);
  }

  function back() {
    if (depth > 0) history.back();
  }

  function skipToContent(event: MouseEvent) {
    event.preventDefault();
    heading.focus();
  }

  async function checkShell() {
    busy = true;
    failed = false;
    if (!isTauri()) {
      status = 'Pratinjau tampilan.';
      busy = false;
      return;
    }
    try {
      const result = await invoke<ShellStatus>('shell_status', { request: { schemaVersion: 1 } });
      if (result.schemaVersion !== 1 || result.profile !== 'migration' || result.mode !== 'fixture') throw new Error('Unexpected profile');
      status = 'Aplikasi siap.';
    } catch {
      status = 'Aplikasi belum siap. Coba lagi.';
      failed = true;
    } finally {
      busy = false;
    }
  }

  onMount(() => {
    const id = pageFromHash(location.hash);
    const initialDepth = navigationDepth(history.state);
    history.replaceState(navigationState(initialDepth), '', `#${id}`);
    void showPage(id, initialDepth, false);
    void checkShell();
    function onPopState() {
      const id = pageFromHash(location.hash);
      const restoredDepth = navigationDepth(history.state);
      history.replaceState(navigationState(restoredDepth), '', `#${id}`);
      void showPage(id, restoredDepth);
    }
    function onHashChange() {
      if (location.hash === `#${current}`) return;
      const id = pageFromHash(location.hash);
      history.replaceState(navigationState(0), '', `#${id}`);
      void showPage(id, 0);
    }
    window.addEventListener('popstate', onPopState);
    window.addEventListener('hashchange', onHashChange);
    return () => {
      window.removeEventListener('popstate', onPopState);
      window.removeEventListener('hashchange', onHashChange);
    };
  });
</script>

<a class="skip-link" href="#page-title" onclick={skipToContent}>Lewati navigasi</a>
<div class="shell">
  <aside class="sidebar">
    <a class="brand" href="#home" onclick={event => navigate(event, 'home')} aria-label="NexaPlay Home">
      <img src="/logo.svg" alt="" width="24" height="24" />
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
      <span class="profile-label">Profil pengujian</span>
    </header>
    <main aria-label="Konten halaman" bind:this={content}>
      <div class="page-content">
        <h1 id="page-title" bind:this={heading} tabindex="-1">{page.label}</h1>
        <p class="description">{page.description}</p>
        <section class="empty-state" aria-labelledby="shell-title">
          <div class="empty-icon">
            <svg aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d={page.icon} /></svg>
          </div>
          <h2 id="shell-title">{current === 'home' ? 'Persiapan aplikasi' : 'Halaman sedang disiapkan'}</h2>
          <p class="secondary">Fitur akan tersedia secara bertahap.</p>
          <p class="shell-status" role="status">{status}</p>
          {#if failed}
            <button class="primary-button" type="button" onclick={checkShell} disabled={busy}>Coba lagi</button>
          {/if}
        </section>
      </div>
    </main>
  </div>
</div>
