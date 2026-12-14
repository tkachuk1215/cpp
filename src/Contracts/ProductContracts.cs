namespace CrossApp.Contracts;

// Спільний HTTP-контракт для Api і Web. Тут лише прості DTO без залежностей
// (жодного Core, EF Core чи ASP.NET) — їх можна безпечно підключати і до сервера, і до клієнта.

/// <summary>Вихідний DTO товару (відповіді Api).</summary>
public sealed record ProductDto(string Id, string Sku, string Name, string Unit, int Quantity);

/// <summary>Вхідний DTO для POST і PUT.</summary>
public sealed record SaveProductRequest(string Sku, string Name, string Unit, int Quantity);

/// <summary>Сторінка результатів: елементи поточної сторінки і загальна кількість.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total);
