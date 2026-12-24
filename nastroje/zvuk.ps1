# Zostaví hru pre Windows a zmeria, či z nej ide zvuk (v menu má byť ticho, v hre nie).
param([switch]$Bez) # -Bez: nezostavovať, použiť poslednú hru v Build\windows
[Console]::OutputEncoding = [Text.Encoding]::UTF8; Set-Location (Split-Path $PSScriptRoot -Parent)
if (-not $Bez) { pwsh -File nastroje\unity.ps1 Dolina.Editor.Zostav.Windows -Ciel Win64 -Grafika; if ($LASTEXITCODE -ne 0) { exit 1 } }
$p = Start-Process Build\windows\Dolina.exe -PassThru -ArgumentList '-force-vulkan', '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-logFile', 'Build\zvuk.log', '-zvuk'
if (-not $p.WaitForExit(90000)) { Stop-Process -Id $p.Id; 'hra sa neskončila včas' }
Select-String Build\zvuk.log -Pattern '^SKUSKA|Exception|FMOD|[Aa]udio' | Select-Object -First 25 | ForEach-Object { $_.Line }
