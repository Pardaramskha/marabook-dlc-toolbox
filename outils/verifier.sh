#!/bin/sh
# verifier.sh — LE WORKFLOW REJOUÉ EN LOCAL, avant de pousser (25/12/2026).
#
#   outils/verifier.sh [dossier de travail]
#
# Rejoue les étapes de .github/workflows/essais.yml sur des COPIES NEUVES :
#   - ce dépôt tel qu'il est COMMITÉ (HEAD) — un fichier oublié au commit
#     manque ici comme il manquera sur GitHub ;
#   - Marabook à la branche que le workflow prend (MARABOOK_REF, défaut
#     feat/2.0.0), telle qu'elle est POUSSÉE (origin/…) — un contrat pas
#     encore poussé manque ici comme il manquera sur GitHub.
# Rien ne passe par le réseau : les copies viennent des dépôts voisins.
#
# Ce que ça ne dit pas : Windows et Linux. Seul ce système est rejoué.
set -e
racine="$(cd "$(dirname "$0")/.." && pwd)"
marabook="${MARABOOK:-$racine/../marabook}"
ref="${MARABOOK_REF:-feat/2.0.0}"
travail="${1:-$(mktemp -d)}"
rm -rf "$travail/marabook-dlc-toolbox" "$travail/marabook"; mkdir -p "$travail"
travail="$(cd "$travail" && pwd)"

if [ -n "$(git -C "$racine" status --porcelain)" ]; then
  echo "ATTENTION : ce dépôt a du travail non commité ; il n'est PAS dans la copie vérifiée :"
  git -C "$racine" status --short | head -20
fi
pousse="$(git -C "$marabook" rev-parse "origin/$ref")"
if [ "$pousse" != "$(git -C "$marabook" rev-parse HEAD)" ] || [ -n "$(git -C "$marabook" status --porcelain --untracked-files=no)" ]; then
  echo "ATTENTION : Marabook est vérifié à origin/$ref ($pousse), pas à votre copie de travail."
fi

git clone -q "$racine" "$travail/marabook-dlc-toolbox"
git clone -q "$marabook" "$travail/marabook"
git -C "$travail/marabook" checkout -q "$pousse"

echo "— Bâtir Marabook ($ref, $(echo "$pousse" | cut -c1-7))"
dotnet build "$travail/marabook/dotnet/Marabook.App/Marabook.App.csproj" -c Release --nologo -v q | tail -3
echo "— Tests des opérations"
cd "$travail/marabook-dlc-toolbox"
dotnet build tests/Toolbox.Tests.csproj -c Release --nologo -v q | tail -3
dotnet tests/bin/Release/net8.0/ToolboxTests.dll | tail -1
echo "— Fabriquer toolbox.mdlc"
outils/fabriquer.sh sortie
echo "Vérifié dans $travail (ce système seulement)."
