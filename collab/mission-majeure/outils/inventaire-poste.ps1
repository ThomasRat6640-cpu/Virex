# Virex · L00 · Inventaire, sauvegarde et essai de restauration d'un poste Windows (Enzo, Ethan) · v2 du 2026-12-03
# Lecture seule sur le dépôt : aucun fetch, aucun commit, aucune modification de branche ou de fichier.
# Usage (PowerShell) :
#   powershell -ExecutionPolicy Bypass -File inventaire-poste.ps1 -Depot "$env:USERPROFILE\Documents\Virex"
# Résultat : un dossier privé unique $env:USERPROFILE\Virex-sauvegardes\<date-heure>-L00\ (à garder sur le poste, hors Git).
# À transmettre à Thomas : le seul fichier resume.txt (sans code, sans données d'affaire, chemins abrégés).
# Rédigé sur Mac, corrigé et vérifié sous Windows (PowerShell 5.1) le 2026-12-03 : PowerShell ne distingue pas $b de $B.
# v3 (Enzo, 2026-12-04) : copie octet par octet des fichiers (noms accentués, fins de ligne LF/CRLF), commits orphelins
# sauvés, git sans verrou optionnel (« git status » ne réécrit plus l'index). Restauration : voir L00-PROTOCOLE-CONSERVATION.md.
param([Parameter(Mandatory=$true)][string]$Depot)
$ErrorActionPreference = 'Stop'
$Depot = (Resolve-Path $Depot).Path
$env:GIT_OPTIONAL_LOCKS = '0'   # lecture seule réelle : sans ça, « git status » rafraîchit et réécrit .git\index
$stamp = Get-Date -Format 'yyyy-MM-dd_HHmmss'
$Racine = Join-Path $env:USERPROFILE 'Virex-sauvegardes'
$B = Join-Path $Racine "$stamp-L00"
if (Test-Path $B) { throw "Le dossier $B existe déjà : relancer dans une seconde." }
New-Item -ItemType Directory -Path "$B\bundles","$B\worktrees","$B\refs","$B\hors-git","$B\essai" | Out-Null
# Dossier privé : héritage coupé, accès au seul utilisateur courant
icacls $Racine /inheritance:r /grant:r "$($env:USERNAME):(OI)(CI)F" | Out-Null

$rapport = "$B\inventaire.txt"; $resume = "$B\resume.txt"
$echecs = New-Object System.Collections.Generic.List[string]
function Note($t)   { Add-Content -Path $rapport -Value $t -Encoding UTF8; Write-Host $t }
function Resume($t) { Add-Content -Path $resume -Value $t -Encoding UTF8; Note $t }
function Abrege($p) { return $p.Replace($env:USERPROFILE, '~') }
# Lance git, vérifie le code retour, rend la sortie (lignes)
function G { param([Parameter(ValueFromRemainingArguments=$true)]$a)
  $eap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'   # git écrit sur stderr sans échouer (PowerShell 5.1)
  $out = & git @a 2>&1 | ForEach-Object { "$_" }; $ErrorActionPreference = $eap; if ($LASTEXITCODE -ne 0) { $echecs.Add("git $($a -join ' ') -> code $LASTEXITCODE"); return $null }; return $out }

Resume "Poste : $env:COMPUTERNAME  Date : $(Get-Date -Format o)"
Resume "git : $(git --version)  dotnet : $(try { dotnet --version } catch { 'absent' })"
Resume "Dépôt : $(Abrege $Depot)  origin : $(G -C $Depot remote get-url origin)"
Resume "Avance et retard mesurés sur les références distantes DÉJÀ présentes sur le poste (aucun fetch fait par ce script)."
$nouveau = G -C $Depot for-each-ref --format='%(refname:short) %(committerdate:short)' --sort=-committerdate refs/remotes | Select-Object -First 1
Resume "Référence distante locale la plus récente : $nouveau"

# Références, worktrees, stashes, dépôts imbriqués
G -C $Depot for-each-ref --format='%(objectname) %(refname)' | Set-Content "$B\refs\refs.txt" -Encoding UTF8
G -C $Depot worktree list --porcelain | Set-Content "$B\refs\worktrees.txt" -Encoding UTF8
$st = G -C $Depot stash list --format='%H %gd %gs'; $st | Set-Content "$B\refs\stash.txt" -Encoding UTF8
Resume "Stashes : $(@($st | Where-Object { $_ }).Count)"
$imbriques = Get-ChildItem $Depot -Recurse -Force -Filter .git -ErrorAction SilentlyContinue | Where-Object { $_.FullName -ne (Join-Path $Depot '.git') -and $_.FullName -notmatch '\\(bin|obj|node_modules)\\' }
foreach ($i in $imbriques) { Resume "Dépôt ou worktree imbriqué : $(Abrege $i.FullName)" }

Resume "--- Branches locales (commits absents de toute référence distante locale)"
foreach ($br in (G -C $Depot for-each-ref refs/heads --format='%(refname:short)')) {
  $n = G -C $Depot rev-list --count $br --not --remotes
  Resume "  $br  $(G -C $Depot rev-parse --short=10 $br)  non poussés=$n"
}

# Bundle complet (branches, distantes, tags, stash)
$bundle = "$B\bundles\depot.bundle"
G -C $Depot bundle create $bundle --all | Out-Null
G -C $Depot bundle verify $bundle | Out-Null
if ($LASTEXITCODE -eq 0) { Resume "Bundle : vérifié (code 0)" } else { Resume "Bundle : ÉCHEC de vérification" }

# Commits orphelins (ancien « stash pop », reset…) : hors de toute référence, donc absents du bundle --all.
# Ils sont mis dans un second bundle via un dépôt nu temporaire qui emprunte les objets : aucune référence créée dans le dépôt.
$orphelins = @(G -C $Depot fsck --unreachable --no-reflogs --connectivity-only | Where-Object { $_ -match '^unreachable commit ' } | ForEach-Object { ($_ -split ' ')[2] })
if ($orphelins.Count -gt 0) {
  $tmp = "$B\essai\orphelins.git"
  G init -q --bare $tmp | Out-Null
  # Fin de ligne LF obligatoire : avec le CRLF de Set-Content, git cherche « …/objects\r » et ne trouve rien
  [IO.File]::WriteAllText("$tmp\objects\info\alternates", ((G -C $Depot rev-parse --path-format=absolute --git-path objects) -replace '\\', '/') + "`n")
  foreach ($o in $orphelins) { G -C $tmp update-ref "refs/sauvegarde/orphelin-$($o.Substring(0,10))" $o | Out-Null }
  G -C $tmp bundle create "$B\bundles\commits-orphelins.bundle" --all | Out-Null
  G -C $tmp bundle verify "$B\bundles\commits-orphelins.bundle" | Out-Null
  Remove-Item $tmp -Recurse -Force
}
Resume "Commits orphelins sauvés : $($orphelins.Count)"

# Chaque worktree : index, modifications, non suivis
$wts = (Get-Content "$B\refs\worktrees.txt") | Where-Object { $_ -like 'worktree *' } | ForEach-Object { $_.Substring(9) }
$k = 0
foreach ($w in $wts) {
  $k++; $nom = "{0:D2}-{1}" -f $k, (Split-Path $w -Leaf); $D = "$B\worktrees\$nom"; New-Item -ItemType Directory -Path $D | Out-Null
  Set-Content "$D\chemin.txt" $w -Encoding UTF8
  G -C $w rev-parse HEAD | Set-Content "$D\HEAD"
  G -C $w status --porcelain=v2 --branch --untracked-files=all | Set-Content "$D\status.txt" -Encoding UTF8
  G -C $w diff --cached --binary "--output=$D\index.diff" | Out-Null
  G -C $w diff --binary "--output=$D\worktree.diff" | Out-Null
  $idx = G -C $w rev-parse --path-format=absolute --git-path index
  Copy-Item -LiteralPath ([string]$idx) -Destination "$D\index.git"
  # Liste brute séparée par NUL : noms accentués ou avec espaces conservés tels quels
  $lst = "$D\non-suivis.list0"
  $p = Start-Process git -ArgumentList @('-C', "`"$w`"", 'ls-files', '--others', '--exclude-standard', '-z') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $lst
  if ($p.ExitCode -ne 0) { $echecs.Add("ls-files $w") }
  # Copie octet par octet des non suivis et des fichiers suivis présents (pas de tar : celui de Windows rate les noms
  # accentués sans échouer ; et un checkout peut changer les fins de ligne LF en CRLF, que diffs et index ne voient pas)
  $lstSuivis = "$D\suivis.list0"
  $p = Start-Process git -ArgumentList @('-C', "`"$w`"", 'ls-files', '--cached', '-z') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $lstSuivis
  if ($p.ExitCode -ne 0) { $echecs.Add("ls-files suivis $w") }
  foreach ($jeu in @(@($lst, 'non-suivis'), @($lstSuivis, 'suivis-octets'))) {
    $noms = [IO.File]::ReadAllText($jeu[0], (New-Object Text.UTF8Encoding $false)).Split([char]0) | Where-Object { $_ } | Select-Object -Unique
    foreach ($rel in $noms) {
      $src = "$w/$rel"; if (-not [IO.File]::Exists($src)) { continue }   # fichier suivi supprimé : déjà dans worktree.diff
      $cible = Join-Path "$D\$($jeu[1])" $rel
      try { [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($cible)); [IO.File]::Copy($src, $cible) } catch { $echecs.Add("copie $rel : $($_.Exception.Message)") }
    }
  }
  $lignes = @(G -C $w status --short)
  Resume "--- Worktree $(Abrege $w) : HEAD $(G -C $w rev-parse --short=10 HEAD), branche $(G -C $w rev-parse --abbrev-ref HEAD), $($lignes.Count) ligne(s) de statut"
  foreach ($l in $lignes) { Note "    $l" }
}

# Hors Git : composants IA, exécutables construits, installés et lancés, données de l'app
Note "--- Hors Git (empreintes SHA-256)"
function Empreinte($f, $etiquette) { if (Test-Path -LiteralPath $f) { $h = (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLower(); Resume "  $etiquette $h  $(Abrege $f)" } }
foreach ($f in @('ia\modele.gguf','ia\vision.gguf')) { Empreinte (Join-Path $Depot $f) 'IA' }
Get-ChildItem (Join-Path $Depot 'ia') -Recurse -File -Include *.exe,*.dll -ErrorAction SilentlyContinue | ForEach-Object { Empreinte $_.FullName 'IA moteur' }
Get-ChildItem (Join-Path $Depot 'windows') -Recurse -Filter Virex.exe -ErrorAction SilentlyContinue | ForEach-Object { Empreinte $_.FullName "construit $($_.LastWriteTime.ToString('s'))" }
foreach ($p in @("$env:LOCALAPPDATA\Programs\Virex", "$env:ProgramFiles\Virex", "${env:ProgramFiles(x86)}\Virex")) {
  Get-ChildItem $p -Recurse -Filter Virex.exe -ErrorAction SilentlyContinue | ForEach-Object { Empreinte $_.FullName "installé v$($_.VersionInfo.FileVersion)" } }
Get-ChildItem (Join-Path $Depot 'dist') -File -ErrorAction SilentlyContinue | ForEach-Object { Empreinte $_.FullName "paquet dist" }
Get-Process -Name Virex, llama-server -ErrorAction SilentlyContinue | ForEach-Object { if ($_.Path) { Empreinte $_.Path "en cours (pid $($_.Id))" } }
foreach ($donnees in (Get-ChildItem $env:APPDATA, $env:LOCALAPPDATA -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^(Virex|CalculLibre)$' })) {
  $dest = "$B\hors-git\$($donnees.Parent.Name)-$($donnees.Name)"
  Copy-Item -LiteralPath $donnees.FullName -Destination $dest -Recurse
  $n = (Get-ChildItem $dest -Recurse -File).Count
  Resume "  données appli : $(Abrege $donnees.FullName) copiées en privé ($n fichiers, contenu non transmis)"
}

# Essai de restauration dans un dépôt vierge
$essai = "$B\essai\depot.git"
G init -q --bare $essai | Out-Null
G -C $essai fetch -q $bundle '+refs/*:refs/*' | Out-Null
$restaure = G -C $essai for-each-ref --format='%(objectname) %(refname)'
$origine = Get-Content "$B\refs\refs.txt"
$diff = Compare-Object @($origine) @($restaure)
if (-not $diff) { Resume "Restauration : $(@($origine).Count) références identiques dans un dépôt vierge" } else { Resume "Restauration : ÉCART sur $(@($diff).Count) référence(s)"; $echecs.Add('restauration refs') }
G -C $essai fsck --no-dangling | Out-Null
if ($LASTEXITCODE -eq 0) { Resume "fsck du dépôt restauré : OK" }

# Bilan, puis manifeste (calculé en dernier, sans s'inclure lui-même), puis contrôle du manifeste
if ($echecs.Count -eq 0) { Resume "Bilan : aucune commande en échec" } else { Resume "Bilan : $($echecs.Count) échec(s)"; foreach ($e in $echecs) { Resume "  ÉCHEC $e" } }
Resume "Dossier privé à garder : $(Abrege $B). Transmettre seulement resume.txt."
$manifeste = "$B\SHA256SUMS.txt"
Get-ChildItem $B -Recurse -File | Where-Object { $_.FullName -ne $manifeste } | Sort-Object FullName |
  ForEach-Object { "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.FullName.Substring($B.Length + 1))" } | Set-Content $manifeste -Encoding UTF8
$ko = 0; foreach ($l in Get-Content $manifeste) { $h, $rel = $l -split '  ', 2; if ((Get-FileHash -LiteralPath (Join-Path $B $rel) -Algorithm SHA256).Hash.ToLower() -ne $h) { $ko++ } }
Write-Host "Manifeste : $((Get-Content $manifeste).Count) fichiers, $ko écart(s)."
