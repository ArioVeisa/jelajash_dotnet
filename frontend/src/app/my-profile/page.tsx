import { Suspense } from 'react';
import { Profile } from '@/components/account';
import { Loading } from '@/components/ui';
export const metadata={title:'Profil saya'};
export default function Page(){return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Profile/></Suspense>;}
