# Génère core/catalogue-elec/<marque>.json depuis elec-candidats.tsv.
# Une référence n'est écrite que si son code figure dans le document cité (page web, ou texte d'une fiche PDF
# extrait avec pdftotext). Les autres sont refusées et listées. La photo (og:image) est relevée sur les pages web.
# Usage (PowerShell) : .\tools\catalogue\generer-elec.ps1
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$sortie = Join-Path $ici '..\..\core\catalogue-elec'
$cache = Join-Path $env:TEMP 'calcul-catalogue-elec'
New-Item -ItemType Directory -Force $sortie, $cache | Out-Null
$ua = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36'
$md5 = [Security.Cryptography.MD5]::Create()
function Texte([string]$url) {
    $cle = -join ($md5.ComputeHash([Text.Encoding]::UTF8.GetBytes($url)) | ForEach-Object { $_.ToString('x2') })
    $txt = Join-Path $cache "$cle.txt"
    if (-not (Test-Path $txt) -or (Get-Item $txt).Length -eq 0) {
        $bin = Join-Path $cache "$cle.bin"
        try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 90 -Uri $url -UserAgent $ua -OutFile $bin } catch { return '' }
        $tete = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($bin), 0, [Math]::Min(5, (Get-Item $bin).Length))
        if ($tete -eq '%PDF-') { & pdftotext -layout -enc UTF-8 $bin $txt 2>$null } else { Copy-Item $bin $txt }
    }
    if (Test-Path $txt) { return [IO.File]::ReadAllText($txt, [Text.Encoding]::UTF8) } else { return '' }
}
$par = [ordered]@{}; $refus = @()
foreach ($ligne in Get-Content (Join-Path $ici 'elec-candidats.tsv') -Encoding UTF8) {
    if ($ligne.StartsWith('#') -or -not $ligne.Trim()) { continue }
    $c = $ligne -split "`t"
    $marque, $pre, $ref, $fam, $des, $poles, $cal, $cou, $sens, $typ, $mod, $src = $c
    $t = Texte $src
    if (-not $t -or $t.IndexOf($ref, [StringComparison]::OrdinalIgnoreCase) -lt 0) { $refus += "$marque $ref"; continue }
    $o = [ordered]@{ id = "$pre." + ($ref -replace '[^A-Za-z0-9.\-]', ''); famille = $fam; reference = $ref; designation = $des }
    if ($poles) { $o.poles = $poles }; if ($cal) { $o.calibre = [double]$cal }; if ($cou) { $o.courbe = $cou }
    if ($sens) { $o.sensibilite = [double]$sens }; if ($typ) { $o.type = $typ }; if ($mod) { $o.modules = [double]$mod }
    $o.source = $src
    $m = [regex]::Match($t, '<meta[^>]+property="og:image"[^>]+content="(https://[^"]+)"')
    if ($m.Success) { $o.image = $m.Groups[1].Value }
    if (-not $par.Contains($marque)) { $par[$marque] = @() }
    $par[$marque] += , $o
}
Get-ChildItem $sortie -Filter *.json | Remove-Item -Confirm:$false
foreach ($m in $par.Keys) {
    $nom = (($m.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-')) + '.json'
    $json = [ordered]@{ marque = $m; references = $par[$m] } | ConvertTo-Json -Depth 5
    $json = [regex]::Replace($json, '\\u([0-9a-fA-F]{4})', { param($x) [string][char][Convert]::ToInt32($x.Groups[1].Value, 16) })
    [IO.File]::WriteAllText((Join-Path $sortie $nom), $json + "`n", (New-Object Text.UTF8Encoding $false))
    $photos = @($par[$m] | Where-Object { $_.Contains('image') }).Count
    "{0,-20} {1,3} références, {2} avec photo" -f $m, $par[$m].Count, $photos
}
"TOTAL : " + ($par.Values | ForEach-Object { $_.Count } | Measure-Object -Sum).Sum
"REFUSÉES ($($refus.Count)) : " + ($refus -join ' ; ')
