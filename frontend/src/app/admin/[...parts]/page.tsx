import { Suspense } from 'react';
import { notFound } from 'next/navigation';
import { Admin } from '@/components/admin';
import { Loading } from '@/components/ui';
export const metadata={title:'Portal Operasional'};
export default async function AdminPage({params}:{params:Promise<{parts:string[]}>}){
  const {parts:[section,id,...tail]}=await params;
  if(tail.length)notFound();
  return <Suspense fallback={<div className="wrap page-stack"><Loading/></div>}><Admin section={section} id={id}/></Suspense>;
}
