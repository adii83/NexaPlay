import { invoke } from '@tauri-apps/api/core';

export const tabs = [
  ['steam-sharing', 'Denuvo'],
  ['steam-sharing-third-party', 'Pihak Ketiga'],
  ['steam-sharing-akun', 'Reguler']
] as const;

export const visit = $state({ category: tabs[0][0] as string, bypass: false, accepted: false, reread: false });

export async function sharing<T>(kind: string, fields: Record<string, unknown> = {}): Promise<T> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  try {
    return await Promise.race([
      invoke<T>('sharing', {schemaVersion: 1, request: {kind, ...fields}}),
      new Promise<never>((_, reject) => {
        timer = setTimeout(() => reject(new Error('timeout')), kind === 'report' ? 15000 : 8500);
      })
    ]);
  } finally { clearTimeout(timer); }
}
