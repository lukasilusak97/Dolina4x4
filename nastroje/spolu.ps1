# Skúška spoločnej hry: dve zostavené hry na tomto počítači spojené cez 127.0.0.1. Obrázky a denníky sú v Build\spolu.
param([switch]$Bez) # -Bez: nezostavovať, použiť poslednú hru v Build\windows
[Console]::OutputEncoding = [Text.Encoding]::UTF8; Set-Location (Split-Path $PSScriptRoot -Parent)
if (-not $Bez) { pwsh -File nastroje\unity.ps1 Dolina.Editor.Zostav.Windows -Ciel Win64 -Grafika; if ($LASTEXITCODE -ne 0) { exit 1 } }
$kam = Join-Path (Get-Location) 'Build\spolu'; New-Item -ItemType Directory -Force $kam | Out-Null; Get-ChildItem $kam -File | Remove-Item
$hry = foreach ($k in 'zaloz', 'pripoj') { Start-Process Build\windows\Dolina.exe -PassThru -ArgumentList '-force-vulkan', '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-logFile', "`"$kam\$k.log`"", '-spolu', $k, '-kam', "`"$kam`""; Start-Sleep 4 }
foreach ($p in $hry) { if (-not $p.WaitForExit(120000)) { Stop-Process -Id $p.Id; "hra $($p.Id) sa neskončila včas" } }
foreach ($k in 'zaloz', 'pripoj') { Select-String "$kam\$k.log" -Pattern '^SKUSKA|Exception|^  at Dolina' | Select-Object -First 25 | ForEach-Object { $_.Line } }
