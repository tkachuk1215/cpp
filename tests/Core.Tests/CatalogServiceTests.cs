using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class CatalogServiceTests
{
    [Fact] // 1) інваріант: відмова і незмінний стан
    public void Receive_WithNegativeQuantity_Throws_AndKeepsState()
    {
        var store = new InMemoryCatalogStore();
        var service = new CatalogService(store);
        var p = service.Add("SKU-1", "Кабель", "м", 10);

        Assert.ThrowsAny<ArgumentException>(() => service.Receive(p.Id, -5));
        Assert.Equal(10, store.GetById(p.Id)!.Quantity);
    }

    [Fact] // 2) подія піднімається рівно один раз
    public void Add_RaisesChangedExactlyOnce()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        service.Add("SKU-2", "Гвинт", "шт", 7);

        Assert.Single(events);
        Assert.Equal(CatalogChangeKind.Added, events[0].Kind);
    }

    [Fact] // 3) бізнес-правило: DomainException і жодної події
    public void Issue_MoreThanStock_ThrowsDomainException_AndRaisesNoEvent()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var p = service.Add("SKU-3", "Болт", "шт", 5);
        var count = 0;
        service.Changed += (_, _) => count++;

        Assert.Throws<DomainException>(() => service.Issue(p.Id, 99));
        Assert.Equal(0, count);
    }
}
