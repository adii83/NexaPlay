import { invoke, isTauri } from '@tauri-apps/api/core';

export type Selection = { generation: number; index: number };
export type Target = { appId: number; selection?: Selection; category?: string };
export type Card = Target & {
  name: string;
  publisher?: string;
  category?: string;
  target?: number;
  premium?: boolean;
  applied?: boolean;
  hasPackage?: boolean;
  website?: boolean;
  hasDenuvo?: boolean;
  thirdParty?: boolean;
  protection?: boolean;
  genre?: string[];
  priceDisplay?: string;
  libraryCapsule?: string | null;
  poster?: string | null;
};
export type Home = { popular: Card[]; recent: Card[]; total: number };
export type Listing = { items: Card[]; total: number; page: number; pages: number; fixed?: number };
export type Detail = Card & {
  premiumRequired: boolean; protectedSharing: boolean;
  entry?: Card;
  routes: Card[];
  installed: boolean;
  tutorial: { id: string; title: string };
};
export type Rich = {
  description: string; developers: string[]; publishers: string[]; categories: string[];
  release: string; hero?: string;
  movies: { name: string; poster?: string; src: string }[];
  screenshots: { full: string; thumb: string }[];
};
export const GameOperationFeedback = {
  Processing: 'Sedang memproses...',
  Success: 'Berhasil.',
  RestartSteamSuccess: 'Berhasil Restart Steam.',
  Cancelled: 'Proses dibatalkan.',
  Unavailable: 'Operasi ini belum tersedia.',
  LoadFailed: 'Game belum dapat dimuat. Coba lagi.'
} as const;

export const categories = [
  ['all', 'Semua'], ['ubisoft', 'Ubisoft'], ['ea', 'EA'], ['rockstar', 'Rockstar'],
  ['playstation', 'PlayStation'], ['activision', 'Activision'], ['denuvo', 'Denuvo'], ['other', 'Other'],
  ['steam-sharing', 'Steam Sharing Denuvo'], ['steam-sharing-third-party', 'Steam Sharing Pihak Ketiga'],
  ['steam-sharing-akun', 'Steam Sharing Reguler']
];
export function categoryLabel(card: Card) {
  if (card.category?.startsWith('steam-')) {
    return card.thirdParty ? 'Steam Sharing Pihak Ketiga' : card.hasDenuvo ? 'Steam Sharing Denuvo' : 'Steam Sharing Reguler';
  }
  return categories.find(([key]) => key === card.category)?.[1] ?? '';
}

export const catalog = $state({ revision: 0, rendered: false });
export function resetCatalogSession() {
  started = false;
  catalog.rendered = false;
  catalog.revision++;
}
let started = false;
export async function refreshSources() {
  if (started || !isTauri()) return;
  started = true;
  try {
    if (await invoke<boolean>('games_refresh', {request: {schemaVersion: 1}})) catalog.revision++;
  } catch {
    // Validated local data remains usable offline.
  }
}

export function browse<T>(request: Record<string, unknown>): Promise<T> {
  return invoke<T>('browse', { schemaVersion: 1, request });
}
export function todaySeed() {
  const now = new Date();
  return now.getFullYear() * 10000 + (now.getMonth() + 1) * 100 + now.getDate();
}
