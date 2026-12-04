# Progress — SignalSpotter

Catatan status proyek supaya pekerjaan bisa dilanjutkan dari PC atau sesi lain.
Terakhir diperbarui: **4 Desember 2026**.

**Versi rilis: 1.0.0** (tag `v1.0.0`): radar, mode Buru, tabel sinyal, vendor dari MAC, suara detektor kustom, zoom radar, EN/ID.

## Latar belakang

SignalSpotter adalah penulisan ulang dari **Wi-Rad** ([protyzoa/Wi-Rad-by-Porthub.id](https://github.com/protyzoa/Wi-Rad-by-Porthub.id), Python + web UI).

Keputusan (4 Des 2026):
- nama baru **SignalSpotter** (by PortHub.id),
- **khusus aplikasi desktop** (mobile ditunda; iOS tidak punya API scan WiFi, Android dibatasi 4 scan per 2 menit),
- stack **.NET 10 + WPF + WPF-UI**, pola MVVM,
- scan **WiFi + Bluetooth (BLE)**,
- antarmuka **English / Bahasa Indonesia**.

Fitur Wi-Rad yang menjadi acuan: radar, mode Buru AP, peta & trilaterasi, survei heatmap.

## Status: milestone 1 sudah jalan ✅

Dicoba di laptop Windows 11 dengan Intel Wi-Fi 6E AX210: terbaca ±14 BSSID WiFi dan ±8–10 perangkat BLE.

### Sudah selesai

- [x] Solution .NET 10: `Core` (net10.0, dites), `Scanning` (Windows), `App` (WPF), `Core.Tests` (xUnit, sekarang 72 tes).
- [x] Pemindai WiFi port dari `wifiscan.py` Wi-Rad ke P/Invoke `wlanapi.dll`: RSSI per BSSID, frekuensi/band/kanal, PHY, host timestamp (hanya sampel baru yang dicatat), RSSI cepat AP tersambung (opcode `0x10000102`, tiap 0,4 dtk), scan tiap 4 dtk, coba ulang otomatis bila izin Lokasi diblokir.
- [x] Pemindai BLE dengan WinRT `BluetoothLEAdvertisementWatcher` (active scan): RSSI, nama, TX power, company ID → vendor, deteksi alamat acak, restart otomatis saat radio Bluetooth dinyalakan lagi.
- [x] `SignalTracker`: EMA (alpha 0,35), puncak, riwayat 120 dtk, kedaluwarsa per jenis (WiFi 45 dtk, BLE 20 dtk), thread-safe.
- [x] Model jarak log-distance + P1m per band. BLE memakai `TxPower − 41 dB` bila disiarkan.
- [x] Tren mendekat/menjauh (regresi 12 dtk).
- [x] UI: Radar (sweep animasi, label tanpa tumpang tindih, klik untuk memilih), tabel Sinyal, panel detail, filter WiFi/BT, pencarian, Jeda/Bersihkan, status bar, banner izin Lokasi dan Bluetooth mati.
- [x] Bahasa EN/ID bisa diganti langsung tanpa restart. Format angka mengikuti bahasa (1,2 m vs 1.2 m).
- [x] Pengaturan tersimpan di `%APPDATA%\SignalSpotter\settings.json`: bahasa, tema, filter, model jarak, penghalusan, suara detektor, zoom radar.

### Milestone 2: mode Buru ✅ (4 Des 2026)

Port dari mode "Buru AP" Wi-Rad, untuk WiFi dan Bluetooth:
- [x] Halaman **Buru** (menu ke-2). Dibuka dengan klik dua kali pada titik radar, baris daftar/tabel, atau tombol "Buru sinyal ini".
- [x] `HuntMath` (Core, dites): kedekatan 0–100 relatif terhadap P1m (0 dB = 100 %, −45 dB = 0 %), level panas (≥85 Sangat dekat, ≥68 Panas, ≥50 Hangat, ≥30 Dingin), ambang tren ±0,25 dB/dtk, timing bunyi (interval 1400→100 ms, nada 380→1480 Hz).
- [x] Tren: jendela 12 dtk (min. 3 sampel), mundur ke 30 dtk bila sampelnya terlalu sedikit (WiFi yang dibatasi pindaian, HP yang jarang menyiarkan sinyal).
- [x] `PeakTracker`: sinyal terkuat selama satu sesi buru, dibandingkan relatif terhadap P1m. Reset saat target berganti atau setelah kalibrasi.
- [x] `HuntGauge` (busur 270°, gradien biru→kuning→merah, denyut makin cepat saat dekat) dan `SignalChart` (90 dtk: titik mentah + garis halus). Riwayat sekarang menyimpan nilai halus per sampel.
- [x] Bunyi detektor (`DetectorBeeper`): nada sinus disintesis di memori lalu diputar lewat `SoundPlayer`, tanpa file audio. Hanya berbunyi saat halaman Buru terbuka dan tidak dijeda. Pilihan nyala/mati tersimpan.
- [x] Kalibrasi 1 m per ID sinyal (dialog konfirmasi) dan reset, tersimpan di `settings.json` → `Calibrations`.
- [x] Badge kecepatan update: BLE menampilkan interval terukur (mis. "±0,6 dtk"); WiFi menampilkan "Tersambung ±0,4 dtk" atau "tiap pindai ±4 dtk". Tombol *Pindai sekarang* untuk WiFi.
- [x] Target yang sempat hilang (kedaluwarsa) otomatis diikuti lagi saat muncul kembali.
- [x] Sudah diuji di laptop ini untuk AP WiFi dan perangkat BLE, dalam EN dan ID. **Belum diuji sambil berjalan di lapangan.**

### Suara detektor kustom ✅ (4 Des 2026)

- [x] Kartu **Suara detektor** di Pengaturan: *Pilih file…* (WAV/MP3), *Tes*, dan *Kembalikan ke bawaan* (hanya tampil bila memakai suara kustom).
- [x] Validasi (`CustomSoundStore`): ekstensi .wav/.mp3, maks. 5 MB, durasi maks. 3 dtk (diukur dengan `MediaPlayer`), file yang tidak bisa diputar ditolak. Pesan galat ikut berganti bahasa.
- [x] File disalin ke `%APPDATA%\SignalSpotter\sounds\custom-beep-<waktu>.ext`, jadi file asli boleh dipindah/dihapus. Salinan lama dihapus otomatis. `settings.json` → `CustomBeepPath`, `CustomBeepName`. Bila salinan hilang, aplikasi kembali ke bunyi bawaan.
- [x] Suara kustom tetap mengikuti tempo (makin dekat makin cepat), tetapi **nadanya tidak berubah** (hanya bunyi bawaan yang naik nadanya).
- [x] Diuji: memilih MP3 berhasil (nama tampil, salinan dibuat, tersimpan). **Belum diuji lewat UI:** pesan galat file rusak/terlalu panjang, dan tombol Reset.

### Vendor dari MAC (OUI) ✅ (4 Des 2026)

- [x] `MacVendors` (Core, dites): lookup offline dari registri IEEE MA-L (24-bit), MA-M (28-bit), MA-S (36-bit), blok paling spesifik menang. Data: `src/SignalSpotter.Core/Data/oui.tsv.gz` (±54 ribu awalan, ±480 KB, embedded resource, dimuat saat pertama dipakai).
- [x] `tools/build_oui.py` membuat ulang file tersebut dari `oui.csv`, `mam.csv`, `oui36.csv` (unduh dari standards-oui.ieee.org). Nama dipendekkan (akhiran "Co., Ltd.", "Inc." dibuang, nama huruf besar semua dijadikan Title Case). Entri "IEEE Registration Authority" dan "Private" dilewati.
- [x] MAC dengan bit *locally administered* (0x02) → tidak di-lookup, ditandai **MAC privat** (badge di panel detail + kolom Vendor). Router sering memakainya untuk BSSID virtual (SSID tamu).
- [x] WiFi: vendor tampil di tabel, panel detail, subjudul halaman Buru, dan nama jaringan tersembunyi ("Huawei · (jaringan tersembunyi)"). BLE: company ID dulu, lalu OUI bila alamatnya publik. Pencarian juga mencocokkan vendor.
- [x] Diuji di laptop ini (EN/ID): terdeteksi Huawei, Routerboard (MikroTik), Ubiquiti, D-Link; beberapa BSSID ditandai MAC privat.
### Zoom radar ✅ (4 Des 2026)

- [x] Scroll mouse di radar (atau tombol −/+ di pojok kanan atas, keyboard `+`/`-`/`0`) mengganti jangkauan: 3, 5, 10, 20, 40, 60, 100, 200 m (`RadarMath.ZoomLevels`, `RadarMath.Zoom`, dites). Tombol reset muncul bila bukan 60 m.
- [x] Transisi dianimasikan (skala log, ±200 ms). Cincin jarak selalu diakhiri nilai jangkauan; cincin yang terlalu dekat dengan tepi (≥ 85 %) dilewati.
- [x] Sinyal di luar jangkauan ditampilkan samar di tepi tanpa label (tetap bisa diklik).
- [x] Jangkauan tersimpan di `settings.json` → `RadarRange`.
- [x] Diuji lewat tombol (zoom in/out, batas 3/200 m, reset, tetap tersimpan setelah restart). Scroll mouse belum diuji otomatis karena butuh mouse sungguhan.
## Cara menjalankan

```powershell
dotnet run --project src/SignalSpotter.App
dotnet test
```

PC ini tidak punya sumber NuGet global, jadi repo menyertakan `nuget.config` (nuget.org).

## Keputusan desain & hal penting

- **Sudut radar bukan arah nyata.** Sudut diambil dari hash FNV-1a ID sinyal supaya titik tidak bertumpuk. Hanya jarak dari pusat yang bermakna.
- **ID sinyal**: `wifi:<bssid>` / `ble:<alamat>`. Alamat ditulis huruf kecil dengan pemisah titik dua.
- **Struct WLAN ditulis manual** (`WlanNative.cs`). `WLAN_BSS_ENTRY` harus 360 byte (ada `Debug.Assert`). Daftar entri dimulai pada offset 8.
- **BLE**: nama/TX power sering hanya ada di sebagian paket (scan response), jadi tracker menyimpan nilai terakhir yang tidak kosong.
- **Lokalisasi**: `Resources/Strings.resx` (English, bawaan) + `Strings.id.resx`. Kunci kedua file harus sama. Di XAML pakai `{l:Tr Kunci}`; di kode pakai `Loc.Instance["Kunci"]` / `Loc.Instance.Format(...)`. Teks yang berisi angka diformat di ViewModel memakai `Loc.Instance.Culture`.
- **Halaman** (indeks nav): 0 Radar, 1 Buru, 2 Sinyal, 3 Pengaturan (`AppPage`). `IndexToVisibilityConverter` menerima beberapa indeks dengan pemisah `|` (koma tidak bisa dipakai di markup extension XAML).
- **Converter warna** jangan mengembalikan `UnsetValue` untuk `Foreground`, karena teks akan jatuh ke warna hitam bawaan.
- **Tema**: `SystemThemeWatcher` hanya boleh dipanggil setelah jendela selesai dimuat (kalau tidak, akan crash). Tema diterapkan di event `Loaded`.
- **Catatan Windows PowerShell 5.1**: `Get-Content` tanpa `-Encoding utf8` membaca file sebagai ANSI dan merusak karakter seperti ≈ … ·. Pakai editor atau `-Encoding utf8`.

## Langkah berikutnya

- [ ] Uji lapangan mode Buru: kalibrasi beberapa AP/perangkat, bandingkan jarak dengan meteran, dan tentukan nilai n yang cocok.
- [ ] Penggabungan BSSID virtual dari satu AP fisik (heuristik Wi-Rad: byte 2–3 sama, 3 byte terakhir beda ≤ 2).
- [ ] Penggabungan alamat BLE acak (berdasarkan payload/manufacturer data).
- [ ] Tebak vendor BSSID virtual: hapus bit 0x02 lalu cocokkan dengan BSSID universal di sekitarnya (mis. `62:22:32:25:b6:a9` ↔ `60:22:32:55:b6:a9` Ubiquiti), tampilkan sebagai "kemungkinan".
- [ ] Peta & Posisi: denah, skala, penempatan AP, trilaterasi, survei titik + heatmap, simpan proyek ke file JSON.
- [ ] Analisis kanal WiFi (tumpang tindih 2.4/5/6 GHz).
- [ ] Ekspor CSV.
- [ ] Ikon aplikasi, installer (MSIX/Inno Setup), dan GitHub Actions untuk build + tes.
