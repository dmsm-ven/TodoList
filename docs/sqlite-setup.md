# Локальная SQLite база и PostgreSQL

## Локальный запуск

WPF-приложение запускает ASP.NET Core API внутри собственного процесса. HTTP-клиент и API-маршруты сохраняются. Kestrel слушает только loopback-интерфейс и автоматически выбирает свободный порт.

Для сборки и запуска требуется **.NET 11 SDK**. Проекты используют целевые платформы `net11.0` и `net11.0-windows`.

По умолчанию локальная база создаётся по пути:

`%LOCALAPPDATA%\TodoListApp\todolist.db`

Запустить приложение из корня репозитория можно командой:

```powershell
.\run-desktop.ps1
```

Либо напрямую:

```powershell
dotnet run --project .\TodoListApp.Desktop\TodoListApp.Desktop.csproj
```

В локальном режиме Docker и PostgreSQL не требуются. При первом запуске приложение создаёт необходимые таблицы SQLite.

## Серверный режим PostgreSQL

API также поддерживает PostgreSQL. Для отдельного запуска API укажите `Database:Provider=PostgreSQL` и `ConnectionStrings:default` в конфигурации.

Чтобы подключить WPF к PostgreSQL вместо SQLite, добавьте в конфигурацию приложения (например, в User Secrets проекта `TodoListApp.Desktop`) значения:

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

WPF и в этом режиме запускает API внутри своего процесса, но данные хранятся в PostgreSQL. Самостоятельно запущенный API также поддерживает выбор провайдера через `Database:Provider`.
