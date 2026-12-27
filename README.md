# MalasBangun

Aplikasi bantuan layar jarak jauh **All-in-One (2 Menu: Minta Tolong & Bantu)** yang bisa langsung dijalankan dengan klik 2x **`MalasBangun.exe`** tanpa perlu membuka terminal atau menjalankan `npm start`.

Dirancang khusus agar:
- **Satu aplikasi untuk semua orang:** Siapa pun cukup membuka `MalasBangun.exe`, lalu memilih **1. MINTA TOLONG** (untuk dibantu) atau **2. BANTU** (untuk membantu laptop lain).
- **Tanpa `npm start` di satu Wi-Fi (Rumah):** Saat pembantu membuka menu **BANTU**, server lokal + auto-discovery Wi-Fi langsung menyala diam-diam di dalam `MalasBangun.exe`.
- **Super ringan untuk laptop jadul** (seperti Acer Aspire V5-431 keluaran 2012 dengan Intel Celeron 887 dan RAM 2 GB): file tunggal **`MalasBangun.exe`** berukuran ~75 KB, tanpa instalasi, jalan di Windows 7 SP1, 8, 10, dan 11 (32-bit maupun 64-bit).
- **Ramah orang tua** (mengikuti prinsip `gehirngerecht.digital/ux-design-for-older-people/`: kontras tinggi, huruf besar mudah dibaca, bahasa Indonesia sederhana, tombol besar, dan kendali `ESC` darurat).
- **Hybrid LAN dan Internet:** Otomatis langsung terhubung di Wi-Fi rumah, dan mendukung beda kota lewat Relay Server (`server/`) yang dapat di-deploy gratis sekali saja.

## Cara Pakai Paling Simpel (Tanpa `npm start`!)

### A. Satu Wi-Fi (Di Rumah)
1. Kirim file **`dist/MalasBangun.exe`** (75 KB) ke laptop yang mau dibantu (lewat WhatsApp atau flashdisk).
2. **Di laptop Pembantu (Kamu):** Klik 2x **`MalasBangun.exe`** -> pilih **2. BANTU**.
3. **Di laptop yang butuh bantuan (Ibu / Teman):** Klik 2x **`MalasBangun.exe`** -> pilih **1. MINTA TOLONG** -> tekan tombol hijau besar **MINTA TOLONG SEKARANG**.
4. Nama laptop tujuan otomatis muncul di daftar **Perangkat di Wi-Fi yang Sama** di aplikasimu -> klik **Bantu Laptop Ini** -> selesai!

### B. Beda Tempat / Beda Wi-Fi (Lewat Internet)
1. Deploy folder `server/` satu kali ke layanan cloud gratis (seperti Render, Railway, atau Fly.io) dengan environment variable `PUBLIC_RELAY=true` (atau sementara jalankan `cloudflared tunnel --url http://localhost:3847`).
2. Di kedua laptop, buka **Pengaturan Server** di `MalasBangun.exe` -> tempelkan alamat `https://...` tersebut -> simpan.
3. Pihak yang butuh bantuan pilih **MINTA TOLONG** dan sebutkan **Kode 6 Angka** -> pembantu pilih **BANTU** dan ketik 6 angka tersebut -> langsung tersambung!

## Struktur Folder

- `dist/MalasBangun.exe` : Aplikasi Desktop Windows All-in-One siap pakai (~75 KB, tanpa instalasi, tanpa `npm start`).
- `client-windows/` : Source C# `.NET Framework 4.0+` (`Program.cs`, `Protocol.cs`, `NativeHelpers.cs`, `HelpSeekerView.cs`, `HelperView.cs`, `build.ps1`).
- `server/` : Relay Server Node.js opsional untuk deploy ke Internet (`PUBLIC_RELAY=true`) dan dukungan akses dari browser HP.
- `web/` : Versi Web Controller Studio (React + TypeScript) opsional untuk membantu dari browser laptop atau HP.
- `PRD.md` & `DESIGN.md` : Dokumen kebutuhan produk dan panduan desain.

## Perintah Developer (Jika Mengubah Kode)

```powershell
cd MalasBangun
npm run build:client   # Build ulang dist/MalasBangun.exe
npm run build:web      # Build ulang web/dist
npm start              # Jalankan Relay Server Node.js + Web App (opsional untuk browser/HP/Internet)
```
