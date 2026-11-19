#!/bin/zsh
# Télécharge l'IA embarquée de CalculLibre dans le dossier ia/ (hors dépôt : trop lourd pour GitHub, 100 Mo par fichier au plus).
# - le moteur llama.cpp (version figée), pour Mac Apple Silicon et Intel ;
# - le modèle Qwen3.5 4B (licence Apache 2.0) et sa partie « vision », au format GGUF.
# Chaque fichier est vérifié par son empreinte SHA-256. À lancer une seule fois : build_app.sh et make_dmg.sh copient ia/ dans l'app.
set -e
cd "$(dirname "$0")/.."
mkdir -p ia
LLAMA=b12359
HF=https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/main
GH=https://github.com/ggml-org/llama.cpp/releases/download/$LLAMA

prendre() {   # prendre <url> <fichier> <sha256>
  if [ -f "$2" ] && [ "$(shasum -a 256 "$2" | cut -d' ' -f1)" = "$3" ]; then echo "Déjà là : $2"; return; fi
  echo "Téléchargement : $2"
  curl -L --fail --retry 3 -C - -o "$2.partiel" "$1"
  if [ "$(shasum -a 256 "$2.partiel" | cut -d' ' -f1)" != "$3" ]; then echo "Empreinte incorrecte : $2" >&2; rm -f "$2.partiel"; exit 1; fi
  mv "$2.partiel" "$2"
}

prendre $GH/llama-$LLAMA-bin-macos-arm64.tar.gz ia/llama-macos-arm64.tar.gz 82b00abc740160e1b9980e6cc79c117345fa34af058c80e6c0a69aa8ddccde75
prendre $GH/llama-$LLAMA-bin-macos-x64.tar.gz   ia/llama-macos-x64.tar.gz   25320d529077ef5a3d16e7b5da26438f221d88c8c0930a32b0c79457f5eede56
prendre $HF/mmproj-F16.gguf                     ia/vision.gguf              cd88edcf8d031894960bb0c9c5b9b7e1fea6ebee02b9f7ce925a00d12891f864
prendre $HF/Qwen3.5-4B-Q4_K_M.gguf              ia/modele.gguf              00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4

for a in arm64 x64; do
  rm -rf ia/moteur-$a; mkdir -p ia/moteur-$a
  tar -xzf ia/llama-macos-$a.tar.gz -C ia/moteur-$a --strip-components 1
  # On ne garde que le serveur, ses bibliothèques et la licence.
  find ia/moteur-$a -type f ! -name 'llama-server' ! -name '*.dylib' ! -name 'LICENSE*' -delete
done
echo "IA prête dans ia/ :"; du -sh ia/modele.gguf ia/vision.gguf ia/moteur-arm64 ia/moteur-x64
