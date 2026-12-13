export class ApiError extends Error {
  constructor(readonly status: number, message: string, readonly fields?: Record<string,string[]>) { super(message); }
}

type ApiOptions = Omit<RequestInit, 'body'> & { body?: unknown };
const request = async <T>(path: string, options: ApiOptions = {}, retry = true): Promise<T> => {
  const { body, headers, ...init } = options;
  let response: Response;
  try {
    response = await fetch(`/api/v1/${path}`, { ...init, headers: { Accept:'application/json', ...(body === undefined ? {} : {'Content-Type':'application/json'}), ...headers }, body: body === undefined ? undefined : JSON.stringify(body), credentials:'same-origin', cache:'no-store' });
  } catch (e) {
    if (init.signal?.aborted) throw e;
    throw new ApiError(0, 'Koneksi ke Jelajah terputus. Coba lagi.');
  }
  if (response.status === 401 && retry && !path.startsWith('auth/')) {
    refreshInFlight ??= request('auth/refresh', { method:'POST',body:{} }, false).then(() => true, () => false).finally(() => { refreshInFlight = undefined; });
    if (await refreshInFlight) return request<T>(path,options,false);
  }
  if (!response.ok) {
    const payload = await response.json().catch(() => null);
    const fields = payload?.errors as Record<string,string[]> | undefined;
    throw new ApiError(response.status, payload?.detail ?? (fields ? 'Periksa kembali isian formulir.' : messages[response.status] ?? 'Terjadi gangguan. Coba lagi.'),fields);
  }
  return (response.status === 204 || response.headers.get('content-length') === '0' ? undefined : await response.text().then(text => text ? JSON.parse(text) : undefined)) as T;
};
let refreshInFlight: Promise<boolean> | undefined;
const messages: Record<number,string> = {400:'Permintaan tidak valid.',401:'Masuk untuk melanjutkan.',403:'Akun ini tidak memiliki akses.',404:'Tidak ditemukan.',429:'Terlalu banyak percobaan. Tunggu sebentar.'};
export const api = request;
export const post = <T>(path:string,body:unknown, key?:string) => api<T>(path,{method:'POST',body,headers:key?{'Idempotency-Key':key}:undefined});
export const errorText = (e: unknown) => e instanceof ApiError ? e.message : 'Terjadi gangguan. Coba lagi.';
export const query = (v:Record<string,string|number|undefined>) => new URLSearchParams(Object.entries(v).filter(([,v])=>v!==undefined&&v!=='').map(([k,v])=>[k,String(v)])).toString();
export const money = (n: number) => `Rp${new Intl.NumberFormat('id-ID').format(n)}`;
export const dateAt = (date?:string) => date ? new Date(date.length===10?`${date}T12:00:00+07:00`:date) : new Date();
export const dateLabel = (date:string, short=false) => new Intl.DateTimeFormat('id-ID',{weekday:short?'short':'long',day:'numeric',month:short?'short':'long',year:'numeric',timeZone:'Asia/Jakarta'}).format(dateAt(date));
export const timeLabel = (date:string) => new Intl.DateTimeFormat('id-ID',{hour:'2-digit',minute:'2-digit',hourCycle:'h23',timeZone:'Asia/Jakarta'}).format(new Date(date));
export const dayPlus = (day:string, n:number) => {const d=new Date(`${day}T12:00:00Z`);d.setUTCDate(d.getUTCDate()+n);return d.toISOString().slice(0,10);};
export const jakartaDay = (date:Date) => new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Jakarta',year:'numeric',month:'2-digit',day:'2-digit'}).format(date);
export const localToday = () => jakartaDay(new Date());
export const img = (name:string) => `/images/${['train3','jogja','bandung','bali','jakarta','stay1','stay2','stay3','stay5'].includes(name)?name:'stay2'}.webp`;

export type User = {id:string;name:string;email:string;phone:string;role:string;emailVerified:boolean};
export type Station = {id:string;name:string;city:string;active:boolean};
export type Train = {id:string;name:string;number:string;origin:Station;destination:Station;departure:string;arrival:string;durationMinutes:number;options:{id:string;name:string;price:number;available:number}[]};
export type Hotel = {id:string;name:string;city:string;area:string;address:string;facilities:string;photo:string;rating:number;active:boolean};
export type HotelResult = {hotel:Hotel;nightlyPrice:number};
export type HotelDetail = {hotel:Hotel;rooms:{id:string;name:string;photo:string;guests:number;refundable:boolean;nightlyPrice:number;available:number}[];checkIn:string;checkOut:string};
export type Selection = {scheduleId?:string;class?:string;departureDate?:string;passengers?:number;hotelId?:string;roomId?:string;checkIn?:string;checkOut?:string;guests?:number;rooms?:number;promoCode?:string};
export type Price = {subtotal:number;tax:number;fee:number;discount:number;total:number};
export type Quote=Price & {product:'train'|'hotel';title:string;option:string;description:string;policy:string;units:number;available:number};
export type Booking=Quote & {code:string;status:string;createdAt:string;expiresAt:string;paidAt?:string;issuedAt?:string;cancelUntil?:string;cancelReason?:string;documentReady:boolean;travelDate?:string;travelEnd?:string;hotelId?:string;seats?:string[];paymentId?:string;paymentStatus?:string;refund?:{amount:number;status:string;reviewReason?:string}};
export type Payment={id:string;code:string;status:string;amount:number;currency:string;provider:string;accountNumber?:string;gatewayReference?:string;bookingStatus:string;expiresAt:string;createdAt:string};
export type Document={code:string;product:'train'|'hotel';title:string;option:string;description:string;travelerName:string;providerReference:string;issuedAt:string;demo:boolean;seats?:string[]};
export type Seat={label:string;available:boolean};
export type HotelReview={id:string;rating:number;comment:string;createdAt:string};
export const statuses:Record<string,string>={PENDING_PAYMENT:'Menunggu pembayaran',CONFIRMATION_PENDING:'Menunggu konfirmasi',ISSUED:'Dokumen terbit',EXPIRED:'Kedaluwarsa',FAILED:'Gagal',CANCEL_REQUESTED:'Pembatalan diajukan',CANCELLED:'Dibatalkan',REFUNDED:'Dana dikembalikan',PARTIALLY_REFUNDED:'Refund sebagian',PENDING:'Menunggu pembayaran',SUCCEEDED:'Berhasil',REQUESTED:'Diajukan',REJECTED:'Ditolak',COMPLETED:'Refund selesai'};
