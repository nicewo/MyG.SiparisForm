# PDF'i Excel olmadan üret
model: sonnet
max_turns: 40

`src/MyG.SiparisForm/MainWindow.xaml.cs` içindeki PDF dışa aktarma Microsoft Excel istiyor (`Excel.Application` COM).
- `PDFsharp-MigraDoc` (güncel kararlı sürüm) paketini ekle. `Services/PdfFormWriter.cs`: `RequestDocument`, `CompanyProfile` ve logo yolundan PDF üretir.
- Düzen `DataService.SaveRequest`'teki formla aynı: A4 dikey, sol üst logo, başlık, LİSTE ADI (kırmızı), firma satırları, siyah TARİH kutusu, gri başlıklı 6 sütun (SIRA NO, MARKA, ÜRÜN KODU, AÇIKLAMA, MİKTAR, BİRİM), en az 30 satır, uzun metin alt satıra iner, tablo başlığı her sayfada tekrarlar, altta sayfa no.
- Yazı tipleri Windows'tan (Times New Roman); Türkçe karakterler (ğ ş ı İ ö ç ü) doğru çıkmalı. PDFsharp 6 için gereken font çözücüyü ayarla.
- Düğme önce Excel'i arar; varsa bugünkü yol, yoksa ya da Excel hata verirse yeni yazıcı kullanılır. README'deki "Excel kurulu olmalı" notunu düzelt.
- Testler: 5 ve 70 kalemle PDF oluşur, 70 kalem birden çok sayfadır (PdfPig ile oku), Türkçe metin PDF'te bulunur.

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MyG.SiparisForm.slnx -v q -nologo` ve (test projesi varsa) `dotnet test --solution MyG.SiparisForm.slnx --no-build`


## BLOCKED (2026-12-24 21:21)
Görev yapılamadı. Bu ortamda derleme çalışmıyor, hiçbir dosyayı değiştirmedim.
- **SDK uyuşmazlığı:** `global.json` .NET SDK 10.0.x istiyor (`rollForward: latestFeature`), makinede yalnızca 11.0.101 kurulu. `dotnet add package`, build ve test bu yüzden çalışmıyor.
- **Engelim:** Doğrulama için `global.json`'u geçici olarak kenara almayı denedim, komut onay istedi ve onay çıkmadı. NuGet sorgusu da onay istedi, bu yüzden `PDFsharp-MigraDoc`'un güncel kararlı sürümünü öğrenemedim.
- **Neden kod yazmadım:** Derleyemeden ve test edemeden yazılan PDFsharp 6 font çözücü ayarı ile MigraDoc düzeni, "Türkçe karakterler doğru çıkmalı" ölçütünü doğrulayamaz.
- **Sahibinin seçeneği:** Ya SDK 10.0.x kurulur, ya `global.json` makineye uygun hale getirilir, ya da `global.json`'u geçici kenara alma izni verilir. Sonra görevi tekrar çalıştırın.
- **Yapılacaklar:** Planım değişmedi: `Services/PdfFormWriter.cs` ve csproj paketi, `ExportPdf_Click`'te Excel varsa mevcut yol yoksa ya da hata verirse yeni yazıcı, README'deki "Excel kurulu olmalı" notu (satır 28 ve 42), testler (5 ve 70 kalem, PdfPig ile çok sayfa ve Türkçe metin).
STATUS: BLOCKED
Files changed: none
Build/Test: çalıştırılamadı. `dotnet add package` SDK uyuşmazlığıyla başarısız oldu (global.json 10.0.100 istiyor, kurulu olan 11.0.101). global.json'u geçici taşıma ve NuGet sorgusu onay gerektirdi.
Remaining: Tüm görev açık. Önce SDK 10.0.x kurulumu ya da global.json kararı gerekiyor. Donanimda dogrulanmadi (donanım gerektirmiyor, yalnızca ortam engeli).
