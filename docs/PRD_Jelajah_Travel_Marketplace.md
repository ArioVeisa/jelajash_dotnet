# PRD --- JELAJAH

## Platform Marketplace Pemesanan Perjalanan: Kereta, Hotel, dan Layanan Travel

**Versi dokumen:** 1.0\
**Status:** Draft untuk baseline product & engineering\
**Tanggal:** 13 Desember 2026\
**Bahasa produk:** Bahasa Indonesia (MVP)\
**Target pasar awal:** Indonesia\
**Mata uang utama:** IDR\
**Timezone operasional:** Asia/Jakarta (simpan timestamp backend dalam
UTC)

------------------------------------------------------------------------

# 1. Ringkasan Eksekutif

Jelajah adalah platform marketplace perjalanan yang memungkinkan
pengguna mencari, membandingkan, memesan, dan membayar layanan
perjalanan dari satu aplikasi. Produk dimulai dengan dua vertikal utama:

1.  **Tiket kereta:** pencarian rute, jadwal, kelas, harga, data
    penumpang, pemesanan, pembayaran, dan penerbitan e-ticket.
2.  **Hotel:** pencarian akomodasi, filter, detail properti,
    ketersediaan kamar, pemesanan, pembayaran, dan penerbitan voucher
    hotel.

Arsitektur produk disiapkan agar dapat diperluas ke bus, pesawat,
airport transfer, aktivitas wisata, dan layanan perjalanan lain tanpa
membangun ulang seluruh sistem.

Jelajah terdiri dari: - **Web customer:** pengalaman pencarian dan
pemesanan untuk pengguna. - **Admin portal:** pengelolaan katalog,
konten, promo, booking, refund, dan operasional. - **Backend API:**
autentikasi, katalog, pencarian, inventory, booking, payment,
ticket/voucher, notifikasi, dan integrasi provider. - **Provider
adapters:** lapisan integrasi ke penyedia inventori/tiket/hotel pihak
ketiga. - **Database:** PostgreSQL sebagai penyimpanan transaksi utama.

## 1.1 Prinsip produk

-   Search-first: pengguna dapat memulai dari pencarian tanpa harus
    login.
-   Harga transparan: rincian harga, biaya layanan, diskon, dan total
    terlihat sebelum pembayaran.
-   Booking dapat dilacak: setiap transaksi mempunyai booking code dan
    status yang jelas.
-   Aman terhadap pembayaran ganda: checkout dan webhook harus
    idempotent.
-   Tidak mengklaim tiket terbit sebelum provider mengonfirmasi
    penerbitan.
-   Modular: kereta dan hotel memiliki aturan inventory berbeda, tetapi
    berbagi fondasi booking, payment, notification, dan customer
    support.

## 1.2 Asumsi dan batasan penting

-   MVP berfokus pada pasar Indonesia, bahasa Indonesia, dan IDR.
-   MVP mencakup tiket kereta dan hotel. Bus/pesawat/aktivitas wisata
    masuk fase berikutnya.
-   Ketersediaan jadwal, harga, kursi, dan kamar real-time bergantung
    pada kontrak/API provider resmi. Selama akses provider belum
    tersedia, gunakan **sandbox/mock provider** atau inventory hotel
    yang dikelola admin. Data mock tidak boleh ditampilkan seolah-olah
    tiket sungguhan.
-   Pembayaran menggunakan payment gateway berizin yang dipilih pada
    fase integrasi. Provider pembayaran diabstraksikan agar dapat
    diganti.
-   Dokumen ini adalah baseline product requirement. Detail legal,
    pajak, SLA provider, kebijakan refund, dan kontrak komersial harus
    divalidasi sebelum production.

------------------------------------------------------------------------

# 2. Visi, Tujuan, dan Ukuran Keberhasilan

## 2.1 Visi

Menyediakan satu tempat yang mudah dipercaya untuk merencanakan dan
memesan perjalanan, mulai dari transportasi hingga akomodasi.

## 2.2 Tujuan bisnis

1.  Menghasilkan transaksi booking kereta dan hotel melalui satu
    platform.
2.  Mengurangi friksi pencarian dan checkout.
3.  Meningkatkan konversi dari pencarian ke pembayaran.
4.  Menyediakan operasional admin yang dapat menangani booking,
    kegagalan pembayaran, refund, dan komplain.
5.  Membangun fondasi teknis yang dapat menambahkan vertikal travel
    baru.

## 2.3 Tujuan pengguna

-   Menemukan pilihan perjalanan sesuai tanggal, lokasi, jumlah
    penumpang/tamu, dan budget.
-   Membandingkan jadwal, harga, fasilitas, dan kebijakan.
-   Menyelesaikan pemesanan dengan proses yang jelas.
-   Mendapatkan e-ticket atau voucher setelah booking dikonfirmasi.
-   Melihat riwayat dan status pesanan tanpa harus menghubungi customer
    service.

## 2.4 KPI awal

  ------------------------------------------------------------------------
  KPI                   Definisi                   Target awal (hipotesis)
  --------------------- --------------------- ----------------------------
  Search-to-detail rate Detail dibuka / hasil                        ≥ 30%
                        pencarian

  Search-to-booking     Booking dibuat / sesi                         ≥ 5%
  rate                  pencarian

  Payment success rate  Pembayaran sukses /     ≥ 90% (bergantung gateway)
                        payment attempt

  Booking confirmation  Booking confirmed /    ≥ 98% (bergantung provider)
  rate                  booking paid

  API availability      Ketersediaan API inti  ≥ 99.5% pada MVP production

  P95 API latency       Latensi endpoint         \< 500 ms sebagai sasaran
                        non-provider                                  awal

  Support contact rate  Booking yang               Dipantau dan diturunkan
                        membutuhkan bantuan
                        manual
  ------------------------------------------------------------------------

Target tersebut merupakan hipotesis awal, bukan jaminan. Nilai final
ditentukan setelah baseline traffic dan provider tersedia.

------------------------------------------------------------------------

# 3. Ruang Lingkup Produk

## 3.1 MVP --- wajib

### Customer

-   Registrasi, login, logout, refresh session.
-   Pencarian kereta berdasarkan stasiun asal, tujuan, tanggal, jumlah
    penumpang.
-   Pencarian hotel berdasarkan kota/area, tanggal check-in/check-out,
    jumlah kamar dan tamu.
-   Filter dan sorting hasil pencarian.
-   Halaman detail jadwal kereta dan hotel.
-   Input data penumpang dan tamu.
-   Ringkasan harga sebelum checkout.
-   Pembuatan booking dan hold inventory sesuai kemampuan provider.
-   Pembayaran melalui payment gateway sandbox lalu production.
-   Status pembayaran dan booking.
-   E-ticket/voucher atau status penerbitan.
-   Riwayat booking dan detail booking.
-   Pembatalan sesuai aturan provider.
-   Notifikasi email; kanal lain dapat menyusul.

### Admin

-   Login admin dengan role.
-   Dashboard ringkas booking dan transaksi.
-   Melihat, mencari, dan memfilter booking.
-   Melihat detail pembayaran dan status provider.
-   Mengelola hotel, tipe kamar, fasilitas, foto, dan inventory jika
    inventory dikelola internal.
-   Mengelola konten stasiun/kota.
-   Mengelola promo/coupon dasar.
-   Memproses permintaan refund secara terkontrol.
-   Audit log untuk aksi penting.

### Platform

-   PostgreSQL.
-   EF Core migrations.
-   Structured logging.
-   Validasi request.
-   Error response konsisten.
-   Idempotency untuk create booking/payment.
-   Background job untuk expiry booking dan rekonsiliasi status.
-   Provider adapter untuk integrasi kereta, hotel, dan payment.

## 3.2 Fase setelah MVP

-   Bus dan pesawat.
-   Multi-city dan multi-segment itinerary.
-   Paket bundling kereta + hotel dalam satu cart.
-   Loyalty points, membership, referral.
-   Dynamic pricing dan rekomendasi personal.
-   Multi-currency dan multi-language.
-   Mobile app.
-   Chat customer support.
-   Corporate booking dan invoice perusahaan.
-   Affiliate/agent portal.
-   Advanced fraud detection.

## 3.3 Bukan target MVP

-   Membuat sistem reservasi kereta nasional sendiri.
-   Mengelola jadwal kereta resmi tanpa provider/otorisasi.
-   Menyimpan data kartu pembayaran mentah.
-   Microservices sejak hari pertama.
-   Real-time seat map kompleks jika provider belum mendukung.
-   Menjamin refund instan; proses mengikuti provider dan payment
    gateway.

------------------------------------------------------------------------

# 4. Persona dan Hak Akses

## 4.1 Persona

### P1 --- Traveler / Customer

Mencari tiket kereta dan hotel, melakukan booking, membayar, dan
mengakses tiket/voucher.

### P2 --- Customer Support

Mencari booking, memeriksa status provider/payment, menambahkan catatan,
dan membantu kasus pelanggan. Tidak boleh mengubah nominal transaksi
atau menandai pembayaran sukses secara manual tanpa prosedur khusus.

### P3 --- Operations Admin

Mengelola katalog hotel, kamar, inventory internal, konten, promo, dan
operasional booking.

### P4 --- Finance Admin

Memantau pembayaran, settlement, refund, dan rekonsiliasi.

### P5 --- Super Admin

Mengelola akun admin, role, konfigurasi, provider, dan audit.

## 4.2 Role & permission

  -----------------------------------------------------------------------
  Role                                Hak utama
  ----------------------------------- -----------------------------------
  Customer                            Mengelola profil dan booking
                                      miliknya

  Support                             Membaca booking, membuat catatan
                                      support, mengajukan eskalasi

  Operations                          Mengelola katalog/inventory dan
                                      operasional

  Finance                             Melihat transaksi dan memproses
                                      refund sesuai approval

  SuperAdmin                          Mengelola role, konfigurasi, dan
                                      seluruh modul
  -----------------------------------------------------------------------

Prinsip: - Deny by default. - Customer hanya dapat membaca booking
miliknya. - Admin menggunakan role-based authorization dan audit log. -
Aksi refund, perubahan provider, dan perubahan konfigurasi sensitif
memerlukan permission khusus.

------------------------------------------------------------------------

# 5. Alur Pengguna Utama

## 5.1 Booking tiket kereta

1.  Pengguna memilih tab Kereta.
2.  Mengisi stasiun asal, tujuan, tanggal berangkat, dan jumlah
    penumpang.
3.  Sistem memvalidasi asal ≠ tujuan dan tanggal sesuai aturan provider.
4.  Sistem meminta jadwal/harga ke provider adapter.
5.  Hasil ditampilkan dengan waktu berangkat/tiba, durasi, kelas, harga,
    dan ketersediaan.
6.  Pengguna memilih jadwal.
7.  Sistem menampilkan ringkasan dan kebijakan.
8.  Pengguna mengisi data setiap penumpang sesuai aturan provider.
9.  Backend membuat booking dan meminta hold/reservasi ke provider.
10. Sistem membuat payment intent/invoice.
11. Pengguna membayar.
12. Payment gateway mengirim webhook.
13. Backend memverifikasi signature dan status transaksi.
14. Backend meminta penerbitan tiket ke provider.
15. Setelah provider mengonfirmasi, booking menjadi confirmed/issued dan
    e-ticket dapat diakses.
16. Pengguna menerima notifikasi.

**Penting:** status PAID tidak otomatis berarti tiket sudah ISSUED.
Penerbitan harus dikonfirmasi provider.

## 5.2 Booking hotel

1.  Pengguna memilih tab Hotel.
2.  Mengisi kota/area, check-in, check-out, jumlah kamar, dan jumlah
    tamu.
3.  Sistem mencari hotel dan ketersediaan tipe kamar.
4.  Pengguna membuka detail hotel.
5.  Pengguna memilih tipe kamar/rate plan.
6.  Sistem menampilkan fasilitas, kebijakan pembatalan, pajak/biaya, dan
    total.
7.  Pengguna mengisi data tamu utama dan tamu lain jika diperlukan.
8.  Backend melakukan recheck harga dan inventory.
9.  Backend membuat booking/hold.
10. Pengguna membayar.
11. Payment gateway mengirim webhook.
12. Backend mengonfirmasi booking ke hotel/provider.
13. Voucher diterbitkan setelah konfirmasi provider.
14. Pengguna menerima notifikasi dan dapat melihat voucher.

## 5.3 Booking gagal atau kedaluwarsa

-   Jika inventory tidak berhasil di-hold, jangan lanjutkan pembayaran.
-   Jika pembayaran gagal, booking menjadi payment_failed atau tetap
    pending sampai expiry sesuai kebijakan.
-   Jika pembayaran sukses tetapi provider gagal menerbitkan, booking
    masuk status confirmation_pending/fulfillment_failed dan dibuatkan
    proses retry/eskalasi.
-   Jika hold kedaluwarsa sebelum pembayaran, checkout ditolak dan
    pengguna harus mencari ulang.
-   Webhook yang sama dapat dikirim berkali-kali; pemrosesan harus
    idempotent.

------------------------------------------------------------------------

# 6. Functional Requirements

Prioritas: - **P0:** wajib untuk MVP. - **P1:** penting setelah alur
inti stabil. - **P2:** peningkatan berikutnya.

## 6.1 Authentication & Account

  -----------------------------------------------------------------------
  ID                Prioritas         Requirement       Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- -----------------
  AUTH-01           P0                Registrasi dengan Email unik;
                                      nama, email,      password tidak
                                      password          disimpan
                                                        plaintext

  AUTH-02           P0                Login             Kredensial valid
                                                        menghasilkan
                                                        session/token

  AUTH-03           P0                Logout            Refresh
                                                        token/session
                                                        dapat dicabut

  AUTH-04           P0                Refresh token     Token baru
                                                        diterbitkan
                                                        dengan rotasi
                                                        yang aman

  AUTH-05           P0                Profil pengguna   Pengguna hanya
                                                        dapat mengubah
                                                        profil sendiri

  AUTH-06           P1                Verifikasi email  Email
                                                        diverifikasi
                                                        sebelum fitur
                                                        sensitif

  AUTH-07           P1                Lupa/reset        Token reset
                                      password          memiliki expiry
                                                        dan sekali pakai
  -----------------------------------------------------------------------

## 6.2 Train Search & Booking

  ------------------------------------------------------------------------------
  ID                Prioritas         Requirement           Acceptance criteria
  ----------------- ----------------- --------------------- --------------------
  TRN-01            P0                Cari jadwal kereta    Memerlukan asal,
                                                            tujuan, tanggal,
                                                            jumlah penumpang

  TRN-02            P0                Daftar hasil          Menampilkan jadwal,
                                                            durasi, kelas,
                                                            harga, provider

  TRN-03            P0                Detail jadwal         Menampilkan aturan
                                                            dan ketersediaan
                                                            terkini

  TRN-04            P0                Data penumpang        Validasi field
                                                            sesuai aturan
                                                            provider

  TRN-05            P0                Recheck availability  Harga/ketersediaan
                                                            diverifikasi sebelum
                                                            booking

  TRN-06            P0                Hold/reservasi        Provider
                                                            mengonfirmasi hold
                                                            atau backend
                                                            menandai gagal

  TRN-07            P0                Penerbitan tiket      E-ticket hanya
                                                            tampil setelah
                                                            provider
                                                            mengonfirmasi

  TRN-08            P1                Pilih kursi           Hanya jika provider
                                                            menyediakan seat
                                                            selection

  TRN-09            P1                Reschedule            Mengikuti aturan
                                                            provider dan
                                                            perhitungan selisih
                                                            biaya

  TRN-10            P1                Cancellation/refund   Mengikuti kebijakan
                                                            provider
  ------------------------------------------------------------------------------

## 6.3 Hotel Search & Booking

  -----------------------------------------------------------------------
  ID                Prioritas         Requirement       Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- -----------------
  HTL-01            P0                Cari hotel        Memerlukan area,
                                                        tanggal, kamar,
                                                        tamu

  HTL-02            P0                Filter/sort       Harga, rating,
                                                        fasilitas, tipe
                                                        akomodasi

  HTL-03            P0                Detail hotel      Foto, fasilitas,
                                                        lokasi,
                                                        kebijakan, tipe
                                                        kamar

  HTL-04            P0                Availability      Memeriksa
                                                        ketersediaan
                                                        untuk seluruh
                                                        tanggal menginap

  HTL-05            P0                Recheck price     Harga final
                                                        diverifikasi
                                                        sebelum booking

  HTL-06            P0                Data tamu         Nama tamu utama
                                                        wajib

  HTL-07            P0                Booking           Konfirmasi dari
                                      confirmation      hotel/provider
                                                        disimpan

  HTL-08            P0                Voucher           Voucher hanya
                                                        diterbitkan
                                                        setelah
                                                        konfirmasi

  HTL-09            P1                Cancellation      Mengikuti
                                                        cancellation
                                                        policy rate plan

  HTL-10            P1                Review hotel      Hanya customer
                                                        dengan booking
                                                        eligible yang
                                                        dapat memberi
                                                        review
  -----------------------------------------------------------------------

## 6.4 Booking & Checkout

  -----------------------------------------------------------------------
  ID                Prioritas         Requirement       Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- -----------------
  BKG-01            P0                Booking code unik Kode dapat dicari
                                                        dan tidak mudah
                                                        ditebak

  BKG-02            P0                Booking status    Transisi status
                                                        mengikuti state
                                                        machine

  BKG-03            P0                Price breakdown   Subtotal, pajak,
                                                        fee, diskon,
                                                        total jelas

  BKG-04            P0                Hold expiry       Booking yang
                                                        tidak dibayar
                                                        kedaluwarsa

  BKG-05            P0                Ownership         Customer hanya
                                                        dapat mengakses
                                                        booking sendiri

  BKG-06            P0                Booking history   Daftar dan detail
                                                        booking tersedia

  BKG-07            P1                Cancellation      Pengguna dapat
                                      request           mengajukan
                                                        pembatalan jika
                                                        eligible
  -----------------------------------------------------------------------

## 6.5 Payment & Refund

  ------------------------------------------------------------------------
  ID                Prioritas         Requirement       Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- ------------------
  PAY-01            P0                Create payment    Payment gateway
                                                        mengembalikan
                                                        instruksi
                                                        pembayaran

  PAY-02            P0                Payment webhook   Signature
                                                        diverifikasi
                                                        sebelum status
                                                        diperbarui

  PAY-03            P0                Idempotency       Event/payment
                                                        request duplikat
                                                        tidak membuat
                                                        transaksi ganda

  PAY-04            P0                Payment status    Pending,
                                                        succeeded, failed,
                                                        expired, refunded

  PAY-05            P0                Reconciliation    Status dapat
                                                        diperiksa ulang ke
                                                        gateway

  PAY-06            P1                Refund            Refund memiliki
                                                        amount, reason,
                                                        status, dan audit

  PAY-07            P1                Partial refund    Hanya jika
                                                        didukung aturan
                                                        provider/gateway
  ------------------------------------------------------------------------

## 6.6 Admin & Operations

  -----------------------------------------------------------------------
  ID                Prioritas         Requirement       Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- -----------------
  ADM-01            P0                Admin login       Admin menggunakan
                                                        role dan
                                                        permission

  ADM-02            P0                Booking           Admin dapat
                                      management        mencari dan
                                                        melihat detail
                                                        booking

  ADM-03            P0                Payment           Admin dapat
                                      monitoring        melihat status
                                                        dan referensi
                                                        gateway

  ADM-04            P0                Audit log         Aksi admin
                                                        penting tercatat

  ADM-05            P0                Hotel catalog     Admin dapat
                                                        mengelola
                                                        properti dan tipe
                                                        kamar internal

  ADM-06            P1                Promo management  Admin membuat,
                                                        mengaktifkan, dan
                                                        menonaktifkan
                                                        coupon

  ADM-07            P1                Refund approval   Refund memerlukan
                                                        permission dan
                                                        jejak audit

  ADM-08            P1                Provider          Admin melihat
                                      monitoring        error dan status
                                                        integrasi
                                                        provider
  -----------------------------------------------------------------------

------------------------------------------------------------------------

# 7. UX, UI, dan Design System

## 7.1 Brand direction

**Nama kerja:** Jelajah\
**Tagline:** "Rencanakan Perjalanan, Jelajahi Lebih Jauh."\
**Karakter:** terpercaya, modern, hangat, mudah digunakan, dan efisien.\
**Gaya visual:** clean travel marketplace; foto destinasi berkualitas,
kartu informatif, tipografi kuat, warna aksen yang terkontrol.

Nama dan tagline bersifat sementara dan dapat diganti setelah brand
validation.

## 7.2 Color palette

Gunakan palet berikut sebagai baseline. Jangan menggunakan semua warna
sekaligus; warna utama untuk navigasi dan identitas, teal untuk aksi
utama, amber untuk highlight/promo.

  Token              Hex         Penggunaan
  ------------------ ----------- ------------------------------
  `brand-900`        `#102A43`   Header, footer, heading kuat
  `brand-800`        `#243B53`   Sidebar, teks brand
  `primary-700`      `#0F766E`   Tombol utama, link penting
  `primary-600`      `#0D9488`   Hover/focus primary
  `primary-100`      `#CCFBF1`   Background highlight
  `accent-500`       `#F59E0B`   Promo, badge penawaran
  `accent-100`       `#FEF3C7`   Background promo
  `success-600`      `#16A34A`   Booking/payment sukses
  `warning-600`      `#D97706`   Pending/perhatian
  `danger-600`       `#DC2626`   Error/cancelled
  `surface`          `#FFFFFF`   Card dan modal
  `background`       `#F8FAFC`   Background halaman
  `text-primary`     `#0F172A`   Teks utama
  `text-secondary`   `#64748B`   Teks sekunder
  `border`           `#E2E8F0`   Border dan divider

### Aturan penggunaan warna

-   Primary CTA: `primary-700` dengan teks putih.
-   Secondary CTA: putih dengan border `#CBD5E1` dan teks `brand-900`.
-   Promo: amber hanya sebagai aksen, bukan background seluruh halaman.
-   Status booking harus memakai teks + icon/badge, tidak hanya warna.
-   Pastikan contrast memenuhi WCAG 2.2 AA untuk teks normal dan
    komponen interaktif.
-   Focus ring harus terlihat jelas.
-   Dark mode tidak wajib untuk MVP; siapkan token agar mudah
    ditambahkan.

## 7.3 Typography & layout

-   Font utama: Inter atau Geist Sans.
-   Heading halaman: 28--36 px desktop; 24--28 px mobile.
-   Body: 14--16 px.
-   Caption/helper: minimal 12 px, jangan gunakan untuk informasi
    kritis.
-   Container desktop: max-width sekitar 1200--1280 px.
-   Grid: 12 kolom desktop; 4 kolom mobile.
-   Radius card: 12--16 px.
-   Button height: 44--48 px.
-   Spacing berdasarkan skala 4/8 px.
-   Mobile-first dan responsive.

## 7.4 Komponen UI reusable

-   `AppHeader`, `AppFooter`, `MobileBottomNav`
-   `SearchTabs` (Kereta, Hotel, nantinya Bus/Pesawat)
-   `TrainSearchForm`, `HotelSearchForm`
-   `LocationAutocomplete`
-   `DateRangePicker`
-   `GuestRoomSelector`
-   `SearchFilterSidebar`, `SortDropdown`
-   `TrainResultCard`, `HotelResultCard`
-   `PriceBreakdown`
-   `PassengerForm`, `GuestForm`
-   `BookingStatusBadge`
-   `PaymentMethodSelector`
-   `BookingTimeline`
-   `TicketCard`, `HotelVoucherCard`
-   `EmptyState`, `ErrorState`, `LoadingSkeleton`
-   `ConfirmationDialog`, `Toast`, `Pagination`

## 7.5 Halaman customer dan kebutuhan UI

  --------------------------------------------------------------------------
  Route                      Halaman                 Konten utama
  -------------------------- ----------------------- -----------------------
  `/`                        Home                    Search tabs,
                                                     destination
                                                     inspiration, promo,
                                                     popular route

  `/trains`                  Search kereta           Form pencarian dan
                                                     filter

  `/trains/[scheduleId]`     Detail kereta           Jadwal, kelas, harga,
                                                     aturan

  `/hotels`                  Search hotel            Form pencarian dan
                                                     filter

  `/hotels/[hotelSlug]`      Detail hotel            Foto, fasilitas,
                                                     lokasi, kamar

  `/checkout/[bookingId]`    Checkout                Data penumpang/tamu,
                                                     price breakdown

  `/payment/[bookingId]`     Payment                 Instruksi dan countdown

  `/booking/[bookingCode]`   Booking detail          Status, item, payment,
                                                     dokumen

  `/my-bookings`             Riwayat                 Daftar booking

  `/my-profile`              Profil                  Data akun dan
                                                     preferensi

  `/login`                   Login                   Email/password

  `/register`                Registrasi              Nama/email/password

  `/help`                    Bantuan                 FAQ dan kontak
  --------------------------------------------------------------------------

### Home page

1.  Header logo Jelajah, navigasi, login/profile.
2.  Hero dengan headline dan foto destinasi.
3.  Search panel dengan tab Kereta dan Hotel.
4.  Popular routes/destinations.
5.  Promo dan rekomendasi.
6.  Trust section: pembayaran aman, bantuan, transparansi harga.
7.  Footer dengan bantuan, syarat, privasi.

### Search result page

-   Search summary sticky atau mudah diakses.
-   Filter relevan per vertikal.
-   Sorting: harga, keberangkatan, durasi atau rating.
-   Kartu hasil harus menampilkan informasi keputusan utama.
-   Loading skeleton, empty state, provider error state.
-   Filter mobile dibuka sebagai drawer/bottom sheet.

### Checkout page

-   Progress: pilih → isi data → bayar → selesai.
-   Ringkasan produk dan kebijakan.
-   Form penumpang/tamu dengan validasi.
-   Price breakdown.
-   Checkbox persetujuan syarat.
-   Tombol bayar dengan total yang jelas.
-   Jangan meminta data yang tidak diperlukan.

### Booking detail page

-   Booking code dan status yang menonjol.
-   Timeline status.
-   Detail jadwal kereta atau hotel.
-   Rincian harga dan pembayaran.
-   Download/view e-ticket atau voucher setelah diterbitkan.
-   Instruksi check-in/boarding.
-   Bantuan dan pembatalan jika eligible.

## 7.6 Admin portal

Prefix route: `/admin`.

Halaman: - `/admin/dashboard` - `/admin/bookings` -
`/admin/bookings/[id]` - `/admin/payments` - `/admin/refunds` -
`/admin/hotels` - `/admin/hotels/[id]` - `/admin/room-types` -
`/admin/inventory` - `/admin/promotions` - `/admin/providers` -
`/admin/users` - `/admin/audit-logs` - `/admin/settings`

Admin UI menggunakan sidebar desktop, tabel dengan filter, detail
drawer/page, confirmation dialog, dan audit history. Jangan menggunakan
dashboard yang hanya berisi grafik dekoratif; utamakan antrian pekerjaan
operasional.

------------------------------------------------------------------------

# 8. Frontend Technical Requirements

## 8.1 Rekomendasi teknologi

Baseline yang direkomendasikan: - Next.js dengan App Router. -
TypeScript strict mode. - Tailwind CSS. - Komponen UI accessible
(misalnya shadcn/ui sebagai fondasi, bukan batas desain). - TanStack
Query untuk server state bila kebutuhan caching/refetch kompleks. -
React Hook Form + Zod untuk form dan validasi client. -
OpenAPI-generated TypeScript client atau typed API layer. - Playwright
untuk end-to-end test. - Vitest/Testing Library untuk unit/component
test.

Pilihan ini adalah rekomendasi arsitektur, bukan ketergantungan wajib.
Frontend dapat diganti tanpa mengubah kontrak REST API.

## 8.2 Struktur folder frontend

``` text
frontend/
├── public/
│   ├── images/
│   ├── icons/
│   └── fonts/
├── src/
│   ├── app/
│   │   ├── (marketing)/
│   │   │   ├── page.tsx
│   │   │   ├── trains/
│   │   │   └── hotels/
│   │   ├── (auth)/
│   │   │   ├── login/
│   │   │   └── register/
│   │   ├── (customer)/
│   │   │   ├── my-bookings/
│   │   │   ├── booking/[bookingCode]/
│   │   │   └── profile/
│   │   ├── checkout/[bookingId]/
│   │   ├── payment/[bookingId]/
│   │   └── admin/
│   ├── components/
│   │   ├── ui/
│   │   ├── layout/
│   │   ├── search/
│   │   ├── booking/
│   │   └── feedback/
│   ├── features/
│   │   ├── auth/
│   │   ├── trains/
│   │   ├── hotels/
│   │   ├── bookings/
│   │   ├── payments/
│   │   └── profile/
│   ├── lib/
│   │   ├── api/
│   │   ├── auth/
│   │   ├── format/
│   │   └── validations/
│   ├── hooks/
│   ├── types/
│   └── styles/
├── tests/
├── .env.example
├── next.config.ts
├── package.json
└── tsconfig.json
```

## 8.3 Frontend rules

-   Server Components untuk halaman yang cocok dirender di server.
-   Client Components hanya untuk interaksi yang membutuhkan browser
    state.
-   Jangan menyimpan secret API/provider di frontend.
-   Semua harga yang ditampilkan harus berasal dari backend; total akhir
    dihitung dan divalidasi ulang oleh backend.
-   Jangan percaya `userId`, `price`, `discount`, `bookingStatus`, atau
    `paymentStatus` dari client.
-   Form harus menampilkan pesan validasi dekat field terkait.
-   Semua halaman punya loading, error, empty, dan success state.
-   Hindari menyimpan PII penumpang di local storage.
-   Payment redirect dan return URL harus diverifikasi backend.

## 8.4 Frontend environment

Contoh `.env.example`:

``` env
NEXT_PUBLIC_API_BASE_URL=http://localhost:5000/api/v1
```

Variabel `NEXT_PUBLIC_` hanya untuk nilai yang aman diekspos ke browser.
Secret payment/provider tidak boleh memakai prefix tersebut.

------------------------------------------------------------------------

# 9. Backend Technical Requirements

## 9.1 Rekomendasi teknologi

-   .NET 10 LTS.
-   ASP.NET Core Web API (Controllers).
-   C#.
-   Entity Framework Core 10.
-   Npgsql PostgreSQL provider.
-   PostgreSQL 16+ sebagai baseline lokal.
-   FluentValidation atau DataAnnotations untuk validasi (pilih satu
    pola konsisten).
-   Built-in Dependency Injection.
-   OpenAPI.
-   Serilog atau structured logging provider.
-   xUnit untuk unit/integration test.
-   Redis sebagai peningkatan untuk cache/distributed lock bila
    dibutuhkan.
-   BackgroundService atau job scheduler untuk expiry dan
    reconciliation.

## 9.2 Arsitektur backend

Mulai dengan **modular monolith berlapis**, bukan microservices. Ini
lebih mudah dikembangkan, diuji, dan di-deploy untuk tim kecil. Modul
dipisah secara logis agar kelak bisa diekstrak jika skala menuntut.

### Layer

1.  **API / Presentation:** controllers, filters, middleware, auth, HTTP
    contracts.
2.  **Application:** use cases, DTOs, validators, interfaces,
    orchestration.
3.  **Domain:** entities, value objects, enums, domain rules.
4.  **Infrastructure:** EF Core, PostgreSQL, provider adapters, payment
    gateway, email, storage.

## 9.3 Struktur solution backend

``` text
backend/
├── Jelajah.sln
├── src/
│   ├── Jelajah.Api/
│   │   ├── Controllers/
│   │   ├── Middleware/
│   │   ├── Extensions/
│   │   ├── Authorization/
│   │   ├── Program.cs
│   │   └── appsettings.json
│   ├── Jelajah.Application/
│   │   ├── Abstractions/
│   │   │   ├── Persistence/
│   │   │   ├── Payments/
│   │   │   ├── TravelProviders/
│   │   │   └── Notifications/
│   │   ├── Features/
│   │   │   ├── Auth/
│   │   │   ├── Trains/
│   │   │   ├── Hotels/
│   │   │   ├── Bookings/
│   │   │   ├── Payments/
│   │   │   └── Admin/
│   │   ├── DTOs/
│   │   ├── Validators/
│   │   └── Common/
│   ├── Jelajah.Domain/
│   │   ├── Entities/
│   │   ├── Enums/
│   │   ├── ValueObjects/
│   │   └── Events/
│   └── Jelajah.Infrastructure/
│       ├── Persistence/
│       │   ├── AppDbContext.cs
│       │   ├── Configurations/
│       │   └── Migrations/
│       ├── Providers/
│       │   ├── Trains/
│       │   └── Hotels/
│       ├── Payments/
│       ├── Notifications/
│       └── Storage/
├── tests/
│   ├── Jelajah.UnitTests/
│   ├── Jelajah.IntegrationTests/
│   └── Jelajah.ArchitectureTests/
├── docker-compose.yml
└── README.md
```

Catatan: StudentApi saat ini dapat tetap menjadi playground. Untuk
produk Jelajah, buat solution baru agar eksperimen belajar tidak
tercampur dengan aplikasi utama.

## 9.4 Backend conventions

-   API prefix: `/api/v1`.
-   PascalCase untuk class/method/property C#.
-   camelCase untuk JSON.
-   Async suffix untuk method asynchronous.
-   DTO tidak sama dengan EF entity.
-   Controller tipis; use case/business logic di Application/Service.
-   `DbContext` scoped.
-   `CancellationToken` diteruskan ke operasi I/O.
-   Gunakan `AsNoTracking()` untuk query read-only yang sesuai.
-   Gunakan pagination untuk list.
-   Gunakan Problem Details untuk error konsisten.
-   Simpan timestamp sebagai UTC; tampilkan sesuai timezone pengguna.
-   Harga menggunakan `decimal`, bukan `double`.
-   Gunakan enum/constant untuk status, bukan string bebas.
-   Semua operasi pembayaran dan booking harus idempotent.

------------------------------------------------------------------------

# 10. Domain Model dan ERD

## 10.1 Prinsip data model

-   `Booking` menjadi agregat transaksi utama.
-   Detail kereta dan hotel dipisah karena atributnya berbeda.
-   Payment terpisah dari booking agar retry dan refund dapat dilacak.
-   Dokumen tiket/voucher baru dibuat setelah provider mengonfirmasi.
-   Provider reference disimpan untuk rekonsiliasi.
-   PII penumpang/tamu hanya dikumpulkan sesuai kebutuhan provider dan
    kebijakan privasi.
-   Harga booking disimpan sebagai snapshot agar perubahan harga katalog
    tidak mengubah transaksi lama.

## 10.2 ERD --- Mermaid

``` mermaid
erDiagram
    USERS ||--o{ BOOKINGS : places
    USERS ||--o{ REFRESH_TOKENS : owns
    USERS ||--o{ REVIEWS : writes
    ROLES ||--o{ USER_ROLES : contains
    USERS ||--o{ USER_ROLES : assigned

    TRAIN_STATIONS ||--o{ TRAIN_SCHEDULES : origin
    TRAIN_STATIONS ||--o{ TRAIN_SCHEDULES : destination
    TRAIN_SCHEDULES ||--o{ TRAIN_BOOKING_DETAILS : booked
    BOOKINGS ||--o| TRAIN_BOOKING_DETAILS : has
    BOOKINGS ||--o| HOTEL_BOOKING_DETAILS : has
    BOOKINGS ||--o{ PAYMENTS : paid_by
    BOOKINGS ||--o{ REFUNDS : refunded_by
    BOOKINGS ||--o{ BOOKING_DOCUMENTS : issues
    BOOKINGS ||--o{ BOOKING_STATUS_HISTORY : tracks
    BOOKINGS ||--o{ TRAIN_PASSENGERS : includes
    BOOKINGS ||--o{ HOTEL_GUESTS : includes

    HOTELS ||--o{ HOTEL_ROOM_TYPES : offers
    HOTEL_ROOM_TYPES ||--o{ HOTEL_ROOM_INVENTORY : has
    HOTELS ||--o{ HOTEL_BOOKING_DETAILS : booked
    HOTEL_ROOM_TYPES ||--o{ HOTEL_BOOKING_DETAILS : selected

    PROMOTIONS ||--o{ BOOKING_PROMOTIONS : applied
    BOOKINGS ||--o{ BOOKING_PROMOTIONS : uses
    HOTELS ||--o{ REVIEWS : receives

    USERS {
      uuid id PK
      varchar full_name
      varchar email UK
      varchar password_hash
      varchar phone
      timestamptz created_at
      timestamptz updated_at
    }

    ROLES {
      uuid id PK
      varchar name UK
    }

    USER_ROLES {
      uuid user_id FK
      uuid role_id FK
    }

    REFRESH_TOKENS {
      uuid id PK
      uuid user_id FK
      varchar token_hash
      timestamptz expires_at
      timestamptz revoked_at
    }

    TRAIN_STATIONS {
      uuid id PK
      varchar provider_code
      varchar name
      varchar city
      varchar province
    }

    TRAIN_SCHEDULES {
      uuid id PK
      varchar provider_code
      varchar provider_schedule_id
      uuid origin_station_id FK
      uuid destination_station_id FK
      timestamptz departure_at
      timestamptz arrival_at
      varchar train_name
      varchar travel_class
      numeric indicative_price
      varchar status
    }

    HOTELS {
      uuid id PK
      varchar name
      varchar slug UK
      text description
      varchar city
      text address
      numeric rating
      varchar status
    }

    HOTEL_ROOM_TYPES {
      uuid id PK
      uuid hotel_id FK
      varchar name
      int max_guests
      int max_adults
      int max_children
    }

    HOTEL_ROOM_INVENTORY {
      uuid id PK
      uuid room_type_id FK
      date stay_date
      int total_rooms
      int available_rooms
      numeric price_per_night
    }

    BOOKINGS {
      uuid id PK
      uuid user_id FK
      varchar booking_code UK
      varchar product_type
      varchar status
      char currency
      numeric subtotal
      numeric tax_amount
      numeric service_fee
      numeric discount_amount
      numeric total_amount
      timestamptz hold_expires_at
      timestamptz created_at
      timestamptz updated_at
    }

    TRAIN_BOOKING_DETAILS {
      uuid booking_id PK,FK
      uuid schedule_id FK
      uuid origin_station_id FK
      uuid destination_station_id FK
      varchar provider_booking_ref
    }

    TRAIN_PASSENGERS {
      uuid id PK
      uuid booking_id FK
      varchar full_name
      varchar identity_number_encrypted
      varchar passenger_type
      varchar seat_number
    }

    HOTEL_BOOKING_DETAILS {
      uuid booking_id PK,FK
      uuid hotel_id FK
      uuid room_type_id FK
      date check_in
      date check_out
      int room_count
      int guest_count
      varchar provider_booking_ref
    }

    HOTEL_GUESTS {
      uuid id PK
      uuid booking_id FK
      varchar full_name
      boolean is_primary
    }

    PAYMENTS {
      uuid id PK
      uuid booking_id FK
      varchar provider
      varchar external_reference
      varchar idempotency_key UK
      numeric amount
      char currency
      varchar status
      timestamptz paid_at
      timestamptz created_at
    }

    REFUNDS {
      uuid id PK
      uuid booking_id FK
      uuid payment_id FK
      numeric amount
      varchar reason
      varchar status
      varchar external_reference
      timestamptz created_at
    }

    BOOKING_DOCUMENTS {
      uuid id PK
      uuid booking_id FK
      varchar document_type
      varchar document_number
      text document_url
      timestamptz issued_at
    }

    BOOKING_STATUS_HISTORY {
      uuid id PK
      uuid booking_id FK
      varchar from_status
      varchar to_status
      varchar actor_type
      varchar actor_id
      text note
      timestamptz created_at
    }

    PROMOTIONS {
      uuid id PK
      varchar code UK
      varchar discount_type
      numeric discount_value
      numeric minimum_spend
      timestamptz starts_at
      timestamptz ends_at
      int usage_limit
      varchar status
    }

    BOOKING_PROMOTIONS {
      uuid booking_id FK
      uuid promotion_id FK
      numeric discount_amount
    }

    REVIEWS {
      uuid id PK
      uuid user_id FK
      uuid hotel_id FK
      uuid booking_id FK
      int rating
      text comment
      timestamptz created_at
    }
```

## 10.3 Entitas inti dan aturan

### Users

-   Email unik dan dinormalisasi.
-   Password hanya disimpan sebagai hash yang aman.
-   User dapat memiliki beberapa role melalui `user_roles`.
-   Jangan menyimpan access token plaintext.

### Bookings

Field penting: - `booking_code`: kode publik yang unik dan tidak
berurutan sederhana. - `product_type`: `TRAIN` atau `HOTEL`. - `status`:
status lifecycle booking. - `subtotal`, `tax_amount`, `service_fee`,
`discount_amount`, `total_amount`. - `currency`: `IDR` pada MVP. -
`hold_expires_at`: batas waktu hold.

Constraint: - `total_amount >= 0`. - `discount_amount >= 0`. -
`hold_expires_at` nullable untuk booking yang tidak memakai hold. -
Simpan snapshot nama produk, harga, kebijakan, dan detail penting di
detail booking atau snapshot JSON terkontrol agar histori transaksi
tidak berubah saat katalog diperbarui.

### TrainSchedules

-   `provider_code` + `provider_schedule_id` harus unik dalam scope
    provider.
-   Waktu keberangkatan harus sebelum waktu kedatangan.
-   Harga merupakan indicative price sampai recheck provider.
-   Jangan menjanjikan ketersediaan kursi dari cache lama.

### HotelRoomInventory

-   Unique constraint: `(room_type_id, stay_date)`.
-   `available_rooms >= 0`.
-   Reservasi multi-malam harus memeriksa seluruh tanggal dalam rentang
    check-in inclusive dan check-out exclusive.
-   Pengurangan inventory harus atomik/transactional agar tidak
    oversell.

### Payments

-   Simpan `external_reference`, status, amount, currency, dan provider.
-   Unique constraint untuk idempotency key.
-   Webhook event/provider reference harus diproses idempotently.
-   Jangan menyimpan nomor kartu atau CVV.

## 10.4 Booking state machine

Status yang disarankan:

-   `DRAFT`
-   `PENDING_PROVIDER`
-   `PENDING_PAYMENT`
-   `PAID`
-   `CONFIRMATION_PENDING`
-   `CONFIRMED`
-   `ISSUED`
-   `CANCEL_REQUESTED`
-   `CANCELLED`
-   `REFUND_PENDING`
-   `REFUNDED`
-   `EXPIRED`
-   `FAILED`

Transisi umum: - DRAFT → PENDING_PROVIDER - PENDING_PROVIDER →
PENDING_PAYMENT atau FAILED - PENDING_PAYMENT → PAID atau
EXPIRED/FAILED - PAID → CONFIRMATION_PENDING - CONFIRMATION_PENDING →
CONFIRMED atau FAILED (dengan kompensasi/refund) - CONFIRMED → ISSUED -
PENDING_PAYMENT → CANCELLED/EXPIRED sesuai aturan - ISSUED →
CANCEL_REQUESTED jika kebijakan mengizinkan - CANCEL_REQUESTED →
CANCELLED atau REFUND_PENDING - REFUND_PENDING → REFUNDED

Implementasikan transisi melalui domain/application service, bukan
menerima status bebas dari client.

## 10.5 Payment state machine

-   `PENDING`
-   `SUCCEEDED`
-   `FAILED`
-   `EXPIRED`
-   `REFUND_PENDING`
-   `PARTIALLY_REFUNDED`
-   `REFUNDED`

Payment gateway webhook tidak boleh langsung dipercaya hanya berdasarkan
payload. Verifikasi signature, amount, currency, merchant reference, dan
status ke provider bila perlu.

------------------------------------------------------------------------

# 11. API Specification

## 11.1 Konvensi

-   Base path: `/api/v1`.
-   JSON request/response.
-   `camelCase` di JSON.
-   UTC timestamp dalam ISO 8601.
-   Pagination: `page`, `pageSize`.
-   Sorting/filtering melalui query parameters yang tervalidasi.
-   Error menggunakan Problem Details (`application/problem+json`).
-   Semua endpoint customer yang mengakses data pribadi membutuhkan
    authentication.
-   Endpoint admin membutuhkan role/permission.
-   Endpoint webhook tidak menggunakan session user biasa; gunakan
    signature verification.

## 11.2 Authentication

  Method   Endpoint                         Keterangan
  -------- -------------------------------- ----------------------
  POST     `/api/v1/auth/register`          Registrasi
  POST     `/api/v1/auth/login`             Login
  POST     `/api/v1/auth/refresh`           Refresh token
  POST     `/api/v1/auth/logout`            Revoke refresh token
  POST     `/api/v1/auth/forgot-password`   Minta reset
  POST     `/api/v1/auth/reset-password`    Reset password
  GET      `/api/v1/me`                     Profil pengguna
  PATCH    `/api/v1/me`                     Update profil

## 11.3 Train catalog & search

  Method   Endpoint                        Keterangan
  -------- ------------------------------- ----------------------------
  GET      `/api/v1/train-stations`        Cari stasiun
  GET      `/api/v1/trains/search`         Cari jadwal
  GET      `/api/v1/trains/{scheduleId}`   Detail jadwal
  POST     `/api/v1/trains/recheck`        Recheck harga/ketersediaan

Contoh search:
`GET /api/v1/trains/search?origin=GMR&destination=BD&departureDate=2026-12-20&passengers=2`

## 11.4 Hotel catalog & search

  Method   Endpoint                                  Keterangan
  -------- ----------------------------------------- ------------------------
  GET      `/api/v1/hotels/search`                   Cari hotel
  GET      `/api/v1/hotels/{slug}`                   Detail hotel
  GET      `/api/v1/hotels/{hotelId}/availability`   Cek kamar
  POST     `/api/v1/hotels/recheck`                  Recheck rate/inventory

## 11.5 Booking

  Method   Endpoint                                     Keterangan
  -------- -------------------------------------------- ---------------------
  POST     `/api/v1/bookings/train`                     Buat booking kereta
  POST     `/api/v1/bookings/hotel`                     Buat booking hotel
  GET      `/api/v1/bookings`                           Booking milik user
  GET      `/api/v1/bookings/{bookingCode}`             Detail booking
  POST     `/api/v1/bookings/{bookingCode}/cancel`      Ajukan pembatalan
  GET      `/api/v1/bookings/{bookingCode}/documents`   Tiket/voucher

## 11.6 Payment

  -------------------------------------------------------------------------------------------
  Method                  Endpoint                                    Keterangan
  ----------------------- ------------------------------------------- -----------------------
  POST                    `/api/v1/bookings/{bookingCode}/payments`   Buat payment

  GET                     `/api/v1/payments/{paymentId}`              Status payment

  POST                    `/api/v1/webhooks/payments/{provider}`      Webhook gateway

  POST                    `/api/v1/payments/{paymentId}/refunds`      Ajukan refund
                                                                      (permission khusus)
  -------------------------------------------------------------------------------------------

Create booking/payment harus menerima `Idempotency-Key` untuk mencegah
duplikasi akibat retry client.

## 11.7 Admin

  Method         Endpoint                     Keterangan
  -------------- ---------------------------- ---------------------------
  GET            `/api/v1/admin/dashboard`    KPI operasional
  GET            `/api/v1/admin/bookings`     Cari booking
  GET            `/api/v1/admin/payments`     Monitoring payment
  GET/POST/PUT   `/api/v1/admin/hotels`       Kelola hotel
  GET/POST/PUT   `/api/v1/admin/room-types`   Kelola tipe kamar
  GET/PUT        `/api/v1/admin/inventory`    Kelola inventory internal
  GET/POST/PUT   `/api/v1/admin/promotions`   Kelola promo
  GET            `/api/v1/admin/audit-logs`   Audit

## 11.8 Contoh Create Student tidak relevan untuk API final

Endpoint StudentApi yang sedang dipelajari adalah playground. Untuk
Jelajah, gunakan kontrak request/response domain travel di atas dan
jangan membawa model Student ke production project.

## 11.9 Contoh error response

``` json
{
  "type": "https://jelajah.example/errors/validation",
  "title": "Validation failed",
  "status": 400,
  "detail": "One or more fields are invalid.",
  "errors": {
    "departureDate": ["Departure date must be in the future."]
  },
  "traceId": "00-example"
}
```

------------------------------------------------------------------------

# 12. Integrasi Provider

## 12.1 Travel provider abstraction

Jangan menaruh kode vendor langsung di Controller.

Buat interface per domain: - `ITrainProvider` - `IHotelProvider` -
`IPaymentProvider` - `INotificationProvider`

Contoh tanggung jawab `ITrainProvider`: - Search schedules. - Recheck
schedule/fare. - Hold/reserve booking. - Confirm/issue ticket. - Cancel
booking. - Check booking status.

Contoh tanggung jawab `IHotelProvider`: - Search properties/rates. -
Recheck availability and price. - Create reservation. - Confirm
reservation. - Cancel reservation. - Retrieve voucher/status.

Implementasi: - `MockTrainProvider` untuk development. -
`MockHotelProvider` untuk development. - Adapter provider resmi setelah
kontrak/API tersedia.

Setiap provider memiliki timeout, retry policy yang aman, correlation
ID, logging, dan error mapping.

## 12.2 Payment provider abstraction

Payment provider bertanggung jawab: - Membuat payment instruction. -
Memverifikasi webhook. - Mengecek status transaksi. - Mengajukan
refund. - Mengecek status refund.

Gunakan sandbox sebelum production. Simpan credential provider di secret
store/environment, bukan source code.

## 12.3 Provider failure handling

-   Timeout saat search: tampilkan partial results jika provider lain
    berhasil.
-   Timeout saat create reservation: cek status ke provider sebelum
    mengulang create.
-   Payment sukses tetapi issue gagal: masuk queue reconciliation/manual
    review dan lakukan refund/kompensasi sesuai kebijakan.
-   Jangan retry operasi non-idempotent tanpa idempotency key atau
    pengecekan status.

------------------------------------------------------------------------

# 13. Security, Privacy, dan Compliance

## 13.1 Authentication & authorization

-   Password hashing menggunakan mekanisme password hashing yang sesuai
    (misalnya ASP.NET Core Identity).
-   Access token berumur pendek.
-   Refresh token rotation dan revocation.
-   Role-based/permission-based authorization.
-   Rate limiting untuk login, register, search, dan endpoint sensitif.
-   Admin wajib MFA sebelum production bila tersedia.

## 13.2 Data protection

-   HTTPS wajib untuk environment non-local.
-   Encrypt secrets at rest dan in transit.
-   PII penumpang/tamu dienkripsi bila disimpan dan akses dibatasi.
-   Jangan log password, token, nomor identitas penuh, atau payment
    secrets.
-   Terapkan retention policy dan prosedur penghapusan data.
-   Batasi akses database berdasarkan least privilege.
-   Backup terenkripsi dan uji restore berkala.

## 13.3 Payment security

-   Jangan pernah menyimpan CVV atau data kartu mentah.
-   Gunakan hosted checkout/tokenization dari gateway.
-   Verifikasi signature webhook.
-   Cocokkan amount, currency, booking reference, dan merchant
    reference.
-   Catat event webhook untuk audit dan replay aman.
-   Terapkan idempotency pada create payment dan proses webhook.

## 13.4 Web security

-   CORS allowlist.
-   CSRF protection bila menggunakan cookie auth.
-   Input validation dan output encoding.
-   SQL injection prevention melalui parameterized query/EF Core.
-   Security headers.
-   File upload validation, size limit, content-type verification, dan
    malware scanning bila diperlukan.
-   Jangan mengekspos stack trace ke client production.

## 13.5 Privasi dan regulasi

Sebelum production, lakukan review terhadap UU Perlindungan Data Pribadi
Indonesia, kewajiban perlindungan konsumen, aturan transaksi elektronik,
ketentuan penyedia perjalanan, serta persyaratan payment gateway.
Kebutuhan legal spesifik harus divalidasi oleh pihak yang kompeten.

------------------------------------------------------------------------

# 14. Non-Functional Requirements

  -----------------------------------------------------------------------
  Area                                Requirement
  ----------------------------------- -----------------------------------
  Availability                        Target awal 99.5% untuk API
                                      production MVP

  Performance                         P95 \< 500 ms untuk endpoint
                                      internal non-provider pada beban
                                      normal

  Scalability                         Horizontal scaling API; stateless
                                      application nodes

  Reliability                         Retry terkontrol, idempotency,
                                      timeout, circuit breaker

  Consistency                         Transaksi database untuk perubahan
                                      booking/payment lokal

  Observability                       Structured logs, metrics, traces,
                                      correlation ID

  Security                            HTTPS, RBAC, secret management,
                                      audit log

  Accessibility                       Target WCAG 2.2 AA

  Responsive                          Mendukung mobile, tablet, desktop

  Localization                        Bahasa Indonesia dan IDR pada MVP

  Maintainability                     Layered modular monolith, testable
                                      services

  Backup                              Backup PostgreSQL terjadwal dan
                                      restore drill

  Data integrity                      Unique constraints, foreign keys,
                                      check constraints
  -----------------------------------------------------------------------

Angka performa harus divalidasi melalui load testing dan disesuaikan
dengan kapasitas provider eksternal.

------------------------------------------------------------------------

# 15. Background Jobs dan Reliability

Background processing dibutuhkan untuk: - Expire unpaid booking setelah
hold expiry. - Memeriksa payment yang statusnya belum final. -
Rekonsiliasi payment dengan gateway. - Retry provider
confirmation/issuance yang aman. - Mengirim email/notifikasi. -
Menyelesaikan refund asynchronous. - Membersihkan idempotency records
sesuai retention.

MVP dapat menggunakan `BackgroundService` dan tabel job/outbox
sederhana. Untuk skala lebih besar, pertimbangkan Hangfire, Quartz.NET,
atau message broker.

## 15.1 Outbox pattern

Untuk event penting seperti `BookingPaid`, simpan perubahan booking dan
outbox event dalam satu transaksi database. Worker mengirim event ke
payment fulfillment/notification. Ini mengurangi risiko database sudah
berubah tetapi pesan tidak terkirim.

------------------------------------------------------------------------

# 16. Observability dan Audit

Log minimal: - `traceId`/correlation ID. - request path dan method. -
response status. - duration. - booking code internal. - provider code
dan provider request ID (tanpa credential/PII sensitif). - payment
reference yang sudah disanitasi. - actor ID untuk admin action.

Metrics: - booking created/paid/confirmed/issued. - payment
success/failure. - provider latency/error rate. - expired hold count. -
refund pending age. - API latency/error rate. - queue backlog.

Audit log: - actor, action, entity type/id, timestamp, before/after yang
aman, reason, IP/device metadata sesuai kebijakan privasi.

------------------------------------------------------------------------

# 17. Testing Strategy

## 17.1 Backend

-   Unit test untuk domain rules, pricing, state transitions, dan
    service.
-   Integration test untuk controller/API dan PostgreSQL.
-   Test migration pada database sementara.
-   Contract test untuk provider adapter.
-   Webhook signature/idempotency test.
-   Authorization test untuk ownership dan role.
-   Concurrency test untuk inventory oversell.

## 17.2 Frontend

-   Unit test komponen/form.
-   Integration test search dan checkout flow.
-   E2E test Playwright untuk login, search, booking, payment sandbox,
    booking history.
-   Accessibility test untuk form dan modal.
-   Responsive visual test untuk mobile/desktop.

## 17.3 Critical test scenarios

1.  Customer A tidak dapat membaca booking Customer B.
2.  POST booking yang dikirim dua kali dengan idempotency key sama tidak
    menghasilkan dua booking.
3.  Webhook payment yang sama diproses dua kali tidak menggandakan
    status atau fulfillment.
4.  Payment amount tidak cocok ditolak dan di-alert.
5.  Booking expired tidak dapat dibayar tanpa revalidation.
6.  Provider timeout tidak menghasilkan tiket palsu.
7.  Dua pengguna tidak dapat membeli inventory terakhir secara
    bersamaan.
8.  Refund tidak melebihi jumlah yang dapat direfund.
9.  API tidak mengembalikan PII yang tidak diperlukan.
10. Admin action sensitif tercatat di audit log.

------------------------------------------------------------------------

# 18. Deployment & Environment

## 18.1 Environment

-   Local development.
-   Development/shared integration.
-   Staging/UAT.
-   Production.

## 18.2 Komponen deployment

-   Frontend Next.js.
-   ASP.NET Core API.
-   PostgreSQL managed/self-hosted.
-   Redis (opsional sesuai kebutuhan).
-   Object storage untuk dokumen/foto.
-   Email provider.
-   Payment gateway.
-   Travel provider API.
-   Monitoring/logging.

## 18.3 Docker baseline

Pada fase deployment, siapkan: - Dockerfile frontend. - Dockerfile
backend. - Docker Compose local untuk API + PostgreSQL. - Health
check. - Environment variables. - Persistent volume database. -
Migration deployment step yang terkontrol.

Jangan menjalankan migration otomatis secara bersamaan dari setiap
replica API saat production start. Gunakan deployment job yang terpisah.

## 18.4 CI/CD

Pipeline minimum: 1. Restore dependencies. 2. Build. 3. Unit test. 4.
Integration test. 5. Security/dependency scan. 6. Build Docker images.
7. Deploy ke staging. 8. Smoke test. 9. Approval production. 10. Deploy
dan monitor.

------------------------------------------------------------------------

# 19. Analytics dan Event Tracking

Event customer: - `search_submitted` - `search_results_viewed` -
`product_detail_viewed` - `checkout_started` - `booking_created` -
`payment_initiated` - `payment_succeeded` - `booking_confirmed` -
`document_issued` - `booking_cancelled`

Event operasional: - `provider_search_failed` -
`provider_booking_timeout` - `payment_webhook_received` -
`payment_reconciliation_mismatch` - `ticket_issuance_failed` -
`refund_requested` - `refund_completed`

Jangan memasukkan data identitas penumpang, email, nomor telepon, atau
token ke analytics event.

------------------------------------------------------------------------

# 20. Acceptance Criteria MVP End-to-End

MVP dianggap siap UAT jika:

## Customer

-   Pengguna dapat registrasi/login/logout.
-   Pengguna dapat mencari kereta dan hotel.
-   Hasil pencarian dapat difilter dan dibuka detailnya.
-   Pengguna dapat mengisi data penumpang/tamu.
-   Total harga dan kebijakan ditampilkan sebelum bayar.
-   Pengguna dapat membuat booking.
-   Pengguna dapat menyelesaikan payment sandbox.
-   Status payment dan booking konsisten.
-   Dokumen hanya tersedia setelah provider mengonfirmasi.
-   Pengguna dapat melihat riwayat dan detail booking.

## Admin

-   Admin dapat login dengan role.
-   Admin dapat mencari dan melihat booking.
-   Admin dapat memantau payment/provider status.
-   Admin dapat mengelola katalog/inventory internal sesuai permission.
-   Aksi sensitif tercatat.

## Platform

-   Data booking/payment tersimpan di PostgreSQL.
-   Restart API tidak menghilangkan transaksi.
-   Migration dapat dijalankan di environment baru.
-   Duplicate webhook tidak membuat duplicate fulfillment.
-   Authorization ownership berfungsi.
-   Logs dan health checks tersedia.
-   Backup dan restore telah diuji.

------------------------------------------------------------------------

# 21. Roadmap Implementasi

Estimasi berikut untuk tim kecil yang fokus; bukan komitmen tanggal.
Durasi bergantung provider API, payment gateway, desain final, dan
kapasitas tim.

  -----------------------------------------------------------------------
  Fase                    Fokus                   Output
  ----------------------- ----------------------- -----------------------
  0                       Discovery & setup       Final scope, provider
                                                  feasibility, repo, CI

  1                       Foundation              Auth, roles, API
                                                  standards, UI shell

  2                       Catalog/search          Train station/search,
                                                  hotel search/detail

  3                       Booking core            Booking model, state
                                                  machine, hold, price
                                                  snapshot

  4                       Payment                 Sandbox gateway,
                                                  webhook, idempotency

  5                       Fulfillment             Ticket/voucher provider
                                                  adapter, reconciliation

  6                       Admin                   Booking/payment
                                                  operations, catalog,
                                                  audit

  7                       Hardening               Security, tests,
                                                  performance,
                                                  accessibility

  8                       Launch                  UAT, production
                                                  readiness, monitoring
  -----------------------------------------------------------------------

## 21.1 Urutan sprint yang disarankan

### Sprint 0 --- Foundation

-   Finalisasi provider feasibility.
-   Setup repository dan CI.
-   Setup backend solution dan frontend.
-   Setup PostgreSQL dan migrations.
-   Setup design tokens dan layout shell.

### Sprint 1 --- Identity & profile

-   Register/login/refresh/logout.
-   Roles dan authorization.
-   Profile.
-   Admin login.

### Sprint 2 --- Hotel catalog

-   Hotel, room type, room inventory.
-   Search/filter/detail.
-   Admin catalog management.

### Sprint 3 --- Train catalog

-   Station catalog.
-   Provider adapter interface.
-   Search schedule.
-   Recheck fare/availability.

### Sprint 4 --- Booking

-   Booking aggregate.
-   Train/hotel detail.
-   Passenger/guest forms.
-   Hold/expiry.
-   Booking history.

### Sprint 5 --- Payment & fulfillment

-   Payment adapter.
-   Webhook verification.
-   Idempotency.
-   Provider confirmation.
-   Ticket/voucher documents.

### Sprint 6 --- Operations

-   Admin dashboard.
-   Booking management.
-   Refund flow.
-   Audit and reconciliation.

### Sprint 7 --- Quality & launch

-   E2E, integration, load, security, accessibility.
-   Backup/restore.
-   Staging UAT.
-   Production rollout.

------------------------------------------------------------------------

# 22. Risiko dan Mitigasi

  -----------------------------------------------------------------------
  Risiko                  Dampak                  Mitigasi
  ----------------------- ----------------------- -----------------------
  Provider kereta/hotel   Booking real tidak bisa Mulai dari
  belum tersedia          diterbitkan             mock/sandbox; validasi
                                                  kontrak provider sejak
                                                  awal

  Harga berubah saat      Selisih harga dan       Recheck sebelum
  checkout                komplain                hold/payment; tampilkan
                                                  perubahan dan minta
                                                  persetujuan

  Webhook                 Status transaksi salah  Signature verification,
  terlambat/duplikat                              idempotency,
                                                  reconciliation

  Payment sukses tetapi   Dana tertahan tanpa     State
  provider gagal          tiket/voucher           confirmation_pending,
                                                  retry aman, refund
                                                  workflow

  Inventory oversell      Booking tidak terpenuhi Atomic reservation,
                                                  locking/constraint,
                                                  provider confirmation

  PII bocor               Dampak hukum dan        Encryption, least
                          reputasi                privilege, redaction,
                                                  audit

  Scope terlalu luas      MVP terlambat           Fokus kereta + hotel;
                                                  vertikal lain fase
                                                  berikutnya

  Admin melakukan         Kerugian transaksi      RBAC, approval, audit,
  kesalahan                                       confirmation step
  -----------------------------------------------------------------------

------------------------------------------------------------------------

# 23. Keputusan Arsitektur yang Direkomendasikan

1.  **Modular monolith terlebih dahulu.** Jangan mulai dengan
    microservices.
2.  **PostgreSQL sebagai source of truth** untuk booking, payment
    ledger/reference, user, dan katalog internal.
3.  **EF Core untuk persistence**, dengan migration yang dikontrol.
4.  **Provider adapter** untuk integrasi train/hotel/payment.
5.  **DTO terpisah dari Entity.**
6.  **Controller tipis dan Application/Service layer.**
7.  **Idempotency dan state machine** untuk booking/payment.
8.  **OpenAPI contract** sebagai kontrak frontend/backend.
9.  **Mock provider** untuk development sampai akses resmi tersedia.
10. **Harga menggunakan decimal** dan transaksi menyimpan snapshot
    harga.

------------------------------------------------------------------------

# 24. Hal yang Harus Diputuskan Sebelum Production

Keputusan berikut belum dapat diasumsikan final:

-   Provider/aggregator resmi untuk tiket kereta.
-   Provider hotel atau inventory hotel direct.
-   Payment gateway dan metode pembayaran yang diaktifkan.
-   Kebijakan refund, reschedule, no-show, dan cancellation.
-   Biaya layanan, pajak, komisi, dan settlement.
-   Apakah MVP menerima booking guest checkout atau wajib login.
-   Apakah hotel inventory dikelola internal, provider, atau hybrid.
-   SLA customer support.
-   Ketentuan legal dan data retention.
-   Hosting, domain, email/SMS provider, dan object storage.

------------------------------------------------------------------------

# 25. Definition of Done untuk Setiap Fitur

Sebuah fitur dinyatakan selesai jika: - Requirement dan acceptance
criteria terpenuhi. - Validasi client dan server tersedia. -
Authorization dan ownership diperiksa. - Loading, empty, error, dan
success state tersedia di frontend. - API response dan error
konsisten. - Unit/integration test relevan lulus. - Logging tidak
membocorkan secret/PII. - Dokumentasi endpoint diperbarui. - Migration
tersedia jika schema berubah. - Tidak ada blocker atau critical security
issue.

------------------------------------------------------------------------

# 26. Referensi Teknis

Dokumentasi resmi untuk implementasi:

-   ASP.NET Core: https://learn.microsoft.com/aspnet/core
-   .NET: https://learn.microsoft.com/dotnet
-   Entity Framework Core: https://learn.microsoft.com/ef/core
-   Npgsql EF Core Provider: https://www.npgsql.org/efcore/
-   PostgreSQL: https://www.postgresql.org/docs/
-   Next.js: https://nextjs.org/docs
-   TypeScript: https://www.typescriptlang.org/docs/
-   Tailwind CSS: https://tailwindcss.com/docs
-   OpenAPI: https://www.openapis.org/
-   OWASP ASVS:
    https://owasp.org/www-project-application-security-verification-standard/

------------------------------------------------------------------------

# Lampiran A --- Contoh CSS Design Tokens

``` css
:root {
  --brand-900: #102A43;
  --brand-800: #243B53;

  --primary-700: #0F766E;
  --primary-600: #0D9488;
  --primary-100: #CCFBF1;

  --accent-500: #F59E0B;
  --accent-100: #FEF3C7;

  --success-600: #16A34A;
  --warning-600: #D97706;
  --danger-600: #DC2626;

  --background: #F8FAFC;
  --surface: #FFFFFF;
  --text-primary: #0F172A;
  --text-secondary: #64748B;
  --border: #E2E8F0;

  --radius-card: 16px;
  --radius-control: 10px;
}
```

# Lampiran B --- Contoh Backend Configuration

Contoh struktur konfigurasi; seluruh credential harus disuplai melalui
secret store/environment, bukan hardcoded:

``` json
{
  "ConnectionStrings": {
    "DefaultConnection": ""
  },
  "Payments": {
    "Provider": "",
    "WebhookSecret": ""
  },
  "TravelProviders": {
    "Train": {
      "BaseUrl": ""
    },
    "Hotel": {
      "BaseUrl": ""
    }
  }
}
```

# Lampiran C --- Catatan Implementasi untuk Project Belajar Saat Ini

Project `StudentApi` adalah playground untuk mempelajari: - ASP.NET Core
Controllers. - REST API dan HTTP methods. - PostgreSQL + EF Core. - DTO
dan validation. - Interface, Service Layer, Dependency Injection.

Untuk membangun Jelajah, buat solution baru bernama `Jelajah` dengan
project API/Application/Domain/Infrastructure dan frontend terpisah.
Jangan langsung mengubah `StudentApi` menjadi aplikasi travel; gunakan
pemahaman dan pola yang sudah dipelajari, lalu terapkan ulang dengan
domain model yang benar.

------------------------------------------------------------------------

**Akhir dokumen PRD --- Jelajah v1.0**
