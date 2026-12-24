# Zostaví hru pre Windows, spustí ju na Vulkane ako na tablete a odfotí do Build\snimky\zostavena.png.
Set-Location (Split-Path $PSScriptRoot -Parent)
pwsh -File nastroje\unity.ps1 Dolina.Editor.Zostav.Windows -Ciel Win64 -Grafika
if ($LASTEXITCODE -ne 0) { exit 1 }
$obr = Join-Path (Get-Location) 'Build\snimky\zostavena.png'; Remove-Item $obr -ErrorAction SilentlyContinue
$p = Start-Process Build\windows\Dolina.exe -PassThru -ArgumentList '-force-vulkan', '-screen-width', '1600', '-screen-height', '900', '-screen-fullscreen', '0', '-logFile', 'Build\windows.log', '-snimka', "`"$obr`""
if (-not $p.WaitForExit(90000)) { Stop-Process -Id $p.Id; 'hra sa neskončila včas' }
Select-String Build\windows.log -Pattern 'Exception|Error|Vulkan API|Shader' | Select-Object -First 15 | ForEach-Object { $_.Line }
Test-Path $obr