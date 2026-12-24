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


## Result (2026-12-24 21:21, sonnet)
Local build: build kirik (baslangictan beri)

Test projesi hazır ve 26 testin hepsi geçti. `global.json` içindeki geçici `rollForward` değişikliğini de geri aldım.
Testler uygulama kodunda hata yakalamadı, bu yüzden uygulama kodunda değişiklik yapmadım.
- **Kapsam:** `DataServiceTests` (13 test) katalog, `SaveRequest`/`LoadRequest` gidiş-dönüşü, firma bilgisi ve `ImportFrom` davranışını denetliyor. `ProjectOrderImportTests` (13 test) `.mygsip` okumasını denetliyor. Hepsi geçici klasörle çalışıyor, Excel gerekmiyor.
- **CI:** `build.yml` içinde derleme ile yayın arasına `dotnet test --solution MyG.SiparisForm.slnx -c Release` adımını ekledim. Bu adımı Actions üzerinde çalıştırmadım.
- **SDK uyarısı:** Bu makinede yalnızca .NET SDK 11.0.101 kurulu. `global.json` 10.0.100 istiyor ve `latestFeature` bir üst ana sürüme geçmiyor. Doğrulamayı yapmak için `rollForward` değerini geçici olarak `latestMajor` yaptım, sonra geri aldım. Bu yüzden Verify komutları bu makinede `global.json`'ın şu hâliyle çalışmaz. 10.x SDK kurulunca veya CI'da sorun olmaz.
- **README:** Kullanıcıya görünen yeni bir özellik olmadığı için README'ye dokunmadım.
STATUS: SUCCESS
Files changed: tests/MyG.SiparisForm.Tests/MyG.SiparisForm.Tests.csproj, tests/MyG.SiparisForm.Tests/TempFolder.cs, tests/MyG.SiparisForm.Tests/DataServiceTests.cs, tests/MyG.SiparisForm.Tests/ProjectOrderImportTests.cs, MyG.SiparisForm.slnx, global.json, .github/workflows/build.yml
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` başarılı, hata yok (SDK 11.0.101 ile, `rollForward` geçici olarak `latestMajor`). `dotnet test --solution MyG.SiparisForm.slnx --no-build`: 26/26 geçti.
Remaining: Yerelde yalnızca SDK 11.0.101 kurulu, 10.0.100 değil; Verify komutları bu makinede `global.json`'ın şu hâliyle SDK bulamaz. Sahibinin 10.x SDK kurması veya `rollForward`'a karar vermesi gerekir.
