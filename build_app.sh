#!/bin/zsh
# Construit Virex.app (release) et l'installe dans ~/Applications.
set -e
cd "$(dirname "$0")"
export DEVELOPER_DIR=/Library/Developer/CommandLineTools
VERSION=${1:-1.0}
BUILD=$HOME/Library/Developer/Virex-build   # hors iCloud (codesign refuse les xattr)
ARCHS="arm64 x64" core/build_native.sh   # cœur de calcul commun (C#)
swift build -c release --scratch-path "$BUILD"
APP=$BUILD/Virex.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/Frameworks"
cp core/out/libVirexCore.dylib "$APP/Contents/Frameworks/"
cp "$BUILD/release/Virex" "$APP/Contents/MacOS/"
[ -f Resources/AppIcon.icns ] && cp Resources/AppIcon.icns "$APP/Contents/Resources/"
cp Resources/logo/virex-icon-1024.png "$APP/Contents/Resources/virex-logo.png"   # logo de l'accueil
# IA embarquée : moteur llama.cpp de ce Mac + modèle (dossier ia/, rempli par tools/telecharger_ia.sh)
# IA en un coup : à la première construction, le dossier ia/ est rempli tout seul (3,4 Go, empreintes vérifiées).
[ -f ia/modele.gguf ] || [ -n "$VIREX_SANS_IA" ] || tools/telecharger_ia.sh
if [ -f ia/modele.gguf ]; then
  A=$([ "$(uname -m)" = arm64 ] && echo arm64 || echo x64)
  mkdir -p "$APP/Contents/Resources/ia"
  cp -c ia/modele.gguf ia/vision.gguf "$APP/Contents/Resources/ia/"
  cp -cR ia/moteur-$A "$APP/Contents/Resources/ia/"
else
  echo "Attention : dossier ia/ absent, l'app est construite SANS son IA. Lancer tools/telecharger_ia.sh."
fi
cat > "$APP/Contents/Info.plist" <<PL
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Virex</string>
<key>CFBundleDisplayName</key><string>Virex</string>
<key>CFBundleIdentifier</key><string>fr.virex.app</string>
<key>CFBundleExecutable</key><string>Virex</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$VERSION</string>
<key>CFBundleVersion</key><string>$VERSION</string>
<key>CFBundleIconFile</key><string>AppIcon</string>
<key>CFBundleDevelopmentRegion</key><string>fr</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>LSApplicationCategoryType</key><string>public.app-category.productivity</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PL
# Vérifications avant signature : cœur embarqué, aucun chemin de développement, selftest depuis l'app finie.
[ -f "$APP/Contents/Frameworks/libVirexCore.dylib" ] || { echo "ERREUR : cœur absent de Contents/Frameworks"; exit 1; }
if strings "$APP/Contents/MacOS/Virex" | grep -q "$PWD"; then echo "ERREUR : chemin du dépôt présent dans le binaire"; exit 1; fi
ST=$(mktemp -d)
"$APP/Contents/MacOS/Virex" --selftest "$ST" || { echo "ERREUR : selftest échoué depuis l'app"; exit 1; }
rm -rf "$ST"
xattr -cr "$APP"
codesign --force --deep -s - "$APP"
mkdir -p "$HOME/Applications"
rm -rf "$HOME/Applications/Virex.app"
cp -cR "$APP" "$HOME/Applications/Virex.app"   # clone : le modèle de 3 Go n'est pas recopié
echo "Installé : $HOME/Applications/Virex.app"
