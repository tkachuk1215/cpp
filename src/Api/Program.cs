using Api;
using Api.Contracts;
using Api.Endpoints;
using Core;
using Core.Abstractions;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();                       // RFC 9457
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();

// Рядок підключення з конфігурації; відносний шлях рахуємо від каталогу застосунку, не від cwd
var raw = builder.Configuration.GetConnectionString("AppDb") ?? "Data Source=data/app.db";
var csb = new SqliteConnectionStringBuilder(raw);
if (!Path.IsPathRooted(csb.DataSource))
    csb.DataSource = Path.Combine(builder.Environment.ContentRootPath, csb.DataSource);
Directory.CreateDirectory(Path.GetDirectoryName(csb.DataSource)!);

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(csb.ConnectionString)); // Scoped
builder.Services.AddScoped<ICatalogStore, EfCatalogStore>();

var app = builder.Build();

if (app.Environment.IsDevelopment())   // у Production міграції застосовує команда dotnet ef
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();

    var store = scope.ServiceProvider.GetRequiredService<ICatalogStore>();
    if (store.List().Count == 0)                        // демо-дані лише в порожню БД
        foreach (var p in SampleData.Products()) store.Add(p);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar/v1
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapProducts();

app.Run();

public partial class Program;   // потрібно для WebApplicationFactory