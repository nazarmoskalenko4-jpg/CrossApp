## Лабораторна робота 8: async/await, скасування, доменні винятки, unit-тести Core

* **Домен:** Замовлення (`Order`, `OrderLine`, `OrderStatus`).
* **Асинхронний ввід-вивід:** реалізовано контракт `IOrderImporter` та клас `JsonOrderImporter` із використанням `FileStream(..., useAsync: true)` і `JsonSerializer.DeserializeAsync` без обгорток `Task.Run`.
* **Кооперативне скасування:** `CancellationToken` передається по всьому ланцюжку (`Cli` → `OrderService.ImportAsync` / `ImportStreamAsync` → `JsonOrderImporter.LoadAsync` / `StreamAsync`) та перевіряється в циклах через `ThrowIfCancellationRequested()`.
* **Доменні винятки:** додано `DomainException` для порушень бізнес-правил (наприклад, повторне підтвердження замовлення, додавання рядків у не-чернетку, невалідні дані при імпорті). Перевірки вхідних аргументів залишаються на `ArgumentException` / `ArgumentOutOfRangeException`.
* **Unit-тести (`tests/Core.Tests`):** xUnit-проєкт із посиланням лише на `Core` (13 тестів: інваріанти, розрахунок суми, доменні винятки, подія `Changed`, звіти з `[Theory]`/`[InlineData]` та детермінований топ-N, скасування, битий тимчасовий файл із видаленням у `finally`).

### Додаткові завдання
1. **Потоковий імпорт:** метод `StreamAsync` у `JsonOrderImporter` повертає `IAsyncEnumerable<Order>` з атрибутом `[EnumeratorCancellation]`, а `OrderService.ImportStreamAsync` обробляє записи через `await foreach`.
2. **Зв'язані токени:** у `Cli` використано `CancellationTokenSource.CreateLinkedTokenSource(userCts.Token, timeoutCts.Token)` для одночасної підтримки `Ctrl+C` та таймауту (`--timeout`), що також підтверджено окремим тестом `ImportAsync_LinkedTokens_TimeoutTriggersCancellation`.
3. **Прогрес імпорту:** підтримка `IProgress<int>` у `OrderService` із відображенням відсотків (або кількості оброблених записів у потоковому режимі) в консолі `Cli`.
4. **Покриття коду:** налаштовано збір звіту через `XPlat Code Coverage` (`coverlet.collector`).

---

### Запуск тестів та покриття

# 1. Запуск усіх unit-тестів (двічі поспіль дають однаковий результат без спільного стану)
```
dotnet test
```
# 2. Запуск тестів зі збором покриття коду (формує coverage.cobertura.xml)
```
dotnet test --collect:"XPlat Code Coverage"
```

---

### Запуск CLI (імпорт, скасування, обробка помилок)

# 1. Асинхронний імпорт JSON-файлу (з відображенням прогресу у %)
```
dotnet run --project src/Cli -- --file data/sample.json
```
# 2. Потоковий імпорт через IAsyncEnumerable / await foreach
```
dotnet run --project src/Cli -- --file data/sample.json --stream
```
# 3. Перевірка скасування через таймаут (зв'язані токени, у секундах)
```
dotnet run --project src/Cli -- --file data/sample.json --timeout 1
```
# 4. Перевірка скасування вручну
Запустіть імпорт великого файлу та натисніть Ctrl+C під час виконання — застосунок коректно обробить OperationCanceledException і виведе:

Plaintext
Імпорт скасовано.
# 5. Перевірка обробки помилок
Зіпсований запис у файлі (наприклад, від'ємна ціна в data/sample.json): виводить Дані відхилено: Запис 4: ... без стектрейсу.
Відсутній файл:
```
dotnet run --project src/Cli -- --file data/not_found.json
```