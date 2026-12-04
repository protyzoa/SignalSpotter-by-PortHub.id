# SignalSpotter

**Radar WiFi & Bluetooth untuk Windows** — oleh PortHub.id

SignalSpotter memindai access point WiFi dan perangkat Bluetooth Low Energy (BLE) di sekitar Anda, lalu menampilkannya sebagai radar beserta perkiraan jaraknya. Antarmuka tersedia dalam **Bahasa Indonesia** dan **English**.

*English: SignalSpotter scans nearby WiFi access points and Bluetooth LE devices and shows them on a radar with an estimated distance. The UI is available in English and Indonesian (Settings → Language).*

## Fitur

| Halaman | Isi |
|---|---|
| **Radar** | Semua sinyal sebagai titik. Jarak dari pusat ≈ perkiraan jarak (skala log, 1 m sampai jangkauan). **Zoom** dengan scroll mouse, tombol −/+ di pojok, atau tombol keyboard `+`/`-`/`0`: jangkauan 3, 5, 10, 20, 40, 60 (bawaan), 100, 200 m, tersimpan otomatis. Sinyal di luar jangkauan tampil samar di tepi. WiFi = lingkaran cyan, Bluetooth = belah ketupat ungu, AP yang tersambung diberi cincin hijau. Klik titik untuk melihat detail: dBm, ≈ meter, tren mendekat/menjauh, puncak, band/kanal, vendor/merek. Klik dua kali (atau tombol **Buru sinyal ini**) untuk membuka mode Buru. |
| **Buru** | Mencari lokasi fisik satu sinyal: pengukur kedekatan besar (dBm, ≈ meter), label **Sangat dekat / Panas / Hangat / Dingin / Sangat jauh**, tren **Mendekat / Menjauh / Stabil** (dB/detik), sinyal terkuat, grafik 90 detik, **bunyi detektor** yang makin cepat dan tinggi saat makin dekat, **kalibrasi 1 m** per perangkat, dan *Pindai sekarang* untuk WiFi. Badge menampilkan kecepatan update yang terukur. |
| **Sinyal** | Tabel semua sinyal yang bisa diurutkan: jenis, nama, alamat, kekuatan, jarak, band, kanal, vendor, terakhir terlihat. |

**Vendor/merek** diambil dari awalan MAC (OUI) memakai daftar resmi IEEE (MA-L, MA-M, MA-S, ±54 ribu awalan) yang tertanam di aplikasi. Lookup berjalan offline. MAC privat/acak (bit *locally administered*) ditandai **MAC privat** karena mereknya memang tidak bisa diketahui. Untuk Bluetooth, vendor diambil dari company ID di paket iklan, atau dari OUI bila alamatnya publik.
| **Pengaturan** | Bahasa (EN/ID), tema (gelap/terang/ikuti Windows), **suara detektor kustom** (unggah file WAV/MP3 sendiri, tombol Tes, dan *Kembalikan ke bawaan*), parameter model jarak, dan penghalusan. |

Filter WiFi/Bluetooth, pencarian (nama, alamat, vendor), serta tombol Jeda dan Bersihkan berlaku untuk Radar dan Sinyal.

## Kebutuhan

- Windows 10 versi 2004 (build 19041) atau lebih baru, atau Windows 11
- Adaptor WiFi dan/atau Bluetooth 4.0+ (BLE)
- [.NET SDK 10](https://dotnet.microsoft.com/download) untuk build

## Build & jalankan

```powershell
dotnet run --project src/SignalSpotter.App
```

Tes:

```powershell
dotnet test
```

Paket satu file `.exe` (self-contained, tidak perlu .NET terpasang):

```powershell
dotnet publish src/SignalSpotter.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

## Izin Windows

- **WiFi**: Windows 11 memblokir daftar access point sampai aplikasi desktop diizinkan memakai lokasi. Aktifkan **Settings → Privacy & security → Location → Let desktop apps access your location**. Jika diblokir, aplikasi menampilkan tombol yang langsung membuka halaman pengaturan tersebut.
- **Bluetooth**: radio Bluetooth harus menyala. Aplikasi otomatis lanjut memindai setelah Bluetooth dinyalakan.

## Tips akurasi

- RSSI berfluktuasi ±5 dB di dalam ruangan. Anggap jarak sebagai **indikasi**, bukan ukuran pasti.
- **Arah tidak bisa diukur** dengan satu antena. Sudut titik di radar hanya untuk memisahkan titik; yang bermakna hanya jarak dari pusat.
- **Kalibrasi 1 m** (mode Buru) per perangkat membuat perkiraan meter jauh lebih masuk akal: berdiri ±1 m dari perangkat, tunggu angka stabil, lalu klik *Kalibrasi 1 m*.
- Saat memburu: jalan pelan, berhenti 3–5 detik di tiap titik, dan ikuti arah yang membuat tren **Mendekat**. Putar badan perlahan 360°, karena tubuh menghalangi sinyal.
- AP yang sedang **tersambung** diperbarui ±0,4 detik. AP lain hanya diperbarui tiap pindai (±4 detik, dibatasi Windows).
- Bluetooth diperbarui jauh lebih cepat, sehingga lebih cocok untuk mencari lokasi perangkat.
- Eksponen *n*: 2 = ruang terbuka, 3 = kantor bersekat, 4 = banyak tembok beton.
- Router sering membuat BSSID tambahan (SSID tamu dll.) dengan MAC *locally administered*, sehingga muncul sebagai **MAC privat** walaupun alamatnya mirip BSSID utama (mis. `62:22:32:…` vs `60:22:32:…`).
- Banyak HP dan earbud memakai **alamat acak** yang berganti tiap beberapa menit, sehingga satu perangkat bisa muncul lebih dari sekali.

## Struktur

```
src/
  SignalSpotter.Core/       Model sinyal, tracker (EMA, puncak, riwayat), model jarak, tren, matematika radar. Lintas platform + dites.
  SignalSpotter.Scanning/   Sumber radio Windows: WiFi (wlanapi.dll via P/Invoke), BLE (WinRT advertisement watcher).
  SignalSpotter.App/        Aplikasi WPF + WPF-UI (MVVM, CommunityToolkit.Mvvm), lokalisasi .resx EN/ID.
tests/
  SignalSpotter.Core.Tests/ xUnit
tools/
  build_oui.py              Membuat ulang src/SignalSpotter.Core/Data/oui.tsv.gz dari CSV IEEE (standards-oui.ieee.org).
```

Lihat [progress.md](progress.md) untuk status, keputusan desain, dan langkah berikutnya.
