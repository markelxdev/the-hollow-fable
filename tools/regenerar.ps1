# Regenera escenas y recursos (y opcionalmente build + QA). Unity debe estar cerrado.
# Uso: powershell -File tools/regenerar.ps1 [-Build] [-Qa] [-Unity <ruta a Unity.exe>]
param([switch]$Build, [switch]$Qa, [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not (Test-Path $Unity)) { throw "No encuentro Unity en $Unity" }
New-Item -ItemType Directory -Force "$root\Logs" | Out-Null
function Invoke-Unity([string]$method, [string]$log) {
    $p = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$root`"", '-executeMethod', $method, '-logFile', "`"$log`"")
    $errors = Select-String -Path $log -Pattern 'error CS\d+' -List
    if ($errors) { Get-Content $log | Select-String 'error CS' | Select-Object -First 10; throw "Errores de compilación (ver $log)" }
    if ($p.ExitCode -ne 0) { throw "Unity terminó con código $($p.ExitCode) (ver $log)" }
}
Invoke-Unity 'HollowFable.EditorTools.HollowFableBuilder.BuildAllBatch' "$root\Logs\regenerar.log"
if (-not (Select-String -Path "$root\Logs\regenerar.log" -SimpleMatch '[HollowFable] Prototipo construido.' -Quiet)) { throw 'El constructor no terminó (ver Logs\regenerar.log)' }
Write-Host 'Regenerado sin errores.'
if ($Build -or $Qa) {
    Invoke-Unity 'HollowFable.EditorTools.HollowFableBuilder.BuildWindows' "$root\Logs\build.log"
    Write-Host 'Build de Windows en Builds\Windows.'
}
if ($Qa) {
    $qa = "$root\Logs\qa"
    Remove-Item -Recurse -Force $qa -ErrorAction SilentlyContinue
    Start-Process -FilePath "$root\Builds\Windows\TheHollowFable.exe" -Wait -ArgumentList @('-hfCapture', "`"$qa`"", '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0')
    $first = Get-Content "$qa\log.txt" -TotalCount 1
    Select-String -Path "$qa\log.txt" -SimpleMatch 'QA FALLO'
    Write-Host "QA: $first ($((Select-String -Path "$qa\log.txt" -SimpleMatch 'QA OK').Count) OK)"
    if ($first -ne 'errores: 0') { exit 1 }
}
