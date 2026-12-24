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


## BLOCKED (2026-12-24 21:19)
- Proje SDK-style (`Sdk="Microsoft.NET.Sdk"`), bu yüzden `<Compile Include>` eklemek gerekmedi.
**Doğrulama**
- `dotnet build MyG.SiparisForm.slnx -v q -nologo` çalıştırılamadı. Komut iki sebeple engellendi:
  1. Bash/PowerShell izin istemi bu komut için onay istedi. Oturum etkileşimsiz olduğu için onay verilemedi, ben de sandbox'ı atlatmadım.
  2. `global.json` SDK `10.0.100` istiyor, kurulu olan yalnızca `11.0.101`. Build çalışsa bile bu uyumsuzluk hata verirdi. Repo dosyasını değiştirmedim, çünkü görev başka dosyaya dokunmamayı açıkça söylüyor.
- Test projesi yok (`**/*Test*/*.csproj` bulunamadı), bu yüzden `dotnet test` adımı yapılmadı.
**Kararlar**
- README'ye satır eklenmedi. Görev "başka dosyaya dokunma" dediği için bu talimat ortak kuralın önüne geçti. `crash.log` bir tanı dosyası; kullanıcıya görünen bir özellik olarak eklemek istersen README'ye bir satır eklenebilir.
**Sana kalan işler**
- `global.json` içindeki SDK sürümünü (10.0.100 veya kurulu 11.0.101) sen karar ver, sonra build'i çalıştır.
- Build'i çalıştırmak için onay ver ya da kendi terminalinde çalıştır.
STATUS: BLOCKED
Files changed: src/MyG.SiparisForm/Services/CrashLog.cs (yeni), src/MyG.SiparisForm/App.xaml.cs
Build/Test: `dotnet build MyG.SiparisForm.slnx -v q -nologo` — çalıştırılamadı (izin istemi onaysız kaldı; global.json 10.0.100 istiyor, kurulu SDK 11.0.101). `dotnet test` — test projesi yok, atlandı.
Remaining: Derleme doğrulaması yapılmadı. global.json SDK pin kararı ve build onayı gerekli. README satırı görevdeki "başka dosyaya dokunma" kuralı nedeniyle eklenmedi.
