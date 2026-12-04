# Installe (ou met à jour) Virex pour Windows, version d'Ethan, avec raccourcis Bureau et menu Démarrer.
# Relancer ce même script pour récupérer la dernière version de la branche.
$ErrorActionPreference = "Stop"
$Branche = "ethan/fix-projectsview-k"
$Depot   = "https://github.com/ThomasRat6640-cpu/Virex.git"
$Source  = Join-Path $env:USERPROFILE "Virex-source"
$Install = Join-Path $env:LOCALAPPDATA "Programs\Virex-Ethan"

# 1. Outils nécessaires : Git et le SDK .NET 8
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { winget install --id Git.Git -e --accept-source-agreements --accept-package-agreements }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { winget install --id Microsoft.DotNet.SDK.8 -e --accept-source-agreements --accept-package-agreements }
$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")

# 2. Récupérer la dernière version de la branche
if (Test-Path (Join-Path $Source ".git")) {
  git -C $Source fetch origin $Branche
  git -C $Source switch $Branche 2>$null; if ($LASTEXITCODE) { git -C $Source switch -c $Branche --track "origin/$Branche" }
  git -C $Source pull --ff-only
} else {
  git clone --branch $Branche $Depot $Source
}
Set-Location $Source
Write-Host "Version : $(git log -1 --format='%h  %ad  %s' --date=short)"

# 3. L'IA embarquée (3,4 Go, une seule fois ; le script saute ce qui est déjà là)
powershell -ExecutionPolicy Bypass -File tools\telecharger_ia.ps1

# 4. Compiler l'application autonome
dotnet publish windows\Virex.Windows\Virex.Windows.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -o $Install --nologo -v q
if ($LASTEXITCODE) { throw "La compilation a échoué." }
if ((Test-Path "$Source\ia") -and -not (Test-Path "$Install\ia")) { Copy-Item -Recurse "$Source\ia" "$Install\ia" }

# 5. Raccourcis
$Exe = Join-Path $Install "Virex.exe"
$Shell = New-Object -ComObject WScript.Shell
foreach ($Lien in @([Environment]::GetFolderPath("Desktop"), (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"))) {
  $Rc = $Shell.CreateShortcut((Join-Path $Lien "Virex (Ethan).lnk"))
  $Rc.TargetPath = $Exe; $Rc.WorkingDirectory = $Install; $Rc.IconLocation = "$Exe,0"; $Rc.Save()
}
Write-Host "Virex est installé : raccourci « Virex (Ethan) » sur le Bureau et dans le menu Démarrer."
