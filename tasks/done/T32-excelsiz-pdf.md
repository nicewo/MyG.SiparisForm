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

## Not
Önceki deneme yalnız SDK sürüm ayarı yüzünden derlenemedi; ayar düzeltildi. Kodun çoğu yazılmış olabilir: önce `git log -3 --stat` ve ilgili dosyalara bak, eksik kalanı tamamla, derle ve test et.


## Result (2026-12-24 21:34, sonnet)
Local build: dotnet ok

PDF üretimi Excel'siz çalışıyor. Derleme temiz, 38 testin 38'i geçti. PDF'in gerçek bir yazıcıda görünüşünü ve Excel kuruluyken eski yolu elle denemedim (donanimda dogrulanmadi).
- **Paket sürümü:** `PDFsharp-MigraDoc` 6.5.1 lisans hatası verdi (`The loaded license is not valid`). Bu yüzden 6.2.4'e sabitledim.
- **Test notu:** PdfPig çıkarılan metinde kelime boşluklarını düzgün vermiyor. Testler metni boşluksuz karşılaştırıyor.
- **Düzen:** `DataService.SaveRequest`'teki forma uydum. Sütun genişlikleri Excel'dekinin ölçeklenmiş hâli değil, benim seçtiğim değerler (toplam 19,5 cm).
- **Yazı tipi:** Times New Roman Windows font klasöründen yükleniyor.
- **Düğme:** Excel varsa eski yol, yoksa ya da Excel hata verirse yeni yazıcı çalışıyor.
STATUS: SUCCESS
Files changed: src/MyG.SiparisForm/Services/PdfFormWriter.cs (yeni), src/MyG.SiparisForm/MainWindow.xaml.cs, src/MyG.SiparisForm/MyG.SiparisForm.csproj, tests/MyG.SiparisForm.Tests/PdfFormWriterTests.cs (yeni), README.md
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` başarılı (0 uyarı, 0 hata); `dotnet test --solution MyG.SiparisForm.slnx --no-build` 38/38 geçti
Remaining: none
