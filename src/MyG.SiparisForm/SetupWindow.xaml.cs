using System.IO;
using System.Windows;
using Microsoft.Win32;
using MyG.SiparisForm.Services;

namespace MyG.SiparisForm;

/// <summary>İlk açılışta (ya da ortak klasöre ulaşılamadığında) veri klasörünü seçtirir.</summary>
public partial class SetupWindow : Window
{
    private readonly AppSettingsService _settings;

    public SetupWindow(AppSettingsService settings, string? warning)
    {
        InitializeComponent();
        _settings = settings;

        if (!string.IsNullOrWhiteSpace(warning))
        {
            WarningText.Text = warning;
            WarningBorder.Visibility = Visibility.Visible;
        }

        FolderTextBox.Text = string.IsNullOrWhiteSpace(settings.DataFolder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MyG Siparis Form")
            : settings.DataFolder;
        FolderTextBox.TextChanged += (_, _) => UpdateFolderInfo();
        UpdateFolderInfo();
    }

    private void UpdateFolderInfo()
    {
        var folder = FolderTextBox.Text.Trim();
        FolderInfoText.Text = folder.Length == 0
            ? ""
            : Directory.Exists(folder) && DataService.LooksLikeDataFolder(folder)
                ? "Bu klasörde mevcut veri var; aynısı kullanılacak."
                : "Yeni klasör: başlangıç kataloğu ile oluşturulacak.";
    }

    private string? PickFolder(string title, string initial)
    {
        var dialog = new OpenFolderDialog { Title = title, Multiselect = false };
        if (Directory.Exists(initial))
            dialog.InitialDirectory = initial;
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder("Ortak veri klasörünü seçin (bulut klasörü önerilir)", FolderTextBox.Text);
        if (folder is not null)
            FolderTextBox.Text = folder;
    }

    private void BrowseLegacy_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder("Eski programın (catalog.xml ve Listeler) bulunduğu klasörü seçin", LegacyTextBox.Text);
        if (folder is not null)
            LegacyTextBox.Text = folder;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderTextBox.Text.Trim();
        var legacy = LegacyTextBox.Text.Trim();
        if (folder.Length == 0)
        {
            MessageBox.Show(this, "Bir veri klasörü seçin.", "Eksik bilgi");
            return;
        }

        if (legacy.Length > 0 && !(Directory.Exists(legacy) && DataService.LooksLikeDataFolder(legacy)))
        {
            MessageBox.Show(this, "Eski veri klasöründe catalog.xml ya da Listeler klasörü bulunamadı.", "Eski veriler");
            return;
        }

        try
        {
            var isNew = !(Directory.Exists(folder) && DataService.LooksLikeDataFolder(folder));
            var service = new DataService(folder);
            if (legacy.Length > 0)
            {
                var report = service.ImportFrom(legacy, overwriteCatalog: isNew);
                MessageBox.Show(this, report, "Eski veriler aktarıldı", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            _settings.DataFolder = service.Root;
            _settings.Save();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Klasör hazırlanamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
