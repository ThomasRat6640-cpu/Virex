#!/bin/zsh
# Fabrique dist/CalculLibre-<version>.dmg : application universelle (Apple Silicon + Intel), à partager.
set -e
cd "$(dirname "$0")"
export DEVELOPER_DIR=/Library/Developer/CommandLineTools
VERSION=${1:-1.0}
ARM=$HOME/Library/Developer/CalculLibre-build
X86=$HOME/Library/Developer/CalculLibre-build-x86
core/build_native.sh   # cœur de calcul commun (C#), universel
swift build -c release --scratch-path "$ARM"
swift build -c release --triple x86_64-apple-macosx14.0 --scratch-path "$X86"

STAGE=$HOME/Library/Developer/CalculLibre-dmg
rm -rf "$STAGE"; mkdir -p "$STAGE"
APP=$STAGE/CalculLibre.app
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/Frameworks"
cp core/out/libCalculLibreCore.dylib "$APP/Contents/Frameworks/"
lipo -create "$ARM/release/CalculLibre" "$X86/x86_64-apple-macosx/release/CalculLibre" -output "$APP/Contents/MacOS/CalculLibre"
[ -f Resources/AppIcon.icns ] && cp Resources/AppIcon.icns "$APP/Contents/Resources/"
# IA embarquée : moteurs llama.cpp (Apple Silicon et Intel) + modèle. Sans elle, le DMG n'a pas d'IA.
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
<key>CFBundleName</key><string>CalculLibre</string>
<key>CFBundleDisplayName</key><string>CalculLibre</string>
<key>CFBundleIdentifier</key><string>fr.calcullibre.app</string>
<key>CFBundleExecutable</key><string>CalculLibre</string>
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
[ -f "$APP/Contents/Frameworks/libCalculLibreCore.dylib" ] || { echo "ERREUR : cœur absent de Contents/Frameworks"; exit 1; }
if strings "$APP/Contents/MacOS/CalculLibre" | grep -q "$PWD"; then echo "ERREUR : chemin du dépôt présent dans le binaire"; exit 1; fi
ST=$(mktemp -d)
"$APP/Contents/MacOS/CalculLibre" --selftest "$ST" || { echo "ERREUR : selftest échoué depuis l'app"; exit 1; }
rm -rf "$ST"
xattr -cr "$APP"
codesign --force --deep -s - "$APP"
ln -s /Applications "$STAGE/Applications"
cat > "$STAGE/LISEZ-MOI.txt" <<TXT
CalculLibre $VERSION
Par Thomas RAT, Enzo DEMAILLY et Ethan DILLY, Licence Pro TEFER.

Installation
1. Glisser CalculLibre dans le dossier Applications.
2. Premier lancement : clic droit sur CalculLibre > Ouvrir > Ouvrir.
   (L'app n'est pas signée par Apple, macOS demande une confirmation une seule fois.)
   Si macOS bloque quand même : Réglages Système > Confidentialité et sécurité > Ouvrir quand même.

Configuration : macOS 14 (Sonoma) ou plus récent, Mac Apple Silicon ou Intel.
TXT
mkdir -p dist
DMG=dist/CalculLibre-$VERSION.dmg
rm -f "$DMG"
hdiutil create -volname "CalculLibre $VERSION" -srcfolder "$STAGE" -ov -format UDZO "$DMG" >/dev/null
echo "DMG prêt : $PWD/$DMG"
lipo -info "$APP/Contents/MacOS/CalculLibre"
