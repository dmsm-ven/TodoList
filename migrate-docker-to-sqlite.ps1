[CmdletBinding()]
param(
    [string]$ContainerName = 'todo_database',
    [string]$DatabasePath = (Join-Path $env:LOCALAPPDATA 'TodoListApp\todolist.db')
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot

function ConvertTo-ConnectionStringValue([string]$Value) {
    return '"' + $Value.Replace('"', '""') + '"'
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 11 SDK не найден в PATH.'
}
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    throw 'Docker CLI не найден. Убедитесь, что Docker Desktop запущен.'
}

$runningApp = Get-Process -Name 'TodoListApp.Desktop' -ErrorAction SilentlyContinue
if ($runningApp) {
    throw 'Сначала полностью закройте TodoListApp.Desktop. Процесс приложения ещё работает.'
}

Write-Host "==> Проверка PostgreSQL контейнера '$ContainerName'" -ForegroundColor Cyan
$inspectJson = (& docker inspect $ContainerName | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($inspectJson)) {
    throw "Не удалось найти Docker-контейнер '$ContainerName'. Проверьте docker compose ps."
}

$container = (ConvertFrom-Json -InputObject $inspectJson)[0]
if (-not $container.State.Running) {
    throw "Контейнер '$ContainerName' остановлен. Запустите его командой: docker start $ContainerName"
}

$environment = @{}
foreach ($entry in $container.Config.Env) {
    $parts = $entry -split '=', 2
    if ($parts.Count -eq 2) {
        $environment[$parts[0]] = $parts[1]
    }
}

$dbUser = if ($environment['POSTGRES_USER']) { $environment['POSTGRES_USER'] } else { 'postgres' }
$dbName = if ($environment['POSTGRES_DB']) { $environment['POSTGRES_DB'] } else { $dbUser }
$dbPassword = $environment['POSTGRES_PASSWORD']

if (-not $dbPassword -and $environment['POSTGRES_PASSWORD_FILE']) {
    $passwordFile = $environment['POSTGRES_PASSWORD_FILE']
    $dbPassword = (& docker exec $ContainerName sh -c "cat '$passwordFile'" | Out-String).TrimEnd()
    if ($LASTEXITCODE -ne 0) {
        throw 'Не удалось прочитать POSTGRES_PASSWORD_FILE из контейнера.'
    }
}
if ([string]::IsNullOrWhiteSpace($dbPassword)) {
    throw 'В контейнере не найдена переменная POSTGRES_PASSWORD или POSTGRES_PASSWORD_FILE. Проверьте конфигурацию PostgreSQL.'
}

$networkName = $container.NetworkSettings.Networks.PSObject.Properties.Name | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($networkName)) {
    throw "Контейнер '$ContainerName' не подключён ни к одной Docker-сети."
}

$connectionString = "Host=$ContainerName;Port=5432;Database=$(ConvertTo-ConnectionStringValue $dbName);Username=$(ConvertTo-ConnectionStringValue $dbUser);Password=$(ConvertTo-ConnectionStringValue $dbPassword)"

$databaseFolder = Split-Path -Parent $DatabasePath
New-Item -ItemType Directory -Force -Path $databaseFolder | Out-Null
$DatabasePath = [System.IO.Path]::GetFullPath($DatabasePath)
$databaseFileName = Split-Path -Leaf $DatabasePath

if (Test-Path -LiteralPath $DatabasePath) {
    $backupPath = "$DatabasePath.backup.$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    Copy-Item -LiteralPath $DatabasePath -Destination $backupPath
    Write-Host "Резервная копия текущей SQLite базы: $backupPath" -ForegroundColor Yellow
}

$publishPath = Join-Path $env:TEMP "TodoListDbMigration-$PID"
if (Test-Path -LiteralPath $publishPath) {
    Remove-Item -LiteralPath $publishPath -Recurse -Force
}

try {
    Write-Host '==> Публикация утилиты переноса' -ForegroundColor Cyan
    dotnet publish .\TodoListApp.DbMigration\TodoListApp.DbMigration.csproj -c Release -o $publishPath
    if ($LASTEXITCODE -ne 0) {
        throw "Публикация утилиты завершилась с кодом $LASTEXITCODE."
    }

    Write-Host "==> Подключение к PostgreSQL через Docker-сеть '$networkName'" -ForegroundColor Cyan
    Write-Host "Источник: $ContainerName / $dbName"
    Write-Host "Назначение: $DatabasePath"
    Write-Host 'Утилита запросит подтверждение YES перед заменой содержимого SQLite.'

    & docker run --rm -i --network $networkName --mount "type=bind,source=$publishPath,target=/app,readonly" --mount "type=bind,source=$databaseFolder,target=/data" mcr.microsoft.com/dotnet/aspnet:11.0 dotnet /app/TodoListApp.DbMigration.dll $connectionString "/data/$databaseFileName"

    if ($LASTEXITCODE -ne 0) {
        throw "Миграция завершилась с кодом $LASTEXITCODE. Смотри сообщение утилиты выше."
    }

    Write-Host '==> Перенос завершён. Запускай WPF-приложение.' -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $publishPath) {
        Remove-Item -LiteralPath $publishPath -Recurse -Force
    }
}
