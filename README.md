## Лабораторна робота 9: Шляхи, JSON, конфігурація, Secrets

* **Кросплатформні шляхи:** усі шляхи будуються через `Path.Combine` та `Path.GetFullPath` відносно `AppContext.BaseDirectory`, без жорстких літералів (`C:\`, `/home/`).
* **Конфігурація:** послідовність джерел `appsettings.json` → `appsettings.{Environment}.json` → `user-secrets` → змінні середовища (`CROSSAPP_`) → аргументи CLI.
* **Атомарний JSON (`FileOrderStore`):** серіалізація в `camelCase`, масив `lines` (`productName`, `quantity`, `price`), читабельна кирилиця (`UnsafeRelaxedJsonEscaping`), запис через `.tmp` + `File.Move(..., overwrite: true)`.
* **Секрети:** ключ `Integration:ApiKey` зберігається в `user-secrets` (локально) або передається через змінну середовища; у консоль друкується лише факт наявності та довжина.

### Профілі запуску

| Профіль | `Logging:MinimumLevel` | `Storage:DataPath` | `Storage:FileName` |
| :--- | :--- | :--- | :--- |
| `Development` (за замовчуванням) | `Debug` | `data` | `orders.json` |
| `Production` | `Warning` | `data-prod` | `orders.json` |

### Таблиця ключів конфігурації

| Ключ у `appsettings.json` | Змінна середовища | Опис | Значення за замовчуванням |
| :--- | :--- | :--- | :--- |
| `EnvironmentName` | `CROSSAPP_ENVIRONMENT` | Активний профіль (`Development` / `Production`) | `Development` |
| `Logging:MinimumLevel` | `CROSSAPP_Logging__MinimumLevel` | Мінімальний рівень логування | `Information` (`Debug` у Dev) |
| `Storage:DataPath` | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | Каталог збереження даних | `data` |
| `Storage:FileName` | `CROSSAPP_Storage__FileName` | Ім'я JSON-файлу сховища | `orders.json` |
| `Orders:Currency` | `CROSSAPP_Orders__Currency` | Валюта для звітів домену замовлень | `UAH` |
| `Integration:ApiKey` | `CROSSAPP_Integration__ApiKey` (або `user-secrets`) | Навчальний секрет (не зберігати в Git!) | *(не заданий)* |

### Приклади запуску та змінних середовища

#### bash / zsh (macOS, Linux)

# Налаштування user-secrets (один раз)
```
dotnet user-secrets init --project src/Cli
dotnet user-secrets set "Integration:ApiKey" "<your-api-key>" --project src/Cli
```

# Експорт та імпорт (запуск із кореня solution або з src/Cli дає той самий файл)
```
dotnet run --project src/Cli -f net10.0 -- export
dotnet run --project src/Cli -f net10.0 -- import
```

# Перевизначення каталогу через просту змінну CROSSAPP_DATA_PATH
```
CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -f net10.0 -- export
```

# Перевизначення профілю, валюти та секрету через префікс CROSSAPP_
```
CROSSAPP_ENVIRONMENT=Production \
CROSSAPP_Orders__Currency=USD \
CROSSAPP_Integration__ApiKey=env-secret-key \
dotnet run --project src/Cli -f net10.0 -- export
```

#### PowerShell (Windows)

# Перевизначення каталогу через CROSSAPP_DATA_PATH
```
$env:CROSSAPP_DATA_PATH = "C:\Temp\crossapp-data"
dotnet run --project src/Cli -f net10.0 -- export
```
# Перевизначення профілю та секрету
```
$env:CROSSAPP_ENVIRONMENT = "Production"
$env:CROSSAPP_Integration__ApiKey = "from-env"
dotnet run --project src/Cli -f net10.0 -- export
```
# Очищення змінних після перевірки
```
Remove-Item Env:CROSSAPP_DATA_PATH, Env:CROSSAPP_ENVIRONMENT, Env:CROSSAPP_Integration__ApiKey -ErrorAction SilentlyContinue
```