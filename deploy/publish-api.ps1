#Requires -Version 5.1
<#
.SYNOPSIS
  发布 Gym.Api，供 IIS 进程内托管。
.EXAMPLE
  ./publish-api.ps1 -Output D:\sites\gym-api
#>
param(
    [string]$Output = "D:\sites\gym-api",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
dotnet publish (Join-Path $root "src\Gym.Api\Gym.Api.csproj") -c $Configuration -o $Output
Write-Host "API 已发布到 $Output"
Write-Host "IIS 站点应用程序池请选择“无托管代码”，并设置 AlwaysRunning + 预加载。"
Write-Host "连接字符串和 Jwt:SigningKey 写入服务器上的 appsettings.Production.json 或环境变量，不要提交到仓库。"
