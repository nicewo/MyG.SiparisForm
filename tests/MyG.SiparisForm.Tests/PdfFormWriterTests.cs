using MyG.SiparisForm.Models;
using MyG.SiparisForm.Services;
using UglyToad.PdfPig;

namespace MyG.SiparisForm.Tests;

public class PdfFormWriterTests
{
    private static RequestDocument MakeRequest(int count)
    {
        var request = new RequestDocument { Name = "Şubat Listesi", CreatedAt = new DateTime(2026, 2, 3) };
        for (int i = 1; i <= count; i++)
        {
            request.Items.Add(new RequestItem
            {
                Brand = "Çağrı",
                Model = "ÜRÜN-" + i,
                Specifications = i == 1 ? "ğüşıöç İĞÜŞÖÇ açıklama " + new string('x', 120) : "Açıklama " + i,
                Quantity = i,
                Unit = "Adet"
            });
        }
        return request;
    }

    /// <summary>PdfPig kelime boşluklarını güvenilir vermediği için boşluksuz karşılaştırılır.</summary>
    private static string Flat(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    private static CompanyProfile Company() => new()
    {
        CompanyName = "Örnek Makina Ltd.",
        Address = "Kütahya",
        TaxOffice = "Merkez",
        TaxNumber = "1234567890",
        Contact = "info@example.com"
    };

    [Fact]
    public void Write_FiveItems_CreatesPdf()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "five.pdf");

        PdfFormWriter.Write(path, MakeRequest(5), Company(), null);

        Assert.True(File.Exists(path));
        using var pdf = PdfDocument.Open(path);
        Assert.True(pdf.NumberOfPages >= 1);
    }

    [Fact]
    public void Write_SeventyItems_SpansMultiplePages()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "seventy.pdf");

        PdfFormWriter.Write(path, MakeRequest(70), Company(), null);

        using var pdf = PdfDocument.Open(path);
        Assert.True(pdf.NumberOfPages > 1);
        // Tablo başlığı her sayfada tekrarlanır
        foreach (var page in pdf.GetPages())
            Assert.Contains("ÜRÜNKODU", Flat(page.Text));
    }

    [Fact]
    public void Write_TurkishText_IsFoundInPdf()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "tr.pdf");

        PdfFormWriter.Write(path, MakeRequest(5), Company(), null);

        using var pdf = PdfDocument.Open(path);
        var text = Flat(string.Join("\n", pdf.GetPages().Select(p => p.Text)));
        Assert.Contains("ŞubatListesi", text);
        Assert.Contains("LİSTEADI", text);
        Assert.Contains("ÖrnekMakina", text);
        Assert.Contains("ğüşıöç", text);
    }
}
