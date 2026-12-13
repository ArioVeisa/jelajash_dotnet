import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import '@fontsource-variable/inter';
import './globals.css';
import { Shell } from '@/components/ui';

export const metadata:Metadata={title:{default:'Jelajah · Kereta & hotel',template:'%s · Jelajah'},description:'Bandingkan jadwal kereta dan hotel di Indonesia. Sandbox Jelajah.'};
export default function RootLayout({children}:{children:ReactNode}){return <html lang="id"><body><Shell>{children}</Shell></body></html>;}
