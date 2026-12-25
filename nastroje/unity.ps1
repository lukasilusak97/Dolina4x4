# Spustí statickú metódu v Unity bez okna. Použitie: pwsh nastroje/unity.ps1 Dolina.Editor.Skuska.Porovnaj [-Grafika] [-Ciel Android]
param([Parameter(Mandatory)][string]$Metoda, [string]$Ciel = 'Android', [string]$Vzor = '^SKUSKA|^DOLINA', [switch]$Grafika, [switch]$Bez, [switch]$Okno, [string]$Len)
[Console]::OutputEncoding = [Text.Encoding]::UTF8; $koren = Split-Path $PSScriptRoot -Parent; Set-Location $koren
$verzia = ((Get-Content ProjectSettings\ProjectVersion.txt -TotalCount 1) -split ' ')[1]; $log = Join-Path $koren 'Build\unity.log'; New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$a = @('-batchmode', '-projectPath', "`"$koren`"", '-buildTarget', $Ciel, '-executeMethod', $Metoda, '-logFile', "`"$log`""); if ($Okno) { $a = @($a | Where-Object { $_ -ne '-batchmode' }) } # dotyky Unity spracuje len s oknom
if (-not $Bez) { $a += '-quit' } # bez -quit len pre metódy, ktoré bežia viac snímok a skončia samy
if ($Len) { $a += '-len', $Len } # len niektoré snímky
if (-not $Grafika) { $a += '-nographics' }
$p = Start-Process "C:\Program Files\Unity\Hub\Editor\$verzia\Editor\Unity.exe" -PassThru -WindowStyle Hidden -ArgumentList $a; $p.WaitForExit()
Select-String -Path $log -Pattern "$Vzor|error CS\d+|Shader error|^\w*Exception|^  at Dolina" -CaseSensitive | Select-Object -Unique -First 200 | ForEach-Object { $_.Line }
exit $p.ExitCode