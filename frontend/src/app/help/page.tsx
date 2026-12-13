import { Suspense } from 'react';
import { Help } from '@/components/account';
import { Loading } from '@/components/ui';
export const metadata={title:'Bantuan'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Help/></Suspense>;}
