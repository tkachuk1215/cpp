using Core.Domain;
using CrossApp.Contracts;

namespace Api.Contracts;

// DTO (ProductDto, SaveProductRequest, PagedResult) живуть у спільному проєкті src/Contracts.
// Тут лишається лише мапінг доменної сутності на DTO — він потребує Core, тому клієнт Web його не бачить.
public static class ProductMapping
{
    public static ProductDto ToContract(this Product p) =>
        new(p.Id, p.Sku, p.Name, p.Unit, p.Quantity);
}
