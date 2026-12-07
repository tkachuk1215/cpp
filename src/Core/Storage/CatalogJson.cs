using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public static class CatalogJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static void Write(string path, IEnumerable<Product> items)
    {
        var dtos = items.Select(p => p.ToDto()).ToList();
        var tmp = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(tmp, JsonSerializer.Serialize(dtos, Options));
        File.Move(tmp, path, overwrite: true);
    }

    public static List<Product> Read(string path)
    {
        var dtos = JsonSerializer.Deserialize<List<ProductDto>>(File.ReadAllText(path), Options) ?? [];
        return dtos.Select(Product.FromDto).ToList();
    }
}
