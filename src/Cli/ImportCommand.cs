using System.Text.Json;
using Core;
using Core.Services;
using Core.Storage;

namespace Cli;

internal static class ImportCommand
{
    public static async Task<int> RunAsync(CatalogService service, string[] args)
    {
        var path = args.Where(a => !a.StartsWith("--")).Skip(1).FirstOrDefault()
                   ?? Path.Combine(AppContext.BaseDirectory, "data", "import.json");

        using var userCts = new CancellationTokenSource();      // Ctrl+C
        using var timeoutCts = new CancellationTokenSource();   // --timeout=мс
        var timeoutArg = args.FirstOrDefault(a => a.StartsWith("--timeout="));
        if (timeoutArg is not null && int.TryParse(timeoutArg["--timeout=".Length..], out var ms))
            timeoutCts.CancelAfter(ms);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(userCts.Token, timeoutCts.Token);

        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; userCts.Cancel(); };
        Console.CancelKeyPress += onCancel;

        var importer = new JsonCatalogImporter();
        var progress = new ImmediateProgress<int>(p => Console.Write($"\r  Прогрес: {p,3}%"));
        try
        {
            var added = args.Contains("--stream")
                ? await service.ImportStreamAsync(importer, path, linked.Token)
                : await service.ImportAsync(importer, path, linked.Token, progress);
            Console.WriteLine();
            Console.WriteLine($"Імпортовано записів: {added}");
            return 0;
        }
        catch (OperationCanceledException)    // раніше за загальні обробники
        {
            Console.WriteLine();
            Console.WriteLine(timeoutCts.IsCancellationRequested
                ? "Імпорт скасовано (таймаут)."
                : "Імпорт скасовано.");
            return 130;
        }
        catch (DomainException ex) { Console.WriteLine($"Дані відхилено: {ex.Message}"); return 2; }
        catch (FileNotFoundException) { Console.WriteLine($"Файл не знайдено: {path}"); return 3; }
        catch (JsonException ex) { Console.WriteLine($"Файл пошкоджено (JSON): {ex.Message}"); return 4; }
        finally { Console.CancelKeyPress -= onCancel; }
    }
}
