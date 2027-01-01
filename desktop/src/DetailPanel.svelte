<script lang="ts">
  import { tick } from 'svelte';
  import { browse, catalog, categoryLabel, GameOperationFeedback, type Detail, type Rich, type Target } from './browse.svelte';
  import SharingPanel from './SharingPanel.svelte';
  import OperationControls from './OperationControls.svelte';
  import BypassControls from './BypassControls.svelte';

  let { target, open, back }: { back: () => void; target: Target; open: (item: Target) => void } = $props();
  let data = $state<Detail>();
  let rich = $state<Rich | null>();
  let failed = $state(false);
  let denied = $state(false);
  let premiumDialog = $state<HTMLDialogElement>();
  $effect(() => {
    if (denied && premiumDialog && !premiumDialog.open) premiumDialog.showModal();
  });
  let retry = $state(0);
  let screenshot = $state(0);
  let play = $state<number | 'tutorial'>();
  let mediaError = $state(false);
  let player = $state<HTMLElement>();
  const entry = $derived(data?.entry);
  const artwork = $derived(rich?.hero || entry?.poster || data?.libraryCapsule);
  const steam = $derived(entry?.category?.startsWith('steam-'));

  $effect(() => {
    const revision = catalog.revision;
    const { appId: id, selection } = target;
    const attempt = retry;
    const controller = new AbortController();
    const current = () => !controller.signal.aborted && catalog.revision === revision && retry === attempt;
    failed = denied = false;
    play = undefined;
    screenshot = 0;
    rich = undefined;
    data = undefined;
    void (async () => {
      try {
        const base = await browse<Detail>({kind: 'detail', id, selection});
        if (!current()) return;
        data = base;
        await tick();
        if (!current()) return;
        const extra = await browse<Rich | null>({kind: 'rich', id}).catch(() => null);
        if (current()) rich = extra;
      } catch (error) {
        if (current()) {
          denied = (error as {code?:string})?.code === 'premium_required';
          failed = true;
        }
      }
    })();
    return () => controller.abort();
  });

  function dispose(node: HTMLVideoElement) {
    return () => {
      node.pause();
      node.removeAttribute('src');
      node.load();
    };
  }

  async function start(which: number | 'tutorial') {
    mediaError = false;
    play = which;
    await tick();
    player?.querySelector('button')?.focus({preventScroll:true});
    player?.scrollIntoView({block:'nearest'});
  }
</script>

<section class="detail" aria-label="Informasi game">
  {#if denied}
    <dialog bind:this={premiumDialog} aria-labelledby="premium-title" onclose={back}>
      <h2 id="premium-title">Fitur Premium</h2>
      <p>Gunakan lisensi Premium untuk membuka detail Steam Sharing.</p>
      <form method="dialog"><button class="primary-button">Kembali ke daftar</button></form>
    </dialog>
  {:else if failed}
    <div class="games-message" role="alert">
      {#if target.selection}Pilihan sudah berubah. Kembali dan pilih lagi.
      {:else}{GameOperationFeedback.LoadFailed} <button class="back-button" onclick={() => retry++}>Coba lagi</button>{/if}
    </div>
  {:else if !data}
    <p role="status">Memuat game…</p>
  {:else}
    <div class="hero">
      {#if artwork}
        {#key artwork}<img src={artwork} alt="" onerror={e => e.currentTarget.setAttribute('hidden', '')} />{/key}
      {/if}
      <div class="hero-copy">
        <span class="eyebrow">{entry ? categoryLabel(entry) : data.premium ? 'Premium' : 'Standard'} · AppID {data.appId}</span>
        <strong>{entry?.name ?? data.name}</strong>
        {#if entry?.target && entry.target !== data.appId}<span>Target AppID {entry.target}</span>{/if}
        <span>{[...(data.genre ?? []), data.priceDisplay].filter(Boolean).join(' · ')}</span>
      </div>
    </div>
    <div class="facts">
      <span>{data.installed ? 'Terpasang' : 'Belum terpasang'}</span>
      <span>{data.applied ? 'Fix aktif' : 'Fix belum aktif'}</span>
      {#if data.protection}<span>Denuvo</span>{/if}
      {#if entry?.website}<span>Website</span>{/if}
      {#each rich?.categories ?? [] as tag}<span>{tag}</span>{/each}
    </div>
    {#if rich?.description}<p class="synopsis">{rich.description}</p>{/if}
    {#if steam && target.selection && !data.premiumRequired}
      <SharingPanel appId={data.appId} selection={target.selection} />
    {/if}
    {#if rich === undefined}<p class="secondary" role="status">Memuat informasi tambahan…</p>
    {:else if !rich}<p class="secondary">Informasi tambahan belum tersedia.</p>{/if}
    {#if rich?.developers.length || rich?.publishers.length || rich?.release || entry?.publisher}
      <dl>
        {#if rich?.developers.length}<div><dt>Pengembang</dt><dd>{rich.developers.join(', ')}</dd></div>{/if}
        {#if rich?.publishers.length || entry?.publisher}<div><dt>Penerbit</dt><dd>{rich?.publishers.join(', ') || entry?.publisher}</dd></div>{/if}
        {#if rich?.release}<div><dt>Tanggal rilis</dt><dd>{rich.release}</dd></div>{/if}
      </dl>
    {/if}
    {#if !entry && data.routes.length}
      <h2>Pilihan game</h2>
      {#if data.protectedSharing}<p>Game ini dilindungi. Periksa syarat Steam Sharing sebelum melanjutkan.</p>{/if}
      <div class="routes">
        {#each data.routes as route}
          <button class="back-button" onclick={() => open(route)}>{categoryLabel(route)} · {route.name}{route.website ? ' · Web' : ''} →</button>
        {/each}
      </div>
    {/if}
    {#if rich?.screenshots.length}
      <h2>Galeri</h2>
      <img class="screenshot" src={rich.screenshots[screenshot].full} alt={'Cuplikan ' + (screenshot + 1)} />
      <div class="thumbs">
        {#each rich.screenshots as shot, i}
          <button aria-label={'Cuplikan ' + (i + 1)} aria-pressed={i === screenshot} onclick={() => screenshot = i}><img src={shot.thumb} alt="" loading="lazy" /></button>
        {/each}
      </div>
    {/if}
    <div class="guide">
      <h2>{steam ? entry?.category === 'steam-sharing' ? 'Panduan Steam Sharing' : 'Panduan akun Steam' : 'Panduan game'}</h2>
      <p>{steam ? 'Periksa pilihan game dan ikuti panduan akun yang sesuai.' : 'Periksa AppID dan status game sebelum mengikuti panduan.'}</p>
      <div class="routes">
        <button class="primary-button tutorial" onclick={() => start('tutorial')}>▶ {data.tutorial.title}</button>
        {#each rich?.movies ?? [] as movie, i}
          <button class="back-button trailer" onclick={() => start(i)}>▶ {movie.name || 'Trailer'}</button>
        {/each}
      </div>
      {#if play !== undefined}
        <div class="player" bind:this={player}>
          <button class="back-button" onclick={() => play = undefined}>Tutup video</button>
          {#key play}
            {#if play === 'tutorial'}
              <iframe title={data.tutorial.title} sandbox="allow-scripts allow-same-origin allow-presentation"
                src={'https://www.youtube-nocookie.com/embed/' + data.tutorial.id + '?autoplay=1&rel=0&playsinline=1'}
                referrerpolicy="strict-origin-when-cross-origin" allow="autoplay; fullscreen; encrypted-media"></iframe>
            {:else if rich}
              {#if mediaError}<p role="alert">Video tidak dapat diputar. Pilih video lain.</p>
              {:else}
                <video {@attach dispose} controls autoplay muted playsinline src={rich.movies[play].src}
                  poster={rich.movies[play].poster} onerror={() => mediaError = true}></video>
              {/if}
            {/if}
          {/key}
        </div>
      {/if}
    </div>
    {#if !entry}
      <OperationControls game={data} />
    {:else if !steam && target.selection && entry.hasPackage && !data.premiumRequired}
      <BypassControls id={data.appId} selection={target.selection}/>
    {:else}
    <div class="operations">
      <button class="back-button" disabled>Bypass</button>
      <span>{data.premiumRequired ? 'Fitur ini memerlukan lisensi Premium.' : GameOperationFeedback.Unavailable}</span>
    </div>
    {/if}
  {/if}
</section>
