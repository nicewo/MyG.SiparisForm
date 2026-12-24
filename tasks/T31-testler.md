# Test projesi
model: sonnet
max_turns: 35

Repoda hiç test yok. `tests/MyG.SiparisForm.Tests` (xunit.v3 4.0.4, `net10.0-windows`, `UseWPF`) oluştur, `MyG.SiparisForm.slnx`'e ekle. `global.json`'a `"test": { "runner": "Microsoft.Testing.Platform" }` ekle ve projede `OutputType=Exe`, `UseMicrosoftTestingPlatformRunner=true` kullan.
Kapsam (geçici klasörle, Excel gerekmeden):
- `Services/DataService.cs`: katalog kaydet/oku, `SaveRequest` → `LoadRequest` gidiş-dönüş (marka, model, açıklama, ondalık miktar, birim, 30'dan fazla kalem), aynı isim hatası, firma bilgisi kaydet/oku, `ImportFrom` var olan listeyi ezmez.
- `Services/ProjectOrderImport.cs`: geçerli `.mygsip`, eksik alan, sıfır/negatif miktar, bozuk dosya.
Test bir hata yakalarsa uygulama kodunu düzelt ve sonuçta belirt.
`.github/workflows/build.yml` içinde derlemeden sonra, yayından önce testleri çalıştıran adım ekle (`dotnet test --solution MyG.SiparisForm.slnx -c Release`).

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MyG.SiparisForm.slnx -v q -nologo` ve (test projesi varsa) `dotnet test --solution MyG.SiparisForm.slnx --no-build`
