using System.Net;
using System.Net.Http.Json;
using System.Text;
using CrossApp.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"api-tests-{Guid.NewGuid():N}.db");

    public ApiFactory() =>
        Environment.SetEnvironmentVariable("ConnectionStrings__AppDb", $"Data Source={_dbPath}");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch (IOException) { }
    }
}

public class ProductApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Post_Returns201_AndLocationLeadsTo200()
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new SaveProductRequest("T-1", "Тест", "шт", 5));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var get = await _client.GetAsync(response.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task Post_Invalid_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new SaveProductRequest("", "X", "", -1));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_BrokenJson_Returns400()
    {
        var response = await _client.PostAsync("/api/products",
            new StringContent("{\"quantity\":\"abc\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_DuplicateSku_Returns409()
    {
        var body = new SaveProductRequest("DUP-1", "Дубль", "шт", 1);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/products", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsJsonAsync("/api/products", body)).StatusCode);
    }

    [Fact]
    public async Task Delete_ThenGet_Returns404()
    {
        var created = await (await _client.PostAsJsonAsync("/api/products",
            new SaveProductRequest("T-2", "Для видалення", "шт", 1)))
            .Content.ReadFromJsonAsync<ProductDto>();

        Assert.Equal(HttpStatusCode.NoContent,
            (await _client.DeleteAsync($"/api/products/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/api/products/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task List_SortsAndSearchesOnServer()
    {
        foreach (var (sku, qty) in new[] { ("SRT-B", 30), ("SRT-A", 10), ("SRT-C", 20) })
            await _client.PostAsJsonAsync("/api/products", new SaveProductRequest(sku, $"Сорт {sku}", "шт", qty));

        var asc = await _client.GetFromJsonAsync<PagedResult<ProductDto>>(
            "/api/products?search=SRT-&sortBy=quantity&desc=false");
        var desc = await _client.GetFromJsonAsync<PagedResult<ProductDto>>(
            "/api/products?search=SRT-&sortBy=quantity&desc=true");

        Assert.Equal(3, asc!.Total);
        Assert.Equal(["SRT-A", "SRT-C", "SRT-B"], asc.Items.Select(p => p.Sku));
        Assert.Equal(["SRT-B", "SRT-C", "SRT-A"], desc!.Items.Select(p => p.Sku));
    }

    [Fact]
    public async Task Cors_AllowsConfiguredWebOrigin_Only()
    {
        HttpRequestMessage Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/products");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            return request;
        }

        var allowed = await _client.SendAsync(Preflight("http://localhost:5090"));
        Assert.True(allowed.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal("http://localhost:5090", values!.Single());

        var foreign = await _client.SendAsync(Preflight("http://evil.example"));
        Assert.False(foreign.Headers.Contains("Access-Control-Allow-Origin"));
    }
}