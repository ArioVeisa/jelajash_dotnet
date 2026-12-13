import { expect, test } from '@playwright/test';
import { dayPlus,localToday } from '../src/lib/api';

const register = async (page: import('@playwright/test').Page) => {
  await page.goto('/register');
  await page.getByLabel('Nama lengkap').fill('Nadia QA');
  await page.getByLabel('Email').fill(`qa-${crypto.randomUUID()}@example.test`);
  await page.getByLabel('Kata sandi', { exact: true }).fill('Jelajah-test-pass-42');
  await page.getByLabel('Saya menyetujui syarat dan privasi').check();
  await page.getByRole('button',{name:'Daftar',exact:true}).click();
  await expect(page.getByRole('heading',{name:'Jelajahi lebih jauh.',exact:false})).toBeVisible();
};

test('kereta: cari, booking, bayar, dokumen dan riwayat', async ({page}) => {
  await register(page);
  await page.getByRole('button',{name:'Cari kereta'}).click();
  await expect(page.getByRole('heading',{name:'Gambir ke Yogyakarta'})).toBeVisible();
  await page.getByRole('article').filter({hasText:'Taksaka'}).getByRole('link',{name:'Pilih jadwal'}).click();
  await page.getByRole('link',{name:'Pilih Ekonomi'}).click();
  await page.getByLabel('Nomor ponsel').fill('081200001111');
  await page.getByLabel('Nama penumpang 1').fill('Nadia QA');
  await page.getByLabel('Nomor identitas 1').fill('0000000000000000');
  const seat=page.locator('.seat-grid button:enabled').first();const label=(await seat.textContent())!;await seat.click();await expect(page.locator('.seat-grid').getByRole('button',{name:label,exact:true})).toHaveAttribute('aria-pressed','true');
  await page.getByLabel('Saya menyetujui syarat pemesanan').check();
  await page.getByRole('button',{name:/Bayar Rp/}).click();
  await page.getByRole('button',{name:'Simulasikan pembayaran berhasil'}).click();
  await expect(page.getByRole('heading',{name:/Menunggu konfirmasi|Tiket kereta terbit/})).toBeVisible();
  await expect(page.getByRole('link',{name:'Lihat e-ticket'})).toBeVisible({timeout:30_000});
  await page.getByRole('link',{name:'Lihat e-ticket'}).click();
  await expect(page.getByRole('heading',{name:'E-ticket kereta'})).toBeVisible();
  await expect(page.getByText(`Kursi: ${label}`)).toBeVisible();
  await page.getByRole('link',{name:'Kembali ke pesanan'}).click();
  await page.getByRole('button',{name:'Ajukan reschedule'}).click();
  await page.getByLabel('Tanggal keberangkatan baru').fill(dayPlus(localToday(),7));
  await page.getByRole('button',{name:'Simpan tanggal baru'}).click();
  await expect(page.getByText(/Tanggal keberangkatan diperbarui/)).toBeVisible();
  await page.goto('/my-bookings');
  await expect(page.getByRole('article').filter({hasText:'Taksaka'})).toHaveCount(1);
});

test('hotel: pencarian mobile dan filter bottom sheet', async ({page}) => {
  await page.setViewportSize({width:390,height:844});
  await page.goto('/?tab=hotel');
  await page.getByRole('button',{name:'Cari hotel'}).click();
  await expect(page.getByRole('heading',{name:'Hotel di Yogyakarta'})).toBeVisible();
  await page.getByRole('button',{name:'Filter',exact:true}).click();
  const dialog=page.getByRole('dialog',{name:'Filter pencarian'});
  await expect(dialog).toBeVisible();
  await dialog.getByLabel('Harga maksimum').fill('500000');
  await dialog.getByRole('button',{name:'Terapkan filter'}).click();
  await expect(page.getByRole('article')).toHaveCount(1);
  await page.getByRole('link',{name:'Lihat kamar'}).click();
  await expect(page.getByRole('heading',{name:'Paviliun Kota'})).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('hotel: gagal bayar, ulangi, voucher dan permintaan pembatalan', async ({page}) => {
  await page.setViewportSize({width:390,height:844});
  await register(page);
  await page.goto('/?tab=hotel');
  await page.getByRole('button',{name:'Cari hotel'}).click();
  await page.getByRole('article').filter({hasText:'Ndalem Sela'}).getByRole('link',{name:'Lihat kamar'}).click();
  await page.getByRole('article').filter({hasText:'Deluxe Double'}).getByRole('link',{name:'Pilih kamar'}).click();
  await page.getByLabel('Nomor ponsel').fill('081200001111');
  await page.getByLabel('Nama tamu utama').fill('Nadia QA');
  await page.getByLabel('Saya menyetujui syarat pemesanan').check();
  await page.getByRole('button',{name:/Bayar Rp/}).click();
  await page.getByRole('button',{name:'Simulasikan pembayaran gagal'}).click();
  await expect(page.getByText('Pembayaran sebelumnya gagal')).toBeVisible();
  await page.getByRole('button',{name:'Simulasikan pembayaran berhasil'}).click();
  await expect(page.getByRole('link',{name:'Lihat voucher'})).toBeVisible({timeout:30_000});
  await page.getByRole('link',{name:'Lihat voucher'}).click();
  await expect(page.getByRole('heading',{name:'Voucher hotel'})).toBeVisible();
  await page.getByRole('link',{name:'Kembali ke pesanan'}).click();
  await page.getByRole('button',{name:'Ajukan pembatalan'}).click();
  await page.getByLabel('Alasan pembatalan').fill('Perubahan rencana perjalanan.');
  await page.getByRole('button',{name:'Kirim permintaan'}).click();
  await expect(page.getByRole('heading',{name:'Permintaan pembatalan diajukan'})).toBeVisible();
});
