# Ajoute à core/donnees/europe-pays.json l'ensoleillement de chaque pays européen, tiré de PVGIS (Commission européenne,
# JRC) au point de repère du pays (là où son nom est écrit) : inclinaison optimale des panneaux plein sud et irradiation
# annuelle reçue à cette inclinaison (kWh/m²/an). Une seule valeur par pays : c'est un ordre de grandeur, à reprendre
# avec PVGIS à l'adresse exacte pour un projet. Sans masque de relief.
# Usage (PowerShell), après generer-europe.ps1 : .\tools\carte\pvgis-pays.ps1
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$fichier = Join-Path $ici '..\..\core\donnees\europe-pays.json'
$j = Get-Content $fichier -Raw -Encoding UTF8 | ConvertFrom-Json
# Points de repère remplacés : la Russie par Moscou (le point de son nom est en Sibérie)
$points = @{ RUS = @(37.62, 55.75) }
foreach ($p in $j.pays) {
    if (-not $p.europe) { continue }
    $lon = [double]$p.lon; $lat = [double]$p.lat
    if ($points.ContainsKey($p.code)) { $lon = $points[$p.code][0]; $lat = $points[$p.code][1] }
    $url = ('https://re.jrc.ec.europa.eu/api/v5_2/PVcalc?lat={0:0.###}&lon={1:0.###}&peakpower=1&loss=14&aspect=0&optimalinclination=1&usehorizon=0&outputformat=json' -f $lat, $lon).Replace(',', '.')
    $r = $null
    for ($essai = 0; $essai -lt 3 -and -not $r; $essai++) { try { $r = Invoke-RestMethod -TimeoutSec 60 -Uri $url } catch { Start-Sleep 2 } }
    if (-not $r) { Write-Warning "PVGIS sans réponse pour $($p.nom)"; continue }
    $p | Add-Member -Force -NotePropertyName latPvgis -NotePropertyValue ([Math]::Round($lat, 2))
    $p | Add-Member -Force -NotePropertyName lonPvgis -NotePropertyValue ([Math]::Round($lon, 2))
    $p | Add-Member -Force -NotePropertyName penteOptimale -NotePropertyValue ([double]$r.inputs.mounting_system.fixed.slope.value)
    $p | Add-Member -Force -NotePropertyName hOptimale -NotePropertyValue ([Math]::Round([double]$r.outputs.totals.fixed.'H(i)_y', 0))
    "{0} {1,-22} {2,3}° {3,5} kWh/m²/an" -f $p.code, $p.nom, $p.penteOptimale, $p.hOptimale
    Start-Sleep -Milliseconds 300
}
$j.source = $j.source + ' ; ensoleillement : PVGIS 5.2 (Commission européenne, JRC), au point de repère de chaque pays européen, panneaux plein sud à l''inclinaison optimale, sans masque de relief'
$json = $j | ConvertTo-Json -Depth 8 -Compress
[IO.File]::WriteAllText($fichier, $json + "`n", (New-Object Text.UTF8Encoding $false))
