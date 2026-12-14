using System.ComponentModel.DataAnnotations;

namespace Web.Contracts;

/// <summary>Модель форми. Атрибути — лише для зручності користувача; остаточні правила перевіряє Api.</summary>
public sealed class ProductModel
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Артикул обов'язковий.")]
    [StringLength(32, ErrorMessage = "Артикул — до 32 символів.")]
    public string Sku { get; set; } = "";

    [Required(ErrorMessage = "Назва обов'язкова.")]
    [StringLength(200, ErrorMessage = "Назва — до 200 символів.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Одиниця виміру обов'язкова.")]
    [StringLength(20, ErrorMessage = "Одиниця виміру — до 20 символів.")]
    public string Unit { get; set; } = "";

    [Range(0, int.MaxValue, ErrorMessage = "Кількість не може бути від'ємною.")]
    public int Quantity { get; set; }
}

/// <summary>Результат виклику, що змінює дані: успіх або повідомлення + помилки по полях.</summary>
public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null);

/// <summary>Тіло відповіді 400/409 (ValidationProblemDetails / ProblemDetails, RFC 9457).</summary>
public sealed record ValidationProblemResponse(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
