## Лабораторна робота 12: Blazor-клієнт до власного API

* **Режим Blazor та виконання коду:** обрано `Interactive Server` (`dotnet new blazor --interactivity Server --all-interactive`, на сторінках задано `@rendermode InteractiveServer`). Весь C#-код компонентів і `HttpClient` виконуються на сервері `src/Web`, а браузер отримує оновлення DOM і надсилає події UI через з'єднання SignalR.
* **Архітектура та межі шарів:** `src/Web` не посилається на `src/Infrastructure` і не містить рядка підключення до SQLite. Клієнт взаємодіє з даними виключно через HTTP-контракт `src/Api` за допомогою типізованого клієнта `OrdersApiClient` (`AddHttpClient<OrdersApiClient>`).
* **Спільний проєкт `src/Contracts`:** містить спільні DTO (`OrderResponseDto`, `SaveOrderRequest`, `PagedResponse<T>` тощо) без залежностей від `Core` чи `Infrastructure`. Плюси — єдина схема JSON і перевірка типів на етапі компіляції без дублювання DTO; мінуси — сильніше зв'язування, оскільки зміна контракту потребує узгодженої перезбірки обох проєктів.
* **Конфігурація та CORS:**
  * у `src/Web/appsettings.json` задано ключ `Api:BaseUrl` (`http://localhost:5080`), у `.cs` та `.razor` файлах `src/Web` немає жодного `localhost`-літерала;
  * у `src/Api/appsettings.json` задано `Cors:WebOrigin` (`http://localhost:5090`), у `src/Api/Program.cs` підключено політику `"web"` через `app.UseCors("web")` до мапінгу маршрутів;
  * у режимі `Interactive Server` виклики `HttpClient` є server-to-server, тому браузерний CORS їх не блокує; політика налаштована для підтримки `Blazor WebAssembly` або іншого браузерного клієнта з іншим origin.
* **Функціональність UI:** список замовлень `/orders` (таблиця із сумою та датою, стан завантаження, порожній стан, пошук і сортування на боці API, пагінація, підтвердження замовлення, видалення з підтвердженням без перезавантаження, скасування запитів через `CancellationTokenSource`) та форма `/orders/new` і `/orders/{id}` (динамічні рядки, `DataAnnotationsValidator`, показ серверних помилок `400` біля полів, обробка `404`, `409 Conflict` і недоступного API).
* **Порти та маршрути:**
  * API: `http://localhost:5080` (Scalar UI: `http://localhost:5080/scalar/v1`)
  * Web: `http://localhost:5090` (список: `http://localhost:5090/orders`, створення: `http://localhost:5090/orders/new`)

### Запуск двох процесів

**Термінал 1 — запуск API (порт 5080):**
```
dotnet run --project src/Api --urls http://localhost:5080
```
**Термінал 2 — запуск Blazor Web (порт 5090):**

```
dotnet run --project src/Web --urls http://localhost:5090
```
### Збірка, тести та самоперевірка

# Збірка рішення та запуск усіх тестів
```
dotnet build
dotnet test
```

# Перевірка, що у .cs та .razor файлах Web немає localhost
```
grep -rn "localhost" src/Web --include="*.cs" --include="*.razor"
```
### Приклади curl (перевірка контракту, сортування та CORS)

# Перевірка списку замовлень із пошуком та сортуванням на боці API (200 OK)
```
curl -i "http://localhost:5080/api/orders?page=1&pageSize=20&sortBy=total&sortDir=desc"
```

# Перевірка заголовка Access-Control-Allow-Origin для Web (200 OK)
```
curl -i -H "Origin: http://localhost:5090" "http://localhost:5080/api/orders"
```

# Перевірка неіснуючого замовлення (404 Not Found)
```
curl -i "http://localhost:5080/api/orders/no-such-id"
```