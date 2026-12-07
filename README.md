## Лабораторна робота 11: EF Core + SQLite, міграції та зв'язок 1:N

* **Архітектура та залежності:** шар `src/Infrastructure` реалізує `IOrderStore` з `src/Core` через `EfOrderStore` та `AppDbContext` (`Scoped`), водночас `src/Core` не має жодної залежності від EF Core.
* **Модель БД (1:N):** таблиця `Orders` (`OrderRow`) пов'язана з `OrderLines` (`OrderLineRow`) зовнішнім ключем `OrderId` із каскадним видаленням (`DeleteBehavior.Cascade`).
* **Підключення до БД:** ключ `ConnectionStrings:AppDb` у `src/Api/appsettings.json` (за замовчуванням `Data Source=data/app.db`). Відносний шлях перетворюється в абсолютний від `ContentRootPath`, тому файл БД створюється за шляхом `src/Api/data/app.db` (додано в `.gitignore`).
* **Порт API та документація:** `http://localhost:5080`, OpenAPI/Scalar UI у Development — `http://localhost:5080/scalar/v1`.

### Міграції та робота з БД


# Створення міграції
```
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api
```

# Застосування міграцій (створення/оновлення схеми БД)
```
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

# Перевірка створених таблиць (Orders, OrderLines, __EFMigrationsHistory)
```
sqlite3 src/Api/data/app.db ".tables"
```

# Скидання бази даних
```
rm -f src/Api/data/app.db src/Api/data/app.db-shm src/Api/data/app.db-wal
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

# Запуск API та тестів
```
dotnet run --project src/Api --urls http://localhost:5080
dotnet test
```

# Приклади curl
# Створення замовлення (201 Created + Location)
```
curl -i -X POST http://localhost:5080/api/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"Назарій","note":"Перевірка SQLite","lines":[{"productName":"Клавіатура","price":2500,"quantity":1}]}'
  ```

# Список замовлень (перевірка збереження після перезапуску API, 200 OK)
```
curl -i "http://localhost:5080/api/orders?page=1&pageSize=20"
```

# Сума конкретного замовлення (200 OK)
```
curl -i http://localhost:5080/api/orders/<id>/total
```

# Видалення замовлення разом із рядками (204 No Content) та перевірка (404 Not Found)
```
curl -i -X DELETE http://localhost:5080/api/orders/<id>
curl -i http://localhost:5080/api/orders/<id>
```