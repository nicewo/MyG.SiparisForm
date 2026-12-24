using MyG.SiparisForm.Models;
using MyG.SiparisForm.Services;

namespace MyG.SiparisForm.Tests;

public class DataServiceTests
{
    [Fact]
    public void Catalog_SaveThenLoad_RoundTrips()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var materials = new List<Material>
        {
            new() { Id = "a1", Category = "Kontaktör", Brand = "Schneider", Model = "LC1D09", Specifications = "9A 24V", Unit = "Adet" },
            new() { Id = "a2", Category = "Kablo", Brand = "Hes", Model = "3x1.5", Unit = "Metre" },
        };

        service.SaveCatalog(materials);
        var loaded = new DataService(tmp.Path).LoadCatalog();

        Assert.Equal(2, loaded.Count);
        Assert.Equal("a1", loaded[0].Id);
        Assert.Equal("Schneider", loaded[0].Brand);
        Assert.Equal("9A 24V", loaded[0].Specifications);
        Assert.Equal("Metre", loaded[1].Unit);
    }

    [Fact]
    public void SaveRequest_LoadRequest_RoundTrips_WithDecimalQuantity()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var request = new RequestDocument { Name = "Test Listesi" };
        request.Items.Add(new RequestItem { Brand = "Siemens", Model = "6ES7", Specifications = "PLC modülü", Quantity = 2.5m, Unit = "Metre" });

        var path = service.SaveRequest(request);
        var items = service.LoadRequest(path);

        var item = Assert.Single(items);
        Assert.Equal("Siemens", item.Brand);
        Assert.Equal("6ES7", item.Model);
        Assert.Equal("PLC modülü", item.Specifications);
        Assert.Equal(2.5m, item.Quantity);
        Assert.Equal("Metre", item.Unit);
    }

    [Fact]
    public void SaveRequest_MoreThan30Items_AllKept()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var request = new RequestDocument { Name = "Uzun Liste" };
        for (int i = 1; i <= 45; i++)
            request.Items.Add(new RequestItem { Brand = "M" + i, Model = "K" + i, Specifications = "A" + i, Quantity = i, Unit = "Adet" });

        var items = service.LoadRequest(service.SaveRequest(request));

        Assert.Equal(45, items.Count);
        Assert.Equal("M45", items[44].Brand);
        Assert.Equal(45m, items[44].Quantity);
    }

    [Fact]
    public void SaveRequest_EmptyList_LoadsNoItems()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);

        var items = service.LoadRequest(service.SaveRequest(new RequestDocument { Name = "Bos" }));

        Assert.Empty(items);
    }

    [Fact]
    public void SaveRequest_SameNameTwice_Throws()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var request = new RequestDocument { Name = "Ayni" };

        service.SaveRequest(request);

        var ex = Assert.Throws<IOException>(() => service.SaveRequest(request));
        Assert.Contains("zaten var", ex.Message);
    }

    [Fact]
    public void SaveRequest_ExistingPath_Overwrites()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var request = new RequestDocument { Name = "Liste" };
        request.Items.Add(new RequestItem { Brand = "A", Quantity = 1 });
        var path = service.SaveRequest(request);

        request.Items.Add(new RequestItem { Brand = "B", Quantity = 2 });
        service.SaveRequest(request, path);

        Assert.Equal(2, service.LoadRequest(path).Count);
    }

    [Fact]
    public void SaveRequest_InvalidFileNameChars_AreReplaced()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);

        var path = service.SaveRequest(new RequestDocument { Name = "A/B:C" });

        Assert.True(File.Exists(path));
        Assert.Equal(service.RequestsPath, Path.GetDirectoryName(path));
    }

    [Fact]
    public void Company_SaveThenLoad_RoundTrips()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        Assert.True(service.LoadCompany().IsEmpty);

        service.SaveCompany(new CompanyProfile
        {
            FormTitle = "TALEP", CompanyName = "MYG TECH", Address = "Kütahya", TaxOffice = "Merkez", TaxNumber = "123", Contact = "0 555"
        });
        var loaded = new DataService(tmp.Path).LoadCompany();

        Assert.Equal("TALEP", loaded.FormTitle);
        Assert.Equal("MYG TECH", loaded.CompanyName);
        Assert.Equal("Kütahya", loaded.Address);
        Assert.Equal("Merkez", loaded.TaxOffice);
        Assert.Equal("123", loaded.TaxNumber);
        Assert.Equal("0 555", loaded.Contact);
        Assert.False(loaded.IsEmpty);
    }

    [Fact]
    public void Company_CorruptFile_ReturnsEmptyProfile()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        File.WriteAllText(service.CompanyPath, "{ bozuk");

        Assert.True(service.LoadCompany().IsEmpty);
    }

    [Fact]
    public void ImportFrom_DoesNotOverwriteExistingLists()
    {
        using var source = new TempFolder();
        using var target = new TempFolder();
        var src = new DataService(source.Path);
        var dst = new DataService(target.Path);

        var srcRequest = new RequestDocument { Name = "Ortak" };
        srcRequest.Items.Add(new RequestItem { Brand = "Kaynak", Quantity = 1 });
        src.SaveRequest(srcRequest);
        var newRequest = new RequestDocument { Name = "Yeni" };
        newRequest.Items.Add(new RequestItem { Brand = "YeniMarka", Quantity = 3 });
        src.SaveRequest(newRequest);

        var dstRequest = new RequestDocument { Name = "Ortak" };
        dstRequest.Items.Add(new RequestItem { Brand = "Hedef", Quantity = 7 });
        var existingPath = dst.SaveRequest(dstRequest);

        var report = dst.ImportFrom(source.Path, overwriteCatalog: false);

        Assert.Contains("1 kopyalandı", report);
        Assert.Contains("1 zaten vardı", report);
        Assert.Equal("Hedef", dst.LoadRequest(existingPath).Single().Brand);
        Assert.Equal(2, dst.GetSavedRequestFiles().Count);
    }

    [Fact]
    public void ImportFrom_Catalog_OnlyReplacedWhenRequested()
    {
        using var source = new TempFolder();
        using var target = new TempFolder();
        var src = new DataService(source.Path);
        src.SaveCatalog([new Material { Brand = "Kaynak" }]);
        var dst = new DataService(target.Path);
        dst.SaveCatalog([new Material { Brand = "Hedef" }]);

        dst.ImportFrom(source.Path, overwriteCatalog: false);
        Assert.Equal("Hedef", dst.LoadCatalog().Single().Brand);

        dst.ImportFrom(source.Path, overwriteCatalog: true);
        Assert.Equal("Kaynak", dst.LoadCatalog().Single().Brand);
    }

    [Fact]
    public void ImportFrom_CompanyOnlyWhenTargetEmpty()
    {
        using var source = new TempFolder();
        using var target = new TempFolder();
        new DataService(source.Path).SaveCompany(new CompanyProfile { CompanyName = "Kaynak AŞ" });
        var dst = new DataService(target.Path);
        dst.SaveCompany(new CompanyProfile { CompanyName = "Hedef AŞ" });

        dst.ImportFrom(source.Path, overwriteCatalog: false);

        Assert.Equal("Hedef AŞ", dst.LoadCompany().CompanyName);
    }

    [Fact]
    public void ImportFrom_SameFolder_IsRefused()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);

        Assert.Contains("aynı", service.ImportFrom(tmp.Path, true));
    }
}
