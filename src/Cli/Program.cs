using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Cli;
using Core;
using Core.Configuration;
using Core.Domain;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Microsoft.Extensions.Configuration;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var envName = Environment.GetEnvironmentVariable("CROSSAPP_ENVIRONMENT") ?? "Development";

// Фільтруємо булеві прапорці CLI, щоб CommandLineConfigurationProvider не трактував їх як пару ключ-значення
var flagSwitches = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "--stream", "--cache", "--memory"
};
var configArgs = args.Where(a => !flagSwitches.Contains(a)).ToArray();

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"appsettings.{envName}.json", optional: true, reloadOnChange: false)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables(prefix: "CROSSAPP_")
    .AddCommandLine(configArgs)
    .Build();

var options = config.Get<AppOptions>() ?? new AppOptions();
var legacyDataPath = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");

var storage = new StorageOptions
{
    DataPath = string.IsNullOrWhiteSpace(legacyDataPath) ? options.Storage.DataPath : legacyDataPath,
    FileName = options.Storage.FileName
};

var dataFilePath = storage.ResolveFullPath(AppContext.BaseDirectory);
var apiKey = config["Integration:ApiKey"];
var currency = options.Orders.Currency;

Console.WriteLine($"Профіль: {options.EnvironmentName} | Лог: {options.Logging.MinimumLevel} | Валюта: {currency}");
Console.WriteLine($"Файл даних: {dataFilePath}");
Console.WriteLine(string.IsNullOrEmpty(apiKey)
    ? "ApiKey: не заданий"
    : $"ApiKey: присутній, довжина {apiKey.Length}");

var store = StoreFactory.Create(args, dataFilePath);
var service = new OrderService(store);

// Парсинг аргументів
var fileIndex = Array.IndexOf(args, "--file");
var importFilePath = (fileIndex >= 0 && fileIndex + 1 < args.Length) ? args[fileIndex + 1] : null;

var timeoutIndex = Array.IndexOf(args, "--timeout");
int? timeoutSeconds = (timeoutIndex >= 0 && timeoutIndex + 1 < args.Length && int.TryParse(args[timeoutIndex + 1], out var sec))
    ? sec
    : null;

var useStream = args.Contains("--stream");
var timeoutArg = timeoutSeconds?.ToString(CultureInfo.InvariantCulture);
var command = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal) && a != importFilePath && a != timeoutArg);

try
{
    // Асинхронний імпорт із зовнішнього файлу (Лаба 8 + збереження у FileOrderStore)
    if (!string.IsNullOrWhiteSpace(importFilePath))
    {
        await RunAsyncImportAsync(service, importFilePath, timeoutSeconds, useStream);
        return;
    }

    switch (command ?? "report-top")
    {
        case "export":
            {
                var current = service.All();
                if (current.Count == 0)
                {
                    foreach (var sample in SampleData.Orders())
                    {
                        if (store.GetById(sample.Id) is null)
                        {
                            store.Add(sample);
                        }
                    }

                    current = service.All();
                }
                else
                {
                    // Перезаписуємо файл у поточному форматі (атомарно через FileOrderStore)
                    store.Update(current[0]);
                }

                Console.WriteLine($"Експортовано {current.Count} записів.");
                break;
            }

        case "import":
            {
                if (!File.Exists(dataFilePath))
                {
                    Console.WriteLine($"Файл даних ще не існує: {dataFilePath}. Спочатку виконайте команду 'export'.");
                    return;
                }

                var loaded = service.All();
                Console.WriteLine($"Імпортовано з файлу {loaded.Count} записів:");
                foreach (var o in loaded)
                {
                    Console.WriteLine($" {o}");
                }

                break;
            }

        case "report-top":
        case "report-high":
        case "report-groups":
        case "report-sum":
        case "report-join":
        case "report-perf":
            {
                var items = service.All();
                if (items.Count == 0)
                {
                    items = SampleData.Orders().ToList();
                }

                RunReport(command ?? "report-top", items, currency);
                break;
            }

        default:
            Console.WriteLine("Доступні команди: export | import | --file <шлях> [--timeout <сек>] [--stream] | report-top | report-high | report-groups | report-sum | report-join | report-perf");
            break;
    }
}
catch (DomainException ex)
{
    Console.WriteLine($"Помилка даних: {ex.Message}");
}
catch (JsonException ex)
{
    Console.WriteLine($"Помилка формату JSON: {ex.Message}");
}
catch (FileNotFoundException ex)
{
    Console.WriteLine($"Файл не знайдено: {ex.FileName ?? ex.Message}");
}
catch (IOException ex)
{
    Console.WriteLine($"Помилка вводу-виводу: {ex.Message}");
}

static async Task RunAsyncImportAsync(OrderService service, string dataPath, int? timeoutSeconds, bool useStream)
{
    using var userCts = new CancellationTokenSource();
    using var timeoutCts = new CancellationTokenSource();

    if (timeoutSeconds is > 0)
    {
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds.Value));
    }

    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(userCts.Token, timeoutCts.Token);

    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        userCts.Cancel();
    };

    var importer = new JsonOrderImporter();

    try
    {
        int added;
        if (useStream)
        {
            var streamProgress = new Progress<int>(count => Console.Write($"\rОброблено потоково: {count}"));
            added = await service.ImportStreamAsync(importer, dataPath, streamProgress, linkedCts.Token);
            Console.WriteLine();
        }
        else
        {
            var percentProgress = new Progress<int>(p => Console.Write($"\rПрогрес імпорту: {p}%"));
            added = await service.ImportAsync(importer, dataPath, percentProgress, linkedCts.Token);
            Console.WriteLine();
        }

        Console.WriteLine($"Імпортовано записів: {added}");
    }
    catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !userCts.IsCancellationRequested)
    {
        Console.WriteLine("\nІмпорт скасовано через таймаут.");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("\nІмпорт скасовано.");
    }
}

static void RunReport(string command, IReadOnlyList<Order> items, string currency)
{
    switch (command)
    {
        case "report-top":
            Console.WriteLine("--- ТОП-5 ЗАМОВЛЕНЬ ЗА СУМОЮ ---");
            Print(ReportService.TopByTotal(items, 5), currency);
            break;
        case "report-high":
            Console.WriteLine($"--- ЗАМОВЛЕННЯ ВІД 15000 {currency} ---");
            Print(ReportService.ExpensiveOrders(items, 15000), currency);
            break;
        case "report-groups":
            Console.WriteLine("--- ГРУПУВАННЯ ЗА СТАТУСОМ ---");
            foreach (var g in ReportService.ByStatus(items))
            {
                Console.WriteLine($" {g.Key,-10} позицій: {g.Count,3}    сумарно: {g.TotalAmount,9:F2} {currency}");
            }

            break;
        case "report-sum":
            Console.WriteLine("--- ПІДСУМКИ ---");
            var t = ReportService.Totals(items);
            Console.WriteLine($" позицій {t.Items}, всього {t.Total:F2} {currency}, середнє {t.Average:F2} {currency}, макс {t.Max:F2} {currency}");
            break;
        case "report-join":
            Console.WriteLine("--- ЗВЕДЕНИЙ ЗВІТ (JOIN) ---");
            foreach (var j in ReportService.JoinedOrderLines(items).Take(15))
            {
                Console.WriteLine($" {j.OrderId,-10} {j.ProductName,-25} {j.Price,8:F2} {currency} x {j.Quantity}");
            }

            break;
        case "report-perf":
            RunPerformanceTest();
            break;
    }
}

static void Print(IReadOnlyList<OrderReportLine> lines, string currency)
{
    foreach (var l in lines)
    {
        Console.WriteLine($" {l.Id,-10} {l.Status,-10} {l.Total,9:F2} {currency}  | {l.Note}");
    }
}

static void RunPerformanceTest()
{
    Console.WriteLine("--- ТЕСТ ПРОДУКТИВНОСТІ (100 000 записів) ---");
    var dummyOrders = new List<Order>(100000);
    for (int i = 0; i < 100000; i++)
    {
        var o = Order.Create($"O-{i}");
        o.AddLine("Item", 100, 1);
        dummyOrders.Add(o);
    }

    var sw = Stopwatch.StartNew();
    var res1 = dummyOrders.Where(x => x.Total > 50).OrderByDescending(x => x.Total).Take(10).ToList();
    sw.Stop();
    Console.WriteLine($"Без ToList в середині ланцюжка: {sw.ElapsedMilliseconds} мс");

    sw.Restart();
    var res2 = dummyOrders.Where(x => x.Total > 50).ToList().OrderByDescending(x => x.Total).Take(10).ToList();
    sw.Stop();
    Console.WriteLine($"З ToList в середині ланцюжка:   {sw.ElapsedMilliseconds} мс");
}
