## Лабораторна робота 10: Minimal API, валідація, OpenAPI (Scalar)

* **Порт API:** `http://localhost:5080` (зафіксовано в `src/Api/Properties/launchSettings.json`).
* **OpenAPI / Scalar UI (лише Development):** `/openapi/v1.json` та `http://localhost:5080/scalar/v1`.
* **Валідація та помилки:** `FluentValidation` через `AddEndpointFilter` (`400 ValidationProblemDetails`), мапінг `DomainException` у `409 Conflict`, глобальна обробка через `AddProblemDetails` + `UseExceptionHandler` (RFC 9457).

### Запуск API та тестів
```
dotnet run --project src/Api --urls http://localhost:5080
dotnet test
```
### Приклади curl

# Створення замовлення (201 Created + Location)
```
curl -i -G "http://localhost:5080/api/orders" \
  --data-urlencode "page=1" \
  --data-urlencode "pageSize=10" \
  --data-urlencode "search=Іван"
  ```

# Список замовлень із пагінацією та пошуком (200 OK)
```
curl -i "http://localhost:5080/api/orders?page=1&pageSize=10&search=Іван"
```

# Сума конкретного замовлення (200 OK)
```
curl -i http://localhost:5080/api/orders/<id>/total
```

# Помилка валідації (400 Bad Request, ValidationProblemDetails)
```
curl -i -X POST http://localhost:5080/api/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"","lines":[]}'
  ```

# Видалення замовлення (204 No Content) та перевірка (404 Not Found)
```
curl -i -X DELETE http://localhost:5080/api/orders/<id>
curl -i http://localhost:5080/api/orders/<id>
```