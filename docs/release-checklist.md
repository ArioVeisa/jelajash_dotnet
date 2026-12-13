# Checklist rilis Jelajah

## Staging lokal

- Jalankan `docker compose -f compose.staging.yaml up -d --build --wait`. Hanya port web loopback 3300 (atau `JELAJAH_STAGE_PORT`) dipublikasikan; API dan PostgreSQL internal.
- Verifikasi status container dengan `docker compose -f compose.staging.yaml ps` dan log dengan `docker compose -f compose.staging.yaml logs --tail=100 api web`.
- Setelah selesai, jalankan `docker compose -f compose.staging.yaml down` tanpa `-v` agar data, kotak masuk, dan kunci staging tetap ada.
- Jalankan Playwright dengan `JELAJAH_STAGE_MAIL=1 JELAJAH_TEST_WEB=http://127.0.0.1:3300 npm test` dari `frontend`. Jalankan `python3 scripts/staging-smoke.py` dari root. Tes beban ringan ini hanya untuk regresi lokal, bukan SLA produksi.
- Periksa manual layout desktop/mobile, keyboard dan fokus dialog; uji ulang kegagalan provider dan jaringan di sandbox resmi sebelum go-live.

## Penghalang go-live

1. Pilih provider kereta, hotel/inventori, payment gateway, dan metode bayar. Dapatkan dokumentasi dan akun sandbox resmi, kontrak refund, webhook, idempotensi, dan rekonsiliasi. Implementasi saat ini tidak mengirim permintaan ke penyedia eksternal.
2. Tentukan kebijakan harga/fee/pajak, settlement, refund/reschedule/no-show, retention data, serta sumber konten dan lisensi foto. Kebijakan sandbox bukan ketentuan komersial.
3. Tentukan hosting staging/produksi, domain, TLS, SMTP, secret store, penyimpanan dokumen dan key ring. Jangan gunakan konfigurasi `Demo__Seed` di produksi. Jalankan migrasi di staging, lalu uji backup/restore dengan database kosong terpisah.
4. Siapkan observabilitas: alert kegagalan webhook, usia antrean penerbitan, order melewati hold, retry email, kapasitas DB, latensi/error API. Jangan masukkan identitas penumpang, token, data transaksi sensitif, atau payload webhook mentah ke log.
5. Jalankan UAT provider, uji beban sesuai trafik target, review authorization dan kontrak, dan uji rollback release sebelum mengaktifkan transaksi nyata. Sandbox lokal belum membuktikan kapasitas produksi atau audit keamanan menyeluruh.
