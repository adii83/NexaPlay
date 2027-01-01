import { invoke } from '@tauri-apps/api/core';

export type Plan = 'Standard' | 'Premium';
export type Session = { status: string; development: boolean; plan?: Plan };
export type Snapshot = {
  version: string; latest: string | null; catalogVersion: number | null;
  compact: boolean; os: string; arch: string; webview: string | null;
  steam: boolean; manifests: number;
  checked: boolean; mandatory: boolean; publishedAt: string | null;
  notes: string[] | null; updateFailed: boolean;
};
export const access = $state<{plan?: Plan; compact: boolean; development: boolean; update?: string}>({
  compact: false, development: false
});

export function account<T>(kind: string, fields: Record<string, unknown> = {}) {
  return invoke<T>('account', { schemaVersion: 1, request: { kind, ...fields } });
}

export const guidance: Record<string,string> = {
  unknown: '',
  invalid: 'Lisensi tidak valid. Periksa kunci lalu coba lagi.',
  banned: 'Lisensi diblokir. Hubungi admin.',
  reset: 'Lisensi telah direset. Masukkan kunci lagi.',
  notFound: 'Lisensi tidak ditemukan. Periksa kembali kuncinya.',
  deviceMismatch: 'Lisensi terikat ke perangkat lain. Hubungi admin.',
  offline: 'Koneksi terputus. Periksa internet lalu coba lagi.',
  networkError: 'Layanan belum dapat dihubungi. Coba lagi nanti.',
  unavailable: 'Layanan lisensi belum dikonfigurasi. Hubungi admin.',
  storage: 'Lisensi belum dapat disimpan. Periksa izin aplikasi.',
  cancelled: 'Pemeriksaan dibatalkan.',
  busy: 'Pemeriksaan sedang berlangsung. Tunggu sebentar.',
  wrongPlan: 'Paket tidak sesuai. Gunakan lisensi Standard.'
};
