# Локальная SQLite база и перенос PostgreSQL

Локальная версия WPF-приложения запускает ASP.NET Core API внутри своего процесса. HTTP-клиент и API-маршруты сохраняются. Kestrel слушает только loopback-интерфейс и выбирает свободный порт автоматически.

Для сборки и запуска требуется **.NET 11 SDK**. Проекты используют целевые платформы `net11.0` и `net11.0-windows`.

По умолчанию файл базы создаётся здесь:

`%LOCALAPPDATA%\TodoListApp\todolist.db`

Запуск WPF без Docker: из корня репозитория выполните `.\run-desktop.ps1` (или `dotnet run --project .\TodoListApp.Desktop\TodoListApp.Desktop.csproj`). Скрипт `build-and-run.ps1` оставлен для отдельного серверного сценария Docker Compose.

При первом запуске создаются таблицы `employeer`, `job_item`, `job_item_history`, `employeer_payment`, `log_entry` и `app_user`.

## Перенос существующей PostgreSQL базы

Сначала сделайте резервную копию PostgreSQL и закройте WPF-приложение. Утилита миграции заменяет содержимое целевой SQLite базы данными PostgreSQL.

Из корня репозитория выполните:

```powershell
dotnet run --project .\TodoListApp.DbMigration -- "Host=localhost;Port=5432;Database=todo;Username=postgres;Password=YOUR_PASSWORD" "$env:LOCALAPPDATA\TodoListApp\todolist.db"
```

Утилита запросит подтверждение `YES`. Переносятся заказчики, задачи, история задач, платежи, журнал запросов и пользователи. Первичные ключи сохраняются, вставка выполняется в одной транзакции.

После переноса запустите WPF-приложение. В локальном режиме Docker и PostgreSQL больше не нужны.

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
