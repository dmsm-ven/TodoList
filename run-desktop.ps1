[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 10 SDK не найден в PATH. Установите .NET 10 SDK.'
}

Write-Host "==> Запуск TodoListApp.Desktop ($Configuration)" -ForegroundColor Cyan
dotnet run --project .\TodoListApp.Desktop\TodoListApp.Desktop.csproj --configuration $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "WPF приложение завершилось с кодом $LASTEXITCODE"
}
