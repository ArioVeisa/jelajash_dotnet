import { Suspense } from 'react';
import { Home } from '@/components/catalog';
import { Loading } from '@/components/ui';
export const metadata={title:'Beranda'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Home/></Suspense>;}
