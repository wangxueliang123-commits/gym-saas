#Requires -Version 5.1
<#
.SYNOPSIS
  生成 EF Core 迁移包并更新 GymSaaS 数据库。
.EXAMPLE
  ./migrate-database.ps1 -ConnectionString "Server=localhost;Database=GymSaaS;User Id=gym;Password=***;TrustServerCertificate=True"
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ConnectionString,
    [string]$BundlePath = ".\efbundle.exe"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet tool restore
    dotnet ef migrations bundle `
        --project src\Gym.Infrastructure\Gym.Infrastructure.csproj `
        --startup-project src\Gym.Api\Gym.Api.csproj `
        --output $BundlePath `
        --force `
        --self-contained `
        --target-runtime win-x64
    & $BundlePath --connection $ConnectionString
    if ($LASTEXITCODE -ne 0) { throw "迁移包执行失败，退出码 $LASTEXITCODE" }
}
finally {
    Pop-Location
}
Write-Host "数据库迁移完成。"
