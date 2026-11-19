# Génère core/donnees/europe-villes.json : les grandes villes d'Europe (capitales et villes de plus de 400 000 habitants)
# placées à leur position réelle, avec leur nom en français, pour la carte du calculateur photovoltaïque.
# Source : Natural Earth, Populated Places 1:10 m, v5.1.2 (domaine public).
# Usage (PowerShell) : .\tools\carte\generer-villes.ps1 [fichier geojson déjà téléchargé]
param([string]$Local = '')
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = 'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_10m_populated_places.geojson'
$sortie = Join-Path $ici '..\..\core\donnees\europe-villes.json'
$cadre = (Get-Content (Join-Path $ici '..\..\core\donnees\europe-pays.json') -Raw -Encoding UTF8 | ConvertFrom-Json).cadre
$texte = if ($Local) { Get-Content $Local -Raw -Encoding UTF8 } else { (Invoke-WebRequest -UseBasicParsing -TimeoutSec 300 -Uri $source).Content }
$villes = @()
foreach ($f in ($texte | ConvertFrom-Json).features) {
    $p = $f.properties
    $lon = [double]$p.LONGITUDE; $lat = [double]$p.LATITUDE
    if ($lon -lt $cadre[0] -or $lon -gt $cadre[1] -or $lat -lt $cadre[2] -or $lat -gt $cadre[3]) { continue }
    $capitale = [int]$p.ADM0CAP -eq 1
    # France : bien plus de villes (dès 60 000 habitants) ; ailleurs : capitales et villes de plus de 400 000 habitants
    $seuil = if ($p.ADM0_A3 -eq 'FRA') { 60000 } else { 400000 }
    if (-not $capitale -and [double]$p.POP_MAX -lt $seuil) { continue }
    $nom = if ($p.NAME_FR) { $p.NAME_FR } else { $p.NAME }
    $villes += [ordered]@{ nom = $nom; pays = $p.ADM0_A3; lon = [Math]::Round($lon, 3); lat = [Math]::Round($lat, 3); population = [int]$p.POP_MAX; capitale = $capitale }
}
$villes = $villes | Sort-Object { -$_.population }
$json = [ordered]@{ source = 'Natural Earth, Populated Places 1:10 m v5.1.2 (domaine public)'; villes = @($villes) } | ConvertTo-Json -Depth 5 -Compress
[IO.File]::WriteAllText($sortie, $json + "`n", (New-Object Text.UTF8Encoding $false))
"{0} villes" -f $villes.Count
