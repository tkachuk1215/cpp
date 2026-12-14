using System.Net;
using System.Net.Http.Json;
using System.Text;
using CrossApp.Contracts;
using Web.Contracts;
using Web.Services;

namespace Web.Tests;

public class ProductsApiClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return respond(request);
        }
    }

    private static (ProductsApiClient Client, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") };
        return (new ProductsApiClient(http), handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string json) => new(code)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    [Fact]
    public async Task List_SendsServerSideQuery_AndParsesPagedResult()
    {
        var (client, handler) = Create(_ => Json(HttpStatusCode.OK,
            """{"items":[{"id":"a1","sku":"A-1","name":"Цемент","unit":"мішок","quantity":40}],"total":7}"""));

        var result = await client.ListAsync("цем", "quantity", desc: true, page: 2, pageSize: 5);

        Assert.Equal(7, result.Total);
        Assert.Equal("A-1", result.Items.Single().Sku);
        var query = handler.LastRequest!.RequestUri!.Query;
        Assert.Contains("page=2", query);
        Assert.Contains("pageSize=5", query);
        Assert.Contains("sortBy=quantity", query);
        Assert.Contains("desc=true", query);
        Assert.Contains("search=", query);
    }

    [Fact]
    public async Task List_WhenApiIsDown_ThrowsHttpRequestException()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("connection refused"));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.ListAsync(null, null, false, 1, 10));
    }

    [Fact]
    public async Task Find_Returns_Null_On404()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Null(await client.FindAsync("missing"));
    }

    [Fact]
    public async Task Create_SendsSaveRequest_WithoutId()
    {
        var (client, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.Created));

        var result = await client.CreateAsync(new ProductModel { Id = "ignored", Sku = "A-1", Name = "Х", Unit = "шт", Quantity = 3 });

        Assert.True(result.Ok);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.DoesNotContain("ignored", handler.LastBody);
        Assert.Contains("\"sku\":\"A-1\"", handler.LastBody);
    }

    [Fact]
    public async Task Update_UsesPut_WithId()
    {
        var (client, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK));

        var result = await client.UpdateAsync(new ProductModel { Id = "abc", Sku = "A", Name = "Н", Unit = "шт" });

        Assert.True(result.Ok);
        Assert.Equal(HttpMethod.Put, handler.LastRequest!.Method);
        Assert.EndsWith("api/products/abc", handler.LastRequest.RequestUri!.AbsolutePath.TrimStart('/'));
    }

    [Fact]
    public async Task Create_On400_ReturnsFieldErrors()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"Sku":["Артикул обов'язковий."],"Unit":["Одиниця виміру обов'язкова."]}}"""));

        var result = await client.CreateAsync(new ProductModel());

        Assert.False(result.Ok);
        Assert.Equal(ProductsApiClient.ValidationFailed, result.Message);
        Assert.Equal(["Артикул обов'язковий."], result.Errors!["Sku"]);
        Assert.True(result.Errors.ContainsKey("Unit"));
    }

    [Fact]
    public async Task Create_On409_ReturnsGeneralMessage_WithoutFieldErrors()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.Conflict,
            """{"title":"Порушено бізнес-правило.","status":409,"detail":"Артикул A-1 уже існує."}"""));

        var result = await client.CreateAsync(new ProductModel { Sku = "A-1", Name = "Х", Unit = "шт" });

        Assert.False(result.Ok);
        Assert.Null(result.Errors);
        Assert.Contains("Артикул A-1 уже існує.", result.Message);
    }

    [Fact]
    public async Task Update_On404_ReturnsNotFoundMessage()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var result = await client.UpdateAsync(new ProductModel { Id = "gone", Sku = "A", Name = "Н", Unit = "шт" });

        Assert.False(result.Ok);
        Assert.Equal(ProductsApiClient.NotFoundMessage, result.Message);
    }

    [Fact]
    public async Task Create_WhenApiIsDown_ReturnsFriendlyMessage()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("connection refused"));
        var result = await client.CreateAsync(new ProductModel { Sku = "A", Name = "Н", Unit = "шт" });

        Assert.False(result.Ok);
        Assert.Equal(ProductsApiClient.ApiUnavailable, result.Message);
    }

    [Fact]
    public async Task Delete_On204_IsOk_And_On404_ReturnsMessage()
    {
        var (ok, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        Assert.True((await ok.DeleteAsync("x1")).Ok);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);

        var (missing, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var result = await missing.DeleteAsync("x1");
        Assert.False(result.Ok);
        Assert.Equal(ProductsApiClient.NotFoundMessage, result.Message);
    }

    [Fact]
    public async Task Server500_IsReportedWithoutDetails()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var result = await client.CreateAsync(new ProductModel { Sku = "A", Name = "Н", Unit = "шт" });

        Assert.False(result.Ok);
        Assert.Equal("Сервер повернув 500.", result.Message);
    }
}
