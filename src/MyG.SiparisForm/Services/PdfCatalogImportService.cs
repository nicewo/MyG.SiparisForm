using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using MyG.SiparisForm.Models;

namespace MyG.SiparisForm.Services;

public sealed class PdfCatalogImportService
{
    private sealed record PdfLine(double Y, List<Word> Words)
    {
        public string Text => string.Join(" ", Words.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
    }

    public List<Material> ReadMaterials(string pdfPath)
    {
        using var document = PdfDocument.Open(pdfPath);
        var results = new List<Material>();

        foreach (var page in document.GetPages())
        {
            var lines = BuildLines(page.GetWords());
            var headerIndex = lines.FindIndex(line =>
                Has(line.Text, "MARKA") && Has(line.Text, "AÇIKLAMA") &&
                Has(line.Text, "MİKTAR") && (Has(line.Text, "ÜRÜN") || Has(line.Text, "KODU")));

            if (headerIndex < 0)
                continue;

            var header = lines[headerIndex];
            var centers = new double?[]
            {
                HeaderCenter(header.Words, w => Has(w.Text, "MARKA")),
                HeaderCenter(header.Words, w => Has(w.Text, "ÜRÜN") || Has(w.Text, "KODU")),
                HeaderCenter(header.Words, w => Has(w.Text, "AÇIKLAMA")),
                HeaderCenter(header.Words, w => Has(w.Text, "MİKTAR")),
                HeaderCenter(header.Words, w => Has(w.Text, "BRİM") || Has(w.Text, "BİRİM"))
            };

            if (centers.Any(c => c is null))
                continue;

            var columns = BuildColumns(centers.Select(c => c!.Value).ToArray(), VerticalLines(page));
            var lineHeight = header.Words.Average(w => w.BoundingBox.Height);
            string[]? previous = null;
            var previousY = 0.0;

            for (var i = headerIndex + 1; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Y >= header.Y)
                    continue;

                var fields = new string[5];
                foreach (var word in line.Words)
                {
                    var x = (word.BoundingBox.Left + word.BoundingBox.Right) / 2;
                    // Sütunlar dışındaki kelimeler (SIRA NO, kenar notları) yok sayılır.
                    var index = Array.FindIndex(columns, c => x >= c.Left && x < c.Right);
                    if (index >= 0)
                        fields[index] = Join(fields[index], word.Text);
                }

                var brand = Clean(fields[0]);
                var model = Clean(fields[1]);
                var description = Clean(fields[2]);
                var quantityText = Clean(fields[3]);
                var unit = Clean(fields[4]);

                // Boş şablon satırları, sayfa numaraları
                if (string.IsNullOrWhiteSpace(brand) &&
                    string.IsNullOrWhiteSpace(model) &&
                    string.IsNullOrWhiteSpace(description))
                    continue;

                if (IsFooterOrNote(brand, model, description))
                    break;

                var hasQuantity = Regex.IsMatch(quantityText, @"\d") || !string.IsNullOrWhiteSpace(unit);
                if (!hasQuantity)
                {
                    // İki satıra kaydırılmış hücrenin ikinci satırı: bir önceki kaleme eklenir.
                    if (previous is not null && previousY - line.Y < lineHeight * 1.9)
                    {
                        previous[0] = Join(previous[0], brand);
                        previous[1] = Join(previous[1], model);
                        previous[2] = Join(previous[2], description);
                        results[^1] = ToMaterial(previous);
                        previousY = line.Y;
                    }
                    continue;
                }

                previous = [brand, model, description, unit];
                previousY = line.Y;
                results.Add(ToMaterial(previous));
            }
        }

        // Keep the first occurrence from the document; catalog merge logic decides
        // whether it updates an existing model or adds a new one.
        return results;
    }

    private static Material ToMaterial(string[] f)
    {
        var description = Clean(f[2]);
        return new Material
        {
            Category = InferCategory(description),
            Brand = Clean(f[0]),
            Model = Clean(f[1]),
            Specifications = description,
            Description = "",
            Unit = NormalizeUnit(f[3])
        };
    }

    private sealed record Column(double Left, double Right);

    /// <summary>Sayfadaki dikey çizgiler (Excel hücre kenarlıkları).</summary>
    private static List<double> VerticalLines(Page page)
    {
        var xs = new List<double>();
        foreach (var path in page.Paths)
            foreach (var sub in path)
            {
                var box = sub.GetBoundingRectangle();
                if (box.HasValue && box.Value.Width < 2 && box.Value.Height > 5)
                    xs.Add((box.Value.Left + box.Value.Right) / 2);
            }

        // Yakın çizgileri (çift kenarlık) tek konumda topla
        var merged = new List<double>();
        foreach (var x in xs.OrderBy(x => x))
            if (merged.Count == 0 || x - merged[^1] > 2)
                merged.Add(x);
        return merged;
    }

    /// <summary>
    /// Her başlık için sütun sınırları: tablo çizgisi varsa başlığın solundaki ve sağındaki en yakın çizgi,
    /// yoksa komşu başlık ortalarının orta noktası.
    /// </summary>
    private static Column[] BuildColumns(double[] centers, List<double> lines)
    {
        var columns = new Column[centers.Length];
        for (var i = 0; i < centers.Length; i++)
        {
            var leftFallback = i == 0
                ? centers[0] - (centers[1] - centers[0]) / 2
                : (centers[i - 1] + centers[i]) / 2;
            var rightFallback = i == centers.Length - 1
                ? centers[i] + (centers[i] - centers[i - 1]) / 2
                : (centers[i] + centers[i + 1]) / 2;

            var left = lines.Where(x => x < centers[i]).DefaultIfEmpty(double.NaN).Max();
            var right = lines.Where(x => x > centers[i]).DefaultIfEmpty(double.NaN).Min();

            // Çizgi, komşu başlığın ötesindeyse (kenarlıksız tablo) tahmine dön
            if (double.IsNaN(left) || (i > 0 && left < centers[i - 1])) left = leftFallback;
            if (double.IsNaN(right) || (i < centers.Length - 1 && right > centers[i + 1])) right = rightFallback;
            columns[i] = new Column(left, right);
        }

        return columns;
    }

    private static List<PdfLine> BuildLines(IEnumerable<Word> words)
    {
        var ordered = words
            .Where(w => !string.IsNullOrWhiteSpace(w.Text))
            .OrderByDescending(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) / 2)
            .ThenBy(w => w.BoundingBox.Left)
            .ToList();

        var lines = new List<PdfLine>();
        foreach (var word in ordered)
        {
            var y = (word.BoundingBox.Top + word.BoundingBox.Bottom) / 2;
            var line = lines.FirstOrDefault(candidate => Math.Abs(candidate.Y - y) <= 2.8);
            if (line is null)
                lines.Add(new PdfLine(y, [word]));
            else
                line.Words.Add(word);
        }

        return lines
            .Select(line => new PdfLine(line.Y, line.Words.OrderBy(w => w.BoundingBox.Left).ToList()))
            .OrderByDescending(line => line.Y)
            .ToList();
    }

    private static double? HeaderCenter(List<Word> words, Func<Word, bool> predicate)
    {
        var matches = words.Where(predicate).ToList();
        return matches.Count == 0
            ? null
            : matches.Average(w => (w.BoundingBox.Left + w.BoundingBox.Right) / 2);
    }

    private static string Join(string left, string right) =>
        string.IsNullOrWhiteSpace(left) ? right : left + " " + right;

    private static bool Has(string source, string value) =>
        Normalize(source).Contains(Normalize(value), StringComparison.Ordinal);

    private static string Normalize(string value) =>
        value.ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G')
            .Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C');

    private static string Clean(string? value) =>
        Regex.Replace((value ?? string.Empty).Replace("\u00A0", " "), @"\s+", " ").Trim().Trim('|', ':', ';');

    private static bool IsFooterOrNote(string brand, string model, string description)
    {
        var text = Normalize($"{brand} {model} {description}");
        return text.Contains("DATA OTOMASYON") ||
               text.Contains("VERGI DAIRESI") ||
               text.Contains("VERGI NO") ||
               text.Contains("MAIL") ||
               text.Contains("ADRES");
    }

    private static string NormalizeUnit(string unit)
    {
        var value = Normalize(unit).Trim().TrimEnd('.', ',');
        return value switch
        {
            "ADET" or "AD" => "Adet",
            "METRE" or "MT" or "M" => "Metre",
            "TAKIM" => "Takım",
            "SET" => "Set",
            "KG" or "KILO" => "Kg",
            _ => string.IsNullOrWhiteSpace(unit) ? "Adet" : unit.Trim()
        };
    }

    private static string InferCategory(string description)
    {
        var text = Normalize(description);
        if (ContainsAny(text, "KABLO KANALI", "BUAT", "PANO", "BARA", "RAY", "PABUC", "KELEPCE", "RAKOR", "SPIRAL")) return "Pano ve Mekanik";
        if (ContainsAny(text, "INVERTER", "SURUCU", "VFD", "FREKANS", "SOFT-STARTER", "SOFT STARTER", "SERVO")) return "Sürücüler ve Motor Kontrol";
        if (ContainsAny(text, "PLC", "CPU", "DIJITAL GIRIS", "ANALOG GIRIS", "HMI")) return "PLC ve Otomasyon";
        if (ContainsAny(text, "NYAF", "NYA", "TTR", "KABLO", "NYY", "H05", "H07")) return "Kablolar";
        if (ContainsAny(text, "POWER SUP", "GUC KAYNAG", "SMPS", "TRAFO")) return "Güç Kaynakları";
        if (ContainsAny(text, "ISI KONTROL", "SICAKLIK", "TERMOSTAT", "TERMOKUPL", "PT100", "ZAMAN ROLE")) return "Ölçüm ve Kontrol";
        if (ContainsAny(text, "KONTAKTOR", "MKS", "TMS", "OTOMAT", "KACAK AKIM", "SIGORTA", "MOTOR KORUMA")) return "Şalt Malzemeleri";
        if (ContainsAny(text, "BUTON", "ANAHTAR", "SINYAL LAMBA", "ACIL STOP", "ETIKET", "POTANSIYOMETRE")) return "Buton ve Sinyal";
        if (ContainsAny(text, "KLEMENS", "ROLE", "KONTAK")) return "Röle ve Klemens";
        if (ContainsAny(text, "SENSOR", "SWITCH", "SWICH", "SWIC", "PROXIMITY", "MAKARALI", "LIMIT")) return "Sensörler";
        if (ContainsAny(text, "HORTUM", "PNOMAT", "PNUMAT", "VALF", "SILINDIR")) return "Pnömatik";
        return "Diğer";
    }

    private static bool ContainsAny(string source, params string[] terms) =>
        terms.Any(term => source.Contains(Normalize(term), StringComparison.Ordinal));
}
