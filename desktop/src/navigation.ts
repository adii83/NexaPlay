export const pages = [
  { id: 'home', label: 'Home', description: 'Selamat datang di NexaPlay.', icon: 'M3 10 12 3l9 7v11h-6v-7H9v7H3Z' },
  { id: 'games', label: 'Games', description: 'Jelajahi koleksi game.', icon: 'M3 3h7v7H3Zm11 0h7v7h-7ZM3 14h7v7H3Zm11 0h7v7h-7Z' },
  { id: 'library', label: 'Library', description: 'Game yang kamu simpan.', icon: 'M4 3v18M9 3v18M14 3v18m3-17 4 16' },
  { id: 'bypass', label: 'Bypass Games', description: 'Temukan pilihan bypass game.', icon: 'M12 3 3 7v5c0 5 9 9 9 9s9-4 9-9V7Zm-4 9 3 3 5-6' },
  { id: 'sharing', label: 'Steam Sharing', description: 'Akses pilihan Steam Sharing.', icon: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2m20 0v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z' },
  { id: 'settings', label: 'Settings', description: 'Atur pengalaman NexaPlay.', icon: 'M4 6h16M4 12h16M4 18h16M8 3v6m8 0v6m-6 0v6' },
] as const;

export type PageId = typeof pages[number]['id'];

export function pageFromHash(hash: string): PageId {
  return pages.find(page => page.id === hash.slice(1))?.id ?? 'home';
}

// Scope the in-app Back button to this shell's own history entries.
export function navigationDepth(state: unknown): number {
  if (typeof state !== 'object' || state === null) return 0;
  if (!('scope' in state) || state.scope !== 'nexaplay-shell') return 0;
  if (!('depth' in state) || !Number.isSafeInteger(state.depth) || Number(state.depth) < 0) return 0;
  return Number(state.depth);
}

export function navigationState(depth: number) {
  return { scope: 'nexaplay-shell', depth };
}
