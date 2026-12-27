# Product Requirements Document (PRD): MalasBangun

- **Nama Produk:** MalasBangun
- **Versi Dokumen:** 1.1
- **Tanggal:** 27 Desember 2026
- **Status Implementasi:** v1.1 All-in-One Desktop App (`MalasBangun.exe` ~75 KB, 2 Menu: Minta Tolong & Bantu, Tanpa `npm start`) + Hybrid Internet Relay
- **Referensi Prinsip UX:** [UX Design for Older People (gehirngerecht.digital)](https://en.gehirngerecht.digital/ux-design-for-older-people/) dan [DESIGN.md](./DESIGN.md)

---

## 1. Latar Belakang & Masalah

Banyak orang tua atau pengguna laptop non-teknis sering mengalami kendala sehari-hari di komputer (mengirim file, mengatur aplikasi, membuka dokumen, atau memperbaiki pengaturan sederhana). Di sisi lain, anggota keluarga atau teman yang ingin membantu sering berada di ruangan lain (sedang fokus di laptop sendiri) atau berada di lokasi berbeda.

Aplikasi *remote desktop* komersial yang sudah ada memiliki dua kendala besar untuk skenario ini:
1. **Terlalu rumit bagi pengguna awam / lansia:** Banyak tombol kecil, istilah teknis, kode panjang, dan dialog izin berlapis yang membingungkan.
2. **Terlalu berat untuk laptop lawas:** Banyak laptop rumah tangga berusia 10+ tahun (contoh perangkat target nyata: **Acer Aspire V5-431-887B2G32Mass**, keluaran 2012, prosesor Intel Celeron 887 1.5 GHz, RAM 2 GB) mudah melambat atau *hang* ketika menjalankan aplikasi modern berbasis Chromium/Electron.

**MalasBangun** hadir sebagai aplikasi bantuan layar jarak jauh yang ringan, ramah orang tua, tidak terikat ke satu laptop saja (bisa dipakai oleh siapa saja), serta bekerja secara **hybrid** di satu Wi-Fi rumah (LAN) maupun lintas jaringan (Internet).

---

## 2. Tujuan Produk

1. Memungkinkan siapa saja yang membutuhkan bantuan untuk membagikan layar laptop Windows hanya dengan **1 tombol besar** tanpa instalasi dan tanpa mengetik alamat IP.
2. Memungkinkan pembantu melihat layar secara *real-time*, mengendalikan mouse dan keyboard langsung dari laptopnya, atau memunculkan **lingkaran merah panduan** agar pemilik laptop bisa ikut belajar.
3. Berjalan ringan dan stabil pada laptop Windows lama (Windows 7 SP1 hingga Windows 11, 32-bit dan 64-bit, RAM 2 GB).
4. Berfungsi di jaringan Wi-Fi lokal (LAN) dengan latensi rendah sekaligus mendukung bantuan jarak jauh beda tempat lewat Internet.

---

## 3. Target Pengguna (Persona)

### A. Pihak yang Meminta Bantuan (Client / Help-Seeker)
- **Profil:** Orang tua, keluarga, atau teman yang kurang terbiasa dengan istilah teknis komputer, sering menggunakan laptop Windows lama maupun baru.
- **Kebutuhan Utama:**
  - Tidak perlu proses instalasi yang panjang.
  - Huruf besar, kontras tinggi, bahasa Indonesia yang jelas.
  - Tahu persis kapan layarnya sedang dilihat orang lain dan bisa menghentikan sesi kapan saja dengan satu klik atau tombol `ESC`.

### B. Pihak Pembantu (Controller / Helper)
- **Profil:** Anak, teman, atau pengguna teknis yang membantu langsung dari browser laptopnya tanpa perlu berpindah tempat.
- **Kebutuhan Utama:**
  - Langsung melihat daftar perangkat yang meminta bantuan di Wi-Fi rumah, atau cukup memasukkan 6 angka kode bantuan untuk beda lokasi.
  - Bisa berpindah cepat antara **Kontrol Penuh** dan **Mode Tunjuk (Lingkaran Panduan)**.
  - Bisa menurunkan kualitas gambar ke mode **Laptop Jadul** agar laptop yang dibantu tidak melambat.

---

## 4. Prinsip UX Ramah Lansia & Aksesibilitas

Seluruh antarmuka Client Windows dan Controller Web disusun berdasarkan pedoman *gehirngerecht.digital*:

| Aspek | Tantangan Pengguna Lansia | Penerapan di MalasBangun |
|---|---|---|
| **Penglihatan** | Mata cepat lelah, sulit membedakan angka mirip (`0`/`O`, `1`/`I`), silau di layar putih murni. | Latar kertas hangat (`#FBF9F5`) + opsi Mode Gelap, font `Atkinson Hyperlegible`, ukuran teks 17px+, jarak baris 155%, kontras minimal WCAG AA/AAA, kode 6 angka dipisah spasi (`482 910`). |
| **Motorik** | Tangan gemetar atau kesulitan mengklik tombol kecil. | Tinggi tombol minimal 48px di Web Controller dan 68px untuk tombol utama di Client Windows. |
| **Pendengaran** | Tidak selalu mendengar notifikasi suara. | Seluruh status koneksi, error, dan panduan ditampilkan lewat teks dan perubahan warna yang kontras. |
| **Beban Kognitif** | Bingung dengan menu bertumpuk atau ikon abstrak tanpa teks. | Satu fokus utama per layar, bahasa Indonesia sehari-hari tanpa jargon, setiap ikon wajib memiliki label teks eksplisit, pengaturan server disembunyikan dalam panel opsional. |

---

## 5. Kebutuhan Fungsional (Functional Requirements)

| ID | Fitur | Deskripsi Kebutuhan | Prioritas |
|---|---|---|---|
| **FR-01** | **Aplikasi Tunggal 2 Menu (Minta Tolong & Bantu) + Kode 6 Angka** | Satu file `MalasBangun.exe` (~75 KB) memiliki dua menu besar: **1. MINTA TOLONG** (berbagi layar & dapat kode 6 angka) dan **2. BANTU** (melihat/mengontrol layar lain). Siapa saja bisa memakai aplikasi yang sama tanpa terikat ke satu perangkat. | Wajib (v1.1) |
| **FR-02** | **Koneksi Hybrid Tanpa Terminal (`npm start`)** | Saat pembantu membuka menu **BANTU** di Wi-Fi rumah, server WebSocket & UDP discovery (`45678`) otomatis menyala diam-diam di dalam `MalasBangun.exe` tanpa terminal. Untuk beda kota/Wi-Fi, kedua sisi cukup mengisi alamat Internet Relay (`https://` / `wss://`) sekali di Pengaturan Server. | Wajib (v1.1) |
| **FR-03** | **Lobby Perangkat Wi-Fi Lokal** | Di jaringan rumah (`PUBLIC_RELAY=false`), pembantu langsung melihat daftar laptop yang sedang meminta bantuan dan cukup menekan **Bantu Laptop Ini**. Saat berjalan publik di Internet (`PUBLIC_RELAY=true`), daftar ini disembunyikan demi privasi. | Wajib (v1.0) |
| **FR-04** | **Streaming Layar Adaptif + Delta-Skip** | Client mengirim frame JPEG biner langsung tanpa overhead Base64, dilengkapi deteksi perubahan layar (*delta-skip*) dan 3 preset kualitas: *Laptop Jadul* (768px, 7 FPS, Q45), *Seimbang* (1024px, 12 FPS, Q60), dan *Jernih* (1366px, 15 FPS, Q78). | Wajib (v1.0) |
| **FR-05** | **Mode Kontrol Penuh** | Pembantu dapat menggerakkan kursor, klik kiri/kanan/tengah, *scroll*, mengetik keyboard (mapping Windows Virtual-Key), serta mengirim tombol pintas (`Win`, `Ctrl+C`, `Ctrl+V`, `Ctrl+Z`, `Alt+Tab`, `Win+D`). | Wajib (v1.0) |
| **FR-06** | **Mode Tunjuk (Lingkaran Panduan)** | Pembantu dapat mengklik bagian mana saja di layar untuk menampilkan lingkaran merah tebal + teks panduan kustom secara *click-through* di layar Client selama 4.5 detik tanpa mengambil alih mouse pemilik laptop. | Wajib (v1.0) |
| **FR-07** | **Kontrol Keamanan & Kendali Pemilik** | Berbagi layar hanya aktif setelah pemilik menekan tombol hijau. Saat pembantu terhubung, banner status berubah warna amber dan menampilkan nama pembantu. Pemilik dapat memutus sesi kapan saja lewat tombol merah besar atau tombol `ESC`. | Wajib (v1.0) |
| **FR-08** | **Telemetri Koneksi Nyata** | Controller menampilkan FPS aktual, penggunaan bandwidth (KB/dtk), dan latensi pulang-pergi (*end-to-end* RTT dalam ms) secara nyata selama sesi berlangsung. | Wajib (v1.0) |
| **FR-09** | **Distribusi Client Portable** | Halaman Web Controller menyediakan tautan unduh langsung `MalasBangun-Client.exe` beserta ukuran file aktual serta daftar alamat Wi-Fi lokal yang bisa disalin sekali klik. | Wajib (v1.0) |
| **FR-10** | **Mode Terang & Mode Gelap** | Web Controller menyediakan tombol pindah Mode Terang dan Mode Gelap yang tersimpan di browser dengan kontras tinggi di kedua mode. | Wajib (v1.0) |

---

## 6. Kebutuhan Non-Fungsional (Non-Functional Requirements)

1. **Kompatibilitas OS Client:** Berjalan di Windows 7 SP1, Windows 8, Windows 10, dan Windows 11 (32-bit maupun 64-bit AnyCPU) menggunakan `.NET Framework 4.0+` bawaan Windows tanpa pustaka pihak ketiga dan tanpa instalasi.
2. **Ukuran & Efisiensi Client:** File executable tunggal di bawah 100 KB (tercapai: ~35 KB) agar mudah dikirim lewat WhatsApp dalam hitungan detik, dengan konsumsi memori rendah agar aman di laptop RAM 2 GB.
3. **Ketahanan Jaringan:** Server membuang frame berlebih (*frame drop*) jika buffer kirim WebSocket melebihi 512 KB untuk mencegah penumpukan delay, serta menjalankan *heartbeat* 20 detik untuk membersihkan koneksi terputus.
4. **Aksesibilitas Web:** Navigasi penuh menggunakan keyboard (`Tab`, `Enter`, `Escape`), indikator fokus terlihat jelas, serta tata letak responsif mulai dari layar mobile (375px) hingga desktop tanpa overflow horizontal.
5. **Privasi:** Tidak ada perekaman layar ke server dan tidak ada penyimpanan data pribadi ke database eksternal; seluruh sesi hanya hidup di memori selama koneksi aktif.

---

## 7. Arsitektur Sistem & Alur Pengguna

```mermaid
flowchart LR
    Client["Laptop Meminta Bantuan\n(MalasBangun-Client.exe, ~35 KB)"]
    Server["Server Hybrid MalasBangun\n(Node.js WebSocket + UDP LAN)"]
    Controller["Laptop Pembantu\n(Controller Studio Web App)"]

    Client -- "1. Auto-discover LAN (UDP 45678)\natau Koneksi Internet (wss://)" --> Server
    Client -- "2. Frame JPEG Biner (Delta-Skip)" --> Server
    Server -- "3. Teruskan Frame & Kode 6 Angka" --> Controller
    Controller -- "4. Perintah Mouse / Keyboard /\nLingkaran Panduan / Preset Kualitas" --> Server
    Server -- "5. Eksekusi Input / Overlay" --> Client
```

### Struktur Modul Implementasi
- `dist/MalasBangun.exe`: Aplikasi Desktop Windows All-in-One (~75 KB) berisi Menu Utama (Minta Tolong & Bantu), Embedded LAN WebSocket + UDP Server, Live Screen Viewer, Kontrol Penuh, Mode Tunjuk Overlay, dan Klien TLS 1.2 untuk Relay Internet.
- `client-windows/`: Sumber kode C# `.NET Framework 4.0+` (`Program.cs`, `Protocol.cs`, `NativeHelpers.cs`, `HelpSeekerView.cs`, `HelperView.cs`, `build.ps1`).
- `server/index.js`: Relay Server Node.js untuk deploy permanen ke Internet (`PUBLIC_RELAY=true`) atau akses pembantu lewat browser HP.
- `web/`: Controller Studio berbasis React + TypeScript + Vite (opsional untuk membantu via browser HP/laptop).

### Alur Pengguna Utama (Satu Wi-Fi Rumah, Tanpa `npm start`)
1. Kirim file `MalasBangun.exe` (75 KB) ke laptop tujuan (cukup sekali).
2. Pembantu klik 2x `MalasBangun.exe` -> pilih **2. BANTU** (server lokal Wi-Fi otomatis menyala di belakang layar tanpa terminal).
3. Pemilik laptop tujuan klik 2x `MalasBangun.exe` -> pilih **1. MINTA TOLONG** -> tekan tombol hijau **MINTA TOLONG SEKARANG**.
4. Laptop tujuan otomatis muncul di panel **Perangkat di Wi-Fi yang Sama** sekaligus menampilkan kode 6 angka besar.
5. Pembantu menekan **Bantu Laptop Ini**, lalu memilih **Kontrol Penuh** atau **Mode Tunjuk (Lingkaran Panduan)**.
6. Setelah selesai, salah satu pihak menekan tombol berhenti (atau `ESC`) untuk memutus sesi.

---

## 8. Kriteria Keberhasilan (Acceptance Criteria)

- **AC-01:** `MalasBangun-Client.exe` terbuka dan berhasil meminta kode bantuan pada laptop target Windows lama (kelas Celeron 2 GB) tanpa meminta instalasi tambahan.
- **AC-02:** Pengguna non-teknis dapat memulai berbagi layar, membaca kode 6 angka, dan menghentikan sesi secara mandiri tanpa dipandu mengetik alamat IP pada skenario satu Wi-Fi.
- **AC-03:** Pembantu dapat mengklik, mengetik, menggulir, dan memunculkan lingkaran merah panduan pada layar tujuan dengan presisi koordinat yang akurat di berbagai resolusi layar.
- **AC-04:** Mode beda tempat (Internet) berjalan normal menggunakan alamat Relay/Tunnel yang sama di kedua sisi, dan `PUBLIC_RELAY=true` menyembunyikan daftar perangkat sekitar.

---

## 9. Rencana Pengembangan Lanjutan (Roadmap v1.1 / v2.0)

Fitur berikut belum termasuk dalam v1.0 dan dicatat sebagai backlog pengembangan selanjutnya:
1. **Konfirmasi Persetujuan Masuk (Accept/Reject Dialog):** Menampilkan tombol besar *"Izinkan [Nama] Melihat Layar?"* sebelum pembantu masuk pada mode Internet publik.
2. **Kirim File Ringan Satu Arah:** Memudahkan pembantu mengirim dokumen/installer langsung ke Desktop laptop yang dibantu.
3. **Kartu Panduan Tersimpan:** Menyimpan catatan langkah-langkah berulang (misal cara kirim foto atau cetak dokumen) yang bisa ditampilkan sebagai teks besar di layar Client.
4. **Dukungan Suara Opsional (WebRTC Audio):** Komunikasi suara langsung di dalam sesi dengan indikator visual jelas bagi pengguna dengan gangguan pendengaran.
5. **Pengaturan Alamat Relay Bawaan saat Build:** Opsi menyematkan alamat Relay Internet pribadi saat kompilasi `.exe` agar pengguna beda kota tidak perlu mengisi pengaturan server sama sekali.
