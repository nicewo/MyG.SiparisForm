using MyG.SiparisForm.Models;
using MyG.SiparisForm.Services;

namespace MyG.SiparisForm.Tests;

public class OrderTrackingServiceTests
{
    private static RequestItem Item(string brand, string model, string desc = "") =>
        new() { Brand = brand, Model = model, Specifications = desc, Quantity = 3 };

    private static string ListPath(TempFolder tmp) => Path.Combine(tmp.Path, "Liste1.xlsx");

    private static KeyValuePair<string, TrackingEntry> Change(RequestItem i, OrderStatus s) =>
        new(OrderTrackingService.KeyOf(i), new TrackingEntry { Status = s, Date = new DateTime(2026, 1, 2) });

    [Fact]
    public void Load_MissingFile_AllRequested()
    {
        using var tmp = new TempFolder();
        var map = OrderTrackingService.Load(ListPath(tmp));
        Assert.Empty(map);
        Assert.Equal(OrderStatus.Requested, OrderTrackingService.Get(map, Item("A", "1")).Status);
    }

    [Fact]
    public void Update_Then_Load_RoundTrips()
    {
        using var tmp = new TempFolder();
        var path = ListPath(tmp);
        var a = Item("Siemens", "6ES7", "PLC");
        OrderTrackingService.Update(path, [new(OrderTrackingService.KeyOf(a), new TrackingEntry
            { Status = OrderStatus.Arrived, Date = new DateTime(2026, 3, 4), ReceivedQuantity = 2.5m, Note = "kısmi" })]);

        var e = OrderTrackingService.Load(path)[OrderTrackingService.KeyOf(a)];
        Assert.Equal(OrderStatus.Arrived, e.Status);
        Assert.Equal(2.5m, e.ReceivedQuantity);
        Assert.Equal("kısmi", e.Note);
        Assert.True(File.Exists(Path.Combine(tmp.Path, "Liste1.takip.json")));
    }

    [Fact]
    public void Key_IgnoresCaseAndWhitespace()
    {
        Assert.Equal(OrderTrackingService.KeyOf(Item("Siemens", "6ES7", "PLC")),
                     OrderTrackingService.KeyOf(Item(" siemens ", "6es7", "plc ")));
    }

    [Fact]
    public void Update_DoesNotOverwriteOtherComputersChanges()
    {
        using var tmp = new TempFolder();
        var path = ListPath(tmp);
        var a = Item("A", "1");
        var b = Item("B", "2");

        // Bu bilgisayar a'yı biliyor; başka bilgisayar b'yi diske yazdı.
        OrderTrackingService.Update(path, [Change(b, OrderStatus.Ordered)]);
        OrderTrackingService.Update(path, [Change(a, OrderStatus.Arrived)]);

        var map = OrderTrackingService.Load(path);
        Assert.Equal(OrderStatus.Arrived, OrderTrackingService.Get(map, a).Status);
        Assert.Equal(OrderStatus.Ordered, OrderTrackingService.Get(map, b).Status);
    }

    [Fact]
    public void Load_CorruptJson_TreatedAsEmpty_AndNextSaveRepairs()
    {
        using var tmp = new TempFolder();
        var path = ListPath(tmp);
        File.WriteAllText(OrderTrackingService.TrackingPath(path), "{ bozuk json ::");
        Assert.Empty(OrderTrackingService.Load(path));

        var a = Item("A", "1");
        OrderTrackingService.Update(path, [Change(a, OrderStatus.Ordered)]);
        Assert.Equal(OrderStatus.Ordered, OrderTrackingService.Get(OrderTrackingService.Load(path), a).Status);
    }

    [Fact]
    public void Update_BackToRequested_RemovesEntry()
    {
        using var tmp = new TempFolder();
        var path = ListPath(tmp);
        var a = Item("A", "1");
        OrderTrackingService.Update(path, [Change(a, OrderStatus.Ordered)]);
        OrderTrackingService.Update(path, [new(OrderTrackingService.KeyOf(a), new TrackingEntry())]);
        Assert.Empty(OrderTrackingService.Load(path));
    }

    [Fact]
    public void Summarize_CountsStatuses()
    {
        var items = new[] { Item("A", "1"), Item("B", "2"), Item("C", "3"), Item("D", "4") };
        var map = new Dictionary<string, TrackingEntry>
        {
            [OrderTrackingService.KeyOf(items[0])] = new() { Status = OrderStatus.Arrived },
            [OrderTrackingService.KeyOf(items[1])] = new() { Status = OrderStatus.Ordered },
        };
        var s = OrderTrackingService.Summarize(items, map);
        Assert.Equal("4 kalem: 1 geldi, 1 siparişte, 2 bekliyor", s.ToString());
    }

    [Fact]
    public void MoveAndDelete_FollowList()
    {
        using var tmp = new TempFolder();
        var oldPath = ListPath(tmp);
        var newPath = Path.Combine(tmp.Path, "Yeni.xlsx");
        OrderTrackingService.Update(oldPath, [Change(Item("A", "1"), OrderStatus.Ordered)]);

        OrderTrackingService.Move(oldPath, newPath);
        Assert.False(File.Exists(OrderTrackingService.TrackingPath(oldPath)));
        Assert.True(File.Exists(OrderTrackingService.TrackingPath(newPath)));

        OrderTrackingService.Delete(newPath);
        Assert.False(File.Exists(OrderTrackingService.TrackingPath(newPath)));
    }

    [Fact]
    public void GetSavedRequestFiles_IgnoresTrackingFiles()
    {
        using var tmp = new TempFolder();
        var service = new DataService(tmp.Path);
        var req = new RequestDocument { Name = "L" };
        req.Items.Add(Item("A", "1"));
        var path = service.SaveRequest(req);
        OrderTrackingService.Update(path, [Change(Item("A", "1"), OrderStatus.Ordered)]);
        Assert.Single(service.GetSavedRequestFiles());
    }
}
