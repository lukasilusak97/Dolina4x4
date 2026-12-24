# Skompiluje podpísané release APK. Použitie: pwsh nastroje/zostav.ps1 [-Vystup cesta.apk]
param([string]$Vystup = "Build\Dolina4x4.apk")
$ErrorActionPreference = 'Stop'
$koren = Split-Path $PSScriptRoot -Parent
Set-Location $koren
$verzia = ((Get-Content ProjectSettings\ProjectVersion.txt -TotalCount 1) -split ' ')[1]
$unity = "C:\Program Files\Unity\Hub\Editor\$verzia\Editor\Unity.exe"
if (-not (Test-Path $unity)) { throw "Unity $verzia nie je nainštalované" }
if (-not $env:DOLINA_PODPIS) { $env:DOLINA_PODPIS = 'C:\Work\UnityProjects\_dolina4x4_podpis' }
$cislo = [int](git rev-list --count HEAD)
$log = Join-Path $koren 'Build\zostav.log'
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$p = Start-Process $unity -PassThru -WindowStyle Hidden -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$koren`"", '-buildTarget', 'Android', '-executeMethod', 'Dolina.Editor.Zostav.Android', '-vystup', "`"$Vystup`"", '-cislo', $cislo, '-logFile', "`"$log`""
$p.WaitForExit()
Select-String -Path $log -Pattern 'DOLINA|error CS\d+|Shader error|BuildFailedException' | Select-Object -Unique -First 40 | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { throw "Unity skončilo s kódom $($p.ExitCode), záznam: $log" }
Write-Output "Hotovo: $Vystup, verzia 0.$cislo"
