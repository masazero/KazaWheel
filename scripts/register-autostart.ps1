<#
.SYNOPSIS
    KazaWheel を Windows ログオン時に管理者権限（UAC ダイアログなし）で自動起動するよう
    タスクスケジューラに登録／解除するスクリプトです。

.EXAMPLE
    # 管理者 PowerShell で実行して登録
    .\scripts\register-autostart.ps1 -ExePath "C:\Program Files\KazaWheel\KazaWheel.exe"

.EXAMPLE
    # 自動起動を解除
    .\scripts\register-autostart.ps1 -Unregister
#>
[CmdletBinding()]
param(
    [string]$ExePath = "",
    [switch]$Unregister
)

$ErrorActionPreference = "Stop"
$taskName = "KazaWheel_AutoStart"

$currentIdentity = [Security.Principal.WindowsIdentity]::GetCurrent()
$currentPrincipal = New-Object Security.Principal.WindowsPrincipal($currentIdentity)
if (-not $currentPrincipal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "This script must be run from an elevated (Administrator) PowerShell."
}

if ($Unregister) {
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
        Write-Host "Removed scheduled task: $taskName" -ForegroundColor Green
    } else {
        Write-Host "Scheduled task not found: $taskName" -ForegroundColor Yellow
    }
    exit 0
}

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $defaultPath = Join-Path (Split-Path $PSScriptRoot -Parent) "publish\win-x64\KazaWheel.exe"
    $ExePath = $defaultPath
}

$resolvedPath = (Resolve-Path $ExePath).Path
if (-not (Test-Path $resolvedPath)) {
    throw "Executable not found: $resolvedPath"
}

$userId = $currentIdentity.Name
$action = New-ScheduledTaskAction -Execute $resolvedPath -WorkingDirectory (Split-Path $resolvedPath -Parent)
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $userId
$principal = New-ScheduledTaskPrincipal -UserId $userId -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -MultipleInstances IgnoreNew

Register-ScheduledTask `
    -TaskName $taskName `
    -Action $action `
    -Trigger $trigger `
    -Principal $principal `
    -Settings $settings `
    -Description "Launch KazaWheel elevated at Windows logon without UAC prompt" `
    -Force | Out-Null

Write-Host "Registered autostart task '$taskName' for $userId -> $resolvedPath" -ForegroundColor Green
