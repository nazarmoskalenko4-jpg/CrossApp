# Лабораторна робота 13
# CrossApp — Замовлення

## Архітектура

Залежності спрямовані всередину — до доменного ядра `Core`:

```text
Core            -> (немає залежностей від наших проєктів, EF Core чи ASP.NET)
Contracts       -> (немає залежностей; спільні HTTP DTO для Api та Web)
Infrastructure  -> Core (EF Core + SQLite: AppDbContext, міграції, EfOrderStore)
Api             -> Core, Infrastructure, Contracts (Minimal API /api/v1, ProblemDetails, DI)
Cli             -> Core (консольний клієнт, FileOrderStore, JSON-імпорт, звіти)
Web             -> Contracts (Blazor Interactive Server, лише HTTP-контракт Api)
Core.Tests      -> Core (доменні тести + тест-вартовий архітектури)
Api.Tests       -> Api, Infrastructure, Contracts (інтеграційні тести API на SQLite in-memory)
```

* **Інверсія залежностей:** `Core` оголошує інтерфейс `IOrderStore`, `Infrastructure` надає реалізацію `EfOrderStore`, а `Api` зв'язує їх у DI-контейнері (`AddScoped<IOrderStore, EfOrderStore>()`).
* **Бізнес-правила домену:** підрахунок підсумкової суми (`Order.Total`) та захист інваріантів статусу (`Order.EnsureEditable()`, `Order.Confirm()`) живуть у `src/Core/Domain/Order.cs`. `Api` віддає готову суму в DTO, а `Web` не перераховує бізнес-правила самостійно.

## Контракти API, помилки та версіонування (`/api/v1`)

* **Формат JSON:** явно зафіксовано `camelCase` (`ConfigureHttpJsonOptions`).
* **Єдиний формат помилок (RFC 9457 `ProblemDetails`):** `400 Bad Request` (валідація з полем `errors` або некоректний JSON), `404 Not Found` (`title` + `detail`), `409 Conflict` (перехоплення `DomainException`). У `Production` stack trace ніколи не віддається клієнту.
* **Політика версіонування (`/api/v1/...`):** поточні маршрути винесені під префікс `/api/v1/orders`. Несумісні зміни контракту (видалення/перейменування полів, зміна типів або семантики відповідей) вносяться лише в нову версію `/api/v2/...`, тоді як `/api/v1/...` залишається стабільною на перехідний період (deprecated) до міграції всіх клієнтів (`Web` та зовнішніх інтеграцій).

## Стиль коду та аналізатори

* `.editorconfig` у корені задає правила форматування (UTF-8, LF, відступи, file-scoped namespaces, сортування `System` usings, `CA1001`, `IDE0005`).
* `Directory.Build.props` у корені задає спільні для всього рішення `LangVersion`, `Nullable`, `ImplicitUsings`, `EnableNETAnalyzers`, `AnalysisLevel=latest-recommended` та `TreatWarningsAsErrors`.

```
dotnet format --verify-no-changes
dotnet restore && dotnet build -warnaserror && dotnet test
```

## Міграції EF Core + SQLite

```
dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

## Запуск двох процесів (Api + Web)

* **API (`http://localhost:5080`, Scalar: `http://localhost:5080/scalar/v1`):**

```
dotnet run --project src/Api --urls http://localhost:5080
```

* **Web (`http://localhost:5090`, список: `http://localhost:5090/orders`):**

```
dotnet run --project src/Web --urls http://localhost:5090
```

### Приклади curl (контракт `/api/v1/orders` і `ProblemDetails`)


# Створення замовлення (201 Created)
```
curl -i -X POST http://localhost:5080/api/v1/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"Назарій","note":"Лаб 13","lines":[{"productName":"Клавіатура","price":2500,"quantity":1}]}'
  ```

# Список замовлень (200 OK)
```
curl -i "http://localhost:5080/api/v1/orders?page=1&pageSize=20&sortBy=total&sortDir=desc"
```

# Невалідне тіло (400 Bad Request + ProblemDetails)
```
curl -i -X POST http://localhost:5080/api/v1/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"","lines":[]}'
  ```

# Неіснуючий id (404 Not Found + ProblemDetails)
```
curl -i "http://localhost:5080/api/v1/orders/no-such-id"
```