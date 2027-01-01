<script lang="ts">
  import { categoryLabel, type Card, type Target } from './browse.svelte';
  let { card, open }: { card: Card; open: (target: Target) => void } = $props();
  const image = $derived(card.poster || card.libraryCapsule);
</script>

<button type="button" class="catalog-card game-card" onclick={() => open(card)} aria-label={card.name + ', AppID ' + card.appId}>
  <div class="game-art">
    <span aria-hidden="true">{card.name.slice(0, 1)}</span>
    {#if image}
      {#key image}
        <img alt="" src={image} loading="lazy" decoding="async" onerror={e => e.currentTarget.setAttribute('hidden', '')} />
      {/key}
    {/if}
    {#if card.applied}<span class="badge">Fix aktif</span>
    {:else if card.premium !== undefined && !card.category?.startsWith('steam-')}<span class="badge">{card.premium ? 'Premium' : 'Standard'}</span>{/if}
  </div>
  <div class="game-card-body">
    <h2 title={card.name}>{card.name}</h2>
    <p class="game-meta">{categoryLabel(card) || 'AppID ' + card.appId}{card.website ? ' · Web' : ''}</p>
  </div>
</button>
