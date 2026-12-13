import { Suspense } from 'react';
import { Checkout } from '@/components/orders';
import { Loading } from '@/components/ui';
export const metadata={title:'Checkout'};
export default async function Page({params}:{params:Promise<{id:string}>}){const {id}=await params;return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Checkout id={id}/></Suspense>;}
