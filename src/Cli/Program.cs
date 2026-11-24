using System.Diagnostics;
using System.Text.Json;
using Core;
using Core.Domain;
using Core.Reports;
using Core.Services;
using Core.Storage;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var store = new InMemoryOrderStore(SampleData.Orders());
var service = new OrderService(store);

// Парсинг аргументів
var fileIndex = Array.IndexOf(args, "--file");
var dataPath = (fileIndex >= 0 && fileIndex + 1 < args.Length) ? args[fileIndex + 1] : null;

var timeoutIndex = Array.IndexOf(args, "--timeout");
int? timeoutSeconds = (timeoutIndex >= 0 && timeoutIndex + 1 < args.Length && int.TryParse(args[timeoutIndex + 1], out var sec))
    ? sec
    : null;

var useStream = args.Contains("--stream");

// Якщо передано --file, виконуємо асинхронний імпорт (Лаба 8)
if (!string.IsNullOrWhiteSpace(dataPath))
{
    using var userCts = new CancellationTokenSource();
    using var timeoutCts = new CancellationTokenSource();

    if (timeoutSeconds is > 0)
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds.Value));

    // Додаткове завдання 2: зв'язані токени (Ctrl+C + таймаут)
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
            added = await service.ImportStreamAsync(importer, dataPath, linkedCts.Token, streamProgress);
            Console.WriteLine();
        }
        else
        {
            // Додаткове завдання 3: IProgress<int> малює відсотки
            var percentProgress = new Progress<int>(p => Console.Write($"\rПрогрес імпорту: {p}%"));
            added = await service.ImportAsync(importer, dataPath, linkedCts.Token, percentProgress);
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
    catch (DomainException ex)
    {
        Console.WriteLine($"\nДані відхилено: {ex.Message}");
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"\nФайл не знайдено: {dataPath}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"\nПомилка формату JSON: {ex.Message}");
    }

    return;
}

// Збережена логіка звітів із Лаби 7
var items = service.All();
var command = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "report-top";

switch (command)
{
    case "report-top":
        Console.WriteLine("--- ТОП-5 ЗАМОВЛЕНЬ ЗА СУМОЮ ---");
        Print(ReportService.TopByTotal(items, 5));
        break;
    case "report-high":
        Console.WriteLine("--- ЗАМОВЛЕННЯ ВІД 15000 ГРН ---");
        Print(ReportService.ExpensiveOrders(items, 15000));
        break;
    case "report-groups":
        Console.WriteLine("--- ГРУПУВАННЯ ЗА СТАТУСОМ ---");
        foreach (var g in ReportService.ByStatus(items))
            Console.WriteLine($" {g.Key,-10} позицій: {g.Count,3}    сумарно: {g.TotalAmount,9:F2} грн");
        break;
    case "report-sum":
        Console.WriteLine("--- ПІДСУМКИ ---");
        var t = ReportService.Totals(items);
        Console.WriteLine($" позицій {t.Items}, всього {t.Total:F2} грн, середнє {t.Average:F2} грн, макс {t.Max:F2} грн");
        break;
    case "report-join":
        Console.WriteLine("--- ЗВЕДЕНИЙ ЗВІТ (JOIN) ---");
        foreach (var j in ReportService.JoinedOrderLines(items).Take(15))
            Console.WriteLine($" {j.OrderId,-10} {j.ProductName,-25} {j.Price,8:F2} грн x {j.Quantity}");
        break;
    case "report-perf":
        RunPerformanceTest();
        break;
    default:
        Console.WriteLine("Доступні команди: --file <шлях> [--timeout <сек>] [--stream] | report-top | report-high | report-groups | report-sum | report-join | report-perf");
        break;
}

static void Print(IReadOnlyList<OrderReportLine> lines)
{
    foreach (var l in lines)
        Console.WriteLine($" {l.Id,-10} {l.Status,-10} {l.Total,9:F2} грн  | {l.Note}");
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