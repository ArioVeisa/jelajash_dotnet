import { Suspense } from 'react';
import { HotelPage } from '@/components/catalog';
import { Loading } from '@/components/ui';
export const metadata={title:'Detail hotel'};
export default async function Page({params}:{params:Promise<{id:string}>}){const {id}=await params;return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><HotelPage id={id}/></Suspense>;}
