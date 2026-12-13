import { Suspense } from 'react';
import { OrderPage } from '@/components/orders';
import { Loading } from '@/components/ui';
export const metadata={title:'Detail pesanan'};
export default async function Page({params}:{params:Promise<{code:string}>}){const {code}=await params;return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><OrderPage code={code}/></Suspense>;}
