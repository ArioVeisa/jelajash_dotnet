import { Suspense } from 'react';
import { HistoryPage } from '@/components/orders';
import { Loading } from '@/components/ui';
export const metadata={title:'Pesanan saya'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><HistoryPage/></Suspense>;}
