# Génère core/donnees/france-departements.json : le contour simplifié de chaque département de métropole et la zone
# solaire du calculateur photovoltaïque (Eclairage.cs, pvZones) à laquelle il appartient.
# Source des contours : IGN, Admin Express COG 2018, via github.com/gregoiredavid/france-geojson (licence ouverte Etalab).
# Usage (PowerShell) : .\tools\carte\generer-france.ps1
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = 'https://raw.githubusercontent.com/gregoiredavid/france-geojson/master/departements-version-simplifiee.geojson'
$sortie = Join-Path $ici '..\..\core\donnees\france-departements.json'
New-Item -ItemType Directory -Force (Split-Path $sortie) | Out-Null

# Zones du calculateur, par région administrative (d'après les libellés de pvZones).
# Occitanie partagée : ancien Midi-Pyrénées (Toulouse) en « so », ancien Languedoc-Roussillon (Montpellier) en « sud ».
$zones = @{
  nord = '02 59 60 62 80 14 27 50 61 76'                               # Hauts-de-France, Normandie
  idf = '75 77 78 91 92 93 94 95 18 28 36 37 41 45 08 10 51 52 54 55 57 67 68 88'   # Île-de-France, Centre-Val de Loire, Grand Est
  ouest = '22 29 35 56 44 49 53 72 85'                                 # Bretagne, Pays de la Loire
  'centre-est' = '21 25 39 58 70 71 89 90 01 03 07 15 26 38 42 43 63 69 73 74'   # Bourgogne-Franche-Comté, Auvergne-Rhône-Alpes
  so = '16 17 19 23 24 33 40 47 64 79 86 87 09 12 31 32 46 65 81 82'   # Nouvelle-Aquitaine, Occitanie ouest
  sud = '04 05 06 13 83 84 11 30 34 48 66'                             # Provence-Alpes-Côte d'Azur, Occitanie est
  corse = '2A 2B'
}
$zoneDe = @{}; foreach ($z in $zones.Keys) { foreach ($c in $zones[$z] -split ' ') { $zoneDe[$c] = $z } }

# Simplification de Douglas-Peucker (tolérance en degrés), puis arrondi à 3 décimales (environ 100 m)
function Simplifier($pts, [double]$tol) {
    if ($pts.Count -le 3) { return ,$pts }
    $garde = New-Object bool[] $pts.Count; $garde[0] = $true; $garde[$pts.Count - 1] = $true
    $pile = New-Object System.Collections.Stack; $pile.Push(@(0, ($pts.Count - 1)))
    while ($pile.Count -gt 0) {
        $s = $pile.Pop(); $a = $s[0]; $b = $s[1]; $dmax = 0; $imax = -1
        $ax = $pts[$a][0]; $ay = $pts[$a][1]; $bx = $pts[$b][0]; $by = $pts[$b][1]; $dx = $bx - $ax; $dy = $by - $ay; $l = [Math]::Sqrt($dx * $dx + $dy * $dy)
        for ($i = $a + 1; $i -lt $b; $i++) {
            $px = $pts[$i][0]; $py = $pts[$i][1]
            $d = if ($l -eq 0) { [Math]::Sqrt(($px - $ax) * ($px - $ax) + ($py - $ay) * ($py - $ay)) } else { [Math]::Abs($dy * $px - $dx * $py + $bx * $ay - $by * $ax) / $l }
            if ($d -gt $dmax) { $dmax = $d; $imax = $i }
        }
        if ($dmax -gt $tol) { $garde[$imax] = $true; $pile.Push(@($a, $imax)); $pile.Push(@($imax, $b)) }
    }
    $r = @(); for ($i = 0; $i -lt $pts.Count; $i++) { if ($garde[$i]) { $r += ,@([Math]::Round([double]$pts[$i][0], 3), [Math]::Round([double]$pts[$i][1], 3)) } }
    return ,$r
}

$geo = (Invoke-WebRequest -UseBasicParsing -TimeoutSec 60 -Uri $source).Content | ConvertFrom-Json
$deps = @(); $points = 0
foreach ($f in $geo.features) {
    $code = $f.properties.code
    if (-not $zoneDe.ContainsKey($code)) { Write-Warning "Département sans zone : $code"; continue }
    # Un polygone simple est mis dans une liste, comme un multipolygone (PowerShell déplierait sinon le tableau)
    $polys = New-Object System.Collections.ArrayList
    if ($f.geometry.type -eq 'Polygon') { [void]$polys.Add($f.geometry.coordinates) } else { foreach ($m in $f.geometry.coordinates) { [void]$polys.Add($m) } }
    $anneaux = @()
    foreach ($p in $polys) {
        $s = Simplifier $p[0] 0.008          # anneau extérieur seulement
        if ($s.Count -ge 4) { $anneaux += ,$s; $points += $s.Count }
    }
    $deps += [ordered]@{ code = $code; nom = $f.properties.nom; zone = $zoneDe[$code]; contours = $anneaux }
}
$json = [ordered]@{ source = 'IGN, Admin Express COG 2018 (licence ouverte Etalab), via github.com/gregoiredavid/france-geojson ; contours simplifiés'; departements = $deps } | ConvertTo-Json -Depth 8 -Compress
[IO.File]::WriteAllText($sortie, $json + "`n", (New-Object Text.UTF8Encoding $false))
"{0} départements, {1} points, {2} Ko" -f $deps.Count, $points, [Math]::Round((Get-Item $sortie).Length / 1KB)
