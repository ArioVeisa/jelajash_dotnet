# Jelajah

Marketplace kereta dan hotel Indonesia. Implementasi web mengacu ke [desain FigCraft](./design/Jelajah.figcraft) dan [PRD](./docs/PRD_Jelajah_Travel_Marketplace.md). [`StudentApi`](../StudentApi/) tetap proyek belajar terpisah.

**Stack:** Next.js App Router, React, TypeScript, Tailwind CSS; ASP.NET Core .NET 10, EF Core/Npgsql, PostgreSQL 16. Bahasa Indonesia, mata uang IDR.

## Jalankan sandbox lokal

Jalankan perintah dari folder `Jelajah/`. Butuh Node.js 20.9+, .NET SDK 10, Docker Compose dan OpenSSL.

1. Buat `.env` lokal dengan `bash scripts/setup.sh`. Skrip tidak menimpa `.env` yang sudah ada, hanya memulai PostgreSQL `jelajah` di port loopback `55432` dan memasang dependency frontend. Port bisa diubah melalui `.env`.
2. Terminal pertama: `bash scripts/backend.sh`. API ada di `http://127.0.0.1:5090`; migrasi dan seed dijalankan otomatis. Kontrak OpenAPI: `http://127.0.0.1:5090/openapi/v1.json`.
3. Terminal kedua: `bash scripts/web.sh`. Buka **http://127.0.0.1:3000**. Portal: **http://127.0.0.1:3000/admin**.

Daftar sebagai customer dari web. Akun admin sandbox: `admin@example.test` (Super Admin), `ops@example.test`, `finance@example.test`, `support@example.test`. Password dibuat acak oleh skrip dan disimpan di `.env` sebagai `JELAJAH_ADMIN_PASSWORD`. Seed tidak mengubah password akun lama bila `.env` diganti.

Alur demo: pilih kereta/hotel → isi data contoh → buat pembayaran → klik **Simulasikan pembayaran berhasil** → tunggu konfirmasi penyedia simulator → buka tiket/voucher → cetak atau simpan PDF. Pesanan yang memenuhi syarat dapat diajukan pembatalan. Finance meninjau dari portal. Periode hold 15 menit. Nomor rekening, properti, jadwal, foto hotel, dan dokumen sandbox bukan layanan sungguhan. Pakai data identitas sintetis.

Email sandbox masuk ke `backend/src/Jelajah.Api/.mail/` secara default. Folder ini privat dan diabaikan Git. Atur `JELAJAH_SMTP_HOST`, `JELAJAH_SMTP_PORT`, dan `JELAJAH_SMTP_TLS` untuk kotak masuk SMTP lokal pilihanmu. API juga mendukung konfigurasi `Smtp__Username`, `Smtp__Password`, `Smtp__From`, dan `Demo__Mailbox`. Tautan reset hanya bisa dipakai sekali. Kunci enkripsi lokal ada di `backend/src/Jelajah.Api/.keys/`; jangan hapus jika masih ingin memakai data dan sesi lama.

## Verifikasi

Dengan kedua server lokal berjalan:

```bash
(cd backend && dotnet build Jelajah.sln && dotnet test Jelajah.sln)
python3 scripts/api-smoke.py
cd frontend
npm run check
npm run build
npm test
```

Jalankan `JELAJAH_TEST_ALLOW_LOCAL_FIXTURES=1 python3 scripts/api-additions.py` untuk verifikasi email, kursi, reschedule, ulasan, dan audit pengaturan. Flag itu hanya untuk PostgreSQL lokal: skrip mensimulasikan check-out pada booking sintetis buatannya, lalu mengembalikan tanggal dan menghapus ulasan tes.

Playwright default memakai Google Chrome lokal. Alternatif: `npx playwright install chromium` lalu `PLAYWRIGHT_CHANNEL=chromium npm test`. Tes API dan browser menulis transaksi sintetis ke database sandbox; tidak menghapus data lama. Tes API memakai kotak masuk lokal default. `JELAJAH_TEST_WEB` / `JELAJAH_TEST_API` bisa mengganti URL tes.

## Staging lokal dan batas produksi

Jalankan `docker compose -f compose.staging.yaml up -d --build --wait`, lalu buka `http://127.0.0.1:3300`. Staging memakai volume dan jaringan sendiri. Database dan API tidak dipublikasikan. Lihat [checklist rilis](docs/release-checklist.md).

Sandbox mendukung verifikasi email, denah 4 kursi per baris, reschedule ke tanggal lain di layanan/kelas yang sama tanpa selisih biaya, dan ulasan setelah check-out. Kontak dan pesan dukungan bisa diubah Super Admin; konfigurasi server tetap hanya baca.

Rail, hotel, rekening virtual, webhook, dan penerbitan dokumen masih simulator lokal. Belum ada operator/gateway eksternal, integrasi seat map atau tarif reschedule provider, hosting publik, maupun verifikasi produksi. Jangan pakai `.env` sandbox atau endpoint simulasi untuk produksi.

Kredit foto dan lisensi ada di [`frontend/public/PHOTO-CREDITS.md`](./frontend/public/PHOTO-CREDITS.md).
