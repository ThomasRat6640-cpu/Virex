#!/bin/zsh
# Fabrique dist/Virex-<version>.dmg : application universelle (Apple Silicon + Intel), à partager.
set -e
cd "$(dirname "$0")"
export DEVELOPER_DIR=/Library/Developer/CommandLineTools
VERSION=${1:-1.0}
ARM=$HOME/Library/Developer/Virex-build
X86=$HOME/Library/Developer/Virex-build-x86
core/build_native.sh   # cœur de calcul commun (C#), universel
swift build -c release --scratch-path "$ARM"
swift build -c release --triple x86_64-apple-macosx14.0 --scratch-path "$X86"

STAGE=$HOME/Library/Developer/Virex-dmg
rm -rf "$STAGE"; mkdir -p "$STAGE"
APP=$STAGE/Virex.app
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/Frameworks"
cp core/out/libVirexCore.dylib "$APP/Contents/Frameworks/"
lipo -create "$ARM/release/Virex" "$X86/x86_64-apple-macosx/release/Virex" -output "$APP/Contents/MacOS/Virex"
[ -f Resources/AppIcon.icns ] && cp Resources/AppIcon.icns "$APP/Contents/Resources/"
cp Resources/logo/virex-icon-1024.png "$APP/Contents/Resources/virex-logo.png"   # logo de l'accueil
# IA embarquée : moteurs llama.cpp (Apple Silicon et Intel) + modèle. Sans elle, le DMG n'a pas d'IA.
# IA en un coup : à la première construction, le dossier ia/ est rempli tout seul (3,4 Go, empreintes vérifiées).
[ -f ia/modele.gguf ] || [ -n "$VIREX_SANS_IA" ] || tools/telecharger_ia.sh
if [ -f ia/modele.gguf ]; then
  mkdir -p "$APP/Contents/Resources/ia"
  cp -c ia/modele.gguf ia/vision.gguf "$APP/Contents/Resources/ia/"
  cp -cR ia/moteur-arm64 ia/moteur-x64 "$APP/Contents/Resources/ia/"
else
  echo "Dossier ia/ absent : lancer tools/telecharger_ia.sh avant de fabriquer le DMG." >&2; exit 1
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
<key>NSHumanReadableCopyright</key><string>Thomas RAT, Enzo DEMAILLY et Ethan DILLY, Licence Pro TEFER</string>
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
ln -s /Applications "$STAGE/Applications"
cat > "$STAGE/LISEZ-MOI.txt" <<TXT
Virex $VERSION
Par Thomas RAT, Enzo DEMAILLY et Ethan DILLY, Licence Pro TEFER.

Installation
1. Glisser Virex dans le dossier Applications.
2. Premier lancement : clic droit sur Virex > Ouvrir > Ouvrir.
   (L'app n'est pas signée par Apple, macOS demande une confirmation une seule fois.)
   Si macOS bloque quand même : Réglages Système > Confidentialité et sécurité > Ouvrir quand même.

Configuration : macOS 14 (Sonoma) ou plus récent, Mac Apple Silicon ou Intel.
TXT
mkdir -p dist
DMG=dist/Virex-$VERSION.dmg
rm -f "$DMG"
hdiutil create -volname "Virex $VERSION" -srcfolder "$STAGE" -ov -format UDZO "$DMG" >/dev/null
echo "DMG prêt : $PWD/$DMG"
lipo -info "$APP/Contents/MacOS/Virex"
