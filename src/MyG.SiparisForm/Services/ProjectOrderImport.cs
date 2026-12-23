using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyG.SiparisForm.Services;

/// <summary>MYG Electrical projesinden gelen sipariş kalemi.</summary>
public sealed record ProjectOrderItem(
    string Category, string Brand, string Model, string OrderNumber, string Description, decimal Quantity, string Unit, List<string> References)
{
    /// <summary>MYG Electrical'da üretici/model girilmemiş cihazlar bu kategoride gelir.</summary>
    public const string MissingCategory = "Bilgisi eksik";

    /// <summary>Siparişte kullanılacak ürün kodu: sipariş no, yoksa model.</summary>
    public string Code => !string.IsNullOrWhiteSpace(OrderNumber) ? OrderNumber.Trim() : Model.Trim();

    public bool IsMissingInfo => Category == MissingCategory;
}

/// <summary>MYG Electrical sipariş listesi (.mygsip): proje bilgisi ve kalemler.</summary>
public sealed record ProjectOrder(string Project, string Machine, string ProjectNumber, List<ProjectOrderItem> Items)
{
    /// <summary>Yeni liste adı: "Proje — Makine" (makine adı projeyle aynıysa yalnız proje).</summary>
    public string ListName
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(Machine) || string.Equals(Machine.Trim(), Project.Trim(), StringComparison.CurrentCultureIgnoreCase)
                ? Project.Trim()
                : $"{Project.Trim()} - {Machine.Trim()}";
            return name.Length == 0 ? "Proje malzeme listesi" : name;
        }
    }
}

/// <summary>
/// MYG Electrical'ın "Raporlar → Sipariş listesi" komutuyla ürettiği .mygsip dosyasını okur (biçim "myg-siparis/1").
/// Eksik alanlar boş kabul edilir; miktarı 0 ya da negatif kalemler atlanır.
/// </summary>
public static class ProjectOrderImport
{
    public const string Extension = ".mygsip";
    public const string FormatPrefix = "myg-siparis/";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed class FileModel
    {
        public string? Format { get; set; }
        public string? Project { get; set; }
        public string? Machine { get; set; }
        public string? ProjectNumber { get; set; }
        public List<ItemModel>? Items { get; set; }
    }

    private sealed class ItemModel
    {
        public string? Category { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? OrderNumber { get; set; }
        public string? Description { get; set; }
        public decimal Quantity { get; set; }
        public string? Unit { get; set; }
        public List<string>? References { get; set; }
    }

    public static ProjectOrder Read(string path) => Parse(File.ReadAllText(path));

    public static ProjectOrder Parse(string json)
    {
        FileModel? file;
        try
        {
            file = JsonSerializer.Deserialize<FileModel>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Dosya okunamadı (geçerli bir sipariş listesi değil): {ex.Message}", ex);
        }
        if (file?.Format is null || !file.Format.StartsWith(FormatPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Bu dosya MYG Electrical sipariş listesi değil (format: myg-siparis/1 bekleniyor).");
        }
        var items = (file.Items ?? [])
            .Where(i => i.Quantity > 0)
            .Select(i => new ProjectOrderItem(
                (i.Category ?? "").Trim(), (i.Brand ?? "").Trim(), (i.Model ?? "").Trim(), (i.OrderNumber ?? "").Trim(),
                (i.Description ?? "").Trim(), i.Quantity, string.IsNullOrWhiteSpace(i.Unit) ? "Adet" : i.Unit.Trim(), i.References ?? []))
            .ToList();
        return new ProjectOrder((file.Project ?? "").Trim(), (file.Machine ?? "").Trim(), (file.ProjectNumber ?? "").Trim(), items);
    }
}
