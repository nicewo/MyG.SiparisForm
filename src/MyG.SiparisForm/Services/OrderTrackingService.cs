using MyG.SiparisForm.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyG.SiparisForm.Services;

public enum OrderStatus
{
    /// <summary>İstendi (varsayılan; takip dosyasında kaydı olmayan kalemler).</summary>
    Requested = 0,
    Ordered = 1,
    Arrived = 2
}

public sealed class TrackingEntry
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public OrderStatus Status { get; set; } = OrderStatus.Requested;
    public DateTime? Date { get; set; }
    public decimal? ReceivedQuantity { get; set; }
    public string Note { get; set; } = "";
}

public readonly record struct TrackingSummary(int Total, int Arrived, int Ordered, int Waiting)
{
    public override string ToString() => $"{Total} kalem: {Arrived} geldi, {Ordered} siparişte, {Waiting} bekliyor";
}

/// <summary>
/// Kalem bazında sipariş takibi. Excel formuna dokunmaz; durumlar
/// <c>&lt;liste adı&gt;.takip.json</c> dosyasında tutulur. Kayıt öncesi dosya diskten yeniden
/// okunur ve yalnız değişen kalemler güncellenir (başka bilgisayarın değişikliği ezilmez).
/// </summary>
public static class OrderTrackingService
{
    public const string FileSuffix = ".takip.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string TrackingPath(string listPath) =>
        Path.Combine(Path.GetDirectoryName(listPath) ?? "", Path.GetFileNameWithoutExtension(listPath) + FileSuffix);

    public static string KeyOf(RequestItem item) => KeyOf(item.Brand, item.Model, item.Specifications);

    public static string KeyOf(string brand, string model, string description) =>
        string.Join("|", Norm(brand), Norm(model), Norm(description));

    private static string Norm(string? s) => (s ?? "").Trim().ToLowerInvariant();

    /// <summary>Takip dosyasını okur. Yok ya da bozuksa boş sözlük (hepsi İstendi) döner.</summary>
    public static Dictionary<string, TrackingEntry> Load(string listPath)
    {
        var result = new Dictionary<string, TrackingEntry>(StringComparer.Ordinal);
        try
        {
            var path = TrackingPath(listPath);
            if (!File.Exists(path))
                return result;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var data = JsonSerializer.Deserialize<Dictionary<string, TrackingEntry>>(stream);
            if (data is not null)
                foreach (var (k, v) in data)
                    if (v is not null)
                        result[k] = v;
        }
        catch
        {
            // Bozuk json: boş sayılır, bir sonraki kayıtta düzelir.
            result.Clear();
        }

        return result;
    }

    public static TrackingEntry Get(IReadOnlyDictionary<string, TrackingEntry> map, RequestItem item) =>
        map.TryGetValue(KeyOf(item), out var e) ? e : new TrackingEntry();

    /// <summary>Dosyayı diskten yeniden okuyup yalnız verilen kalemleri günceller; sonucu döndürür.</summary>
    public static Dictionary<string, TrackingEntry> Update(string listPath, IEnumerable<KeyValuePair<string, TrackingEntry>> changes)
    {
        var map = Load(listPath);
        foreach (var (key, entry) in changes)
        {
            if (entry.Status == OrderStatus.Requested && entry.Date is null && entry.ReceivedQuantity is null && string.IsNullOrEmpty(entry.Note))
                map.Remove(key); // varsayılan durum dosyada yer tutmaz
            else
                map[key] = entry;
        }

        var path = TrackingPath(listPath);
        if (map.Count == 0 && !File.Exists(path))
            return map;
        DataService.WriteAtomic(path, temp => File.WriteAllText(temp, JsonSerializer.Serialize(map, JsonOptions)));
        return map;
    }

    public static TrackingSummary Summarize(IEnumerable<RequestItem> items, IReadOnlyDictionary<string, TrackingEntry> map)
    {
        int total = 0, arrived = 0, ordered = 0, waiting = 0;
        foreach (var item in items)
        {
            total++;
            switch (Get(map, item).Status)
            {
                case OrderStatus.Arrived: arrived++; break;
                case OrderStatus.Ordered: ordered++; break;
                default: waiting++; break;
            }
        }

        return new TrackingSummary(total, arrived, ordered, waiting);
    }

    /// <summary>Durumu kalemlere uygular.</summary>
    public static void Apply(IEnumerable<RequestItem> items, IReadOnlyDictionary<string, TrackingEntry> map)
    {
        foreach (var item in items)
            item.Status = Get(map, item).Status;
    }

    /// <summary>Liste yeniden adlandırılınca takip dosyasını da taşır.</summary>
    public static void Move(string oldListPath, string newListPath)
    {
        var from = TrackingPath(oldListPath);
        var to = TrackingPath(newListPath);
        if (File.Exists(from) && !string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            File.Move(from, to, overwrite: true);
    }

    /// <summary>Liste silinince takip dosyasını da siler.</summary>
    public static void Delete(string listPath)
    {
        try { File.Delete(TrackingPath(listPath)); } catch { }
    }
}
