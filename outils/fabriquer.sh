#!/bin/sh
# fabriquer.sh — fabrique le paquet toolbox.mdlc (macOS, Linux ; sous Windows :
# outils\fabriquer.ps1). Un .mdlc est un zip : module.json à sa racine et,
# sous bin/, les DEUX bibliothèques du module (Toolbox.Marabook.dll,
# Toolbox.Core.dll). Avalonia, SkiaSharp et Marabook viennent de l'application.
#
#   outils/fabriquer.sh [dossier de sortie]      (défaut : ./sortie)
#
# Le module se compile CONTRE Marabook.dll : MARABOOK_DLL, ou le dépôt voisin
# ../marabook bâti en Release (dotnet build dotnet/Marabook.App -c Release).
set -e
racine="$(cd "$(dirname "$0")/.." && pwd)"
sortie="${1:-$racine/sortie}"
mkdir -p "$sortie"
sortie="$(cd "$sortie" && pwd)"

version="$(tr -d '[:space:]' < "$racine/VERSION")"
# La version du manifeste suit VERSION.
if ! grep -q "\"version\": \"$version\"" "$racine/module.json"; then
  echo "module.json ne porte pas la version $version (VERSION) : corrigez l'un ou l'autre." >&2
  exit 1
fi

dotnet build "$racine/src/Toolbox.Marabook/Toolbox.Marabook.csproj" -c Release --nologo -v q
bin="$racine/src/Toolbox.Marabook/bin/Release/net8.0"
for dll in Toolbox.Marabook.dll Toolbox.Core.dll; do
  [ -f "$bin/$dll" ] || { echo "$dll introuvable dans $bin" >&2; exit 1; }
done

travail="$(mktemp -d)"
trap 'rm -rf "$travail"' EXIT
mkdir -p "$travail/bin"
cp "$racine/module.json" "$travail/module.json"
cp "$bin/Toolbox.Marabook.dll" "$bin/Toolbox.Core.dll" "$travail/bin/"
rm -f "$sortie/toolbox.mdlc"
(cd "$travail" && zip -q -r -X "$sortie/toolbox.mdlc" module.json bin)
echo "$sortie/toolbox.mdlc ($version)"
unzip -l "$sortie/toolbox.mdlc" | sed -n '4,$p'
