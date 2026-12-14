using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CrossApp.Contracts;
using Web.Contracts;

namespace Web.Services;

/// <summary>
/// Типізований клієнт до Api. Читання кидають HttpRequestException (Api недоступний / помилка сервера) —
/// це обробляє сторінка; методи, що змінюють дані, повертають ApiResult з готовим повідомленням.
/// </summary>
public sealed class ProductsApiClient(HttpClient http)
{
    public const string ApiUnavailable = "Api недоступний. Перевірте, чи запущено src/Api.";
    public const string NotFoundMessage = "Запис не знайдено - можливо, його вже видалили.";
    public const string ValidationFailed = "Дані не пройшли перевірку.";

    /// <summary>Список із серверними пошуком, сортуванням і пагінацією (query-параметри Api).</summary>
    public async Task<PagedResult<ProductDto>> ListAsync(
        string? search, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct = default)
    {
        var url = $"api/products?page={page}&pageSize={pageSize}" +
                  $"&sortBy={Uri.EscapeDataString(sortBy ?? "sku")}&desc={(desc ? "true" : "false")}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search)}";

        return await http.GetFromJsonAsync<PagedResult<ProductDto>>(url, ct)
               ?? new PagedResult<ProductDto>([], 0);
    }

    /// <summary>404 -> null (це "немає такого", а не виняток).</summary>
    public async Task<ProductModel?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/products/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        var dto = await response.Content.ReadFromJsonAsync<ProductDto>(ct);
        return dto is null ? null : new ProductModel
        {
            Id = dto.Id, Sku = dto.Sku, Name = dto.Name, Unit = dto.Unit, Quantity = dto.Quantity
        };
    }

    public Task<ApiResult> CreateAsync(ProductModel m, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/products", ToRequest(m), ct);

    public Task<ApiResult> UpdateAsync(ProductModel m, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/products/{Uri.EscapeDataString(m.Id)}", ToRequest(m), ct);

    public Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/products/{Uri.EscapeDataString(id)}", null, ct);

    private static SaveProductRequest ToRequest(ProductModel m) => new(m.Sku, m.Name, m.Unit, m.Quantity);

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, SaveProductRequest? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null) request.Content = JsonContent.Create(body);

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) return new ApiResult(true);
            return await ReadFailureAsync(response, ct);
        }
        catch (HttpRequestException)   // Api не запущений або недоступний по мережі
        {
            return new ApiResult(false, ApiUnavailable);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)   // тайм-аут HttpClient
        {
            return new ApiResult(false, "Api не відповів вчасно.");
        }
    }

    private static async Task<ApiResult> ReadFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new ApiResult(false, NotFoundMessage);

        if (response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.Conflict))   // 500 та інші
            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");

        ValidationProblemResponse? problem = null;
        try { problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct); }
        catch (JsonException) { /* тіло не у форматі ProblemDetails — покажемо загальний текст */ }

        // 400 зі словником errors -> помилки біля полів форми
        if (problem?.Errors is { Count: > 0 })
            return new ApiResult(false, ValidationFailed, problem.Errors);

        // 409 (доменний конфлікт) та 400 без errors -> одне загальне повідомлення
        var text = string.Join(" ", new[] { problem?.Title, problem?.Detail }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new ApiResult(false, text.Length > 0 ? text : ValidationFailed);
    }
}
