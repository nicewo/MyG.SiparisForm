using System.Windows.Data;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using ClosedXML.Excel;
using MyG.SiparisForm.Models;
using MyG.SiparisForm.Services;

namespace MyG.SiparisForm;

public partial class MainWindow : Window
{
    private readonly AppSettingsService _settings;
    private readonly UpdateService _updates = new();
    private readonly DispatcherTimer _syncTimer = new() { Interval = TimeSpan.FromSeconds(20) };
    private DataService _service;
    private readonly ObservableCollection<RequestItem> _items = [];
    private List<Material> _materials = [];
    private string? _currentListPath;
    private Dictionary<string, TrackingEntry> _tracking = [];
    private DateTime _currentListCreatedAt = DateTime.Now;

    // Ortak (bulut) klasör eşitlemesi: başka bilgisayarın yaptığı değişiklikleri fark etmek için
    private DateTime _catalogLoadedUtc;
    private bool _catalogDirty;
    private DateTime _currentListWriteUtc;
    private string _requestsSignature = "";

    public MainWindow(AppSettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        _service = new DataService(settings.DataFolder!);
        RequestGrid.ItemsSource = _items;
        CollectionViewSource.GetDefaultView(_items).Filter = o =>
            OnlyMissingCheck?.IsChecked != true || o is not RequestItem { Status: OrderStatus.Arrived };
        CatalogGrid.AddHandler(Mouse.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(CatalogGrid_PreviewMouseWheel), true);

        LoadDataFolder();
        _syncTimer.Tick += (_, _) => CheckExternalChanges();
        _syncTimer.Start();

        ShowPage("dashboard");
        UpdateCount();
    }

    private void LoadDataFolder()
    {
        DataFolderText.Text = _service.Root;
        DataFolderText.ToolTip = _service.Root + "\n(Ayarlar için tıklayın)";
        try
        {
            ReloadCatalog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Katalog hatası");
        }

        _requestsSignature = "";
        RefreshRequests();
    }

    private void ReloadCatalog()
    {
        _materials = _service.LoadCatalog();
        _catalogLoadedUtc = _service.CatalogLastWriteUtc;
        _catalogDirty = false;
        CatalogGrid.ItemsSource = _materials;
        CatalogCountText.Text = _materials.Count.ToString();
        RefreshCatalogSelectors();
    }

    /// <summary>Katalog kaydı; başka bilgisayarın değişikliğini sessizce ezmemek için tarih kontrolü yapar.</summary>
    private bool SaveCatalogChecked()
    {
        if (_service.CatalogLastWriteUtc != _catalogLoadedUtc)
        {
            var answer = MessageBox.Show(this,
                "Katalog siz düzenlerken başka bir bilgisayarda değiştirildi.\n\n" +
                "Evet: Sizin halinizle kaydedilsin (diğer bilgisayarın değişiklikleri kaybolur).\n" +
                "Hayır: Sizin değişiklikleriniz bırakılsın, güncel katalog yüklensin.\n" +
                "İptal: Hiçbir şey yapma.",
                "Katalog çakışması", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.No)
            {
                ReloadCatalog();
                StatusText.Text = "Güncel katalog yüklendi.";
                return false;
            }
            if (answer != MessageBoxResult.Yes)
                return false;
        }

        _service.SaveCatalog(_materials);
        _catalogLoadedUtc = _service.CatalogLastWriteUtc;
        _catalogDirty = false;
        return true;
    }

    private void CatalogGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction == DataGridEditAction.Commit)
            _catalogDirty = true;
    }

    /// <summary>Katalogda kaydedilmemiş değişiklik ya da yarım kalmış hücre düzenlemesi var mı?</summary>
    private bool CatalogHasPendingEdits =>
        _catalogDirty || ((System.ComponentModel.IEditableCollectionView)CatalogGrid.Items).IsEditingItem;

    private void MainWindow_Activated(object? sender, EventArgs e) => CheckExternalChanges();

    /// <summary>Ortak klasörde başka bilgisayarın yaptığı değişiklikleri yükler.</summary>
    private void CheckExternalChanges()
    {
        try
        {
            if (!Directory.Exists(_service.Root))
            {
                StatusText.Text = "Ortak klasöre şu an ulaşılamıyor: " + _service.Root;
                return;
            }

            if (_service.CatalogLastWriteUtc != _catalogLoadedUtc)
            {
                if (!CatalogHasPendingEdits)
                {
                    ReloadCatalog();
                    StatusText.Text = "Katalog başka bir bilgisayarda güncellendi, yeniden yüklendi.";
                }
                else
                {
                    StatusText.Text = "Katalog başka bir bilgisayarda değişti. Kaydederken seçim sorulacak.";
                }
            }

            if (!string.IsNullOrWhiteSpace(_currentListPath) && File.Exists(_currentListPath) &&
                File.GetLastWriteTimeUtc(_currentListPath) != _currentListWriteUtc)
            {
                _items.Clear();
                foreach (var item in _service.LoadRequest(_currentListPath))
                    _items.Add(item);
                _currentListWriteUtc = File.GetLastWriteTimeUtc(_currentListPath);
                UpdateCount();
                StatusText.Text = "Açık liste başka bir bilgisayarda değişti, yeniden yüklendi.";
            }

            RefreshRequests();
            if (!string.IsNullOrWhiteSpace(_currentListPath))
                LoadTracking();
        }
        catch
        {
            // Bulut eşitlemesi sırasında dosya anlık kilitli olabilir; sonraki turda tekrar denenir.
        }
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Base breakpoints on window size; the left navigation consumes a fixed
        // portion of the window, so keep the dashboard layout conservative.
        var compact = ActualWidth < 1050;
        var narrow = ActualWidth < 680;

        DashboardArtColumn.Width = compact ? new GridLength(0) : new GridLength(150);
        DashboardHeroArt.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;

        if (narrow)
        {
            // Very narrow: one full-width statistic card per row.
            StatsColumn1.Width = new GridLength(1, GridUnitType.Star);
            StatsColumn2.Width = new GridLength(0);
            StatsColumn3.Width = new GridLength(0);
            Grid.SetRow(TotalListsCard, 0);
            Grid.SetColumn(TotalListsCard, 0);
            Grid.SetRow(LastCreatedCard, 1);
            Grid.SetColumn(LastCreatedCard, 0);
            Grid.SetRow(CatalogStatsCard, 2);
            Grid.SetColumn(CatalogStatsCard, 0);
            Grid.SetColumnSpan(TotalListsCard, 1);
            Grid.SetColumnSpan(LastCreatedCard, 1);
            Grid.SetColumnSpan(CatalogStatsCard, 1);
            TotalListsCard.Margin = new Thickness(0, 0, 0, 10);
            LastCreatedCard.Margin = new Thickness(0, 0, 0, 10);
            CatalogStatsCard.Margin = new Thickness(0);
            StatsRow1.Height = GridLength.Auto;
            StatsRow2.Height = GridLength.Auto;
        }
        else if (compact)
        {
            // Medium: two cards on the first row, catalog card spans the second.
            StatsColumn1.Width = new GridLength(1, GridUnitType.Star);
            StatsColumn2.Width = new GridLength(1, GridUnitType.Star);
            StatsColumn3.Width = new GridLength(0);
            Grid.SetRow(TotalListsCard, 0);
            Grid.SetColumn(TotalListsCard, 0);
            Grid.SetRow(LastCreatedCard, 0);
            Grid.SetColumn(LastCreatedCard, 1);
            Grid.SetRow(CatalogStatsCard, 1);
            Grid.SetColumn(CatalogStatsCard, 0);
            Grid.SetColumnSpan(TotalListsCard, 1);
            Grid.SetColumnSpan(LastCreatedCard, 1);
            Grid.SetColumnSpan(CatalogStatsCard, 2);
            TotalListsCard.Margin = new Thickness(0, 0, 8, 0);
            LastCreatedCard.Margin = new Thickness(8, 0, 0, 0);
            CatalogStatsCard.Margin = new Thickness(0, 10, 0, 0);
            StatsRow1.Height = GridLength.Auto;
            StatsRow2.Height = GridLength.Auto;
        }
        else
        {
            // Wide: three equal statistic cards in one row.
            StatsColumn1.Width = new GridLength(1, GridUnitType.Star);
            StatsColumn2.Width = new GridLength(1, GridUnitType.Star);
            StatsColumn3.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(TotalListsCard, 0);
            Grid.SetColumn(TotalListsCard, 0);
            Grid.SetRow(LastCreatedCard, 0);
            Grid.SetColumn(LastCreatedCard, 1);
            Grid.SetRow(CatalogStatsCard, 0);
            Grid.SetColumn(CatalogStatsCard, 2);
            Grid.SetColumnSpan(TotalListsCard, 1);
            Grid.SetColumnSpan(LastCreatedCard, 1);
            Grid.SetColumnSpan(CatalogStatsCard, 1);
            TotalListsCard.Margin = new Thickness(0, 0, 8, 0);
            CatalogStatsCard.Margin = new Thickness(8, 0, 0, 0);
            StatsRow1.Height = GridLength.Auto;
            StatsRow2.Height = new GridLength(0);
        }

        if (compact)
        {
            QuickActionsColumn.Width = new GridLength(1, GridUnitType.Star);
            GettingStartedColumn.Width = new GridLength(0);
            Grid.SetRow(QuickActionsCard, 0);
            Grid.SetColumn(QuickActionsCard, 0);
            Grid.SetRow(GettingStartedCard, 1);
            Grid.SetColumn(GettingStartedCard, 0);
            QuickActionsCard.Margin = new Thickness(0, 0, 0, 12);
            GettingStartedCard.Margin = new Thickness(0);
            QuickActionsRow.Height = GridLength.Auto;
            GettingStartedRow.Height = GridLength.Auto;
        }
        else
        {
            QuickActionsColumn.Width = new GridLength(1.25, GridUnitType.Star);
            GettingStartedColumn.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(QuickActionsCard, 0);
            Grid.SetColumn(QuickActionsCard, 0);
            Grid.SetRow(GettingStartedCard, 0);
            Grid.SetColumn(GettingStartedCard, 1);
            QuickActionsCard.Margin = new Thickness(0, 0, 12, 0);
            GettingStartedCard.Margin = new Thickness(12, 0, 0, 0);
            QuickActionsRow.Height = GridLength.Auto;
            GettingStartedRow.Height = GridLength.Auto;
        }

        if (DashboardPanel.Visibility == Visibility.Visible)
            MainContentScrollViewer.ScrollToTop();
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ShowPage(string page)
    {
        DashboardPanel.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
        NewRequestPanel.Visibility = page == "new" ? Visibility.Visible : Visibility.Collapsed;
        PreviousPanel.Visibility = page == "previous" ? Visibility.Visible : Visibility.Collapsed;
        CatalogPanel.Visibility = page == "catalog" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;

        SetNav(DashboardNav, page == "dashboard");
        SetNav(NewRequestNav, page == "new");
        SetNav(PreviousNav, page == "previous");
        SetNav(CatalogNav, page == "catalog");
        SetNav(SettingsNav, page == "settings");

        PageTitle.Text = page switch
        {
            "new" => "Liste Düzenleme",
            "previous" => "Kayıtlı Listeler",
            "catalog" => "Malzeme Kataloğu",
            "settings" => "Ayarlar",
            _ => "Genel Bakış"
        };
        PageSubtitle.Text = page switch
        {
            "new" => "Malzeme ekleyin; değişiklikler açık Excel listesine kaydedilir.",
            "previous" => "Kaydedilmiş Excel listelerinizi açın.",
            "catalog" => $"XML kataloğunda {_materials.Count} malzeme tanımlı.",
            "settings" => "Ortak klasör, form logosu, firma bilgileri ve güncellemeler.",
            _ => "Malzeme listelerinizi tek yerden yönetin."
        };

        if (page == "previous")
            RefreshRequests();
        if (page == "settings")
            LoadSettingsPage();
    }

    private static void SetNav(Button button, bool active)
    {
        button.Background = active
            ? new SolidColorBrush(Color.FromRgb(32, 43, 73))
            : Brushes.Transparent;
        button.Foreground = active
            ? new SolidColorBrush(Color.FromRgb(199, 210, 254))
            : new SolidColorBrush(Color.FromRgb(169, 184, 204));
    }

    private void DashboardNav_Click(object sender, RoutedEventArgs e) => ShowPage("dashboard");

    private void NewRequestNav_Click(object sender, RoutedEventArgs e)
    {
        var name = AskListName();
        if (string.IsNullOrWhiteSpace(name))
            return;

        CreateList(name.Trim());
    }

    /// <summary>Boş liste oluşturup açar; başarısızsa false.</summary>
    private bool CreateList(string name)
    {
        try
        {
            var path = _service.SaveRequest(new RequestDocument
            {
                Name = name,
                CreatedAt = DateTime.Now,
                Items = []
            });

            _currentListPath = path;
            _currentListWriteUtc = File.GetLastWriteTimeUtc(path);
            _currentListCreatedAt = DateTime.Now;
            _items.Clear();
            RequestNameTextBox.Text = name;
            CurrentListTitle.Text = name;
            StatusText.Text = "Boş Excel listesi oluşturuldu. Malzeme ekleyebilirsiniz.";
            UpdateCount();
            RefreshRequests();
            ShowPage("new");
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Liste oluşturulamadı");
            return false;
        }
    }

    // ================= MYG Electrical projesinden malzeme listesi =================

    /// <summary>
    /// MYG Electrical'ın "Raporlar → Sipariş listesi" dosyasını (.mygsip) listeye aktarır. Ürün kodu katalogdaysa
    /// katalog kaydı (kategori, marka, birim) kullanılır; değilse dosyadaki bilgilerle eklenir ve sonda kataloğa
    /// eklemek sorulur. Liste açık değilse proje adıyla yeni liste açılır.
    /// </summary>
    private void ImportProjectOrder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "MYG Electrical sipariş listesi",
            Filter = $"MYG Electrical sipariş listesi (*{ProjectOrderImport.Extension})|*{ProjectOrderImport.Extension}|Tüm dosyalar (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != true)
            return;

        ProjectOrder order;
        try
        {
            order = ProjectOrderImport.Read(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Sipariş listesi okunamadı", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (order.Items.Count == 0)
        {
            MessageBox.Show(this, "Dosyada malzeme yok.", "Projeden malzeme listesi");
            return;
        }

        // Açık liste doluysa: üstüne mi eklensin, yeni liste mi?
        if (!string.IsNullOrWhiteSpace(_currentListPath) && _items.Count > 0)
        {
            var answer = MessageBox.Show(this,
                $"\"{order.ListName}\" projesinden {order.Items.Count} kalem gelecek.\n\n" +
                $"Evet: açık listeye ({CurrentListTitle.Text}) ekle (aynı ürünlerin miktarı toplanır)\n" +
                "Hayır: proje adıyla yeni liste aç\nİptal: vazgeç",
                "Projeden malzeme listesi", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel)
                return;
            if (answer == MessageBoxResult.No && !CreateList(UniqueListName(order.ListName)))
                return;
        }
        else if (string.IsNullOrWhiteSpace(_currentListPath) && !CreateList(UniqueListName(order.ListName)))
        {
            return;
        }

        var fromCatalog = 0;
        var newMaterials = new List<Material>();
        var missing = new List<string>();
        foreach (var item in order.Items)
        {
            var code = item.Code;
            var material = code.Length > 0
                ? _materials.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Model) &&
                    string.Equals(NormalizeModel(m.Model), NormalizeModel(code), StringComparison.OrdinalIgnoreCase))
                : null;
            if (material is not null)
            {
                fromCatalog++;
            }
            else
            {
                var knownBrand = _materials.Select(m => m.Brand)
                    .FirstOrDefault(b => !string.IsNullOrWhiteSpace(b) && SameCatalogText(b, item.Brand));
                var spec = item.IsMissingInfo
                    ? $"{item.Description} (bilgi eksik: {string.Join(", ", item.References)})".Trim()
                    : item.Description;
                material = new Material
                {
                    Category = item.Category.Length == 0 ? "Diğer" : item.Category,
                    Brand = knownBrand ?? item.Brand,
                    Model = code,
                    Specifications = spec,
                    Unit = item.Unit,
                };
                if (item.IsMissingInfo)
                    missing.AddRange(item.References);
                else if (code.Length > 0 || item.Description.Length > 0)
                    newMaterials.Add(material);
            }
            AddToList(material, item.Quantity, save: false);
        }
        SaveCurrentListSilently();

        var note = "";
        if (newMaterials.Count > 0)
        {
            var add = MessageBox.Show(this,
                $"{newMaterials.Count} ürün katalogda yok:\n" +
                string.Join("\n", newMaterials.Take(15).Select(m => $"  • {m.Brand} {m.Model} {m.Specifications}".TrimEnd())) +
                (newMaterials.Count > 15 ? "\n  …" : "") +
                "\n\nKataloğa eklensin mi? (Bir sonraki projede kendiliğinden eşleşir.)",
                "Katalogda olmayan ürünler", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (add == MessageBoxResult.Yes)
            {
                _materials.AddRange(newMaterials);
                _catalogDirty = true;
                if (SaveCatalogChecked())
                {
                    note = $" {newMaterials.Count} ürün kataloğa eklendi.";
                    CatalogGrid.ItemsSource = null;
                    CatalogGrid.ItemsSource = _materials;
                    CatalogCountText.Text = _materials.Count.ToString();
                    RefreshCatalogSelectors();
                }
                else
                {
                    foreach (var m in newMaterials)
                        _materials.Remove(m);
                }
            }
        }
        if (missing.Count > 0)
        {
            MessageBox.Show(this,
                $"{missing.Count} cihazın projede üretici/model bilgisi yok, listeye \"Bilgisi eksik\" olarak eklendi:\n" +
                string.Join(", ", missing.Take(40)) + (missing.Count > 40 ? " …" : "") +
                "\n\nSiparişten önce ürün kodlarını tamamlayın.",
                "Bilgisi eksik cihazlar", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        StatusText.Text = $"Projeden {order.Items.Count} kalem aktarıldı ({fromCatalog} katalogdan eşleşti).{note}";
        ShowPage("new");
    }

    /// <summary>Aynı adlı liste varsa "(2)", "(3)" eklenir.</summary>
    private string UniqueListName(string name)
    {
        var existing = _service.GetSavedRequestFiles().Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var candidate = name;
        for (var i = 2; existing.Contains(candidate); i++)
            candidate = $"{name} ({i})";
        return candidate;
    }

    private string? AskListName()
    {
        var dialog = new Window
        {
            Title = "Yeni Liste",
            Width = 430,
            Height = 205,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(17, 28, 48)),
            Foreground = Brushes.White
        };

        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock
        {
            Text = "Liste adı",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        });

        var input = new TextBox
        {
            Height = 36,
            Padding = new Thickness(9, 7, 9, 7),
            FontSize = 14,
            Background = new SolidColorBrush(Color.FromRgb(23, 36, 58)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 68, 95))
        };
        panel.Children.Add(input);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0)
        };
        var cancel = new Button { Content = "İptal", Width = 85, Height = 32, Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        var create = new Button { Content = "Liste Oluştur", Width = 115, Height = 32, IsDefault = true };
        create.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text))
            {
                MessageBox.Show(dialog, "Bir liste adı girin.", "Eksik bilgi");
                input.Focus();
                return;
            }
            dialog.DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(create);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        dialog.Loaded += (_, _) => input.Focus();

        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private void PreviousNav_Click(object sender, RoutedEventArgs e) => ShowPage("previous");
    private void CatalogNav_Click(object sender, RoutedEventArgs e) => ShowPage("catalog");

    /// <summary>Kategori/marka seçicilerinde filtresiz seçenek.</summary>
    private const string AllLabel = "Tümü";

    private static bool IsAll(string? value) => value is null || value == AllLabel;

    private void CategoryCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductCombo is null || CategoryCombo.SelectedItem is not string category)
            return;

        var brands = _materials
            .Where(m => IsAll(category) || m.Category == category)
            .Select(m => m.Brand).Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct().OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToList();
        brands.Insert(0, AllLabel);
        BrandCombo.ItemsSource = brands;
        BrandCombo.SelectedIndex = 0; // Tümü → ürünler hemen listelenir
    }

    private void BrandCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductCombo is null || BrandCombo.SelectedItem is not string brand)
            return;

        var category = CategoryCombo.SelectedItem as string;
        var products = _materials
            .Where(m => (IsAll(category) || m.Category == category) && (IsAll(brand) || m.Brand == brand))
            .OrderBy(m => m.Brand, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(m => m.Model, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(m => m.Specifications, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        ProductCombo.ItemsSource = products;
        ProductCombo.SelectedIndex = -1;
        ProductDescriptionText.Text = products.Count == 0
            ? "Bu seçimde ürün yok."
            : $"{products.Count} ürün. Model seçildiğinde açıklama ve birim burada görünür.";
    }

    private void ProductCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductCombo.SelectedItem is Material material)
            ProductDescriptionText.Text = $"Açıklama: {material.Specifications} {material.Description}    |    Birim: {material.Unit}";
    }

    private void AddItem_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentListPath))
        {
            MessageBox.Show("Önce yeni bir liste oluşturun.", "Liste seçilmedi");
            return;
        }

        if (ProductCombo.SelectedItem is not Material material)
        {
            MessageBox.Show("Önce bir malzeme seçin.");
            return;
        }

        if (!decimal.TryParse(QuantityTextBox.Text, out var quantity) || quantity <= 0)
        {
            MessageBox.Show("Miktar sıfırdan büyük bir sayı olmalı.");
            return;
        }

        AddToList(material, quantity);
        QuantityTextBox.Text = "1";
    }

    /// <summary>Listeye kalem ekler; aynı ürün zaten listedeyse miktarı artırır.</summary>
    private void AddToList(Material material, decimal quantity, bool save = true)
    {
        var existing = _items.FirstOrDefault(i =>
            SameCatalogText(i.Brand, material.Brand) &&
            SameCatalogText(i.Model, material.Model) &&
            // Ürün kodu olmayan kalemler (kablo vb.) açıklamasıyla ayırt edilir
            (!string.IsNullOrWhiteSpace(material.Model) || SameCatalogText(i.Specifications, material.Specifications)));

        if (existing is not null)
            existing.Quantity += quantity;
        else
            _items.Add(new RequestItem
            {
                Category = material.Category,
                Brand = material.Brand,
                Model = material.Model,
                Specifications = material.Specifications,
                Unit = material.Unit,
                Quantity = quantity
            });

        RequestGrid.Items.Refresh();
        UpdateCount();
        if (save)
            SaveCurrentListSilently();
    }

    // ================= Elle yeni ürün =================

    private static readonly string[] DefaultUnits = ["Adet", "Metre", "Takım", "Set", "Paket", "Kg", "Rulo", "Top"];

    private void ToggleManualEntry_Click(object sender, RoutedEventArgs e)
    {
        var show = ManualEntryPanel.Visibility != Visibility.Visible;
        ManualEntryPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ManualToggleButton.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (!show)
            return;

        static List<string> Distinct(IEnumerable<string> values) => values
            .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim())
            .GroupBy(v => v, StringComparer.CurrentCultureIgnoreCase).Select(g => g.First())
            .OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToList();

        ManualCategoryCombo.ItemsSource = Distinct(_materials.Select(m => m.Category));
        ManualBrandCombo.ItemsSource = Distinct(_materials.Select(m => m.Brand));
        ManualUnitCombo.ItemsSource = DefaultUnits
            .Concat(Distinct(_materials.Select(m => m.Unit)).Where(u => !DefaultUnits.Contains(u, StringComparer.CurrentCultureIgnoreCase)))
            .ToList();

        // Üstte kategori/marka seçiliyse hazır gelsin
        if (CategoryCombo.SelectedItem is string category && !IsAll(category) && string.IsNullOrWhiteSpace(ManualCategoryCombo.Text))
            ManualCategoryCombo.Text = category;
        if (BrandCombo.SelectedItem is string brand && !IsAll(brand) && string.IsNullOrWhiteSpace(ManualBrandCombo.Text))
            ManualBrandCombo.Text = brand;
        if (string.IsNullOrWhiteSpace(ManualUnitCombo.Text))
            ManualUnitCombo.Text = "Adet";

        Dispatcher.BeginInvoke(() => (string.IsNullOrWhiteSpace(ManualBrandCombo.Text) ? (Control)ManualBrandCombo : ManualModelBox).Focus(),
            DispatcherPriority.Input);
    }

    private void AddManualItem_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentListPath))
        {
            MessageBox.Show(this, "Önce yeni bir liste oluşturun veya kayıtlı bir listeyi açın.", "Liste seçilmedi");
            return;
        }

        var category = ManualCategoryCombo.Text.Trim();
        var brand = ManualBrandCombo.Text.Trim();
        var model = ManualModelBox.Text.Trim();
        var spec = ManualSpecBox.Text.Trim();
        var unit = string.IsNullOrWhiteSpace(ManualUnitCombo.Text) ? "Adet" : ManualUnitCombo.Text.Trim();

        if (model.Length == 0 && spec.Length == 0)
        {
            MessageBox.Show(this, "Ürün kodu ya da açıklamadan en az birini yazın.", "Eksik bilgi");
            ManualModelBox.Focus();
            return;
        }

        if (!decimal.TryParse(ManualQuantityBox.Text, out var quantity) || quantity <= 0)
        {
            MessageBox.Show(this, "Miktar sıfırdan büyük bir sayı olmalı.", "Miktar");
            ManualQuantityBox.Focus();
            return;
        }

        // Aynı markanın farklı yazımı katalogdakiyle birleşsin
        var knownBrand = _materials.Select(m => m.Brand)
            .FirstOrDefault(b => !string.IsNullOrWhiteSpace(b) && SameCatalogText(b, brand));
        if (knownBrand is not null)
            brand = knownBrand;
        var knownCategory = _materials.Select(m => m.Category)
            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && SameCatalogText(c, category));
        if (knownCategory is not null)
            category = knownCategory;

        var material = new Material
        {
            Category = category.Length == 0 ? "Diğer" : category,
            Brand = brand,
            Model = model,
            Specifications = spec,
            Description = "",
            Unit = unit
        };

        var note = "";
        if (ManualAddToCatalogCheck.IsChecked == true)
        {
            var existing = model.Length > 0
                ? _materials.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Model) &&
                    string.Equals(NormalizeModel(m.Model), NormalizeModel(model), StringComparison.OrdinalIgnoreCase))
                : _materials.FirstOrDefault(m => string.IsNullOrWhiteSpace(m.Model) &&
                    SameCatalogText(m.Brand, brand) && SameCatalogText(m.Specifications, spec));

            if (existing is not null)
            {
                material = existing; // katalogdaki kayıt kullanılır, kopyası eklenmez
                note = " (zaten katalogdaydı)";
            }
            else
            {
                try
                {
                    CatalogGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                    CatalogGrid.CommitEdit(DataGridEditingUnit.Row, true);
                    _materials.Add(material);
                    _catalogDirty = true;
                    if (SaveCatalogChecked())
                    {
                        note = " ve kataloğa eklendi";
                        // SaveCatalogChecked "Hayır" ile kataloğu yeniden yüklediyse ürün oraya girmemiştir
                        CatalogGrid.ItemsSource = null;
                        CatalogGrid.ItemsSource = _materials;
                        CatalogCountText.Text = _materials.Count.ToString();
                    }
                    else
                    {
                        _materials.Remove(material);
                        note = " (kataloğa eklenmedi)";
                    }
                }
                catch (Exception ex)
                {
                    _materials.Remove(material);
                    note = " (kataloğa eklenemedi: " + ex.Message + ")";
                }

                ManualCategoryCombo.ItemsSource = _materials.Select(m => m.Category).Where(v => !string.IsNullOrWhiteSpace(v))
                    .Distinct().OrderBy(v => v).ToList();
                ManualBrandCombo.ItemsSource = _materials.Select(m => m.Brand).Where(v => !string.IsNullOrWhiteSpace(v))
                    .Distinct().OrderBy(v => v).ToList();
                RefreshCatalogSelectorsKeepingSelection();
            }
        }

        try
        {
            AddToList(material, quantity);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Liste kaydedilemedi:\n" + ex.Message, "Kayıt hatası");
            return;
        }

        StatusText.Text = $"Listeye eklendi{note}: {$"{material.Brand} {material.Model} {material.Specifications}".Trim()} × {quantity:0.##} {material.Unit}";

        // Arka arkaya giriş için kategori, marka ve birim kalsın; diğerleri temizlensin
        ManualModelBox.Text = "";
        ManualSpecBox.Text = "";
        ManualQuantityBox.Text = "1";
        ManualCategoryCombo.Text = material.Category;
        ManualBrandCombo.Text = material.Brand;
        ManualUnitCombo.Text = material.Unit;
        ManualModelBox.Focus();
    }

    /// <summary>Elle girişte Enter = Listeye ekle (açık açılır liste varsa önce seçim yapılır).</summary>
    private void ManualEntryPanel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        if (ManualCategoryCombo.IsDropDownOpen || ManualBrandCombo.IsDropDownOpen || ManualUnitCombo.IsDropDownOpen)
            return;
        e.Handled = true;
        AddManualItem_Click(sender, e);
    }

    /// <summary>Kategori listesini yeniler ama kullanıcının üstte yaptığı seçimi korur.</summary>
    private void RefreshCatalogSelectorsKeepingSelection()
    {
        var category = CategoryCombo.SelectedItem as string;
        var brand = BrandCombo.SelectedItem as string;
        RefreshCatalogSelectors();
        if (category is null)
            return;
        CategoryCombo.SelectedItem = category;
        if (brand is not null)
            BrandCombo.SelectedItem = brand;
    }

    private void LoadTracking()
    {
        if (string.IsNullOrWhiteSpace(_currentListPath))
        {
            TrackingSummaryText.Text = "";
            return;
        }

        _tracking = OrderTrackingService.Load(_currentListPath);
        OrderTrackingService.Apply(_items, _tracking);
        UpdateTrackingSummary();
    }

    private void UpdateTrackingSummary()
    {
        TrackingSummaryText.Text = _items.Count == 0 || string.IsNullOrWhiteSpace(_currentListPath)
            ? ""
            : OrderTrackingService.Summarize(_items, _tracking).ToString();
        CollectionViewSource.GetDefaultView(_items).Refresh();
    }

    private void OnlyMissing_Changed(object sender, RoutedEventArgs e) =>
        CollectionViewSource.GetDefaultView(_items).Refresh();

    private void StatusBadge_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: RequestItem item } || string.IsNullOrWhiteSpace(_currentListPath))
            return;

        try
        {
            var key = OrderTrackingService.KeyOf(item);
            var old = OrderTrackingService.Load(_currentListPath).GetValueOrDefault(key) ?? new TrackingEntry();
            var next = (OrderStatus)(((int)item.Status + 1) % 3);
            var entry = new TrackingEntry
            {
                Status = next,
                Date = next == OrderStatus.Requested ? null : DateTime.Today,
                ReceivedQuantity = next == OrderStatus.Arrived ? item.Quantity : null,
                Note = old.Note
            };
            // Dosya diskten yeniden okunur; yalnız bu kalem değişir.
            _tracking = OrderTrackingService.Update(_currentListPath, [new(key, entry)]);
            OrderTrackingService.Apply(_items, _tracking);
            UpdateTrackingSummary();
            RequestGrid.Items.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Takip kaydı hatası");
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RequestItem item })
        {
            _items.Remove(item);
            UpdateCount();
            SaveCurrentListSilently();
        }
    }

    private void SaveRequest_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentListPath))
        {
            MessageBox.Show("Önce yeni bir liste oluşturun.");
            return;
        }

        try
        {
            SaveCurrentListSilently();
            StatusText.Text = "Liste kaydedildi: " + Path.GetFileName(_currentListPath);
            RefreshRequests();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Kayıt hatası");
        }
    }

    private void SaveCurrentListSilently()
    {
        if (string.IsNullOrWhiteSpace(_currentListPath))
            return;

        var name = Path.GetFileNameWithoutExtension(_currentListPath);
        _service.SaveRequest(new RequestDocument
        {
            Name = name,
            CreatedAt = _currentListCreatedAt,
            Items = new ObservableCollection<RequestItem>(_items)
        }, _currentListPath);
        _currentListWriteUtc = File.GetLastWriteTimeUtc(_currentListPath);

        StatusText.Text = "Değişiklikler Excel listesine kaydedildi.";
        RefreshRequests();
        LoadTracking();
    }

    private void UpdateCount()
    {
        if (RequestCountText is not null)
            RequestCountText.Text = _items.Count == 0 ? "Henüz malzeme eklenmedi" : $"{_items.Count} malzeme satırı";
    }

    private void RefreshRequests_Click(object sender, RoutedEventArgs e) => RefreshRequests();

    private void RefreshRequests()
    {
        var files = _service.GetSavedRequestFiles();
        var signature = string.Join("|", files.Select(f => f + File.GetLastWriteTimeUtc(f).Ticks));
        if (signature == _requestsSignature)
            return;
        _requestsSignature = signature;
        var savedRequests = files.Select(path => new SavedRequest(path)).ToList();

        if (PreviousList is not null)
            PreviousList.ItemsSource = savedRequests;

        if (SidebarSavedLists is not null)
            SidebarSavedLists.ItemsSource = savedRequests;

        if (TotalRequestsText is not null)
            TotalRequestsText.Text = files.Count.ToString();

        if (LastCreatedNameText is not null && LastCreatedDateText is not null)
        {
            if (files.Count > 0)
            {
                var latestPath = files[0];
                LastCreatedNameText.Text = Path.GetFileNameWithoutExtension(latestPath);
                LastCreatedDateText.Text = File.GetLastWriteTime(latestPath).ToString("dd.MM.yyyy HH:mm");
                LastCreatedCard.ToolTip = latestPath;
            }
            else
            {
                LastCreatedNameText.Text = "—";
                LastCreatedDateText.Text = "Henüz liste kaydı yok";
                LastCreatedCard.ToolTip = null;
            }
        }
    }

    private void PreviousList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PreviousList.SelectedItem is SavedRequest request)
            OpenSavedRequest(request);
    }

    private void SidebarSavedLists_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SidebarSavedLists.SelectedItem is SavedRequest request)
            OpenSavedRequest(request);
    }

    private void OpenSavedRequest(SavedRequest request)
    {
        try
        {
            _items.Clear();
            foreach (var item in _service.LoadRequest(request.Path))
                _items.Add(item);

            _currentListPath = request.Path;
            _currentListWriteUtc = File.GetLastWriteTimeUtc(request.Path);
            _currentListCreatedAt = _service.ReadRequestDate(request.Path) ?? File.GetLastWriteTime(request.Path);
            RequestNameTextBox.Text = request.Name;
            CurrentListTitle.Text = request.Name;
            StatusText.Text = "Açıldı: " + request.Name;
            UpdateCount();
            LoadTracking();
            ShowPage("new");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Liste açılamadı");
        }
    }

    private void CatalogGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not DataGrid grid)
            return;

        // First scroll the DataGrid itself. When it reaches its boundary (or its
        // rows do not overflow), forward the wheel to the page ScrollViewer.
        var gridScrollViewer = FindVisualChild<ScrollViewer>(grid);
        if (gridScrollViewer is not null &&
            ((e.Delta < 0 && gridScrollViewer.VerticalOffset < gridScrollViewer.ScrollableHeight) ||
             (e.Delta > 0 && gridScrollViewer.VerticalOffset > 0)))
        {
            gridScrollViewer.ScrollToVerticalOffset(
                gridScrollViewer.VerticalOffset - e.Delta / 3.0);
            e.Handled = true;
            return;
        }

        if (MainContentScrollViewer is not null)
        {
            MainContentScrollViewer.ScrollToVerticalOffset(
                MainContentScrollViewer.VerticalOffset - e.Delta / 3.0);
            e.Handled = true;
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T target)
                return target;

            var nested = FindVisualChild<T>(child);
            if (nested is not null)
                return nested;
        }

        return null;
    }

    private void AddCatalogItem_Click(object sender, RoutedEventArgs e)
    {
        var material = new Material
        {
            Category = "",
            Brand = "",
            Model = "",
            Specifications = "",
            Description = "",
            Unit = "Adet"
        };
        _materials.Add(material);
        _catalogDirty = true;
        CatalogGrid.ItemsSource = null;
        CatalogGrid.ItemsSource = _materials;
        CatalogGrid.SelectedItem = material;
        CatalogGrid.ScrollIntoView(material);
        CatalogGrid.BeginEdit();
        CatalogCountText.Text = _materials.Count.ToString();
    }

    private void DeleteCatalogItem_Click(object sender, RoutedEventArgs e)
    {
        var selectedMaterials = CatalogGrid.SelectedItems
            .OfType<Material>()
            .Distinct()
            .ToList();

        if (selectedMaterials.Count == 0)
        {
            MessageBox.Show("Silmek için bir veya daha fazla ürün seçin.\n\n" +
                "Bir aralık seçmek için Shift, tek tek ürün seçmek veya seçimi değiştirmek için Ctrl tuşunu kullanabilirsiniz.",
                "Ürün seçilmedi", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var preview = string.Join("\n", selectedMaterials.Take(8)
            .Select(m => $"• {m.Brand} {m.Model}".Trim()));
        if (selectedMaterials.Count > 8)
            preview += $"\n… ve {selectedMaterials.Count - 8} ürün daha";

        if (MessageBox.Show(
            $"Seçili {selectedMaterials.Count} ürün katalogdan silinsin mi?\n\n{preview}",
            "Seçili Ürünleri Sil", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        foreach (var material in selectedMaterials)
            _materials.Remove(material);
        _catalogDirty = true;

        CatalogGrid.ItemsSource = null;
        CatalogGrid.ItemsSource = _materials;
        CatalogCountText.Text = _materials.Count.ToString();
        RefreshCatalogSelectors();

        try
        {
            if (!SaveCatalogChecked())
                return;
            MessageBox.Show($"{selectedMaterials.Count} ürün silindi.", "Katalog güncellendi",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Katalog kaydedilemedi:\n" + ex.Message,
                "Kayıt hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportCatalogPdf_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Malzeme listesi PDF dosyalarını seçin (birden fazla seçilebilir)",
            Filter = "PDF dosyaları (*.pdf)|*.pdf",
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            CatalogGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            CatalogGrid.CommitEdit(DataGridEditingUnit.Row, true);

            var importer = new PdfCatalogImportService();
            var extracted = new List<Material>();
            var unreadable = new List<string>();
            foreach (var file in dialog.FileNames)
            {
                var items = importer.ReadMaterials(file);
                if (items.Count == 0)
                    unreadable.Add(Path.GetFileName(file));
                extracted.AddRange(items);
            }

            if (extracted.Count == 0)
            {
                MessageBox.Show(this,
                    "PDF içinde okunabilir malzeme satırı bulunamadı. PDF taranmış görüntü olabilir veya tablo biçimi desteklenmiyor. Metin seçilebilen bir PDF ile tekrar deneyin.",
                    "PDF okunamadı", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int added = 0, updated = 0, same = 0;
            foreach (var incoming in extracted)
            {
                // Aynı markanın farklı yazılışı (SCHNEİDER / Schneider) tek markada toplansın
                var knownBrand = _materials.Select(m => m.Brand)
                    .FirstOrDefault(b => !string.IsNullOrWhiteSpace(b) && SameCatalogText(b, incoming.Brand));
                if (knownBrand is not null)
                    incoming.Brand = knownBrand;

                // Ürün kodu varsa koda göre, yoksa marka + açıklamaya göre eşleştir
                var existing = !string.IsNullOrWhiteSpace(incoming.Model)
                    ? _materials.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Model) &&
                        string.Equals(NormalizeModel(m.Model), NormalizeModel(incoming.Model), StringComparison.OrdinalIgnoreCase))
                    : _materials.FirstOrDefault(m => string.IsNullOrWhiteSpace(m.Model) &&
                        SameCatalogText(m.Brand, incoming.Brand) &&
                        (SameCatalogText(m.Specifications, incoming.Specifications) ||
                         SameCatalogText(m.Description, incoming.Specifications)));

                if (existing is null)
                {
                    _materials.Add(incoming);
                    added++;
                    continue;
                }

                // Mevcut kategori ve elle yazılmış açıklama korunur; boş alanlar PDF'ten doldurulur
                var changed = false;
                if (!string.IsNullOrWhiteSpace(incoming.Brand) && existing.Brand != incoming.Brand) { existing.Brand = incoming.Brand; changed = true; }
                // Açıklama yalnızca daha ayrıntılıysa değişir (ör. "YAY BASKILI GRİ KLEMENS" → "2.5mm YAY BASKILI GRİ KLEMENS");
                // böylece iki PDF'teki farklı yazımlar her içe aktarmada birbirini ezip durmaz.
                if (!string.IsNullOrWhiteSpace(incoming.Specifications) &&
                    (string.IsNullOrWhiteSpace(existing.Specifications) ||
                     (!SameCatalogText(existing.Specifications, incoming.Specifications) &&
                      NormalizeHeader(incoming.Specifications).Contains(NormalizeHeader(existing.Specifications), StringComparison.Ordinal))))
                {
                    existing.Specifications = incoming.Specifications;
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Category)) { existing.Category = incoming.Category; changed = true; }
                if (string.IsNullOrWhiteSpace(existing.Unit)) { existing.Unit = incoming.Unit; changed = true; }
                if (changed) updated++; else same++;
            }

            _catalogDirty = true;
            if (!SaveCatalogChecked())
                return;
            CatalogGrid.ItemsSource = null;
            CatalogGrid.ItemsSource = _materials;
            CatalogCountText.Text = _materials.Count.ToString();
            RefreshCatalogSelectors();

            var message = $"Okunan PDF: {dialog.FileNames.Length}  ·  okunan satır: {extracted.Count}\n\n" +
                $"Yeni ürün: {added}\nGüncellenen: {updated}\nZaten katalogda (değişiklik yok): {same}\n" +
                $"Katalogdaki toplam ürün: {_materials.Count}";
            if (unreadable.Count > 0)
                message += "\n\nOkunamayan: " + string.Join(", ", unreadable);
            MessageBox.Show(this, message, "PDF içe aktarma tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "PDF içe aktarılırken hata oluştu:\n" + ex.Message,
                "PDF içe aktarma hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string NormalizeModel(string model) =>
        string.Join("", model.Trim().Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    private void ExportCatalogExcel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CatalogGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            CatalogGrid.CommitEdit(DataGridEditingUnit.Row, true);

            var dialog = new SaveFileDialog
            {
                Title = "Kataloğu Excel olarak dışa aktar",
                Filter = "Excel çalışma kitabı (*.xlsx)|*.xlsx",
                FileName = $"MalzemeKatalogu_{DateTime.Now:yyyyMMdd}.xlsx",
                DefaultExt = ".xlsx",
                AddExtension = true,
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(this) != true)
                return;

            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Katalog");
            string[] headers = ["Kategori", "Marka", "Ürün Kodu", "Teknik Özellikler", "Açıklama", "Birim"];
            for (var col = 1; col <= headers.Length; col++)
            {
                var cell = sheet.Cell(1, col);
                cell.Value = headers[col - 1];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B2A4B");
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }

            for (var i = 0; i < _materials.Count; i++)
            {
                var material = _materials[i];
                var row = i + 2;
                sheet.Cell(row, 1).Value = material.Category;
                sheet.Cell(row, 2).Value = material.Brand;
                sheet.Cell(row, 3).Value = material.Model;
                sheet.Cell(row, 4).Value = material.Specifications;
                sheet.Cell(row, 5).Value = material.Description;
                sheet.Cell(row, 6).Value = material.Unit;
            }

            sheet.SheetView.FreezeRows(1);
            sheet.RangeUsed()?.SetAutoFilter();
            sheet.Columns().AdjustToContents();
            sheet.Column(4).Width = Math.Min(Math.Max(sheet.Column(4).Width, 24), 55);
            sheet.Column(5).Width = Math.Min(Math.Max(sheet.Column(5).Width, 20), 45);
            sheet.Columns().Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            workbook.SaveAs(dialog.FileName);

            MessageBox.Show($"Katalog Excel'e aktarıldı.\n{dialog.FileName}",
                "Dışa aktarma tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Katalog Excel'e aktarılamadı:\n" + ex.Message,
                "Dışa aktarma hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportCatalogExcel_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Düzenlenmiş katalog Excel dosyasını seçin",
            Filter = "Excel çalışma kitabı (*.xlsx)|*.xlsx",
            Multiselect = false,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            CatalogGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            CatalogGrid.CommitEdit(DataGridEditingUnit.Row, true);

            using var workbook = new XLWorkbook(dialog.FileName);
            var sheet = workbook.Worksheets.FirstOrDefault();
            if (sheet is null || sheet.LastRowUsed() is null)
            {
                MessageBox.Show("Excel dosyasında okunabilir bir katalog tablosu bulunamadı.",
                    "İçe aktarma", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var lastHeaderColumn = sheet.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
            for (var col = 1; col <= lastHeaderColumn; col++)
            {
                var header = NormalizeHeader(sheet.Cell(1, col).GetString());
                if (!string.IsNullOrWhiteSpace(header) && !headerMap.ContainsKey(header))
                    headerMap[header] = col;
            }

            int FindColumn(params string[] aliases)
            {
                foreach (var alias in aliases)
                    if (headerMap.TryGetValue(NormalizeHeader(alias), out var column))
                        return column;
                return 0;
            }

            var categoryCol = FindColumn("Kategori", "Category");
            var brandCol = FindColumn("Marka", "Brand");
            var modelCol = FindColumn("Ürün Kodu", "Urun Kodu", "Model", "Product Code", "ProductCode");
            var specsCol = FindColumn("Teknik Özellikler", "Teknik Ozellikler", "Specifications", "Özellikler");
            var descriptionCol = FindColumn("Açıklama", "Aciklama", "Description");
            var unitCol = FindColumn("Birim", "Unit");

            if (modelCol == 0)
            {
                MessageBox.Show("Excel başlıklarında 'Ürün Kodu' veya 'Model' sütunu bulunamadı. Dışa aktarılan şablonu kullan.",
                    "Geçersiz katalog dosyası", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var incomingMaterials = new List<Material>();
            for (var row = 2; row <= sheet.LastRowUsed()!.RowNumber(); row++)
            {
                string Read(int column) => column == 0 ? string.Empty : sheet.Cell(row, column).GetString().Trim();

                var incoming = new Material
                {
                    Category = Read(categoryCol),
                    Brand = Read(brandCol),
                    Model = Read(modelCol),
                    Specifications = Read(specsCol),
                    Description = Read(descriptionCol),
                    Unit = string.IsNullOrWhiteSpace(Read(unitCol)) ? "Adet" : Read(unitCol)
                };

                if (string.IsNullOrWhiteSpace(incoming.Category) &&
                    string.IsNullOrWhiteSpace(incoming.Brand) &&
                    string.IsNullOrWhiteSpace(incoming.Model) &&
                    string.IsNullOrWhiteSpace(incoming.Specifications) &&
                    string.IsNullOrWhiteSpace(incoming.Description))
                    continue;

                incomingMaterials.Add(incoming);
            }

            if (incomingMaterials.Count == 0)
            {
                MessageBox.Show("Excel dosyasında içe aktarılacak ürün satırı bulunamadı.",
                    "İçe aktarma", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var added = 0;
            var updated = 0;
            var noCodeAdded = 0;

            // Aynı Excel dosyası tekrar içe aktarıldığında kodsuz satırların
            // tekrar eklenmesini önlemek için her mevcut kayıt en fazla bir kez eşleşsin.
            var matchedWithoutCode = new HashSet<Material>();

            foreach (var incoming in incomingMaterials)
            {
                Material? existing = null;

                if (!string.IsNullOrWhiteSpace(incoming.Model))
                {
                    existing = _materials.FirstOrDefault(m =>
                        !string.IsNullOrWhiteSpace(m.Model) &&
                        string.Equals(NormalizeModel(m.Model), NormalizeModel(incoming.Model),
                            StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    // Ürün kodu yoksa kategori + marka + teknik özellik + açıklama + birim
                    // üzerinden eşleştir. Böylece dışa aktarılıp hiç değiştirilmemiş
                    // kodsuz ürünler yeniden eklenmez.
                    existing = _materials.FirstOrDefault(m =>
                        string.IsNullOrWhiteSpace(m.Model) &&
                        !matchedWithoutCode.Contains(m) &&
                        !string.IsNullOrWhiteSpace(m.Description) &&
                        SameCatalogText(m.Description, incoming.Description));

                    if (existing is not null)
                        matchedWithoutCode.Add(existing);
                }

                if (existing is not null)
                {
                    existing.Category = incoming.Category;
                    existing.Brand = incoming.Brand;
                    existing.Model = incoming.Model;
                    existing.Specifications = incoming.Specifications;
                    existing.Description = incoming.Description;
                    existing.Unit = incoming.Unit;
                    updated++;
                }
                else
                {
                    _materials.Add(incoming);
                    added++;
                    if (string.IsNullOrWhiteSpace(incoming.Model))
                        noCodeAdded++;
                }
            }

            _catalogDirty = true;
            if (!SaveCatalogChecked())
                return;
            CatalogGrid.ItemsSource = null;
            CatalogGrid.ItemsSource = _materials;
            CatalogCountText.Text = _materials.Count.ToString();
            RefreshCatalogSelectors();

            MessageBox.Show(
                $"Excel içe aktarma tamamlandı.\n\nGüncellenen ürün: {updated}\nYeni eklenen ürün: {added}\n" +
                $"Ürün kodu olmayan yeni kayıt: {noCodeAdded}\nKatalog toplamı: {_materials.Count}",
                "Katalog içe aktarma", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Excel katalog içe aktarılırken hata oluştu:\n" + ex.Message,
                "İçe aktarma hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static bool SameCatalogText(string? left, string? right) =>
        string.Equals(
            string.Join(" ", (left ?? string.Empty).Trim().ToUpperInvariant()
                .Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G')
                .Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            string.Join(" ", (right ?? string.Empty).Trim().ToUpperInvariant()
                .Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G')
                .Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            StringComparison.OrdinalIgnoreCase);

    private static string NormalizeHeader(string value) =>
        string.Join(" ", value.Trim().ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S')
            .Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private void SaveCatalog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CatalogGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            CatalogGrid.CommitEdit(DataGridEditingUnit.Row, true);

            foreach (var material in _materials)
            {
                material.Category = material.Category?.Trim() ?? "";
                material.Brand = material.Brand?.Trim() ?? "";
                material.Model = material.Model?.Trim() ?? "";
                material.Specifications = material.Specifications?.Trim() ?? "";
                material.Description = material.Description?.Trim() ?? "";
                material.Unit = string.IsNullOrWhiteSpace(material.Unit) ? "Adet" : material.Unit.Trim();
            }

            if (!SaveCatalogChecked())
                return;
            CatalogCountText.Text = _materials.Count.ToString();
            RefreshCatalogSelectors();
            MessageBox.Show("Katalog kaydedildi.", "Malzeme Kataloğu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Katalog kaydedilemedi");
        }
    }

    private void RefreshCatalogSelectors()
    {
        var categories = _materials.Select(m => m.Category)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct().OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToList();
        categories.Insert(0, AllLabel);
        CategoryCombo.ItemsSource = categories;
        CategoryCombo.SelectedIndex = 0; // Tümü / Tümü: bütün katalog listelenir
    }

    private string? ChooseCurrentListPath()
    {
        if (string.IsNullOrWhiteSpace(_currentListPath) || !File.Exists(_currentListPath))
        {
            MessageBox.Show(this, "Önce bir liste oluşturun veya kayıtlı listelerden birini açın.", "Liste seçilmedi");
            return null;
        }

        SaveCurrentListSilently();
        return _currentListPath;
    }

    private void ExportExcel_Click(object sender, RoutedEventArgs e)
    {
        var sourcePath = ChooseCurrentListPath();
        if (sourcePath is null)
            return;

        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Excel dosyasının kopyalanacağı klasörü seçin",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var destination = Path.Combine(dialog.FolderName, Path.GetFileName(sourcePath));
            if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Seçilen klasör zaten listenin bulunduğu klasör.", "Excel Çıkar");
                return;
            }

            File.Copy(sourcePath, destination, true);
            StatusText.Text = "Excel dosyası kopyalandı: " + destination;
            MessageBox.Show(this, $"Excel dosyası kopyalandı:\n{destination}", "Excel Çıkar");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Excel dosyası kopyalanamadı:\n" + ex.Message, "Excel Çıkar");
        }
    }

    private void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        var sourcePath = ChooseCurrentListPath();
        if (sourcePath is null)
            return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "PDF olarak kaydet",
            Filter = "PDF dosyası (*.pdf)|*.pdf",
            FileName = Path.GetFileNameWithoutExtension(sourcePath) + ".pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            // Excel kuruluysa bugünkü yol (Excel'in kendi PDF çıktısı); yoksa ya da hata verirse yerleşik yazıcı.
            var viaExcel = TryExportPdfWithExcel(sourcePath, dialog.FileName);
            if (!viaExcel)
            {
                var request = new RequestDocument
                {
                    Name = Path.GetFileNameWithoutExtension(sourcePath),
                    CreatedAt = _service.ReadRequestDate(sourcePath) ?? File.GetLastWriteTime(sourcePath)
                };
                foreach (var item in _service.LoadRequest(sourcePath))
                    request.Items.Add(item);
                PdfFormWriter.Write(dialog.FileName, request, _service.LoadCompany(), _service.LogoPath);
            }

            StatusText.Text = "PDF oluşturuldu: " + dialog.FileName;
            MessageBox.Show(this, $"PDF oluşturuldu:\n{dialog.FileName}", "PDF Çıkar");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "PDF oluşturulamadı:\n" + ex.Message, "PDF Çıkar");
        }
    }

    /// <summary>Excel varsa PDF'i onunla üretir. Excel yoksa ya da hata verirse false döner.</summary>
    private static bool TryExportPdfWithExcel(string sourcePath, string pdfPath)
    {
        object? excelApp = null;
        object? workbooks = null;
        object? workbook = null;
        try
        {
            var excelType = Type.GetTypeFromProgID("Excel.Application");
            if (excelType is null)
                return false;

            excelApp = Activator.CreateInstance(excelType);
            if (excelApp is null)
                return false;
            excelApp.GetType().InvokeMember("Visible", System.Reflection.BindingFlags.SetProperty, null, excelApp, new object[] { false });
            excelApp.GetType().InvokeMember("DisplayAlerts", System.Reflection.BindingFlags.SetProperty, null, excelApp, new object[] { false });

            workbooks = excelApp.GetType().InvokeMember("Workbooks", System.Reflection.BindingFlags.GetProperty, null, excelApp, null);
            workbook = workbooks!.GetType().InvokeMember("Open", System.Reflection.BindingFlags.InvokeMethod, null, workbooks, new object[] { sourcePath });
            workbook!.GetType().InvokeMember("ExportAsFixedFormat", System.Reflection.BindingFlags.InvokeMethod, null, workbook,
                new object[] { 0, pdfPath });

            workbook.GetType().InvokeMember("Close", System.Reflection.BindingFlags.InvokeMethod, null, workbook, new object[] { false });
            excelApp.GetType().InvokeMember("Quit", System.Reflection.BindingFlags.InvokeMethod, null, excelApp, null);
            return true;
        }
        catch
        {
            try { workbook?.GetType().InvokeMember("Close", System.Reflection.BindingFlags.InvokeMethod, null, workbook, new object[] { false }); } catch { }
            try { excelApp?.GetType().InvokeMember("Quit", System.Reflection.BindingFlags.InvokeMethod, null, excelApp, null); } catch { }
            return false;
        }
        finally
        {
            if (workbook is not null && System.Runtime.InteropServices.Marshal.IsComObject(workbook))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(workbook);
            if (workbooks is not null && System.Runtime.InteropServices.Marshal.IsComObject(workbooks))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(workbooks);
            if (excelApp is not null && System.Runtime.InteropServices.Marshal.IsComObject(excelApp))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(excelApp);
        }
    }

    // ================= Ayarlar =================

    private void SettingsNav_Click(object sender, RoutedEventArgs e) => ShowPage("settings");

    private void DataFolderText_Click(object sender, MouseButtonEventArgs e) => ShowPage("settings");

    private void LoadSettingsPage()
    {
        SettingsFolderText.Text = _service.Root;

        var company = _service.LoadCompany();
        FormTitleBox.Text = company.FormTitle;
        CompanyNameBox.Text = company.CompanyName;
        AddressBox.Text = company.Address;
        TaxOfficeBox.Text = company.TaxOffice;
        TaxNumberBox.Text = company.TaxNumber;
        ContactBox.Text = company.Contact;

        LoadLogoPreview();
        VersionText.Text = $"MyG Sipariş Form v{_updates.CurrentVersion} · MYG TECH" +
            (_updates.IsInstalled ? "" : "  (geliştirme derlemesi)");
    }

    private void LoadLogoPreview()
    {
        LogoPreview.Source = null;
        var logo = _service.LogoPath;
        if (logo is not null)
        {
            try
            {
                // Dosyayı kilitlememek için belleğe alarak yükle (bulut eşitleme/değiştirme engellenmesin)
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.UriSource = new Uri(logo);
                image.EndInit();
                image.Freeze();
                LogoPreview.Source = image;
            }
            catch
            {
                // Bozuk görsel: "Logo yok" gösterilir.
            }
        }

        NoLogoText.Visibility = LogoPreview.Source is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChooseLogo_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Form logosunu seçin",
            Filter = "Görsel (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            _service.SetLogo(dialog.FileName);
            LoadLogoPreview();
            StatusText.Text = "Form logosu güncellendi.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Logo kaydedilemedi:\n" + ex.Message, "Form logosu");
        }
    }

    private void RemoveLogo_Click(object sender, RoutedEventArgs e)
    {
        if (_service.LogoPath is null)
            return;
        if (MessageBox.Show(this, "Form logosu ortak klasörden kaldırılsın mı? Diğer bilgisayarlarda da kalkar.",
                "Form logosu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _service.RemoveLogo();
            LoadLogoPreview();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Logo kaldırılamadı:\n" + ex.Message, "Form logosu");
        }
    }

    private void SaveCompany_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _service.SaveCompany(new CompanyProfile
            {
                FormTitle = FormTitleBox.Text.Trim(),
                CompanyName = CompanyNameBox.Text.Trim(),
                Address = AddressBox.Text.Trim(),
                TaxOffice = TaxOfficeBox.Text.Trim(),
                TaxNumber = TaxNumberBox.Text.Trim(),
                Contact = ContactBox.Text.Trim()
            });
            StatusText.Text = "Firma bilgileri kaydedildi.";
            MessageBox.Show(this, "Firma bilgileri kaydedildi. Bundan sonra kaydedilen listelerde kullanılır.",
                "Firma bilgileri", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Firma bilgileri kaydedilemedi:\n" + ex.Message, "Firma bilgileri");
        }
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{_service.Root}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Klasör açılamadı");
        }
    }

    private void ChangeDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Yeni ortak veri klasörünü seçin (bulut klasörü önerilir)",
            Multiselect = false,
            InitialDirectory = Directory.GetParent(_service.Root)?.FullName ?? ""
        };
        if (dialog.ShowDialog(this) != true)
            return;

        var target = Path.GetFullPath(dialog.FolderName);
        if (string.Equals(target.TrimEnd('\\'), _service.Root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var hasData = DataService.LooksLikeDataFolder(target);
            var copy = false;
            if (!hasData)
            {
                var answer = MessageBox.Show(this,
                    "Seçilen klasör boş.\n\nMevcut katalog, listeler, logo ve firma bilgileri bu klasöre kopyalansın mı?\n" +
                    "(Hayır derseniz başlangıç kataloğuyla boş başlanır.)",
                    "Klasörü değiştir", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Cancel)
                    return;
                copy = answer == MessageBoxResult.Yes;
            }
            else if (MessageBox.Show(this,
                         "Seçilen klasörde zaten veri var; o klasördeki katalog ve listeler kullanılacak.\nDevam edilsin mi?",
                         "Klasörü değiştir", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            var oldRoot = _service.Root;
            var next = new DataService(target);
            if (copy)
                next.ImportFrom(oldRoot, overwriteCatalog: true);

            _service = next;
            _settings.DataFolder = next.Root;
            _settings.Save();
            CloseCurrentList();
            LoadDataFolder();
            LoadSettingsPage();
            StatusText.Text = "Ortak klasör değiştirildi: " + next.Root;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Klasör değiştirilemedi:\n" + ex.Message, "Klasörü değiştir",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportLegacy_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Eski programın (catalog.xml ve Listeler) bulunduğu klasörü seçin",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;

        if (!DataService.LooksLikeDataFolder(dialog.FolderName))
        {
            MessageBox.Show(this, "Bu klasörde catalog.xml ya da Listeler klasörü bulunamadı.", "Eski veriler");
            return;
        }

        var overwrite = File.Exists(Path.Combine(dialog.FolderName, DataService.CatalogFileName)) &&
            MessageBox.Show(this,
                "Eski katalog, ortak klasördeki kataloğun yerine geçsin mi?\n\n" +
                "Evet: Katalog eskisiyle değiştirilir.\nHayır: Katalog korunur; sadece listeler, logo ve firma bilgisi aktarılır.",
                "Eski veriler", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        try
        {
            var report = _service.ImportFrom(dialog.FolderName, overwrite);
            LoadDataFolder();
            LoadSettingsPage();
            MessageBox.Show(this, report, "Eski veriler aktarıldı", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Aktarma başarısız:\n" + ex.Message, "Eski veriler",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CloseCurrentList()
    {
        _currentListPath = null;
        _items.Clear();
        RequestNameTextBox.Text = "";
        CurrentListTitle.Text = "Liste düzenleme";
        _tracking = [];
        UpdateCount();
        UpdateTrackingSummary();
    }

    // ================= Güncelleme =================

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Açılışta sessizce denetle; indirildiyse başlıkta buton çıkar.
        var (ready, _) = await _updates.CheckAndDownloadAsync();
        if (ready)
            ShowUpdateReady();
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        UpdateStatusText.Text = "Denetleniyor…";
        var (ready, message) = await _updates.CheckAndDownloadAsync();
        UpdateStatusText.Text = message;
        if (ready)
            ShowUpdateReady();
    }

    private void ShowUpdateReady()
    {
        UpdateReadyButton.Content = $"v{_updates.PendingVersion} hazır · Yeniden başlat";
        UpdateReadyButton.Visibility = Visibility.Visible;
    }

    private void UpdateReady_Click(object sender, RoutedEventArgs e)
    {
        if (CatalogHasPendingEdits &&
            MessageBox.Show(this, "Katalogda kaydedilmemiş değişiklikler var. Güncelleme için program kapanınca bunlar kaybolur.\n\nYine de yeniden başlatılsın mı?",
                "Kaydedilmemiş değişiklik", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            SaveCurrentListSilently();
        }
        catch
        {
            // Liste kaydı başarısız olsa da güncelleme sürsün; liste zaten her değişiklikte kaydediliyor.
        }

        _updates.ApplyAndRestart();
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (CatalogHasPendingEdits &&
            MessageBox.Show(this, "Katalogda kaydedilmemiş değişiklikler var. Kaydetmeden çıkılsın mı?",
                "Kaydedilmemiş değişiklik", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }

        _syncTimer.Stop();
        _updates.ApplyOnExit();
    }

    private sealed class SavedRequest(string path)
    {
        public string Path { get; } = path;
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
        public string ModifiedText => File.GetLastWriteTime(Path).ToString("dd.MM.yyyy HH:mm");
        public override string ToString() => Name + " • " + ModifiedText;
    }
}
