using System.Net;
using System.Net.Http.Json;
using Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

public class ProductApiTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Post_Returns201_AndLocationLeadsTo200()
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new SaveProductRequest("T-1", "Тест", "шт", 5));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var location = response.Headers.Location!.ToString();

        var get = await _client.GetAsync(location);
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
    public async Task Post_BrokenJson_Returns400()
    {
        var response = await _client.PostAsync("/api/products",
            new StringContent("{\"quantity\":\"abc\"}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
