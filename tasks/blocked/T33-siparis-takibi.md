# Kalem bazında sipariş takibi
model: sonnet
max_turns: 40

Amaç: listedeki hangi malzemenin sipariş edildiği ve geldiği görünsün.
- Durumlar: İstendi (varsayılan), Sipariş edildi, Geldi. Excel formu DEĞİŞMEZ; durumlar listenin yanında `<liste adı>.takip.json` dosyasında tutulur (anahtar: marka + model + açıklama; değer: durum, tarih, gelen miktar, not). `DataService.WriteAtomic` ile yazılır, dosya yoksa hepsi İstendi sayılır.
- Aynı klasör birden çok bilgisayarda kullanılıyor: kaydetmeden önce dosya diskten yeniden okunur, yalnız değişen kalem güncellenir.
- Liste düzenleme ekranında kalem satırına durum seçimi (renkli rozet) ve üstte özet: "12 kalem: 5 geldi, 4 siparişte, 3 bekliyor". "Yalnız eksikler" süzgeci.
- Liste yeniden adlandırma/silme varsa takip dosyası da taşınır/silinir. `GetSavedRequestFiles` yalnız .xlsx listelemeye devam eder.
- Mantık `Services/OrderTrackingService.cs` içinde; testleri ekle (kaydet/oku, başka PC'nin değişikliğini ezmeme, bozuk json).

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MyG.SiparisForm.slnx -v q -nologo` ve (test projesi varsa) `dotnet test --solution MyG.SiparisForm.slnx --no-build`


## BLOCKED (2026-12-24 21:23)
Kalem bazında sipariş takibini yazdım ama derleyemedim ve test edemedim. Makinedeki SDK yalnızca 11.0.101, `global.json` ise 10.0.100 istiyor (`rollForward: latestFeature` major sürüme geçmiyor). Bu yüzden Verify komutları SDK hatası verdi. `global.json`'ı değiştirmedim. Depo dışı dizinden build almayı da denedim, ama komut izin istedi. Yazdığım kod ve yeni testler çalıştırılmadı.
- **Servis:** `OrderTrackingService` durumları listenin yanındaki `<liste adı>.takip.json` dosyasına yazıyor. Dosya yoksa ya da bozuksa hepsi İstendi sayılıyor. Kaydetmeden önce dosya diskten yeniden okunuyor ve yalnız değişen kalem güncelleniyor. Özet metni ("12 kalem: 5 geldi, 4 siparişte, 3 bekliyor"), taşıma ve silme de servisin içinde.
- **Arayüz:** liste ekranında her kalemde "Durum" rozeti var. Rozete tıklayınca durum İstendi → Sipariş edildi → Geldi → İstendi diye dönüyor. Üstte özet ve "Yalnız eksikler" süzgeci var. Açık listede takip dosyası 20 saniyelik eşitleme turunda da yeniden okunuyor.
- **Rozet seçimi:** "durum seçimi" için açılır liste yerine döngülü rozet yaptım.
- **Taşıma ve silme:** uygulamada liste yeniden adlandırma ya da silme yok. Bu yüzden `Move` ve `Delete` yöntemlerini yazdım, ama hiçbir yere bağlamadım.
- **Diğer değişiklikler:** `RequestItem`'a `Status` ve `StatusText` eklendi, `DataService.WriteAtomic` `internal` yapıldı, README'ye bir satır eklendi. `GetSavedRequestFiles` hâlâ yalnız `.xlsx` listeliyor, bunu kapsayan bir test de ekledim.
- **Testler:** 9 test yazdım (kaydet/oku, anahtar normalizasyonu, başka PC'nin değişikliğini ezmeme, bozuk json, özet, taşıma/silme).
STATUS: BLOCKED
Files changed: src/MyG.SiparisForm/Services/OrderTrackingService.cs (yeni), src/MyG.SiparisForm/Services/DataService.cs, src/MyG.SiparisForm/Models/Material.cs, src/MyG.SiparisForm/MainWindow.xaml, src/MyG.SiparisForm/MainWindow.xaml.cs, tests/MyG.SiparisForm.Tests/OrderTrackingServiceTests.cs (yeni), README.md
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` ve `dotnet test --solution ... --no-build` SDK hatasıyla çalışmadı (global.json 10.0.100, kurulu yalnız 11.0.101). Derleme ve test doğrulanmadı. Arayüz davranışı da hiç çalıştırılmadı.
Remaining: 10.x SDK kurulmalı ya da global.json'a izin verilmeli, sonra Verify komutları çalıştırılıp derleme ve testler doğrulanmalı. Liste yeniden adlandırma/silme özelliği eklenirse `OrderTrackingService.Move` / `Delete` çağrılmalı. Gelen miktar ve not servis ve dosya düzeyinde var, arayüzden girilmiyor: rozet Geldi'ye alınınca miktar = istenen miktar yazılıyor.
