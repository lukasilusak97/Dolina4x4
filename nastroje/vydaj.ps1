# Automatické vydanie: skompiluje posledný commit vetvy main z GitHubu a dá APK do GitHub Releases.
# Spúšťa ho .githooks/pre-push po každom pushi do main, ručne: pwsh nastroje/vydaj.ps1
# Kompiluje v samostatnom klone Build\zdroj, takže rozrobené súbory v projekte sa do APK nedostanú.
param([string]$Cakaj = '') # commit, ktorý sa práve posiela; skript počká, kým bude na GitHube
$ErrorActionPreference = 'Stop'
$koren = Split-Path $PSScriptRoot -Parent
$repo = 'lukasilusak97/Dolina4x4'
$klon = Join-Path $koren 'Build\zdroj'
New-Item -ItemType Directory -Force (Join-Path $koren 'Build') | Out-Null
$dennik = Join-Path $koren 'Build\vydaj.log'
function Zapis($t) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $t" | Tee-Object -FilePath $dennik -Append }
function Git-Ok { git @args; if ($LASTEXITCODE -ne 0) { throw "git $args zlyhal ($LASTEXITCODE)" } }

# hook odovzdá skriptu svoje premenné GIT_*, tie by v klone ukazovali na nesprávny repozitár
Get-ChildItem env:GIT_* | Remove-Item

try {
    if ($Cakaj) {
        for ($i = 0; $i -lt 60; $i++) {
            if (((git -C $koren ls-remote origin refs/heads/main) -split '\s')[0] -eq $Cakaj) { break }
            Start-Sleep 5
        }
        if ($i -eq 60) { Zapis "commit $Cakaj sa na GitHube neobjavil, nevydávam"; exit 1 }
    }
    # naraz beží jedno vydanie; kto čaká, vydá potom už najnovší commit
    $zamok = [Threading.Mutex]::new($false, 'Dolina4x4Vydanie')
    try { [void]$zamok.WaitOne() } catch [Threading.AbandonedMutexException] { }
    try {
        if (-not (Test-Path "$klon\.git")) { Git-Ok clone --quiet "https://github.com/$repo.git" $klon }
        Git-Ok -C $klon fetch --quiet origin main
        Git-Ok -C $klon checkout --quiet --force --detach origin/main
        $commit = git -C $klon rev-parse HEAD
        $znacka = "v0.$(git -C $klon rev-list --count HEAD)"
        gh release view $znacka --repo $repo *> $null
        if ($LASTEXITCODE -eq 0) { Zapis "$znacka už je vydaná"; exit 0 }
        Zapis "$znacka kompilujem ($commit)"
        $apk = Join-Path $klon "Build\Dolina4x4-$znacka.apk"
        & (Join-Path $klon 'nastroje\zostav.ps1') -Vystup $apk | ForEach-Object { Zapis $_ }
        $popis = Join-Path $klon 'Build\popis.md'
        git -C $klon log -1 --format='%s%n%n%b' | Where-Object { $_ -notmatch '^Co-Authored-By:' } | Set-Content $popis
        gh release create $znacka $apk --repo $repo --target $commit --title "Dolina 4x4 $($znacka.Substring(1))" --notes-file $popis
        if ($LASTEXITCODE -ne 0) { throw 'gh release create zlyhal' }
        Remove-Item $apk
        Zapis "$znacka vydaná"
    } finally { $zamok.ReleaseMutex() }
} catch { Zapis "CHYBA: $_"; exit 1 }
