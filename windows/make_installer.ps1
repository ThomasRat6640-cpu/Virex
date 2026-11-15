# Fabrique dist\CalculLibre-Setup-<version>.exe : l'application Windows complète (rien d'autre à installer).
# Équivalent Windows de make_dmg.sh. Usage, depuis la racine du dépôt :
#     powershell -ExecutionPolicy Bypass -File windows\make_installer.ps1
# Prérequis : SDK .NET 8, et Inno Setup 6 (winget install --id JRSoftware.InnoSetup -e).
# La version vient de <Version> dans CalculLibre.Windows.csproj : l'augmenter avant chaque publication.
$ErrorActionPreference = 'Stop'
$racine = Split-Path $PSScriptRoot -Parent
$projet = Join-Path $PSScriptRoot 'CalculLibre.Windows\CalculLibre.Windows.csproj'
$publie = Join-Path $PSScriptRoot 'publish'

$version = ([xml](Get-Content $projet)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "Version introuvable dans $projet" }

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = 'C:\Program Files\dotnet\dotnet.exe' }
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 introuvable : winget install --id JRSoftware.InnoSetup -e" }

# 1. Les tests du cœur doivent passer avant de publier.
& $dotnet test (Join-Path $racine 'core.tests') --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Tests du cœur en échec : pas de publication." }

# 2. Application autonome : .NET et Windows App SDK sont embarqués.
if (Test-Path $publie) { Remove-Item -Recurse -Force $publie }
& $dotnet publish $projet -c Release -r win-x64 --self-contained true -p:Platform=x64 -o $publie --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publication en échec." }
if (-not (Test-Path (Join-Path $publie 'CalculLibre.exe'))) { throw "CalculLibre.exe absent du dossier publié." }

# 3. Fichier d'installation.
& $iscc "/DVersion=$version" "/DSource=$publie" /Q (Join-Path $PSScriptRoot 'installer\CalculLibre.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup en échec." }

$fichier = Join-Path $racine "dist\CalculLibre-Setup-$version.exe"
$empreinte = (Get-FileHash $fichier -Algorithm SHA256).Hash.ToLower()
"Fichier d'installation : $fichier"
"Taille : {0:N0} Mo" -f ((Get-Item $fichier).Length / 1MB)
"SHA-256 : $empreinte"
