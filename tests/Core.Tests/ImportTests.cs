using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class ImportTests
{
    private const string GoodJson =
        """[{"Id":"f1","Sku":"F-1","Name":"Один","Unit":"шт","Quantity":5,"Note":null,"Status":"Active"},{"Id":"f2","Sku":"F-2","Name":"Два","Unit":"м","Quantity":7,"Note":null,"Status":"Active"}]""";

    private const string BadJson =
        """[{"Id":"f1","Sku":"F-1","Name":"Один","Unit":"шт","Quantity":-1,"Note":null,"Status":"Active"}]""";

    [Fact] // 6) скасування: заздалегідь скасований токен
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var service = new CatalogService(new InMemoryCatalogStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonCatalogImporter(), "any.json", cts.Token));
    }

    [Fact] // 7) поганий запис: DomainException з номером і InnerException
    public Task ImportAsync_BadRecord_ThrowsDomainException() =>
        TestData.WithTempFileAsync(BadJson, async path =>
        {
            var service = new CatalogService(new InMemoryCatalogStore());
            var ex = await Assert.ThrowsAsync<DomainException>(
                () => service.ImportAsync(new JsonCatalogImporter(), path));
            Assert.Contains("Запис 1", ex.Message);
            Assert.IsAssignableFrom<ArgumentException>(ex.InnerException);
        });

    [Fact] // 8) імпорт додає записи, повторний ідемпотентний
    public Task ImportAsync_IsIdempotent() =>
        TestData.WithTempFileAsync(GoodJson, async path =>
        {
            var service = new CatalogService(new InMemoryCatalogStore());
            var importer = new JsonCatalogImporter();

            Assert.Equal(2, await service.ImportAsync(importer, path));
            Assert.Equal(0, await service.ImportAsync(importer, path));
            Assert.Equal(2, service.All().Count);
        });

    [Fact] // 9) зв'язані токени: спрацював саме таймаут
    public async Task ImportAsync_LinkedToken_TimeoutIsTheCause()
    {
        using var user = new CancellationTokenSource();
        using var timeout = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(user.Token, timeout.Token);
        await timeout.CancelAsync();
        var service = new CatalogService(new InMemoryCatalogStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonCatalogImporter(), "any.json", linked.Token));

        Assert.True(timeout.IsCancellationRequested);
        Assert.False(user.IsCancellationRequested);
    }

    [Fact] // 10) потоковий імпорт (IAsyncEnumerable)
    public Task ImportStreamAsync_AddsAllRecords() =>
        TestData.WithTempFileAsync(GoodJson, async path =>
        {
            var service = new CatalogService(new InMemoryCatalogStore());
            Assert.Equal(2, await service.ImportStreamAsync(new JsonCatalogImporter(), path));
        });

    [Fact] // 11) прогрес закінчується на 100
    public Task ImportAsync_ReportsProgressUpTo100() =>
        TestData.WithTempFileAsync(GoodJson, async path =>
        {
            var service = new CatalogService(new InMemoryCatalogStore());
            var reported = new List<int>();

            await service.ImportAsync(new JsonCatalogImporter(), path,
                CancellationToken.None, new ImmediateProgress<int>(reported.Add));

            Assert.NotEmpty(reported);
            Assert.Equal(100, reported[^1]);
        });
}
