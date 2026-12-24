# Çökme kaydı
model: haiku
max_turns: 15

Program çökünce iz bırakmıyor. `src/MyG.SiparisForm/Services/CrashLog.cs` dosyasını aşağıdaki kodla oluştur (NAMESPACE = `MyG.SiparisForm.Services`):

```csharp
using System.IO;
using System.Windows;

namespace MyG.SiparisForm.Services;

/// <summary>Yakalanmayan hataları crash.log'a yazar. Arayüz hatasında program açık kalır.</summary>
internal static class CrashLog
{
    private static readonly object Gate = new();
    private static string _file = "";

    public static void Install(Application app, string folder)
    {
        _file = Path.Combine(folder, "crash.log");
        app.DispatcherUnhandledException += (_, e) => { Write("Arayüz", e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("Program", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Write("Görev", e.Exception); e.SetObserved(); };
    }

    private static void Write(string source, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                if (File.Exists(_file) && new FileInfo(_file).Length > 1_000_000) File.Move(_file, _file + ".old", true);
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{source}] {ex}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
```

`src/MyG.SiparisForm/App.xaml.cs` içinde `OnStartup`'ta `base.OnStartup(e);` satırından hemen sonra `CrashLog.Install(this, <klasör>);` çağır. Klasör: `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyG", "SiparisForm")`

Başka dosyaya dokunma.

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MyG.SiparisForm.slnx -v q -nologo` ve (test projesi varsa) `dotnet test --solution MyG.SiparisForm.slnx --no-build`

## Not
Önceki deneme yalnız SDK sürüm ayarı yüzünden derlenemedi; ayar düzeltildi. Kodun çoğu yazılmış olabilir: önce `git log -3 --stat` ve ilgili dosyalara bak, eksik kalanı tamamla, derle ve test et.


## Result (2026-12-24 21:31, haiku)
Local build: dotnet ok

Görev zaten büyük ölçüde uygulanmış durumdaydı, ben bir değişiklik yapmadım.
- `src/MyG.SiparisForm/Services/CrashLog.cs` içeriği görevdeki kodla birebir aynı.
- `src/MyG.SiparisForm/App.xaml.cs` içinde `OnStartup`, `base.OnStartup(e);` satırının hemen ardından `CrashLog.Install(this, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyG", "SiparisForm"));` çağrısını yapıyor.
- Ana proje SDK-style (`<Project Sdk="Microsoft.NET.Sdk">`), yani yeni `.cs` dosyası için `<Compile Include>` gerekmiyor.
- Derleme ve testler geçti (aşağıda). Bu, çökme kaydının gerçek bir çökmede `crash.log` yazdığını göstermez; o doğrulama için donanım/çalışan uygulama gerekir ve yapılmadı.
Açık kalanlar: `CrashLog` için birim test yazılmadı, çünkü `Write` özel metot ve `Install` bir `Application` istiyor; görev de "başka dosyaya dokunma" dediği için test dosyası eklemedim. README'ye satır da eklenmedi; bu bir kullanıcıya görünen özellik sayılmadığı için atladım. İsterseniz bunları ayrı bir görev olarak yapabilirim. Git diff'i de kontrol edemedim, çünkü `git` komutları onay istedi; dosya içeriklerini doğrudan okuyarak doğruladım.
STATUS: SUCCESS
Files changed: none (this run; `src/MyG.SiparisForm/Services/CrashLog.cs` and `src/MyG.SiparisForm/App.xaml.cs` were already in the required state)
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` → başarılı, 0 uyarı, 0 hata. `dotnet test --solution MyG.SiparisForm.slnx --no-build` → 35/35 başarılı, 0 başarısız. The build finished in 0.27s, which suggests it was up to date. Crash logging to `crash.log` was not verified at runtime.
Remaining: no unit test for CrashLog (requires touching a file outside scope); no README line added; runtime crash-log verification not done.
