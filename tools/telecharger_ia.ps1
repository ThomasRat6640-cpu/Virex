# Télécharge l'IA embarquée de CalculLibre dans le dossier ia\ (hors dépôt : trop lourd pour GitHub, 100 Mo par fichier au plus).
# Version Windows de tools/telecharger_ia.sh : mêmes fichiers du modèle, moteur llama.cpp pour Windows (même version figée).
# Chaque fichier est vérifié par son empreinte SHA-256. À lancer une seule fois, dans PowerShell, depuis le dossier du dépôt :
#   powershell -ExecutionPolicy Bypass -File tools\telecharger_ia.ps1
# Ensuite, dotnet build de l'app Windows copie ia\ à côté de CalculLibre.exe ; le cœur (core/Ia.cs) le trouve tout seul.
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
New-Item -ItemType Directory -Force ia | Out-Null
$LLAMA = "b12359"
$HF = "https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/main"
$GH = "https://github.com/ggml-org/llama.cpp/releases/download/$LLAMA"

function Prendre($url, $fichier, $sha) {
  if ((Test-Path $fichier) -and ((Get-FileHash $fichier -Algorithm SHA256).Hash.ToLower() -eq $sha)) { Write-Host "Déjà là : $fichier"; return }
  Write-Host "Téléchargement : $fichier"
  Invoke-WebRequest -Uri $url -OutFile "$fichier.partiel" -UseBasicParsing
  if ((Get-FileHash "$fichier.partiel" -Algorithm SHA256).Hash.ToLower() -ne $sha) { Remove-Item "$fichier.partiel"; throw "Empreinte incorrecte : $fichier" }
  Move-Item -Force "$fichier.partiel" $fichier
}

Prendre "$GH/llama-$LLAMA-bin-win-cpu-x64.zip" "ia\llama-win-x64.zip" "837c1655e87df3b66989f4be33a792a1399c785bf259038dc75c900096683e69"
Prendre "$HF/mmproj-F16.gguf"                 "ia\vision.gguf"       "cd88edcf8d031894960bb0c9c5b9b7e1fea6ebee02b9f7ce925a00d12891f864"
Prendre "$HF/Qwen3.5-4B-Q4_K_M.gguf"          "ia\modele.gguf"       "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4"

if (Test-Path ia\moteur-win-x64) { Remove-Item -Recurse -Force ia\moteur-win-x64 }
Expand-Archive ia\llama-win-x64.zip -DestinationPath ia\moteur-win-x64
# L'archive peut ranger les fichiers dans un sous-dossier : on les remonte.
$exe = Get-ChildItem ia\moteur-win-x64 -Recurse -Filter llama-server.exe | Select-Object -First 1
if ($exe.DirectoryName -ne (Resolve-Path ia\moteur-win-x64).Path) { Get-ChildItem $exe.DirectoryName | Move-Item -Destination ia\moteur-win-x64 -Force }
# On ne garde que le serveur, ses bibliothèques et la licence.
Get-ChildItem ia\moteur-win-x64 -Recurse -File | Where-Object { $_.Name -ne "llama-server.exe" -and $_.Extension -ne ".dll" -and $_.Name -notlike "LICENSE*" } | Remove-Item
Write-Host "IA prête dans ia\ :"; Get-ChildItem ia -File | Format-Table Name, Length
