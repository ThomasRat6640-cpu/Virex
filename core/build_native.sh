#!/bin/zsh
# Compile le cœur C# en bibliothèque native macOS universelle : core/out/libCalculLibreCore.dylib
# (utilisée par l'app Mac ; l'app Windows référence directement le projet C#).
set -e
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 PATH="$HOME/.dotnet:$PATH"
ARCHS=${ARCHS:-"arm64 x64"}
OUTS=()
for a in ${=ARCHS}; do
  dotnet publish CalculLibre.Core.csproj -c Release -r osx-$a -p:NativeLib=Shared -o out/osx-$a -v q -nologo
  OUTS+=(out/osx-$a/CalculLibreCore.dylib)
done
lipo -create $OUTS -output out/libCalculLibreCore.dylib
install_name_tool -id @rpath/libCalculLibreCore.dylib out/libCalculLibreCore.dylib
codesign --force -s - out/libCalculLibreCore.dylib 2>/dev/null || true
lipo -info out/libCalculLibreCore.dylib
