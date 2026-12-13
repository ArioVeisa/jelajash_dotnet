import { Suspense } from 'react';
import { DocumentPage } from '@/components/orders';
import { Loading } from '@/components/ui';
export const metadata={title:'Dokumen perjalanan'};
export default async function Page({params}:{params:Promise<{code:string}>}){const {code}=await params;return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><DocumentPage code={code}/></Suspense>;}
