import { Channel, invoke } from '@tauri-apps/api/core';
import { GameOperationFeedback, catalog, type Selection } from './browse.svelte';

type Settings = {master:boolean; games:boolean; cloud:boolean; version?:string; pending:boolean; available:boolean};
type Request = {kind:'add'|'remove'; id:number} | {kind:'master'|'games'|'cloud'; enabled:boolean} | {kind:'startup'|'restart'|'health'};
const failures: Record<string,string> = {
  busy: 'Tunggu proses lain selesai, lalu coba lagi.',
  cancelled: GameOperationFeedback.Cancelled,
  installed: 'Game masih terpasang. Hapus dari Steam terlebih dahulu.',
  not_installed: 'Game belum terpasang. Pasang melalui Steam terlebih dahulu.',
  modified: 'File game berubah. Periksa perubahan sebelum mencoba lagi.',
  rate_limited: 'Pemeriksaan dibatasi. Coba lagi nanti.',
  recovery: 'Pemulihan belum selesai. Coba hapus Online-Fix lagi.',
  timeout: 'Waktu tunggu habis. Coba lagi.',
  premium_required:'Gunakan lisensi Premium untuk game ini.',
  stale_selection:'Pilihan berubah. Pilih kembali game dari daftar.',
  locked: 'File masih digunakan. Tutup game lalu coba lagi.',
  pending: 'Perubahan belum terkonfirmasi. Coba Restart Steam.',
  denied: 'Izin belum cukup. Periksa izin aplikasi.',
  unavailable: 'Data uji belum tersedia. Periksa pengaturan.'
};
export const operation = $state({busy:false, message:'', failed:false, status:undefined as Settings|undefined});
let job=0;
type OnlineResult='available'|'present'|'applied'|'removed'|'legacyRemoved'|'unavailable';
const onlineMessages:Record<OnlineResult,string>={
  available:'', present:'', applied:'Online-Fix berhasil diterapkan.',
  removed:'Online-Fix dihapus dan file asli dipulihkan.',
  legacyRemoved:'Online-Fix lama dihapus. File asli tidak memiliki cadangan.',
  unavailable:'Online-Fix belum tersedia untuk game ini.'
};
type BypassResult = {
  outcome:'applied'|'cancelled'|'declined'|'missing'|'busy'|'failed';
  gameFilesMayHaveChanged:boolean;
};
const bypassMessages:Record<BypassResult['outcome'],string>={
  applied:'Bypass berhasil diterapkan.',
  cancelled:GameOperationFeedback.Cancelled,
  declined:'Izin ditolak. Izinkan akses untuk melanjutkan.',
  missing:'Game belum ditemukan. Periksa lokasi instalasi.',
  busy:failures.busy,
  failed:'Bypass gagal. Periksa paket game.'
};
export const gameJob=$state({id:0,percent:0});
export async function runPackage(id:number,action:'check'|'apply'|'remove'|Selection){
  if(operation.busy)return;
  const current=++job;
  gameJob.id=id;
  gameJob.percent=0;
  operation.busy=true;
  operation.failed=false;
  operation.message=action==='check'?'Memeriksa Online-Fix…':GameOperationFeedback.Processing;
  const progress=new Channel<number>();
  progress.onmessage=value=>{
    if(current===job && gameJob.id===id && operation.busy) gameJob.percent=value;
  };
  try{
    const request = typeof action==='string' ? {online:action,id,progress} : {bypass:action,id,progress};
    const result=await invoke<OnlineResult|BypassResult>('game_operation',{schemaVersion:1,job:current,request});
    if(current!==job || gameJob.id!==id)return;
    if(typeof result==='object'){
      operation.failed=result.outcome!=='applied';
      operation.message=operation.failed && result.gameFilesMayHaveChanged
        ? 'Sebagian file game mungkin berubah. Ulangi Bypass untuk menyelesaikannya.'
        : bypassMessages[result.outcome];
      return;
    }
    operation.message=onlineMessages[result];
    return result;
  }catch(error){
    if(current!==job || gameJob.id!==id)return;
    operation.failed=true;
    operation.message=failures[(error as {code?:string}).code??'']??'Proses gagal. Periksa paket game.';
  }finally{
    if(current===job){operation.busy=false;gameJob.percent=0;}
  }
}
export function leavePackage(id:number){
  if(gameJob.id!==id)return;
  cancelOperation();
  gameJob.id=0;
  operation.message='';
}
export async function perform(request:Request) {
  if (operation.busy) return;
  gameJob.id=0;
  const current=++job;
  operation.busy=true;
  operation.failed=false;
  operation.message=request.kind==='startup'?'':GameOperationFeedback.Processing;
  try {
    const result=await invoke<Settings>('game_operation',{schemaVersion:1,job:current,request});
    if (current!==job) return;
    operation.status=result;
    switch (request.kind) {
      case 'startup': break;
      case 'restart': operation.message=GameOperationFeedback.RestartSteamSuccess; break;
      case 'add': operation.message='Game ditambahkan. Silahkan Restart Steam'; break;
      case 'remove': operation.message='Game dihapus dari Library.'; break;
      case 'health': operation.message='Plugin siap digunakan.'; break;
      default: operation.message='Pilihan tersimpan.';
    }
    if (!['restart','startup'].includes(request.kind) || (request.kind==='startup' && result.available)) catalog.revision++;
  } catch (error) {
    if (current!==job) return;
    operation.failed=true;
    operation.message=failures[(error as {code?:string}).code??'']??'Perubahan belum selesai. Coba lagi.';
  } finally {
    if (current===job) operation.busy=false;
  }
}
export function cancelOperation(){
  if (operation.busy) void invoke('game_operation',{schemaVersion:1,job,cancel:true}).catch(()=>{});
}
export function resetOperations(){
  cancelOperation();
  gameJob.id=0;
  job++;
  operation.busy=false;
  operation.message='';
  operation.status=undefined;
}
