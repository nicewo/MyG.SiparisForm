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

## Not
Önceki deneme yalnız SDK sürüm ayarı yüzünden derlenemedi; ayar düzeltildi. Kodun çoğu yazılmış olabilir: önce `git log -3 --stat` ve ilgili dosyalara bak, eksik kalanı tamamla, derle ve test et.
