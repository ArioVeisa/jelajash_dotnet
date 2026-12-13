import { Suspense } from 'react';
import { PayPage } from '@/components/orders';
import { Loading } from '@/components/ui';
export const metadata={title:'Pembayaran'};
export default async function Page({params}:{params:Promise<{code:string}>}){const {code}=await params;return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><PayPage code={code}/></Suspense>;}
