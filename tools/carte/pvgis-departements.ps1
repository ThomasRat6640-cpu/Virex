# Ajoute à core/donnees/france-departements.json l'ensoleillement de chaque département, tiré de PVGIS
# (Commission européenne, JRC, base SARAH-2) au centre du département : inclinaison optimale des panneaux orientés
# plein sud, et irradiation annuelle reçue à cette inclinaison (kWh/m²/an). Sans masque de relief : au centre
# d'un département de montagne, l'ombre des sommets ne représente pas une maison en vallée ou en plaine.
# Usage (PowerShell), après generer-france.ps1 : .\tools\carte\pvgis-departements.ps1
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$fichier = Join-Path $ici '..\..\core\donnees\france-departements.json'
$j = Get-Content $fichier -Raw -Encoding UTF8 | ConvertFrom-Json
$ci = [Globalization.CultureInfo]::InvariantCulture
foreach ($d in $j.departements) {
    # Centre : moyenne des points du plus grand contour
    $c = $d.contours | Sort-Object { $_.Count } -Descending | Select-Object -First 1
    $lon = ($c | ForEach-Object { [double]$_[0] } | Measure-Object -Average).Average
    $lat = ($c | ForEach-Object { [double]$_[1] } | Measure-Object -Average).Average
    $url = 'https://re.jrc.ec.europa.eu/api/v5_2/PVcalc?lat={0:0.###}&lon={1:0.###}&peakpower=1&loss=14&aspect=0&optimalinclination=1&usehorizon=0&outputformat=json' -f $lat, $lon
    $url = $url.Replace(',', '.')
    $r = $null
    for ($essai = 0; $essai -lt 3 -and -not $r; $essai++) { try { $r = Invoke-RestMethod -TimeoutSec 60 -Uri $url } catch { Start-Sleep 2 } }
    if (-not $r) { Write-Warning "PVGIS sans réponse pour $($d.code)"; continue }
    $d | Add-Member -Force -NotePropertyName lat -NotePropertyValue ([Math]::Round($lat, 3))
    $d | Add-Member -Force -NotePropertyName lon -NotePropertyValue ([Math]::Round($lon, 3))
    $d | Add-Member -Force -NotePropertyName penteOptimale -NotePropertyValue ([double]$r.inputs.mounting_system.fixed.slope.value)
    $d | Add-Member -Force -NotePropertyName hOptimale -NotePropertyValue ([Math]::Round([double]$r.outputs.totals.fixed.'H(i)_y', 0))
    "{0,-3} {1,-26} {2,3}° {3,5} kWh/m²/an" -f $d.code, $d.nom, $d.penteOptimale, $d.hOptimale
    Start-Sleep -Milliseconds 300
}
$j.source = $j.source + ' ; ensoleillement : PVGIS 5.2 (Commission européenne, JRC, base SARAH-2), au centre de chaque département, panneaux plein sud à l''inclinaison optimale, sans masque de relief'
$json = $j | ConvertTo-Json -Depth 8 -Compress
[IO.File]::WriteAllText($fichier, $json + "`n", (New-Object Text.UTF8Encoding $false))
