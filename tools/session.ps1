# Virex · séances (collab/PROTOCOLE.md). Usage : powershell -ExecutionPolicy Bypass -File tools\session.ps1 start | start --court | start --actualiser | doctor
# Lance l'outil commun tools\Session (même code que sur Mac). Compatible PowerShell 5.1.
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) {
  $local = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
  if (Test-Path $local) { $dotnet = $local }
}
if (-not $dotnet) { Write-Output 'session : SDK .NET introuvable'; exit 0 }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
& $dotnet run --project (Join-Path $ici 'Session') -c Release --verbosity quiet -- @args
exit $LASTEXITCODE
