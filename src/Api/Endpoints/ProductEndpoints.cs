using System.Security.Cryptography;
using Api.Contracts;
using Core.Abstractions;
using Core.Domain;
using CrossApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class ProductEndpoints
{
    public static void MapProducts(this WebApplication app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        // GET /api/products?page=1&pageSize=20&search=...&sortBy=sku|name|unit|quantity&desc=false
        // Пошук і сортування виконує Api, а не UI: клієнт лише передає параметри запиту.
        group.MapGet("/", (ICatalogStore store, int page = 1, int pageSize = 20,
            string? search = null, string? sortBy = null, bool desc = false) =>
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, 100);

            IEnumerable<Product> query = store.List();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.Sku.Contains(search, StringComparison.OrdinalIgnoreCase));

            // невідоме поле сортування -> типове сортування за артикулом; другий ключ (Sku) робить порядок стабільним
            IOrderedEnumerable<Product> ordered = (sortBy?.ToLowerInvariant(), desc) switch
            {
                ("name", false) => query.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase),
                ("name", true) => query.OrderByDescending(p => p.Name, StringComparer.OrdinalIgnoreCase),
                ("unit", false) => query.OrderBy(p => p.Unit, StringComparer.OrdinalIgnoreCase),
                ("unit", true) => query.OrderByDescending(p => p.Unit, StringComparer.OrdinalIgnoreCase),
                ("quantity", false) => query.OrderBy(p => p.Quantity),
                ("quantity", true) => query.OrderByDescending(p => p.Quantity),
                (_, true) => query.OrderByDescending(p => p.Sku, StringComparer.Ordinal),
                _ => query.OrderBy(p => p.Sku, StringComparer.Ordinal)
            };

            var filtered = ordered.ThenBy(p => p.Sku, StringComparer.Ordinal).ToList();
            var items = filtered.Skip((page - 1) * pageSize).Take(pageSize)
                                .Select(p => p.ToContract()).ToList();
            return TypedResults.Ok(new PagedResult<ProductDto>(items, filtered.Count));
        });

        group.MapGet("/low-stock", (ICatalogStore store, int threshold = 5) =>
            TypedResults.Ok(store.List()
                .Where(p => p.Quantity < threshold)
                .OrderBy(p => p.Quantity).ThenBy(p => p.Sku, StringComparer.Ordinal)
                .Select(p => p.ToContract()).ToList()));

        group.MapGet("/{id}", Results<Ok<ProductDto>, NotFound> (string id, ICatalogStore store) =>
            store.GetById(id) is { } found
                ? TypedResults.Ok(found.ToContract())
                : TypedResults.NotFound());

        group.MapPost("/", Results<Created<ProductDto>, ValidationProblem> (
            SaveProductRequest request, ICatalogStore store) =>
        {
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
            var created = Product.Create(id, request.Sku, request.Name, request.Unit, request.Quantity);
            store.Add(created);
            return TypedResults.Created($"/api/products/{created.Id}", created.ToContract());
        }).AddEndpointFilter<ValidationFilter<SaveProductRequest>>();

        group.MapPut("/{id}", Results<Ok<ProductDto>, NotFound, ValidationProblem> (
            string id, SaveProductRequest request, ICatalogStore store) =>
        {
            if (store.GetById(id) is not { } existing)
                return TypedResults.NotFound();

            // PUT замінює стан: новий валідний Product з тим самим id (нотатку й статус зберігаємо)
            var replacement = Product.Create(id, request.Sku, request.Name, request.Unit,
                request.Quantity, existing.Note, existing.Status);
            store.Update(replacement);
            return TypedResults.Ok(replacement.ToContract());
        }).AddEndpointFilter<ValidationFilter<SaveProductRequest>>();

        group.MapDelete("/{id}", Results<NoContent, NotFound> (string id, ICatalogStore store) =>
            store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound());
    }
}
