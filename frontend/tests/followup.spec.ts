import { expect,test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';

const options=() => readFileSync('../.env','utf8');
const secret=()=>process.env.JELAJAH_ADMIN_PASSWORD ?? options().match(/^JELAJAH_ADMIN_PASSWORD=(.+)$/m)?.[1];
const root=process.env.JELAJAH_APP_ROOT??'..';

test('verifikasi email dari profil lewat mailbox lokal',async ({page})=>{
  const email=`verify-qa-${crypto.randomUUID()}@example.test`;
  await page.goto('/register');await page.getByLabel('Nama lengkap').fill('QA Verifikasi');await page.getByLabel('Email').fill(email);await page.getByLabel('Kata sandi',{exact:true}).fill('Jelajah-test-pass-42');await page.getByLabel('Saya menyetujui syarat dan privasi').check();await page.getByRole('button',{name:'Daftar',exact:true}).click();
  await expect(page.getByRole('heading',{name:/Jelajahi lebih jauh/})).toBeVisible();
  await page.goto('/my-profile');await expect(page.getByText('Email belum terverifikasi')).toBeVisible();
  await page.getByRole('button',{name:'Kirim tautan verifikasi'}).click();await expect(page.getByText('Tautan verifikasi dikirim.')).toBeVisible();
  let token:string|undefined;
  await expect.poll(()=>{
    let corpus='';
    try {
      if(process.env.JELAJAH_STAGE_MAIL==='1') {
        corpus=execFileSync('docker',['compose','-f','compose.staging.yaml','exec','-T','api','sh','-c','for f in /app/.mail/verify-*.txt; do if [ -f "$f" ]; then cat "$f"; printf "\\n\\n"; fi; done'],{cwd:root,encoding:'utf8'});
      } else {
        const dir='../backend/src/Jelajah.Api/.mail';
        corpus=execFileSync('sh',['-c','for f in "$1"/verify-*.txt; do if [ -f "$f" ]; then cat "$f"; printf "\\n\\n"; fi; done','sh',dir],{encoding:'utf8'});
      }
      token=corpus.split(/\n\n(?=Untuk:)/).find(x=>x.startsWith(`Untuk: ${email}\n`))?.match(/verify-email\?token=([A-F0-9]{64})/)?.[1];
    }catch{ /* Poll while outbox delivery is pending. */ }
    return !!token;
  },{timeout:20_000}).toBe(true);
  await page.goto(`/verify-email?token=${token}`);await page.getByRole('button',{name:'Verifikasi alamat email'}).click();await expect(page.getByText('Email terverifikasi',{exact:true})).toBeVisible();
  await page.getByRole('link',{name:'Buka profil'}).click();await expect(page.getByText('Email terverifikasi',{exact:true})).toBeVisible();
});

test('Super Admin mengubah dukungan dan melihatnya di bantuan',async ({page})=>{
  await page.goto('/admin/login');await page.getByLabel('Email').fill('admin@example.test');await page.getByLabel('Kata sandi',{exact:true}).fill(secret()??'');await page.getByRole('button',{name:'Masuk',exact:true}).click();await expect(page.getByRole('heading',{name:'Dashboard operasional'})).toBeVisible();
  await page.getByRole('navigation',{name:'Portal admin'}).getByRole('link',{name:'Pengaturan',exact:true}).click();
  const field=page.getByLabel('Pesan dukungan');const original=await field.inputValue();const change='Siapkan kode pesanan untuk tim dukungan.';
  async function save(value:string){await field.fill(value);await page.getByRole('button',{name:'Tinjau perubahan'}).click();await page.getByRole('dialog',{name:'Konfirmasi pengaturan'}).getByRole('button',{name:'Simpan pengaturan'}).click();await expect(page.getByText('Pengaturan disimpan.')).toBeVisible();}
  try {await save(change);await page.goto('/help');await expect(page.getByText(change,{exact:true})).toBeVisible();}
  finally {await page.goto('/admin/settings');await save(original);}
});
