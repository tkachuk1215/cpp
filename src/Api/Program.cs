using Api;
using Api.Contracts;
using Api.Endpoints;
using Core;
using Core.Abstractions;
using Core.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();                       // RFC 9457
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();
// Singleton: одне сховище на весь застосунок, потокобезпечне (lock)
builder.Services.AddSingleton<ICatalogStore>(_ => new InMemoryCatalogStore(SampleData.Products()));

var app = builder.Build();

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