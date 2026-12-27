# Локальная SQLite база и перенос PostgreSQL

Локальная версия WPF-приложения запускает ASP.NET Core API внутри своего процесса. HTTP-клиент и API-маршруты сохраняются. Kestrel слушает только loopback-интерфейс и выбирает свободный порт автоматически.

Для сборки и запуска требуется **.NET 11 SDK**. Проекты используют целевые платформы `net11.0` и `net11.0-windows`.

По умолчанию файл базы создаётся здесь:

`%LOCALAPPDATA%\TodoListApp\todolist.db`

Запуск WPF без Docker: из корня репозитория выполните `.\run-desktop.ps1` (или `dotnet run --project .\TodoListApp.Desktop\TodoListApp.Desktop.csproj`). Скрипт `build-and-run.ps1` оставлен для отдельного серверного сценария Docker Compose.

При первом запуске создаются таблицы `employeer`, `job_item`, `job_item_history`, `employeer_payment`, `log_entry` и `app_user`.

## Перенос данных из существующего Docker PostgreSQL

Для стандартной конфигурации репозитория (контейнер PostgreSQL называется `todo_database`, сеть — `todo_network`) используйте готовый скрипт из корня репозитория:

```powershell
.\migrate-docker-to-sqlite.ps1
```

Скрипт:
- подключается к уже работающему контейнеру `todo_database` и считывает из него параметры PostgreSQL;
- запускает утилиту переноса во временном контейнере в той же Docker-сети, поэтому открывать PostgreSQL-порт наружу не требуется;
- переносит данные из PostgreSQL в `%LOCALAPPDATA%\TodoListApp\todolist.db`;
- создаёт резервную копию существующей SQLite базы перед переносом;
- сначала показывает количество записей в каждой таблице PostgreSQL, затем запрашивает подтверждение `YES` перед заменой данных в SQLite;
- автоматически отменяет перенос, если все таблицы источника оказались пустыми.

Перед запуском закройте WPF-приложение. Контейнер PostgreSQL должен быть запущен. Скрипт не удаляет и не изменяет данные PostgreSQL.

Если имя контейнера отличается, его можно передать параметром:

```powershell
.\migrate-docker-to-sqlite.ps1 -ContainerName 'имя_контейнера'
```

Утилита переносит заказчиков, задачи, историю задач, платежи, журнал запросов и пользователей. Первичные ключи сохраняются, вставка выполняется в одной транзакции.

После успешного переноса запускайте WPF-приложение обычным способом. В локальном режиме Docker и PostgreSQL больше не нужны — но исходный Docker-контейнер и его volume рекомендуется сохранить до проверки полноты переноса.

## Ручной перенос PostgreSQL

Если PostgreSQL доступен с Windows-машины по TCP, можно запустить утилиту напрямую:

```powershell
dotnet run --project .\TodoListApp.DbMigration -- "Host=localhost;Port=5432;Database=todo;Username=postgres;Password=YOUR_PASSWORD" "$env:LOCALAPPDATA\TodoListApp\todolist.db"
```

## Серверный режим PostgreSQL

API по-прежнему поддерживает PostgreSQL. Для отдельного запуска укажите `Database:Provider=PostgreSQL` и `ConnectionStrings:default` в конфигурации. По умолчанию для отдельного API используется PostgreSQL; встроенный WPF-хост явно выбирает SQLite.

## Выбор PostgreSQL для WPF

По умолчанию встроенный API использует SQLite. Если требуется подключить WPF к PostgreSQL, добавьте в конфигурацию приложения (например, в User Secrets проекта `TodoListApp.Desktop`) значения:

```json
{
  "Database": {
    "Provider": "PostgreSQL"
  },
  "ConnectionStrings": {
    "default": "Host=localhost;Port=5432;Database=todo;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```

В этом режиме WPF всё равно запускает API внутри своего процесса, но данные хранятся в PostgreSQL. Самостоятельный API также поддерживает выбор через `Database:Provider`.
