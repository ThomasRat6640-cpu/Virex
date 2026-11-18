# Génère core/donnees/europe-pays.json : le contour simplifié des pays d'Europe (sauf la France, dessinée par départements),
# pour le fond de la carte du calculateur photovoltaïque.
# Source : Natural Earth, Admin 0 – Countries 1:50 m, version 5.1.2 (domaine public), via github.com/nvkelso/natural-earth-vector.
# Usage (PowerShell) : .\tools\carte\generer-europe.ps1
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = 'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_50m_admin_0_countries.geojson'
$sortie = Join-Path $ici '..\..\core\donnees\europe-pays.json'
# Cadre de la carte (degrés) : de l'Atlantique à la mer Noire, de l'Afrique du Nord à la Scandinavie
$lonMin = -12.5; $lonMax = 32.5; $latMin = 34.0; $latMax = 61.0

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

$geo = (Invoke-WebRequest -UseBasicParsing -TimeoutSec 120 -Uri $source).Content | ConvertFrom-Json
$pays = @(); $points = 0
foreach ($f in $geo.features) {
    $p = $f.properties
    if ($p.ADM0_A3 -eq 'FRA') { continue }
    $polys = New-Object System.Collections.ArrayList
    if ($f.geometry.type -eq 'Polygon') { [void]$polys.Add($f.geometry.coordinates) } else { foreach ($m in $f.geometry.coordinates) { [void]$polys.Add($m) } }
    $anneaux = @()
    foreach ($poly in $polys) {
        $ext = $poly[0]
        # Morceau gardé s'il touche le cadre (avec une marge) et n'est pas minuscule
        $xs = $ext | ForEach-Object { [double]$_[0] }; $ys = $ext | ForEach-Object { [double]$_[1] }
        $x0 = ($xs | Measure-Object -Minimum).Minimum; $x1 = ($xs | Measure-Object -Maximum).Maximum
        $y0 = ($ys | Measure-Object -Minimum).Minimum; $y1 = ($ys | Measure-Object -Maximum).Maximum
        if ($x1 -lt $lonMin - 3 -or $x0 -gt $lonMax + 3 -or $y1 -lt $latMin - 3 -or $y0 -gt $latMax + 3) { continue }
        if (($x1 - $x0) * ($y1 - $y0) -lt 0.02) { continue }
        $s = Simplifier $ext 0.04
        if ($s.Count -ge 4) { $anneaux += ,$s; $points += $s.Count }
    }
    if ($anneaux.Count -eq 0) { continue }
    $nom = if ($p.NAME_FR) { $p.NAME_FR } else { $p.NAME }
    # iso2 : code à deux lettres (pour reconnaître le pays d'une adresse) ; europe : pays du continent européen (calculables)
    $pays += [ordered]@{ code = $p.ADM0_A3; iso2 = $p.ISO_A2_EH; nom = $nom; europe = ($p.CONTINENT -eq 'Europe'); lon = [Math]::Round([double]$p.LABEL_X, 2); lat = [Math]::Round([double]$p.LABEL_Y, 2); contours = $anneaux }
}
$json = [ordered]@{ source = 'Natural Earth, Admin 0 – Countries 1:50 m v5.1.2 (domaine public) ; contours simplifiés'; cadre = @($lonMin, $lonMax, $latMin, $latMax); pays = $pays } | ConvertTo-Json -Depth 8 -Compress
[IO.File]::WriteAllText($sortie, $json + "`n", (New-Object Text.UTF8Encoding $false))
"{0} pays, {1} points, {2} Ko" -f $pays.Count, $points, [Math]::Round((Get-Item $sortie).Length / 1KB)
