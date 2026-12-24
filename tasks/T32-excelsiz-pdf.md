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
