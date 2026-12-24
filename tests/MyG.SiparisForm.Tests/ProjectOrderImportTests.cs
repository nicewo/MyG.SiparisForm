using MyG.SiparisForm.Services;

namespace MyG.SiparisForm.Tests;

public class ProjectOrderImportTests
{
    private const string Valid = """
        {
          "format": "myg-siparis/1",
          "project": " Fırın Projesi ",
          "machine": "Hat 1",
          "projectNumber": "P-42",
          "items": [
            { "category": "Kontaktör", "brand": "Schneider", "model": "LC1D09", "orderNumber": "ON-1", "description": "9A", "quantity": 2.5, "unit": "Metre", "references": ["K1", "K2"] },
            { "category": "Bilgisi eksik", "quantity": 1 }
          ]
        }
        """;

    [Fact]
    public void Parse_ValidFile_ReadsAllFields()
    {
        var order = ProjectOrderImport.Parse(Valid);

        Assert.Equal("Fırın Projesi", order.Project);
        Assert.Equal("Hat 1", order.Machine);
        Assert.Equal("P-42", order.ProjectNumber);
        Assert.Equal("Fırın Projesi - Hat 1", order.ListName);
        Assert.Equal(2, order.Items.Count);

        var first = order.Items[0];
        Assert.Equal("Schneider", first.Brand);
        Assert.Equal("LC1D09", first.Model);
        Assert.Equal("ON-1", first.Code);
        Assert.Equal(2.5m, first.Quantity);
        Assert.Equal("Metre", first.Unit);
        Assert.Equal(["K1", "K2"], first.References);
        Assert.False(first.IsMissingInfo);
        Assert.True(order.Items[1].IsMissingInfo);
    }

    [Fact]
    public void Parse_MissingFields_BecomeEmptyAndDefaultUnit()
    {
        var order = ProjectOrderImport.Parse("""{ "format": "myg-siparis/1", "items": [ { "quantity": 3 } ] }""");

        var item = Assert.Single(order.Items);
        Assert.Equal("", item.Brand);
        Assert.Equal("", item.Model);
        Assert.Equal("Adet", item.Unit);
        Assert.Empty(item.References);
        Assert.Equal("Proje malzeme listesi", order.ListName);
    }

    [Fact]
    public void Parse_NoItemsProperty_GivesEmptyList()
    {
        Assert.Empty(ProjectOrderImport.Parse("""{ "format": "myg-siparis/1" }""").Items);
    }

    [Fact]
    public void Parse_ZeroAndNegativeQuantity_AreSkipped()
    {
        var order = ProjectOrderImport.Parse("""
            { "format": "myg-siparis/1", "items": [
              { "model": "A", "quantity": 0 },
              { "model": "B", "quantity": -2 },
              { "model": "C" },
              { "model": "D", "quantity": 1 } ] }
            """);

        Assert.Equal("D", Assert.Single(order.Items).Model);
    }

    [Fact]
    public void Code_FallsBackToModel_WhenNoOrderNumber()
    {
        var order = ProjectOrderImport.Parse("""{ "format": "myg-siparis/1", "items": [ { "model": " X1 ", "quantity": 1 } ] }""");

        Assert.Equal("X1", order.Items[0].Code);
    }

    [Fact]
    public void ListName_SameMachineAndProject_UsesProjectOnly()
    {
        var order = ProjectOrderImport.Parse("""{ "format": "myg-siparis/1", "project": "Kazan", "machine": "kazan" }""");

        Assert.Equal("Kazan", order.ListName);
    }

    [Theory]
    [InlineData("{ bozuk json")]
    [InlineData("")]
    [InlineData("[1,2,3]")]
    [InlineData("""{ "project": "x" }""")]
    [InlineData("""{ "format": "baska/1" }""")]
    [InlineData("null")]
    public void Parse_InvalidContent_ThrowsInvalidData(string json)
    {
        Assert.Throws<InvalidDataException>(() => ProjectOrderImport.Parse(json));
    }

    [Fact]
    public void Read_File_Works_AndCorruptFileThrows()
    {
        using var tmp = new TempFolder();
        var good = Path.Combine(tmp.Path, "a" + ProjectOrderImport.Extension);
        File.WriteAllText(good, Valid);
        Assert.Equal(2, ProjectOrderImport.Read(good).Items.Count);

        var bad = Path.Combine(tmp.Path, "b" + ProjectOrderImport.Extension);
        File.WriteAllBytes(bad, [0x00, 0xFF, 0x12, 0x80]);
        Assert.Throws<InvalidDataException>(() => ProjectOrderImport.Read(bad));
    }
}
