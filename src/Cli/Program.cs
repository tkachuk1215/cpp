using System.Reflection;
using System.Text.Json;
using Cli;
using Core;
using Core.Abstractions;
using Core.Configuration;
using Core.Domain;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Microsoft.Extensions.Configuration;

var envName = Environment.GetEnvironmentVariable("CROSSAPP_ENVIRONMENT") ?? "Development";
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"appsettings.{envName}.json", optional: true)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables(prefix: "CROSSAPP_")
    .AddCommandLine(args)
    .Build();

var options = config.Get<AppOptions>() ?? new AppOptions();
var legacy = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");
var storage = new StorageOptions
{
    DataPath = string.IsNullOrWhiteSpace(legacy) ? options.Storage.DataPath : legacy,
    FileName = options.Storage.FileName
};
var dataFile = storage.ResolveFullPath(AppContext.BaseDirectory);
var apiKey = config["Integration:ApiKey"];

var command = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "report-top";

try
{
    ICatalogStore store = StoreFactory.Create(args, dataFile);
    var service = new CatalogService(store);
    IReadOnlyList<Product> items = args.Contains("--empty") ? Array.Empty<Product>() : service.All();

    switch (command)
    {
        case "config":
            PrintConfig();
            break;
        case "export":
            PrintConfig();
            CatalogJson.Write(dataFile, items);
            Console.WriteLine($"Експортовано {items.Count} записів.");
            break;
        case "report-top":
            ReportPrinter.Print(ReportService.TopByQuantity(items, 5));
            break;
        case "report-low":
            ReportPrinter.Print(ReportService.LowStock(items, 10));
            break;
        case "report-groups":
            ReportPrinter.Print(ReportService.ByUnit(items));
            break;
        case "report-groups-q":
            ReportPrinter.Print(ReportService.ByUnitQuery(items));
            break;
        case "report-sum":
            ReportPrinter.Print(ReportService.Totals(items));
            break;
        case "report-join":
            ReportPrinter.Print(ReportService.MovementLines(items, SampleData.Movements()));
            Console.WriteLine();
            ReportPrinter.Print(ReportService.MovementSummaries(items, SampleData.Movements()));
            break;
        case "report-moved":
            ReportPrinter.Print(ReportService.TopMoved(items, SampleData.Movements(), 3));
            break;
        case "demo-deferred":
            DeferredDemo.Run(items);
            break;
        case "bench":
            Benchmark.Run();
            break;
        case "import":
            return await ImportCommand.RunAsync(service, args);
        default:
            Console.WriteLine("config | export | import | report-top | report-low | report-groups | report-groups-q");
            Console.WriteLine("report-sum | report-join | report-moved | demo-deferred | bench");
            break;
    }
    return 0;
}
catch (JsonException ex)
{
    Console.WriteLine($"Файл даних пошкоджено (JSON): {ex.Message.Split('\n')[0]}");
    Console.WriteLine($"Файл: {dataFile}");
    return 4;
}
catch (Exception ex) when (ex is DomainException or ArgumentException)
{
    Console.WriteLine($"Дані у файлі некоректні: {ex.Message.Split('\n')[0]}");
    return 2;
}

void PrintConfig()
{
    Console.WriteLine($"Середовище : {envName} (рівень логу: {options.Logging.MinimumLevel})");
    Console.WriteLine($"Файл даних : {dataFile}");
    Console.WriteLine($"Одиниця за замовчуванням: {options.Warehouse.DefaultUnit}");
    Console.WriteLine(apiKey is null ? "ApiKey: не заданий" : $"ApiKey: присутній, довжина {apiKey.Length}");
}
