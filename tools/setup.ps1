# Prepara este clon para trabajar (una vez por ordenador). Uso: powershell -File tools/setup.ps1 -Nombre ana
param([Parameter(Mandatory = $true)][string]$Nombre)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if ($Nombre -notmatch '^[a-z0-9][a-z0-9-]{1,20}$') { throw "Nombre no válido: minúsculas, números y guiones (p. ej. ana)." }
git config core.hooksPath .githooks
git config core.autocrlf false
git config pull.rebase true
git config hf.nombre $Nombre
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe"
if (-not (Test-Path $unity)) { Write-Warning "No encuentro Unity 6000.6.12f1 en $unity. Instálalo desde Unity Hub (o pasa -Unity a tools/regenerar.ps1)." }
Write-Host "Listo. Tus ramas: $Nombre/<tarea>. Bloqueos locales activos (.githooks)."
