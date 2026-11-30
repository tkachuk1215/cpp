using Core.Domain;

namespace Core.Abstractions;

public interface ICatalogImporter
{
    Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default);

    // Додаткове 1: потоковий імпорт
    IAsyncEnumerable<Product> StreamAsync(string path, CancellationToken ct = default);
}
