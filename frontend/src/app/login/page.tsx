import { Suspense } from 'react';
import { Auth } from '@/components/account';
import { Loading } from '@/components/ui';
export const metadata={title:'Masuk'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Auth mode="login"/></Suspense>;}
