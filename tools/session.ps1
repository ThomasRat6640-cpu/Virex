# Virex · séances (collab/PROTOCOLE.md). Usage : powershell -ExecutionPolicy Bypass -File tools\session.ps1 start | start --court | start --actualiser | doctor
# Lance l'outil commun tools\Session (même code que sur Mac). Il est compilé une fois, HORS du dépôt, dans le dossier d'état
# du poste, et recompilé seulement quand ses sources changent. Avec --court (hook de Claude Code) : rien n'est compilé ni écrit ;
# si l'outil n'est pas encore compilé, on le dit et on rend 0. Compatible PowerShell 5.1.
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
$court = $args -contains '--court'
$doux = $court -or ($args -contains '--ouverture')   # à l'ouverture d'une séance, un outil manquant ne bloque rien
function Fin($message) { Write-Output "session : $message"; if ($doux) { exit 0 } else { exit 1 } }

$etat = if ($env:VIREX_SESSION_DIR) { $env:VIREX_SESSION_DIR } else { Join-Path $env:LOCALAPPDATA 'Virex-session' }
$dotnet = $null
$cmd = Get-Command dotnet -ErrorAction SilentlyContinue
if ($cmd) { $dotnet = $cmd.Source }
if (-not $dotnet) { $local = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'; if (Test-Path $local) { $dotnet = $local } }
if (-not $dotnet) { Fin 'SDK .NET introuvable' }
$sdks = & $dotnet --list-sdks 2>$null
if (-not ($sdks | Where-Object { $_ -match '^8\.' })) { Fin "SDK .NET 8 absent ($dotnet)" }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'

$fichiers = Get-ChildItem (Join-Path $ici 'Session') -File | Where-Object { $_.Extension -eq '.cs' -or $_.Extension -eq '.csproj' } | Sort-Object Name
$flux = New-Object System.IO.MemoryStream
foreach ($f in $fichiers) { $o = [System.IO.File]::ReadAllBytes($f.FullName); $flux.Write($o, 0, $o.Length) }
$sha = [System.Security.Cryptography.SHA256]::Create()
$empreinte = (($sha.ComputeHash($flux.ToArray()) | ForEach-Object { $_.ToString('x2') }) -join '').Substring(0, 16)
$sortie = Join-Path $etat "outil\$empreinte"
$dll = Join-Path $sortie 'bin\Session\release\Virex.Session.dll'
if (-not (Test-Path $dll)) {
  if ($court) { Fin 'outil pas encore compilé sur ce poste (lancer une fois : tools\session.ps1 doctor)' }
  New-Item -ItemType Directory -Force -Path $sortie | Out-Null
  & $dotnet build (Join-Path $ici 'Session\Session.csproj') -c Release --artifacts-path $sortie -v q *> (Join-Path $sortie 'compilation.log')
  if ($LASTEXITCODE -ne 0 -or -not (Test-Path $dll)) { Write-Output "session : compilation de l'outil impossible (journal : $sortie\compilation.log)"; exit 1 }
}
& $dotnet $dll @args
exit $LASTEXITCODE
