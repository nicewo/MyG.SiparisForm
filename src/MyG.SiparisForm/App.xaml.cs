using System.IO;
using System.Windows;
using MyG.SiparisForm.Services;

namespace MyG.SiparisForm;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CrashLog.Install(this, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyG", "SiparisForm"));
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var settings = AppSettingsService.Load();
        if (!settings.HasUsableDataFolder)
        {
            var message = string.IsNullOrWhiteSpace(settings.DataFolder)
                ? null
                : $"Kayıtlı ortak klasöre ulaşılamadı:\n{settings.DataFolder}\n\nBulut eşitleme programı çalışmıyor olabilir. Klasör hazır olunca yeniden deneyin ya da başka klasör seçin.";
            var setup = new SetupWindow(settings, message);
            if (setup.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
        }

        var window = new MainWindow(settings);
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }
}
