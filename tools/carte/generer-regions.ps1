# Génère core/donnees/europe-regions.json : les régions des pays européens (provinces, cantons, comtés… selon le pays),
# avec leur ensoleillement PVGIS, pour la carte et le calcul photovoltaïque hors de France.
# Contours : Natural Earth, Admin 1 – States, Provinces 1:10 m, v5.1.2 (domaine public). Les pays très découpés
# (communes, arrondissements) sont regroupés par grande région (champ « region » de Natural Earth).
# Ensoleillement : PVGIS 5.2 (Commission européenne, JRC) au point de repère de chaque région, plein sud, inclinaison
# optimale, sans masque de relief.
# Usage (PowerShell), après generer-europe.ps1 et pvgis-pays.ps1 : .\tools\carte\generer-regions.ps1 [fichier geojson déjà téléchargé]
param([string]$Local = '')
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = 'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_10m_admin_1_states_provinces.geojson'
$sortie = Join-Path $ici '..\..\core\donnees\europe-regions.json'
$pays = (Get-Content (Join-Path $ici '..\..\core\donnees\europe-pays.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
$cadre = $pays.cadre
$codes = @{}; foreach ($p in $pays.pays) { if ($p.europe -and $p.hOptimale -gt 0) { $codes[$p.code] = $p.nom } }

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
    $r = @(); for ($i = 0; $i -lt $pts.Count; $i++) { if ($garde[$i]) { $r += ,@([Math]::Round([double]$pts[$i][0], 2), [Math]::Round([double]$pts[$i][1], 2)) } }
    return ,$r
}

$texte = if ($Local) { Get-Content $Local -Raw -Encoding UTF8 } else { (Invoke-WebRequest -UseBasicParsing -TimeoutSec 300 -Uri $source).Content }
$geo = $texte | ConvertFrom-Json
$feats = $geo.features | Where-Object { $codes.ContainsKey($_.properties.adm0_a3) }
# Pays très découpés : regroupés par grande région
$parPays = $feats | Group-Object { $_.properties.adm0_a3 }
$groupes = [ordered]@{}
foreach ($gp in $parPays) {
    $regrouper = $gp.Count -gt 60
    foreach ($f in $gp.Group) {
        $pr = $f.properties
        $nom = if ($regrouper -and $pr.region) { $pr.region } elseif ($pr.name_fr) { $pr.name_fr } else { $pr.name }
        if (-not $nom) { continue }
        $cle = $gp.Name + '|' + $nom
        if (-not $groupes.Contains($cle)) { $groupes[$cle] = [ordered]@{ pays = $gp.Name; nom = $nom; contours = New-Object System.Collections.ArrayList; lx = New-Object System.Collections.ArrayList; ly = New-Object System.Collections.ArrayList } }
        $g = $groupes[$cle]
        [void]$g.lx.Add([double]$pr.longitude); [void]$g.ly.Add([double]$pr.latitude)
        $polys = New-Object System.Collections.ArrayList
        if ($f.geometry.type -eq 'Polygon') { [void]$polys.Add($f.geometry.coordinates) } else { foreach ($m in $f.geometry.coordinates) { [void]$polys.Add($m) } }
        foreach ($poly in $polys) {
            $ext = $poly[0]
            $xs = $ext | ForEach-Object { [double]$_[0] }; $ys = $ext | ForEach-Object { [double]$_[1] }
            $x0 = ($xs | Measure-Object -Minimum).Minimum; $x1 = ($xs | Measure-Object -Maximum).Maximum
            $y0 = ($ys | Measure-Object -Minimum).Minimum; $y1 = ($ys | Measure-Object -Maximum).Maximum
            if ($x1 -lt $cadre[0] - 2 -or $x0 -gt $cadre[1] + 2 -or $y1 -lt $cadre[2] - 2 -or $y0 -gt $cadre[3] + 2) { continue }
            if (($x1 - $x0) * ($y1 - $y0) -lt 0.002) { continue }
            $s = Simplifier $ext 0.02
            if ($s.Count -ge 4) { [void]$g.contours.Add($s) }
        }
    }
}
$regions = @(); $n = 0
foreach ($cle in $groupes.Keys) {
    $g = $groupes[$cle]
    if ($g.contours.Count -eq 0) { continue }
    $lon = ($g.lx | Measure-Object -Average).Average; $lat = ($g.ly | Measure-Object -Average).Average
    $url = ('https://re.jrc.ec.europa.eu/api/v5_2/PVcalc?lat={0:0.###}&lon={1:0.###}&peakpower=1&loss=14&aspect=0&optimalinclination=1&usehorizon=0&outputformat=json' -f $lat, $lon).Replace(',', '.')
    $r = $null
    for ($essai = 0; $essai -lt 3 -and -not $r; $essai++) { try { $r = Invoke-RestMethod -TimeoutSec 60 -Uri $url } catch { Start-Sleep 2 } }
    if (-not $r) { Write-Warning "PVGIS sans réponse : $cle"; continue }
    $n++
    $regions += [ordered]@{ id = ('{0}-{1:000}' -f $g.pays, $n); pays = $g.pays; nom = $g.nom; lon = [Math]::Round($lon, 2); lat = [Math]::Round($lat, 2)
                            penteOptimale = [double]$r.inputs.mounting_system.fixed.slope.value; hOptimale = [Math]::Round([double]$r.outputs.totals.fixed.'H(i)_y', 0); contours = @($g.contours) }
    if ($n % 25 -eq 0) { "$n régions…" }
    Start-Sleep -Milliseconds 150
}
$json = [ordered]@{ source = 'Natural Earth, Admin 1 – States, Provinces 1:10 m v5.1.2 (domaine public), contours simplifiés ; ensoleillement : PVGIS 5.2 (Commission européenne, JRC) au point de repère de chaque région, plein sud, inclinaison optimale, sans masque de relief'; regions = $regions } | ConvertTo-Json -Depth 8 -Compress
[IO.File]::WriteAllText($sortie, $json + "`n", (New-Object Text.UTF8Encoding $false))
"{0} régions, {1} Ko" -f $regions.Count, [Math]::Round((Get-Item $sortie).Length / 1KB)
