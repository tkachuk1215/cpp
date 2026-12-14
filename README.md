# CrossApp — складський облік (Крос-платформне програмування)

Рішення складається з дев'яти проєктів:

- `src/Contracts` — спільні HTTP-контракти (`ProductDto`, `SaveProductRequest`, `PagedResult<T>`) без залежностей від Core/EF/ASP.NET
- `src/Core` — доменна модель, DTO, абстракції, сховища, сервіси, події, звіти, імпорт, опції конфігурації (без ASP.NET і без EF Core)
- `src/Infrastructure` — EF Core + SQLite (`AppDbContext`, `ProductRow`, `BatchRow`, `EfCatalogStore`, міграції), посилання Infrastructure → Core
- `src/Cli` — консольний застосунок (composition root, збирання конфігурації), посилання Cli → Core
- `src/Api` — Minimal API (CRUD, FluentValidation, CORS, OpenAPI / Scalar), посилання Api → Contracts, Core, Infrastructure
- `src/Web` — Blazor Web App (Interactive Server), клієнт до Api; посилання лише на `Contracts` (без `Core` та `Infrastructure`)
- `tests/Core.Tests` — unit-тести `Core` (xUnit), посилання лише на Core
- `tests/Api.Tests` — інтеграційні тести `Api` на `WebApplicationFactory<Program>` із тимчасовою SQLite БД
- `tests/Web.Tests` — unit-тести `ProductsApiClient` із підставним `HttpMessageHandler`

Цільові фреймворки: `net8.0` і `net10.0`. Для `dotnet run` вказуйте `-f net8.0` або `-f net10.0`.

## Доменна модель (тиждень 4)

Стан сутностей інкапсульований: конструктори приватні, об'єкти створюються лише фабричними методами Create,
змінити стан можна лише методами з бізнес-назвами (`RegisterArrival`, `Issue`, `Discontinue`, `Reactivate`, `Archive`).

### Інваріанти

- Id, SKU, назва та одиниця виміру товару не порожні (`ArgumentException`, `Product.Create`)
- Початковий залишок ≥ 0 (`ArgumentOutOfRangeException`, `Product.Create`)
- Статус товару — відомий елемент ProductStatus (`ArgumentOutOfRangeException` / `ArgumentException`, `Product.Create`, `Product.FromDto`)
- Архівний товар не може мати залишок (`ArgumentException`, `Product.Create`)
- Кількість приходу > 0 (`ArgumentOutOfRangeException`, `Product.RegisterArrival`)
- Кількість видачі > 0 (`ArgumentOutOfRangeException`, `Product.Issue`)
- Не можна видати більше, ніж є на залишку (`DomainException`, `Product.Issue`)
- Прихід лише для активного товару, видача не для архівного (`DomainException`, `Product.RegisterArrival`, `Product.Issue`)
- Допустимі переходи статусу: Active ↔ Discontinued, Discontinued → Archived (`DomainException`)
- Архівувати можна лише товар із нульовим залишком (`DomainException`, `Product.Archive`)
- Id, назва й адреса складу не порожні (`ArgumentException`, `Warehouse.Create`, `Warehouse.ChangeAddress`)
- На складі не більше 5 різних товарів, без дублів SKU і без архівних (`DomainException`, `WarehousePlacementPolicy`)
- `FromDto` не обходить перевірки: відновлює сутність через `Create`

## Сервісний шар (тиждень 5)

Сервіс працює з абстракцією `ICatalogStore`, конкретна реалізація обирається вручну в точці входу (ручний DI, без контейнера).

| Компонент | Файл | Призначення |
| :--- | :--- | :--- |
| `ICatalogStore` | `src/Core/Abstractions/ICatalogStore.cs` | Контракт: `List`, `GetById`, `Add`, `Update`, `Remove` |
| `InMemoryCatalogStore` | `src/Core/Storage/InMemoryCatalogStore.cs` | Сховище в пам'яті |
| `FileCatalogStore` | `src/Core/Storage/FileCatalogStore.cs` | JSON-файл, кеш у пам'яті, атомарний запис (`.tmp` + `File.Move`), шлях із конфігурації |
| `CachingCatalogStore` | `src/Core/Storage/CachingCatalogStore.cs` | Декоратор над будь-яким сховищем |
| `CatalogService` | `src/Core/Services/CatalogService.cs` | Бізнес-операції, подія `Changed`, асинхронний імпорт |
| `StoreFactory` | `src/Cli/StoreFactory.cs` | Вибір реалізації за прапорцями |

Режими: без прапорців — пам'ять; `--file` — файл; `--cache` — декоратор; `--file --cache` — обидва.

## Доменні події (тиждень 6)

`CatalogService.Changed` (`EventHandler<CatalogChangedEventArgs>`) піднімається лише після успішної зміни.
`Core` не друкує і не пише логи. Додатково: `INotificationSink`, `FindAll(Func<Product,bool>)`,
`ImportLines(lines, Action<string>)`. Демо подій лаби 6 дивіться в коміті lab06.

## LINQ-звіти (тиждень 7)

Чисті функції в `Core/Reports` приймають `IEnumerable<Product>` і повертають `IReadOnlyList<DTO>`.
Команди: `report-top`, `report-low`, `report-groups`, `report-groups-q`, `report-sum`, `report-join`, `report-moved`,
`demo-deferred`, `bench`. У `demo-deferred` `Count()` дає 5, після `Add` — 6, `ToList()` фіксує знімок (6),
після `Clear` запит дає 0.

## Асинхронність, скасування, тести (тиждень 8)

- `DomainException` — бізнес-правила; `ArgumentException` — аргументи; технічні помилки не маскуються.
- `ICatalogImporter` / `JsonCatalogImporter`: `FileStream` з `useAsync: true`, `StreamAsync` (`IAsyncEnumerable`).
- Токен: Cli → `ImportAsync` → `LoadAsync`; Ctrl+C і `--timeout=мс` з'єднані через `CreateLinkedTokenSource`.
- `dotnet test`: 12 тестів на кожен фреймворк, сховище в тестах `InMemoryCatalogStore`.

## Шляхи, JSON, конфігурація, Secrets (тиждень 9)

### Принципи

- У коді немає абсолютних шляхів (`C:\`, `/home/`): шляхи будуються через `Path.Combine`, бо роздільник залежить від ОС (`\` у Windows, `/` у Linux і macOS), а конкатенація з `"\"` ламається на іншій ОС.
- Базовий каталог — `AppContext.BaseDirectory`, а не `Environment.CurrentDirectory`, який залежить від того, звідки запущено процес. Тому запуск з кореня solution і з `src/Cli` дає один і той самий файл даних.
- Пакети конфігурації підключено лише в `src/Cli`. `Core` містить тільки класи опцій (`AppOptions`, `StorageOptions`) і не знає про JSON-конфігурацію чи user-secrets.

### Порядок джерел (наступне перекриває попередні)

```
appsettings.json → appsettings.{Environment}.json → user-secrets → змінні середовища (CROSSAPP_) → аргументи командного рядка
```
Окремо проста змінна `CROSSAPP_DATA_PATH` перекриває `Storage:DataPath`.

### Таблиця ключів

| Ключ | За замовчуванням | Змінна середовища | Призначення |
| :--- | :--- | :--- | :--- |
| `EnvironmentName` | `Development` | `CROSSAPP_EnvironmentName` | Назва середовища |
| `Storage:DataPath` | `data` | `CROSSAPP_Storage__DataPath`, `CROSSAPP_DATA_PATH` | Каталог даних (відносний — від `AppContext.BaseDirectory`) |
| `Storage:FileName` | `items.json` | `CROSSAPP_Storage__FileName` | Назва файлу даних |
| `Logging:MinimumLevel` | `Information` | `CROSSAPP_Logging__MinimumLevel` | Рівень логу |
| `Warehouse:DefaultUnit` | `шт` | `CROSSAPP_Warehouse__DefaultUnit` | Одиниця за замовчуванням |
| `Integration:ApiKey` | (немає) | `CROSSAPP_Integration__ApiKey` | Secret: user-secrets або змінна середовища |

У файлах вкладені ключі пишуться через `:`, у змінних середовища `:` замінюється на `__`.
Профіль задає `CROSSAPP_ENVIRONMENT` (за замовчуванням `Development`).

### Профілі

| Профіль | Файл | Рівень логу | Дані |
| :--- | :--- | :--- | :--- |
| Development | `appsettings.Development.json` | `Debug` | `data/items.json` поруч зі збіркою |
| Production | `appsettings.Production.json` | `Warning` | `data-prod/items.json` поруч зі збіркою |

### Приклади перевизначення

bash / zsh:
```bash
CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -f net8.0 -- export
CROSSAPP_Storage__FileName=other.json dotnet run --project src/Cli -f net8.0 -- config
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -f net8.0 -- config
```

PowerShell:
```powershell
$env:CROSSAPP_DATA_PATH = "C:\Users\st\data"
$env:CROSSAPP_Storage__FileName = "other.json"
$env:CROSSAPP_ENVIRONMENT = "Production"
dotnet run --project src/Cli -f net8.0 -- export
```

Аргумент командного рядка: `dotnet run --project src/Cli -f net8.0 -- config --Storage:DataPath=tmp`.

### Secrets

`Integration:ApiKey` не зберігається в репозиторії: у git потрапляє лише `UserSecretsId` у `Cli.csproj`.

```bash
dotnet user-secrets init --project src/Cli
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
```

`secrets.json` лежить поза репозиторієм:
- Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`
- Linux / macOS: `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`

user-secrets не шифруються, тож це лише для локальної розробки. Для розгорнутого застосунку використовуйте змінні середовища або спеціалізоване сховище секретів. У консоль друкується лише факт наявності та довжина ключа.

### Експорт та імпорт колекції

```bash
dotnet run --project src/Cli -f net8.0 -- config   # шлях до даних, наявність ApiKey
dotnet run --project src/Cli -f net8.0 -- export   # уся колекція -> items.json
dotnet run --project src/Cli -f net8.0 -- import <шлях до items.json>
```

Формат: масив `ProductDto` (`id`, `sku`, `name`, `unit`, `quantity`), camelCase, з відступами, кирилиця без екранування (`UnsafeRelaxedJsonEscaping`; безпечно, бо JSON не вбудовується в HTML). Запис атомарний: дані пишуться в `*.tmp`, потім `File.Move(..., overwrite: true)`, тому збій посеред запису не пошкодить основний файл. Зіпсований JSON дає зрозуміле повідомлення, а не stack trace.

## Minimal API, валідація, OpenAPI / Scalar (тиждень 10)

HTTP API надає доступ до доменного шару `Core` через стабільний JSON-контракт. `Core` не залежить від ASP.NET Core, а `Cli` залишається повністю робочим.

### Запуск і документація

Порт зафіксовано в `src/Api/Properties/launchSettings.json`: **`http://localhost:5080`**.

```bash
dotnet run --project src/Api
# або явно з портом:
dotnet run --project src/Api --urls http://localhost:5080
```

У середовищі `Development` доступні:
- OpenAPI-документ: `http://localhost:5080/openapi/v1.json`
- Scalar UI: `http://localhost:5080/scalar/v1`

### Маршрути

| Метод | Шлях | Тіло запиту | Коди відповідей |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | — | `200 OK` |
| `GET` | `/api/products?page=1&pageSize=20&search=...` | — | `200 OK` (`{ items, total }`) |
| `GET` | `/api/products/low-stock?threshold=5` | — | `200 OK` (`ProductDto[]`) |
| `GET` | `/api/products/{id}` | — | `200 OK`, `404 Not Found` |
| `POST` | `/api/products` | `SaveProductRequest` | `201 Created` (`Location`), `400 Bad Request` |
| `PUT` | `/api/products/{id}` | `SaveProductRequest` | `200 OK`, `400 Bad Request`, `404 Not Found` |
| `DELETE` | `/api/products/{id}` | — | `204 No Content`, `404 Not Found` |

### Архітектура, DI, валідація та помилки

- **DTO**: у JSON віддається `ProductDto` (`id`, `sku`, `name`, `unit`, `quantity`), на вхід приймається `SaveProductRequest`; доменна сутність `Product` напряму не серіалізується.
- **Валідація**: `SaveProductRequestValidator` (`FluentValidation`) підключено до `POST` і `PUT` через `ValidationFilter<SaveProductRequest>` (`AddEndpointFilter`). Порушення повертає `400 Bad Request` у форматі `ValidationProblemDetails` (RFC 9457).
- **Обробка помилок**: `AddProblemDetails()` + `UseExceptionHandler()` + `DomainExceptionHandler`: `DomainException` → `409 Conflict`, `BadHttpRequestException` / `ArgumentException` → `400 Bad Request`, непередбачені винятки → `500` без stack trace.
- **DI**: `ICatalogStore` зареєстровано як `Singleton` (`InMemoryCatalogStore` із потокобезпекою через `lock`), `IValidator<SaveProductRequest>` — як `Singleton`. Усі обробники отримують сховище параметром делегата.

### Приклади `curl`

```bash
# Список (пагінація + пошук)
curl "http://localhost:5080/api/products?page=1&pageSize=5&search=каб"

# Дефіцит
curl "http://localhost:5080/api/products/low-stock?threshold=10"

# Створити (201 Created + Location)
curl -i -X POST http://localhost:5080/api/products \
  -H "Content-Type: application/json" \
  -d '{"sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}'

# Невалідний запит (400 ValidationProblemDetails)
curl -i -X POST http://localhost:5080/api/products \
  -H "Content-Type: application/json" \
  -d '{"sku":"","name":"X","unit":"","quantity":-1}'

# Отримати за id (200 або 404)
curl -i http://localhost:5080/api/products/s0000001

# Оновити (200 або 400 / 404)
curl -i -X PUT http://localhost:5080/api/products/s0000001 \
  -H "Content-Type: application/json" \
  -d '{"sku":"SKU-001","name":"Мишка USB (нова)","unit":"шт","quantity":55}'

# Видалити (204, повторний GET -> 404)
curl -i -X DELETE http://localhost:5080/api/products/s0000001
```

Готовий набір запитів для VS Code REST Client також лежить у `src/Api/Api.http`.

### Інтеграційні тести

У `tests/Api.Tests` (5 тестів на `WebApplicationFactory<Program>` із тимчасовою SQLite БД) перевіряються: `POST` → `201` + `GET` за `Location` → `200`, невалідний `POST` → `400`, битий JSON → `400`, дубль `Sku` → `409`, `DELETE` + `GET` → `404`.

## EF Core + SQLite, міграції, зв'язок 1:N (тиждень 11)

Сховище в пам'яті замінено на постійну БД SQLite через незмінений інтерфейс `ICatalogStore` — HTTP-маршрути та DTO тижня 10 не змінилися.

### Архітектура та модель даних

- **Залежності**: `Core` не містить пакетів EF Core; `Infrastructure` залежить від `Core` та `Microsoft.EntityFrameworkCore.Sqlite`; `Api` реєструє `AppDbContext` (`AddDbContext` — `Scoped`) і `ICatalogStore → EfCatalogStore` (`AddScoped`).
- **Persistence-моделі (`src/Infrastructure/Persistence/Rows.cs`)**: `ProductRow` **1:N** `BatchRow` (зовнішній ключ `ProductId`, `DeleteBehavior.Cascade`, унікальний індекс по `Sku`). Доменний `Product` не містить навігації й відновлюється в `EfCatalogStore` лише через `Product.Create(...)`.
- **Читання/запис**: читання виконується з `.AsNoTracking()`, запис — через `SaveChanges()`; порушення унікальності `Sku` або `DbUpdateException` перетворюється на `DomainException` → **`409 Conflict`**.

### Рядок підключення

Задається ключем `ConnectionStrings:AppDb` у `src/Api/appsettings.json` (можна перекрити змінною середовища `ConnectionStrings__AppDb`):

```json
"ConnectionStrings": { "AppDb": "Data Source=data/app.db" }
```

Відносний шлях автоматично перетворюється на абсолютний відносно `ContentRootPath` (`src/Api/data/app.db`) через `Path.Combine`, каталог створюється автоматично. Файли `*.db`, `*.db-shm`, `*.db-wal` додані в `.gitignore`, а `src/Infrastructure/Migrations/` зберігаються в Git.

### Команди міграцій

```bash
# Створити міграцію
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api

# Застосувати міграції до БД
dotnet ef database update --project src/Infrastructure --startup-project src/Api

# Переглянути список міграцій і таблиці в SQLite
dotnet ef migrations list --project src/Infrastructure --startup-project src/Api
sqlite3 src/Api/data/app.db ".tables"
```

### Як скинути БД

```bash
rm -f src/Api/data/app.db src/Api/data/app.db-shm src/Api/data/app.db-wal
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

У середовищі `Development` при запуску `src/Api` міграції також застосовуються автоматично (`Database.Migrate()`), а порожня БД заповнюється початковими даними з `SampleData`.

## Blazor-клієнт до власного API (тиждень 12)

Веб-інтерфейс `src/Web` працює виключно через HTTP-контракт `src/Api` — він не посилається на `Infrastructure` і не має доступу до SQLite чи рядка підключення.

### Режим виконання та CORS

- **Обраний режим**: **Blazor Web App — Interactive Server** (`dotnet new blazor --interactivity Server --all-interactive`, глобальний `@rendermode="InteractiveServer"` у `App.razor`). Увесь C#-код компонентів і `ProductsApiClient` виконується на сервері `Web`, а браузер обмінюється з сервером дифами DOM і подіями UI через WebSocket/SignalR.
- **CORS у `src/Api`**: у `Program.cs` зареєстровано політику `"web"` з origin із `Cors:WebOrigin` (`http://localhost:5090`) і підключено `app.UseCors("web")` до `app.MapProducts()`. Для `InteractiveServer` браузерний CORS не застосовується (бо `HttpClient` викликає `Api` напряму із сервера `Web`), але політика дозволяє підключити до цього самого `Api` браузерний клієнт Blazor WebAssembly чи інший SPA з іншим origin.

### Запуск двох процесів і порти

| Процес | Порт | Команда запуску |
| :--- | :--- | :--- |
| `src/Api` | `http://localhost:5080` | `dotnet run --project src/Api --urls http://localhost:5080` |
| `src/Web` | `http://localhost:5090` | `dotnet run --project src/Web --urls http://localhost:5090` |

### Ключі конфігурації

| Файл | Ключ | Значення за замовчуванням | Призначення |
| :--- | :--- | :--- | :--- |
| `src/Web/appsettings.json` | `Api:BaseUrl` | `http://localhost:5080` | Базова адреса типізованого `ProductsApiClient` (жодного `localhost` у `.razor`/`.cs`) |
| `src/Web/appsettings.json` | `Ui:LowStockThreshold` | `10` | Поріг жовтої підсвітки дефіцитних товарів у таблиці |
| `src/Api/appsettings.json` | `Cors:WebOrigin` | `http://localhost:5090` | Дозволений origin веб-клієнта для CORS |

### Маршрути UI та взаємодія з Api

| Сторінка | Маршрут UI | Виклик Api | Коди відповіді |
| :--- | :--- | :--- | :--- |
| Головна | `/` | — | — |
| Список товарів | `/products` | `GET /api/products?page=...&pageSize=...&search=...&sortBy=...&desc=...` | `200 OK` |
| Видалення (зі списку) | `/products` | `DELETE /api/products/{id}` | `204 No Content`, `404 Not Found` |
| Створення товару | `/products/new` | `POST /api/products` | `201 Created`, `400 Bad Request`, `409 Conflict` |
| Редагування товару | `/products/{id}` | `GET /api/products/{id}`, `PUT /api/products/{id}` | `200 OK`, `400 Bad Request`, `404 Not Found`, `409 Conflict` |

### Реалізовані можливості (включно з 4 додатковими завданнями)

1. **Видалення з підтвердженням без перезавантаження**: інлайн-підтвердження («Видалити «SKU»? Так / Ні») у рядку таблиці, після `DELETE` список оновлюється асинхронно.
2. **Пошук і сортування на боці Api**: `Products.razor` передає `search` (з debounce 300 мс), `sortBy` (`sku`/`name`/`unit`/`quantity`), `desc`, `page`, `pageSize` як query-параметри в `GET /api/products` — фільтрація й сортування відбуваються на сервері.
3. **Спільний проєкт `src/Contracts` для Api і Web**:
   - *Плюси*: єдине джерело правди для імен і типів полів JSON (`ProductDto`, `SaveProductRequest`, `PagedResult<T>`), неможливість тихої розбіжності між клієнтом і сервером (компілятор одразу виявляє злам контракту), відсутність дублювання DTO.
   - *Мінуси*: спільне версіонування й компіляційне зв'язування клієнта та сервера (оновлення контракту вимагає узгодженого перезбирання обох проєктів; у мікросервісах або з не-.NET-клієнтами зручніше генерувати клієнт із OpenAPI).
4. **Скасування запитів (`CancellationTokenSource`)**: у `Products.razor` і `ProductEdit.razor` кожен новий запит на читання (або `Dispose()` при швидкому переході сторінок) скасовує попередній `CancellationTokenSource`, тому застарілі відповіді не перезаписують актуальний стан.

### Скріншот списку товарів (`/products`)

![Список товарів складу](docs/lab12-products.png)

## Запуск та збірка

```bash
dotnet build
dotnet test
dotnet run --project src/Cli -f net8.0 -- report-top
dotnet run --project src/Api --urls http://localhost:5080
dotnet run --project src/Web --urls http://localhost:5090
```

## Публікація (Publishing)

- macOS (osx-arm64) Self-contained: `dotnet publish src/Cli -c Release -r osx-arm64 --self-contained true -o publish/sc`
- macOS (osx-arm64) Framework-dependent: `dotnet publish src/Cli -c Release -r osx-arm64 --self-contained false -o publish/fd`
- Linux (linux-x64) Self-contained: `dotnet publish src/Cli -c Release -r linux-x64 --self-contained true`
- Windows (win-x64) Self-contained: `dotnet publish src/Cli -c Release -r win-x64 --self-contained true`

| RID | Режим | Потрібен runtime | Розмір publish |
| :--- | :--- | :---: | :---: |
| osx-arm64 | Framework-dependent (`fd`) | Так | ~0.2 МБ |
| osx-arm64 | Self-contained (`sc`) | Ні | ~80 МБ |
| osx-arm64 | Single-file (`single`) | Ні | ~80 МБ |
| osx-arm64 | Trimmed (`trimmed`) | Ні | ~15 МБ |

`appsettings*.json` копіюються і в збірку, і в publish (`CopyToOutputDirectory` / `CopyToPublishDirectory`).