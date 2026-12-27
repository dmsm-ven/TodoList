[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 11 SDK не найден в PATH. Установите .NET 11 SDK.'
}

$sdkVersion = (& dotnet --version).Trim()
if (-not $sdkVersion.StartsWith('11.')) {
    throw "Для этого проекта требуется .NET 11 SDK. Обнаружена версия: $sdkVersion"
}

Write-Host "==> Запуск TodoListApp.Desktop ($Configuration)" -ForegroundColor Cyan
dotnet run --project .\TodoListApp.Desktop\TodoListApp.Desktop.csproj --configuration $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "WPF приложение завершилось с кодом $LASTEXITCODE"
}
