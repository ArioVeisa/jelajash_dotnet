import { Suspense } from 'react';
import { Results } from '@/components/catalog';
import { Loading } from '@/components/ui';
export const metadata={title:'Hotel'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Results hotel/></Suspense>;}
