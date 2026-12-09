using System.IO;
using System.Text.Json;

namespace MyG.SiparisForm.Services;

/// <summary>
/// Bilgisayara özel ayarlar (%APPDATA%\MyG\SiparisForm\settings.json).
/// Yalnızca ortak veri klasörünün yolu burada tutulur; katalog, listeler, logo ve firma bilgileri
/// o klasörde durur, böylece aynı bulut klasörünü gösteren tüm bilgisayarlar aynı veriyi kullanır.
/// </summary>
public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyG", "SiparisForm");

    private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public string? DataFolder { get; set; }

    public static AppSettingsService Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var dto = JsonSerializer.Deserialize<SettingsDto>(File.ReadAllText(SettingsPath));
                return new AppSettingsService { DataFolder = dto?.DataFolder };
            }
        }
        catch
        {
            // Bozuk ayar dosyası: kurulum ekranı yeniden sorar.
        }

        return new AppSettingsService();
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new SettingsDto { DataFolder = DataFolder }, JsonOptions));
    }

    public bool HasUsableDataFolder => !string.IsNullOrWhiteSpace(DataFolder) && Directory.Exists(DataFolder);

    private sealed class SettingsDto
    {
        public string? DataFolder { get; set; }
    }
}
