using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public sealed class JsonCatalogImporter : ICatalogImporter
{
    public async Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var stream = Open(path);
        var dtos = await JsonSerializer.DeserializeAsync<List<ProductDto>>(stream, CatalogJson.Options, ct)
            ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");

        var result = new List<Product>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try { result.Add(Product.FromDto(dtos[i])); }
            catch (ArgumentException ex)
            { throw new DomainException($"Запис {i + 1}: {ex.Message.Split('\n')[0]}", ex); }
        }
        return result;
    }

    public async IAsyncEnumerable<Product> StreamAsync(
        string path, [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var stream = Open(path);
        var index = 0;
        await foreach (var dto in JsonSerializer.DeserializeAsyncEnumerable<ProductDto>(
                           stream, CatalogJson.Options, ct))
        {
            ct.ThrowIfCancellationRequested();
            index++;
            Product product;
            try { product = Product.FromDto(dto!); }
            catch (ArgumentException ex)
            { throw new DomainException($"Запис {index}: {ex.Message.Split('\n')[0]}", ex); }
            yield return product;
        }
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
}
