import { expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';

const secret = () => process.env.JELAJAH_ADMIN_PASSWORD ?? readFileSync('../.env', 'utf8').match(/^JELAJAH_ADMIN_PASSWORD=(.+)$/m)?.[1];

test('admin: masuk, edit inventori, cek audit', async ({page}) => {
  await page.goto('/admin/login');
  await page.getByLabel('Email').fill('admin@example.test');
  await page.getByLabel('Kata sandi',{exact:true}).fill(secret()??'');
  await page.getByRole('button',{name:'Masuk',exact:true}).click();
  await expect(page.getByRole('heading',{name:'Dashboard operasional'})).toBeVisible();
  await page.getByRole('navigation',{name:'Portal admin'}).getByRole('link',{name:'Inventori',exact:true}).click();
  await expect(page.getByRole('heading',{name:'Inventori kamar'})).toBeVisible();
  const row=page.getByRole('row').filter({hasText:'sela-deluxe'});
  await row.getByRole('link',{name:'Atur stok'}).click();
  await expect(page.getByRole('heading',{name:'Atur inventori kamar'})).toBeVisible();
  const stock=page.getByLabel('Jumlah kamar');
  await stock.fill(String(Number(await stock.inputValue())+1));
  await page.getByRole('button',{name:'Tinjau perubahan'}).click();
  await page.getByRole('dialog').getByRole('button',{name:'Simpan perubahan'}).click();
  await expect(page.getByText('Perubahan disimpan.',{exact:true})).toBeVisible();
  await page.getByRole('navigation',{name:'Portal admin'}).getByRole('link',{name:'Audit log'}).click();
  await expect(page.getByRole('row').filter({hasText:'INVENTORY_UPDATED'}).first()).toBeVisible();
});

test('pengunjung tidak bisa membuka portal admin', async ({page}) => {
  await page.goto('/admin/dashboard');
  await expect(page.getByRole('heading',{name:'Masuk untuk melanjutkan'})).toBeVisible();
});
