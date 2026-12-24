---
model: sonnet
max_turns: 25
---
# Lisans ve üçüncü taraf bildirimleri

Amaç: repoda ve kurulan uygulamada lisans durumu açık ve tutarlı olsun.
- Mevcut GPL lisans dosyası DEĞİŞMEZ. README "Lisans" bölümü GPL ile tutarlı mı bak.
- `THIRD-PARTY-NOTICES.md`: kurulumla dağıtılan paketlerin adı, sürümü, lisansı, bağlantısı. Dosya varsa yalnız eksikleri tamamla. Sürümleri `Directory.Packages.props` / `.csproj` dosyalarından al; test paketleri yazılmaz.
- Bilinen lisanslar (bunları kullan, araştırma yapma): .NET Runtime / WPF / System.* / Microsoft.Data.Sqlite / DocumentFormat.OpenXml / CommunityToolkit.Mvvm / Velopack / QRCoder / PDFsharp-MigraDoc / ClosedXML = MIT; HidSharp / PdfPig / ZXing.Net / Serilog / SQLitePCLRaw = Apache-2.0; SQLite = public domain; Dirkster.AvalonDock = Ms-PL. Listede olmayan bir paketin lisansını UYDURMA: tabloya "doğrulanmadı" yaz ve Remaining'de bildir.
- Lisans dosyası ve `THIRD-PARTY-NOTICES.md` ana uygulama projesinin publish çıktısına kopyalansın (`<None Include=... CopyToPublishDirectory="PreserveNewest" Link=... />`).
- Uygulamada Hakkında penceresi veya sürüm yazan bir ayar alanı varsa oraya tek satır lisans bilgisi ekle; yoksa yeni ekran yapma.

## Ortak kurallar
- Arayüz metinleri Türkçe; mevcut stil kullanılır. Yeni NuGet paketi eklenmez.
- Telif satırı: `© 2026 Muhammed Yusuf Gültekin (MYG TECH)`. Üçüncü taraf telif/lisans bildirimleri silinmez, değiştirilmez.
- Hiçbir belgede veya commit metninde Claude/Anthropic adı geçmez.

## Verify
`dotnet build MyG.SiparisForm.slnx -v q -nologo`


## Result (2026-12-24 22:55, sonnet)
Local build: dotnet ok

Lisans dosyası, bildirim dosyası ve Hakkında satırı tamam. Derleme hatasız geçti (0 uyarı, 0 hata). Publish çıktısını çalıştırıp dosyaların kopyalandığını kontrol etmedim.
- **Lisans dosyası:** `LICENSE.txt` (GPL v3) değişmedi.
- **README:** "Lisans" bölümü GPL ile zaten tutarlıydı. Telif satırını `© 2026 Muhammed Yusuf Gültekin (MYG TECH)` olarak güncelledim ve bildirim dosyasına bağlantı ekledim.
- **`THIRD-PARTY-NOTICES.md`:** Dosya yoktu, yeni oluşturdum. Sürümler `MyG.SiparisForm.csproj` ve `obj/project.assets.json` içinden alındı. Repoda `Directory.Packages.props` yok. Test paketleri yazılmadı.
- **Publish:** Ana proje csproj'una `LICENSE.txt` ve `THIRD-PARTY-NOTICES.md` için `<None ... CopyToPublishDirectory="PreserveNewest" Link=... />` öğeleri eklendi.
- **Hakkında:** `MainWindow.xaml` içindeki "Sürüm ve güncelleme" panelinin altına tek satır telif ve GPL v3 bilgisi eklendi. Yeni ekran yapılmadı.
STATUS: SUCCESS
Files changed: THIRD-PARTY-NOTICES.md, README.md, src/MyG.SiparisForm/MyG.SiparisForm.csproj, src/MyG.SiparisForm/MainWindow.xaml
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` — başarılı, 0 uyarı, 0 hata
Remaining: Verilen listede olmayan ClosedXML.Parser 2.0.0, ExcelNumberFormat 1.1.0, RBush.Signed 4.0.0 ve SixLabors.Fonts 1.0.0 paketlerinin lisansı tabloda "doğrulanmadı" olarak duruyor. Yayından önce kontrol edilmeli. Hakkında satırı ve publish kopyalaması çalıştırılıp görülmedi; ikisi de donanimda dogrulanmadi sınıfında değil, sadece çalıştırılmadı.
