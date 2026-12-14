namespace Infrastructure.Persistence;

public sealed class ProductRow
{
    public string Id { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = "Active";
    public List<BatchRow> Batches { get; set; } = [];
}

// Журнал надходжень (аудит). Quantity у ProductRow — поточний залишок.
public sealed class BatchRow
{
    public int Id { get; set; }
    public string ProductId { get; set; } = "";
    public int Amount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public ProductRow Product { get; set; } = null!;
}
