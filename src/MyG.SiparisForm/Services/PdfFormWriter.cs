using System.IO;
using System.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using MyG.SiparisForm.Models;
using PdfSharp.Fonts;

namespace MyG.SiparisForm.Services;

/// <summary>
/// Talep formunu Excel kurulu olmadan PDF olarak üretir (PDFsharp/MigraDoc).
/// Düzen <see cref="DataService.SaveRequest"/> ile aynı formu izler.
/// </summary>
public static class PdfFormWriter
{
    private const string FontName = "Times New Roman";
    private const int MinRows = 30;

    // Sütun genişlikleri (cm): SIRA NO, MARKA, ÜRÜN KODU, AÇIKLAMA, MİKTAR, BİRİM — toplam 19.5
    private static readonly double[] ColumnWidths = [1.2, 2.8, 4.4, 7.6, 1.8, 1.7];
    private static readonly string[] Headers = ["SIRA NO", "MARKA", "ÜRÜN KODU", "AÇIKLAMA", "MİKTAR", "BİRİM"];

    private static readonly object FontLock = new();

    public static void Write(string pdfPath, RequestDocument request, CompanyProfile company, string? logoPath)
    {
        EnsureFontResolver();

        var document = Build(request, company, logoPath);
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();

        var directory = Path.GetDirectoryName(Path.GetFullPath(pdfPath));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        DataService.WriteAtomic(pdfPath, temp => renderer.PdfDocument.Save(temp));
    }

    private static void EnsureFontResolver()
    {
        lock (FontLock)
        {
            if (GlobalFontSettings.FontResolver is not WindowsFontResolver)
                GlobalFontSettings.FontResolver = new WindowsFontResolver();
        }
    }

    private static Document Build(RequestDocument request, CompanyProfile company, string? logoPath)
    {
        var document = new Document();
        document.Info.Title = request.Name;

        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = 9;

        var section = document.AddSection();
        var page = section.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = Orientation.Portrait;
        page.TopMargin = Unit.FromCentimeter(0.8);
        page.BottomMargin = Unit.FromCentimeter(1.2);
        page.LeftMargin = Unit.FromCentimeter(0.75);
        page.RightMargin = Unit.FromCentimeter(0.75);
        page.FooterDistance = Unit.FromCentimeter(0.5);

        AddHeader(section, request, company, logoPath);
        AddItemsTable(section, request);
        AddFooter(section);
        return document;
    }

    private static void AddHeader(Section section, RequestDocument request, CompanyProfile company, string? logoPath)
    {
        // Logo + başlık
        var top = section.AddTable();
        top.Borders.Visible = false;
        top.AddColumn(Unit.FromCentimeter(3.2));
        top.AddColumn(Unit.FromCentimeter(16.3));
        var topRow = top.AddRow();
        topRow.Height = Unit.FromCentimeter(2.2);
        topRow.VerticalAlignment = VerticalAlignment.Center;

        if (logoPath is not null && File.Exists(logoPath))
        {
            var image = topRow.Cells[0].AddImage(logoPath);
            image.LockAspectRatio = true;
            image.Width = Unit.FromCentimeter(2.8);
        }

        var title = topRow.Cells[1].AddParagraph(
            string.IsNullOrWhiteSpace(company.FormTitle) ? new CompanyProfile().FormTitle : company.FormTitle);
        title.Format.Font.Size = 18;
        title.Format.Font.Bold = true;
        title.Format.Alignment = ParagraphAlignment.Center;

        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(2);

        // LİSTE ADI
        var name = section.AddTable();
        name.Borders.Visible = false;
        name.AddColumn(Unit.FromCentimeter(8.4));
        name.AddColumn(Unit.FromCentimeter(11.1));
        var nameRow = name.AddRow();
        nameRow.VerticalAlignment = VerticalAlignment.Center;
        var label = nameRow.Cells[0].AddParagraph("LİSTE ADI :");
        label.Format.Font.Bold = true;
        label.Format.Font.Size = 11;
        label.Format.Alignment = ParagraphAlignment.Right;
        label.Format.RightIndent = Unit.FromPoint(4);
        var value = nameRow.Cells[1].AddParagraph(request.Name ?? "");
        value.Format.Font.Bold = true;
        value.Format.Font.Size = 16;
        value.Format.Font.Color = Colors.Red;
        value.Format.Alignment = ParagraphAlignment.Center;
        nameRow.Cells[1].Borders.Bottom.Width = 0.5;

        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);

        // Firma satırları + TARİH kutusu
        var info = section.AddTable();
        info.Borders.Visible = false;
        info.AddColumn(Unit.FromCentimeter(15.5));
        info.AddColumn(Unit.FromCentimeter(4.0));
        var infoRow = info.AddRow();
        infoRow.VerticalAlignment = VerticalAlignment.Top;

        static string Line(string label, string value) =>
            string.IsNullOrWhiteSpace(value) ? "" : label + value.Trim();
        string[] lines =
        [
            (company.CompanyName ?? "").Trim(),
            Line("ADRES: ", company.Address ?? ""),
            Line("VERGİ DAİRESİ: ", company.TaxOffice ?? ""),
            Line("VERGİ NO: ", company.TaxNumber ?? ""),
            (company.Contact ?? "").Trim()
        ];
        foreach (var line in lines.Where(l => l.Length > 0))
        {
            var p = infoRow.Cells[0].AddParagraph(line);
            p.Format.Font.Size = 8;
            p.Format.Font.Bold = true;
        }

        var dateCell = infoRow.Cells[1];
        dateCell.Shading.Color = Colors.Black;
        var dateLabel = dateCell.AddParagraph("TARİH:");
        dateLabel.Format.Font.Bold = true;
        dateLabel.Format.Font.Color = Colors.White;
        dateLabel.Format.Alignment = ParagraphAlignment.Center;
        var dateValue = dateCell.AddParagraph(request.CreatedAt.ToString("dd.MM.yyyy"));
        dateValue.Format.Font.Bold = true;
        dateValue.Format.Font.Color = Colors.White;
        dateValue.Format.Alignment = ParagraphAlignment.Center;
        dateValue.Format.SpaceBefore = Unit.FromPoint(4);
        dateValue.Format.SpaceAfter = Unit.FromPoint(2);

        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(6);
    }

    private static void AddItemsTable(Section section, RequestDocument request)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.Borders.Color = Colors.Black;
        table.Format.Font.Name = FontName;
        table.Rows.LeftIndent = 0;
        table.LeftPadding = Unit.FromPoint(2);
        table.RightPadding = Unit.FromPoint(2);
        table.TopPadding = Unit.FromPoint(1.5);
        table.BottomPadding = Unit.FromPoint(1.5);

        foreach (var width in ColumnWidths)
            table.AddColumn(Unit.FromCentimeter(width));

        var header = table.AddRow();
        header.HeadingFormat = true; // her sayfada tekrarlanır
        header.Height = Unit.FromCentimeter(0.95);
        header.VerticalAlignment = VerticalAlignment.Center;
        header.Shading.Color = new Color(200, 200, 200);
        for (int i = 0; i < Headers.Length; i++)
        {
            var p = header.Cells[i].AddParagraph(Headers[i]);
            p.Format.Font.Bold = true;
            p.Format.Font.Size = 8;
            p.Format.Alignment = ParagraphAlignment.Center;
        }

        var items = request.Items;
        int rowCount = Math.Max(items.Count, MinRows);
        for (int i = 0; i < rowCount; i++)
        {
            var row = table.AddRow();
            row.Height = Unit.FromCentimeter(0.6);
            row.HeightRule = RowHeightRule.AtLeast;
            row.VerticalAlignment = VerticalAlignment.Top;
            row.KeepWith = 0;

            string[] values = ["", "", "", "", "", ""];
            values[0] = (i + 1).ToString();
            if (i < items.Count)
            {
                var item = items[i];
                values[1] = item.Brand ?? "";
                values[2] = item.Model ?? "";
                values[3] = item.Specifications ?? "";
                values[4] = item.Quantity.ToString("0.##");
                values[5] = item.Unit ?? "";
            }

            for (int c = 0; c < values.Length; c++)
            {
                var p = row.Cells[c].AddParagraph(values[c]);
                p.Format.Font.Size = 9;
                p.Format.Alignment = ParagraphAlignment.Left;
            }
        }
    }

    private static void AddFooter(Section section)
    {
        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Center;
        footer.Format.Font.Size = 8;
        footer.AddText("Sayfa ");
        footer.AddPageField();
        footer.AddText(" / ");
        footer.AddNumPagesField();
    }

    /// <summary>Windows yazı tipleri klasöründen Times New Roman'ı yükler (PDFsharp 6 için gerekli).</summary>
    private sealed class WindowsFontResolver : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            var file = FileFor(isBold, isItalic);
            return FindFile(file) is null ? null : new FontResolverInfo(file);
        }

        public byte[]? GetFont(string faceName)
        {
            var path = FindFile(faceName)
                ?? throw new FileNotFoundException("Yazı tipi dosyası bulunamadı: " + faceName);
            return File.ReadAllBytes(path);
        }

        private static string FileFor(bool bold, bool italic) =>
            (bold, italic) switch
            {
                (true, true) => "timesbi.ttf",
                (true, false) => "timesbd.ttf",
                (false, true) => "timesi.ttf",
                _ => "times.ttf"
            };

        private static string? FindFile(string fileName)
        {
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")
            };
            foreach (var dir in dirs)
            {
                if (string.IsNullOrEmpty(dir)) continue;
                var path = Path.Combine(dir, fileName);
                if (File.Exists(path)) return path;
            }
            return null;
        }
    }
}
