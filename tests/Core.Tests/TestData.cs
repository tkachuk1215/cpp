using Core.Domain;

namespace Core.Tests;

internal static class TestData
{
    public static IReadOnlyList<Product> Items() =>
    [
        Product.Create("t1", "SKU-BIG", "Великий", "шт", 100),
        Product.Create("t2", "SKU-MID", "Середній", "шт", 50),
        Product.Create("t3", "SKU-LOW1", "Малий 1", "м", 5),
        Product.Create("t4", "SKU-LOW2", "Малий 2", "м", 3),
    ];

    // Тимчасовий файл, який завжди видаляється
    public static async Task WithTempFileAsync(string json, Func<string, Task> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"core-tests-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, json);
        try { await body(path); }
        finally { File.Delete(path); }
    }
}
