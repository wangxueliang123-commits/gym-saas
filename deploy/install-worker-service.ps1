#Requires -Version 5.1
<#
.SYNOPSIS
  用 sc.exe 把 Gym.Worker 注册为 Windows 服务，失败后自动重启。
.EXAMPLE
  ./install-worker-service.ps1 -BinPath D:\services\gym-worker\Gym.Worker.exe
#>
param(
    [string]$BinPath = "D:\services\gym-worker\Gym.Worker.exe",
    [string]$ServiceName = "GymWorker"
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path $BinPath)) {
    throw "找不到 $BinPath，请先运行 publish-worker.ps1。"
}

$existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existing) {
    if ($existing.Status -eq "Running") {
        sc.exe stop $ServiceName | Out-Host
    }
    sc.exe delete $ServiceName | Out-Host
    Start-Sleep -Seconds 2
}

sc.exe create $ServiceName binPath= "`"$BinPath`"" start= auto DisplayName= "Gym SaaS Worker" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "sc.exe create 失败，退出码 $LASTEXITCODE" }

sc.exe description $ServiceName "Gym SaaS 后台任务（Hangfire，含会籍卡到期提醒）" | Out-Host
sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/5000/restart/5000 | Out-Host
sc.exe failureflag $ServiceName 1 | Out-Host
sc.exe start $ServiceName | Out-Host
Write-Host "服务 $ServiceName 已注册并启动。"
