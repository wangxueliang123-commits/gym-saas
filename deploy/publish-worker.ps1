#Requires -Version 5.1
<#
.SYNOPSIS
  发布 Gym.Worker，供 sc.exe 注册为 Windows 服务。
.EXAMPLE
  ./publish-worker.ps1 -Output D:\services\gym-worker
#>
param(
    [string]$Output = "D:\services\gym-worker",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
dotnet publish (Join-Path $root "src\Gym.Worker\Gym.Worker.csproj") -c $Configuration -o $Output
Write-Host "Worker 已发布到 $Output"
