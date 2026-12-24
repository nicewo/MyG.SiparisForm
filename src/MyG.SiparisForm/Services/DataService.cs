using ClosedXML.Excel;
using MyG.SiparisForm.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Serialization;
using Path = System.IO.Path;

namespace MyG.SiparisForm.Services;

/// <summary>
/// Ortak veri klasörü (bulut klasörü olabilir) üzerindeki tüm dosya işlemleri:
/// catalog.xml, Listeler\*.xlsx, firma.json ve logo.(png|jpg).
/// Yazmalar önce geçici dosyaya yapılıp sonra yerine taşınır; bulut eşitleme yarım dosya görmez.
/// </summary>
public sealed class DataService
{
    public const string CatalogFileName = "catalog.xml";
    public const string RequestsFolderName = "Listeler";
    public const string CompanyFileName = "firma.json";
    private const string LogoBaseName = "logo";
    private static readonly string[] LogoExtensions = [".png", ".jpg", ".jpeg"];
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string TemplateCatalogPath => Path.Combine(AppContext.BaseDirectory, "Data", CatalogFileName);

    public string Root { get; }
    public string CatalogPath => Path.Combine(Root, CatalogFileName);
    public string RequestsPath => Path.Combine(Root, RequestsFolderName);
    public string CompanyPath => Path.Combine(Root, CompanyFileName);

    /// <summary>Klasördeki form logosu; yoksa null.</summary>
    public string? LogoPath => LogoExtensions
        .Select(ext => Path.Combine(Root, LogoBaseName + ext))
        .FirstOrDefault(File.Exists);

    public DataService(string root)
    {
        Root = Path.GetFullPath(root);
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(RequestsPath);
        if (!File.Exists(CatalogPath))
            WriteCatalog(CatalogPath, new MaterialCatalog { Materials = ReadCatalog(TemplateCatalogPath) });
    }

    // ---------------- Katalog ----------------

    public List<Material> LoadCatalog() => ReadCatalog(CatalogPath);

    public DateTime CatalogLastWriteUtc => File.Exists(CatalogPath) ? File.GetLastWriteTimeUtc(CatalogPath) : DateTime.MinValue;

    private static List<Material> ReadCatalog(string path)
    {
        if (!File.Exists(path))
            return [];

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return ((MaterialCatalog?)new XmlSerializer(typeof(MaterialCatalog)).Deserialize(stream))?.Materials ?? [];
    }

    private static void WriteCatalog(string path, MaterialCatalog catalog) =>
        WriteAtomic(path, temp =>
        {
            using var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None);
            new XmlSerializer(typeof(MaterialCatalog)).Serialize(stream, catalog);
        });

    public void SaveCatalog(List<Material> materials) => WriteCatalog(CatalogPath, new MaterialCatalog { Materials = materials });

    // ---------------- Firma bilgileri ----------------

    public CompanyProfile LoadCompany()
    {
        try
        {
            if (File.Exists(CompanyPath))
                return JsonSerializer.Deserialize<CompanyProfile>(File.ReadAllText(CompanyPath)) ?? new CompanyProfile();
        }
        catch
        {
            // Okunamayan firma.json: boş profil gösterilir, kaydedilince düzelir.
        }

        return new CompanyProfile();
    }

    public void SaveCompany(CompanyProfile profile) =>
        WriteAtomic(CompanyPath, temp => File.WriteAllText(temp, JsonSerializer.Serialize(profile, JsonOptions)));

    // ---------------- Logo ----------------

    public void SetLogo(string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext == ".jpeg")
            ext = ".jpg";
        if (!LogoExtensions.Contains(ext))
            throw new InvalidOperationException("Logo PNG veya JPG olmalı.");

        var target = Path.Combine(Root, LogoBaseName + ext);
        if (string.Equals(Path.GetFullPath(sourcePath), target, StringComparison.OrdinalIgnoreCase))
            return;

        WriteAtomic(target, temp => File.Copy(sourcePath, temp, true));
        foreach (var other in LogoExtensions.Select(e => Path.Combine(Root, LogoBaseName + e)))
            if (!string.Equals(other, target, StringComparison.OrdinalIgnoreCase) && File.Exists(other))
                File.Delete(other);
    }

    public void RemoveLogo()
    {
        foreach (var path in LogoExtensions.Select(e => Path.Combine(Root, LogoBaseName + e)))
            if (File.Exists(path))
                File.Delete(path);
    }

    // ---------------- Aktarma ----------------

    /// <summary>Klasör bu uygulamanın verisini (katalog veya liste) içeriyor mu?</summary>
    public static bool LooksLikeDataFolder(string folder) =>
        File.Exists(Path.Combine(folder, CatalogFileName)) || Directory.Exists(Path.Combine(folder, RequestsFolderName));

    /// <summary>
    /// Başka bir klasördeki veriyi (eski DataMalzemeTalep exe klasörü ya da önceki ortak klasör) bu klasöre kopyalar.
    /// Var olan listelerin üzerine yazmaz. Katalog yalnızca overwriteCatalog true ise değiştirilir.
    /// </summary>
    public string ImportFrom(string sourceFolder, bool overwriteCatalog)
    {
        sourceFolder = Path.GetFullPath(sourceFolder);
        if (string.Equals(sourceFolder.TrimEnd('\\', '/'), Root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            return "Kaynak ve hedef klasör aynı.";

        var report = new List<string>();

        var sourceCatalog = Path.Combine(sourceFolder, CatalogFileName);
        if (File.Exists(sourceCatalog) && overwriteCatalog)
        {
            var materials = ReadCatalog(sourceCatalog);
            SaveCatalog(materials);
            report.Add($"Katalog: {materials.Count} ürün");
        }

        var sourceLists = Path.Combine(sourceFolder, RequestsFolderName);
        if (Directory.Exists(sourceLists))
        {
            int copied = 0, skipped = 0;
            foreach (var file in Directory.GetFiles(sourceLists, "*.xlsx"))
            {
                var target = Path.Combine(RequestsPath, Path.GetFileName(file));
                if (File.Exists(target)) { skipped++; continue; }
                File.Copy(file, target);
                File.SetLastWriteTime(target, File.GetLastWriteTime(file));
                copied++;
            }
            report.Add($"Liste: {copied} kopyalandı" + (skipped > 0 ? $", {skipped} zaten vardı" : ""));
        }

        if (LogoPath is null)
        {
            var sourceLogo = LogoExtensions.Select(e => Path.Combine(sourceFolder, LogoBaseName + e))
                .Concat([Path.Combine(sourceFolder, "Logo.png")])
                .FirstOrDefault(File.Exists);
            if (sourceLogo is not null)
            {
                SetLogo(sourceLogo);
                report.Add("Logo kopyalandı");
            }
        }

        if (LoadCompany().IsEmpty)
        {
            var sourceCompany = Path.Combine(sourceFolder, CompanyFileName);
            CompanyProfile? profile = null;
            if (File.Exists(sourceCompany))
                profile = new DataService(sourceFolder).LoadCompany();
            else if (Directory.Exists(sourceLists))
                profile = Directory.GetFiles(sourceLists, "*.xlsx")
                    .OrderByDescending(File.GetLastWriteTime)
                    .Select(TryReadCompanyFromForm)
                    .FirstOrDefault(p => p is not null && !p.IsEmpty);

            if (profile is not null && !profile.IsEmpty)
            {
                SaveCompany(profile);
                report.Add("Firma bilgileri alındı");
            }
        }

        return report.Count == 0 ? "Aktarılacak veri bulunamadı." : string.Join("\n", report);
    }

    /// <summary>Daha önce kaydedilmiş bir form Excel'inin başlığından firma bilgilerini okur.</summary>
    private static CompanyProfile? TryReadCompanyFromForm(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheet(1);
            if (!sheet.Cell("A12").GetString().Trim().Equals("SIRA NO", StringComparison.OrdinalIgnoreCase))
                return null;

            static string Strip(string value, params string[] prefixes)
            {
                value = value.Trim();
                foreach (var prefix in prefixes)
                    if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        return value[prefix.Length..].Trim();
                return value;
            }

            var title = sheet.Cell("A2").GetString().Trim();
            return new CompanyProfile
            {
                FormTitle = string.IsNullOrWhiteSpace(title) ? new CompanyProfile().FormTitle : title,
                CompanyName = sheet.Cell("B6").GetString().Trim(),
                Address = Strip(sheet.Cell("B7").GetString(), "ADRES:"),
                TaxOffice = Strip(sheet.Cell("B8").GetString(), "VERGİ DAİRESİ:", "VERGI DAIRESI:"),
                TaxNumber = Strip(sheet.Cell("B9").GetString(), "VERGİ NO:", "VERGI NO:"),
                Contact = sheet.Cell("B10").GetString().Trim()
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Önce geçici dosyaya yazar, sonra hedefin yerine taşır.</summary>
    internal static void WriteAtomic(string path, Action<string> write)
    {
        var temp = path + ".tmp";
        try
        {
            write(temp);
            File.Move(temp, path, overwrite: true);
        }
        catch (UnauthorizedAccessException ex)
        {
            TryDelete(temp);
            throw new IOException($"{Path.GetFileName(path)} yazılamadı. Dosya başka bir programda (ör. Excel) açık olabilir.", ex);
        }
        catch (IOException ex) when (File.Exists(temp))
        {
            TryDelete(temp);
            throw new IOException($"{Path.GetFileName(path)} yazılamadı. Dosya başka bir programda (ör. Excel) açık olabilir.", ex);
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }

    public List<string> GetSavedRequestFiles() =>
        Directory.GetFiles(RequestsPath, "*.xlsx")
            .Where(f => !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal)) // Excel kilit dosyaları
            .OrderByDescending(File.GetLastWriteTime).ToList();

    public string SaveRequest(RequestDocument request, string? existingPath = null)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var safeName = new string(request.Name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray()).Trim();
        if (safeName.Length == 0)
            safeName = "Malzeme_Listesi";

        var path = existingPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Path.Combine(RequestsPath, safeName + ".xlsx");
            if (File.Exists(path))
                throw new IOException("Bu isimde bir liste zaten var.");
        }

        int rowCount = Math.Max(request.Items.Count, 30);
        int lastRow = 12 + rowCount;   // 44 kalemde 56 eder

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Sayfa1");
        sheet.Style.Font.FontName = "Calibri";
        sheet.Style.Font.Bold = true;
        sheet.PageSetup.PaperSize = (XLPaperSize)9;
        sheet.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        sheet.PageSetup.Margins.Top = 0.35;
        sheet.PageSetup.Margins.Bottom = 0.35;
        sheet.PageSetup.Margins.Left = 0.25;
        sheet.PageSetup.Margins.Right = 0.25;
        sheet.PageSetup.PrintAreas.Clear();
        sheet.PageSetup.PrintAreas.Add($"A1:F{lastRow}");
        sheet.PageSetup.PagesWide = 1;
        sheet.PageSetup.PagesTall = 0;

        // Keep the original form's compact six-column proportions.
        sheet.Column("A").Width = 3.50;
        sheet.Column("B").Width = 14;
        sheet.Column("C").Width = 22.14;
        sheet.Column("D").Width = 36.86;
        sheet.Column("E").Width = 6.86;
        sheet.Column("F").Width = 8;

        sheet.Range("A2:F2").Merge();
        // Company logo in the upper-left area of the form.
        var company = LoadCompany();
        var logoPath = LogoPath;
        if (logoPath is not null)
        {
            sheet.AddPicture(logoPath)
                .MoveTo(sheet.Cell("A2"), 5, 5)
                .WithSize(105, 78);
        }

        sheet.Cell("A2").Value = string.IsNullOrWhiteSpace(company.FormTitle) ? new CompanyProfile().FormTitle : company.FormTitle;
        sheet.Cell("A2").Style.Font.FontName = "Times New Roman";
        sheet.Cell("A2").Style.Font.FontSize = 18;
        sheet.Cell("A2").Style.Font.Bold = true;
        sheet.Cell("A2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.Cell("A2").Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(2).Height = 25;

        sheet.Cell("C4").Value = "LİSTE ADI :";
        sheet.Cell("C4").Style.Font.FontName = "Times New Roman";
        sheet.Cell("C4").Style.Font.Bold = true;
        sheet.Cell("C4").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        sheet.Cell("D4").Value = request.Name;
        sheet.Cell("D4").Style.Font.FontName = "Times New Roman";
        sheet.Cell("D4").Style.Font.FontSize = 16;
        sheet.Cell("D4").Style.Font.Bold = true;
        sheet.Cell("D4").Style.Font.FontColor = XLColor.Red;
        sheet.Cell("D4").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.Range("D4:F4").Merge();
        sheet.Range("D4:F4").Style.Border.BottomBorder = XLBorderStyleValues.Thin;

        // Company details occupy the full B:D area; keep the date in E:F.
        foreach (var range in new[] { "B6:D6", "B7:D7", "B8:D8", "B9:D9", "B10:D10" })
            sheet.Range(range).Merge();

        static string Line(string label, string value) =>
            string.IsNullOrWhiteSpace(value) ? "" : label + value.Trim();
        sheet.Cell("B6").Value = company.CompanyName.Trim();
        sheet.Cell("B7").Value = Line("ADRES: ", company.Address);
        sheet.Cell("B8").Value = Line("VERGİ DAİRESİ: ", company.TaxOffice);
        sheet.Cell("B9").Value = Line("VERGİ NO: ", company.TaxNumber);
        sheet.Cell("B10").Value = company.Contact.Trim();
        foreach (var address in new[] { "B6", "B7", "B8", "B9", "B10" })
        {
            sheet.Cell(address).Style.Font.FontName = "Times New Roman";
            sheet.Cell(address).Style.Font.FontSize = 8;
            sheet.Cell(address).Style.Font.Bold = true;
            sheet.Cell(address).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Cell(address).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            sheet.Cell(address).Style.Alignment.WrapText = true;
        }
        sheet.Row(6).Height = 18;
        sheet.Row(7).Height = 30;
        sheet.Row(8).Height = 18;
        sheet.Row(9).Height = 18;
        sheet.Row(10).Height = 22;

        sheet.Range("E9:F9").Merge();
        sheet.Cell("E9").Value = "TARİH:";
        sheet.Cell("E9").Style.Fill.BackgroundColor = XLColor.FromArgb(0, 0, 0);
        sheet.Cell("E9").Style.Font.FontColor = XLColor.FromArgb(255, 255, 255);
        sheet.Cell("E9").Style.Font.Bold = true;
        sheet.Cell("E9").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.Cell("E9").Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Range("E10:F10").Merge();
        sheet.Cell("E10").Style.Fill.BackgroundColor = XLColor.FromArgb(0, 0, 0);
        sheet.Cell("E10").Style.Font.FontColor = XLColor.FromArgb(255, 255, 255);
        sheet.Cell("E10").Value = request.CreatedAt;
        sheet.Cell("E10").Style.DateFormat.Format = "dd.MM.yyyy";
        sheet.Cell("E10").Style.Font.Bold = true;
        sheet.Cell("E10").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        string[] headers = ["SIRA NO", "MARKA", "ÜRÜN KODU", "AÇIKLAMA", "MİKTAR", "BİRİM"];
        for (int col = 1; col <= headers.Length; col++)
        {
            var cell = sheet.Cell(12, col);
            cell.Value = headers[col - 1];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 10;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(200, 200, 200);
            cell.Style.Border.TopBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.RightBorder = XLBorderStyleValues.Thin;
        }
        sheet.Row(12).Height = 27;

        for (int i = 0; i < rowCount; i++)
        {
            int rowNumber = 13 + i;
            var row = sheet.Row(rowNumber);
            row.Height = 17;
            var item = i < request.Items.Count ? request.Items[i] : null;
            sheet.Cell(rowNumber, 1).Value = i + 1;

            if (item is not null)
            {
                sheet.Cell(rowNumber, 2).Value = item.Brand;
                sheet.Cell(rowNumber, 3).Value = item.Model;
                sheet.Cell(rowNumber, 4).Value = item.Specifications;
                sheet.Cell(rowNumber, 5).Value = item.Quantity;
                sheet.Cell(rowNumber, 6).Value = item.Unit;
            }

            int requiredLines = 1;
            for (int col = 1; col <= 6; col++)
            {
                var cell = sheet.Cell(rowNumber, col);
                cell.Style.Font.FontName = "Times New Roman";
                cell.Style.Font.FontSize = 9;
                cell.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.RightBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.TopBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                // All list data is aligned to the top-left as requested.
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

                // Reduce to 9 pt first; if text still exceeds the cell width, wrap to at most 2 lines.
                if (col == 2 || col == 3 || col == 4)
                {
                    var value = cell.GetString();
                    var maxCharsPerLine = col switch
                    {
                        2 => 18, // Brand
                        3 => 30, // Product code / model
                        _ => 52  // Description
                    };
                    int lines = Math.Max(1, (int)Math.Ceiling(value.Length / (double)maxCharsPerLine));
                    lines = Math.Min(2, lines);
                    if (lines > 1)
                    {
                        cell.Style.Alignment.WrapText = true;
                        requiredLines = Math.Max(requiredLines, lines);
                    }
                }
            }

            // Make rows tall enough for wrapped content, without changing single-line row heights.
            row.Height = requiredLines > 1 ? 30 : 17;
        }

        // Show normal Excel worksheet gridlines outside the explicitly bordered form.
        sheet.ShowGridLines = true;
        WriteAtomic(path, temp =>
        {
            using var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None);
            workbook.SaveAs(stream);
        });
        return path;
    }

    /// <summary>Formdaki TARİH hücresi (E10). Dosya her kayıtta yeniden yazıldığı için dosya tarihine güvenilmez.</summary>
    public DateTime? ReadRequestDate(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var workbook = new XLWorkbook(stream);
            var cell = workbook.Worksheet(1).Cell("E10");
            if (cell.DataType == XLDataType.DateTime)
                return cell.GetDateTime();
            return cell.TryGetValue<DateTime>(out var date) ? date : null;
        }
        catch
        {
            return null;
        }
    }

    public List<RequestItem> LoadRequest(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var list = new List<RequestItem>();

        // Support the supplied company form as well as older app-generated spreadsheets.
        if (sheet.Cell("A12").GetString().Trim().Equals("SIRA NO", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var row in sheet.RowsUsed().Where(r => r.RowNumber() >= 13))
            {
                var brand = row.Cell(2).GetString().Trim();
                var model = row.Cell(3).GetString().Trim();
                var description = row.Cell(4).GetString().Trim();
                var quantityText = row.Cell(5).GetString().Trim();
                var unit = row.Cell(6).GetString().Trim();
                if (string.IsNullOrWhiteSpace(brand) && string.IsNullOrWhiteSpace(model) &&
                    string.IsNullOrWhiteSpace(description) && string.IsNullOrWhiteSpace(quantityText) &&
                    string.IsNullOrWhiteSpace(unit))
                    continue;

                decimal.TryParse(quantityText, out var quantity);
                var parts = description.Split(" • ", 2, StringSplitOptions.None);
                list.Add(new RequestItem
                {
                    Category = parts.Length > 1 ? parts[0] : "",
                    Brand = brand,
                    Model = model,
                    Specifications = parts.Length > 1 ? parts[1] : description,
                    Quantity = quantity,
                    Unit = unit
                });
            }
        }
        else
        {
            foreach (var row in sheet.RowsUsed().Where(r => r.RowNumber() >= 6))
            {
                if (row.Cell(1).IsEmpty() && row.Cell(2).IsEmpty() && row.Cell(3).IsEmpty() &&
                    row.Cell(4).IsEmpty() && row.Cell(5).IsEmpty() && row.Cell(6).IsEmpty())
                    continue;

                list.Add(new RequestItem
                {
                    Category = row.Cell(1).GetString(),
                    Brand = row.Cell(2).GetString(),
                    Model = row.Cell(3).GetString(),
                    Specifications = row.Cell(4).GetString(),
                    Quantity = row.Cell(5).GetValue<decimal>(),
                    Unit = row.Cell(6).GetString()
                });
            }
        }

        return list;
    }
}
