<p align="center">
  <img src="assets/app-256.png" width="112" alt="MyG Sipariş Form">
</p>

<h1 align="center">MyG Sipariş Form</h1>

<p align="center">
  Malzeme kataloğu, sipariş/talep listeleri ve şirket formuna uygun Excel/PDF çıktısı — birden fazla bilgisayarda aynı katalogla.
</p>

<p align="center">
  <a href="https://github.com/nicewo/MyG.SiparisForm/releases/latest/download/MyG.SiparisForm-win-Setup.exe"><b>⬇ Windows için indir</b></a> ·
  <a href="https://github.com/nicewo/MyG.SiparisForm/releases">Sürüm geçmişi</a>
</p>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white">
  <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-0078D4?logo=windows&logoColor=white">
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%20x64-0078D4?logo=windows&logoColor=white">
  <img alt="Lisans" src="https://img.shields.io/badge/License-GPLv3-blue.svg">
</p>

## Özellikler

- **Ortak veri klasörü**: katalog, listeler, form logosu ve firma bilgileri seçtiğiniz klasörde durur. OneDrive / Google Drive / Dropbox gibi bir bulut klasörü seçilirse tüm bilgisayarlar aynı kataloğu kullanır.
- Başka bilgisayarda yapılan değişiklikler (katalog, açık liste, yeni listeler) otomatik yüklenir; aynı anda düzenlenen katalogda çakışma sorulur, sessizce ezilmez.
- Kategori → marka → model seçerek talep listesi hazırlama; her değişiklik Excel listesine anında kaydedilir.
- **Sipariş takibi**: her kalem İstendi / Sipariş edildi / Geldi durumuna alınabilir (rozete tıklayın); özet ve "Yalnız eksikler" süzgeci liste ekranında. Durumlar Excel'e değil, listenin yanındaki `<liste adı>.takip.json` dosyasına yazılır.
- Şirket formuna uygun Excel çıktısı; Excel kurulu olmadan da çalışan PDF çıktısı (çok sayfada tablo başlığı tekrarlanır).
- **Seçilebilir form logosu** ve **form başlığı / firma bilgileri** (unvan, adres, vergi dairesi, vergi no, iletişim) — Ayarlar sayfasından.
- **Projeden malzeme listesi (MYG Electrical)**: şema programında *Raporlar → Sipariş listesi* ile kaydedilen `.mygsip` dosyası tek tıkla listeye aktarılır. Ürün kodu katalogdaysa katalog kaydı kullanılır, olmayanlar kataloğa eklenebilir; kablolar metre olarak gelir, üretici/model bilgisi eksik cihazlar ayrıca uyarılır.
- Katalog yönetimi: ekle, düzenle, çoklu sil; Excel'e aktar / Excel'den güncelle; PDF malzeme listesinden okuma.
- Eski *DataMalzemeTalep* klasöründen tek tıkla veri aktarma (katalog, listeler, logo, firma bilgileri).
- **Otomatik güncelleme**: açılışta GitHub Releases denetlenir, yeni sürüm arka planda iner; başlıktaki butonla ya da program kapanınca kurulur.

## Kurulum

1. [MyG.SiparisForm-win-Setup.exe](https://github.com/nicewo/MyG.SiparisForm/releases/latest/download/MyG.SiparisForm-win-Setup.exe) dosyasını indirip çalıştırın (yönetici izni gerekmez).
2. İlk açılışta **ortak veri klasörünü** seçin. Birden fazla bilgisayar kullanacaksanız bulut klasörünüzün içinde bir klasör seçin (ör. `OneDrive\MyG Siparis Form`).
3. Eski programdan geçiyorsanız aynı ekranda eski programın klasörünü (içinde `catalog.xml` ve `Listeler` olan) seçin; veriler kopyalanır.
4. Diğer bilgisayarlarda kurup **aynı bulut klasörünü** seçin.

> PDF çıktısı için Excel gerekmez: Excel kuruluysa onunla, değilse uygulamanın kendi PDF yazıcısıyla üretilir.

## Ortak klasör düzeni

```
<Ortak klasör>\
├─ catalog.xml      malzeme kataloğu
├─ firma.json       form başlığı ve firma bilgileri
├─ logo.png|jpg     form logosu
└─ Listeler\*.xlsx  kayıtlı sipariş/talep listeleri
```

Bilgisayara özel tek ayar (ortak klasörün yolu) `%APPDATA%\MyG\SiparisForm\settings.json` içindedir.
Dosyalar önce geçici dosyaya yazılıp sonra yerine taşınır; bulut eşitleme yarım dosya görmez.

## Derleme

```powershell
git clone https://github.com/nicewo/MyG.SiparisForm.git
cd MyG.SiparisForm
dotnet build MyG.SiparisForm.slnx -c Release
dotnet run --project src/MyG.SiparisForm
```

Gereksinim: .NET 10 SDK. Proje `EnableWindowsTargeting` sayesinde Linux'ta da derlenir (çalıştırmak için Windows gerekir).

## Sürüm ve yayın

`master` dalına uygulama dosyası (src/, Directory.Build.props, global.json, slnx) değiştiren her push'ta
GitHub Actions `1.0.<çalıştırma no>` sürümünü derler, [Velopack](https://velopack.io) ile paketler ve GitHub Release olarak yayınlar.
Yalnız belge değişikliklerinde release çıkmaz. Elle yayın: **Actions → build → Run workflow**.

## Teknoloji

C# / .NET 10 · WPF · ClosedXML · PdfPig · Velopack

## Lisans

[GNU GPL v3](LICENSE.txt) · © 2026 Muhammed Yusuf Gültekin (MYG TECH) · [Üçüncü taraf bildirimleri](THIRD-PARTY-NOTICES.md)
