<#
.SYNOPSIS
    KazaWheel を Windows ログオン時に管理者権限（UAC ダイアログなし）で自動起動するよう
    タスクスケジューラに登録／解除するスクリプトです。

.EXAMPLE
    # 管理者 PowerShell で実行して登録
    .\scripts\register-autostart.ps1 -ExePath "C:\Tools\KazaWheel\KazaWheel.exe"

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

$currentPrincipal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $currentPrincipal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "このスクリプトは「管理者として実行」した PowerShell から実行してください。"
}

if ($Unregister) {
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
        Write-Host "タスク '$taskName' を削除しました。" -ForegroundColor Green
    } else {
        Write-Host "タスク '$taskName' は登録されていません。" -ForegroundColor Yellow
    }
    exit 0
}

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $defaultPath = Join-Path (Split-Path $PSScriptRoot -Parent) "publish\win-x64\KazaWheel.exe"
    $ExePath = $defaultPath
}

$resolvedPath = (Resolve-Path $ExePath).Path
if (-not (Test-Path $resolvedPath)) {
    throw "実行ファイルが見つかりません: $resolvedPath"
}

$action = New-ScheduledTaskAction -Execute $resolvedPath -WorkingDirectory (Split-Path $resolvedPath -Parent)
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest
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
    -Description "KazaWheel をログオン時に管理者権限で自動起動します" `
    -Force | Out-Null

Write-Host "自動起動タスク '$taskName' を登録しました: $resolvedPath" -ForegroundColor Green
Write-Host "今すぐ起動するには次を実行してください: Start-ScheduledTask -TaskName '$taskName'" -ForegroundColor Cyan
