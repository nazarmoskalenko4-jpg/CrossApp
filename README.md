# Лабораторна робота 14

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

## Запуск у Docker

Система (`Api` + Blazor `Web`) упакована у multi-stage контейнерні образи (`sdk:10.0` для збірки -> `aspnet:10.0` для виконання) і запускається однією командою з кореня репозиторію.

### Конфігурація через `.env`

За потреби скопіюйте шаблон `.env.example` у `.env` (`.env` додано до `.gitignore` та `.dockerignore`, справжні секрети до репозиторію не потрапляють):

```
cp .env.example .env
```

Змінні за замовчуванням: `API_PORT=8080`, `WEB_PORT=8081`, `DB_FILE=app.db`. Якщо `.env` відсутній, Compose автоматично використовує ці значення.

### Основні команди

# Збірка та запуск усієї системи (з -d — у фоновому режимі)
```
docker compose up --build
docker compose up --build -d
```

# Стан контейнерів та логи API (запуск Kestrel і міграції)
```
docker compose ps
docker compose logs -f api
```

# Зупинка контейнерів (дані SQLite у ./data/app.db зберігаються)
```
docker compose down
```

# Зупинка з видаленням named volumes (небезпечно для даних у named volume)
```
docker compose down -v
```

### Адреси на хості та взаємодія `Web` -> `Api`

* **API Healthcheck:** `http://localhost:8080/health` (повертає `200 OK`, `Healthy`)
* **API CRUD:** `http://localhost:8080/api/v1/orders`
* **Scalar UI:** `http://localhost:8080/scalar/v1` (вмикається через `OpenApi__Enabled=true`)
* **Blazor Web UI:** `http://localhost:8081/orders`
* **Зв'язок `Web` із контейнером `Api`:**
  * усередині мережі Docker Compose сервіс `web` отримує `Api__BaseUrl=http://api:8080` через `environment` (звернення за іменем сервісу);
  * якщо запускати `src/Web` локально на хості проти API у контейнері, задайте у `src/Web/appsettings.json` (або змінній `Api__BaseUrl`) адресу `http://localhost:8080`.
* **Якщо порт на хості зайнятий:** змініть `API_PORT` або `WEB_PORT` у `.env` (або ліву частину `ports` у `docker-compose.yml`, наприклад `"8082:8080"`) без зміни коду й перезбирання образу.

### Міграції БД у контейнері

Обрано автоматичне застосування міграцій під час старту API у `src/Api/Program.cs` (`Database.Migrate()`). На відміну від `EnsureCreated()`, міграції підтримують еволюцію схеми та таблицю `__EFMigrationsHistory`, і водночас не вимагають встановлення `dotnet-ef` та SDK у фінальний runtime-образ. Файл БД зберігається на хості в `./data/app.db` через bind mount `./data:/app/data`.

### Багатоплатформна збірка та GitHub Container Registry (GHCR)

Для кросплатформної сумісності між машинами на Apple Silicon (`linux/arm64`) і Windows/Linux (`linux/amd64`) образи збираються через `docker buildx` та публікуються в GHCR:

```
docker buildx build --platform linux/amd64,linux/arm64 \
  -t ghcr.io/nazarmoskalenko4-jpg/crossapp-api:latest --push .
```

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

## Запуск двох процесів локально (Api + Web)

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
  -d '{"customer":"Назарій","note":"Лаб 14","lines":[{"productName":"Клавіатура","price":2500,"quantity":1}]}'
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


### Перевірка `/health`, CRUD і персистентності (Docker, порт 8080)

# Перевірка стану API (200 OK, Healthy)
```
curl -i http://localhost:8080/health
```

# Створення замовлення (201 Created)
```
curl -i -X POST http://localhost:8080/api/v1/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"Тест","note":"Захист","lines":[{"productName":"Миша","price":1000,"quantity":1}]}'
  ```

# Перевірка файлу БД на хості, перезапуск API і повторний GET
```
ls -lh data/app.db
docker compose restart api
curl -s http://localhost:8080/api/v1/orders
```