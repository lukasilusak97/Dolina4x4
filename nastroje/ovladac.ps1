# Zostaví hru pre Windows, prejde menu a panely umelým ovládačom a odfotí ich do Build\ovladac.
param([switch]$Bez) # -Bez: nezostavovať, použiť poslednú hru v Build\windows
[Console]::OutputEncoding = [Text.Encoding]::UTF8; Set-Location (Split-Path $PSScriptRoot -Parent)
if (-not $Bez) { pwsh -File nastroje\unity.ps1 Dolina.Editor.Zostav.Windows -Ciel Win64 -Grafika; if ($LASTEXITCODE -ne 0) { exit 1 } }
$kam = Join-Path (Get-Location) 'Build\ovladac'; New-Item -ItemType Directory -Force $kam | Out-Null; Get-ChildItem $kam -File | Remove-Item
$p = Start-Process Build\windows\Dolina.exe -PassThru -ArgumentList '-force-vulkan', '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-logFile', "`"$kam\hra.log`"", '-ovladac', "`"$kam`""
if (-not $p.WaitForExit(90000)) { Stop-Process -Id $p.Id; 'hra sa neskončila včas' }
Select-String "$kam\hra.log" -Pattern '^SKUSKA|Exception|^  at Dolina' | Select-Object -First 25 | ForEach-Object { $_.Line }
