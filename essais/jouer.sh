#!/bin/sh
# jouer.sh — fabrique le paquet et joue l'essai du module DANS Marabook
# (macOS, Linux). Le paquet est installé par le vrai Modules.Install, dans un
# dossier de DLC temporaire : ni vos réglages ni vos DLC installés ne sont lus.
#
#   essais/jouer.sh <dossier de travail> [parcours|reprises|boites|skins|tout] [--visible]
#
#   parcours : les 13 outils de bout en bout, par les gestes (clics, frappe,
#              Tab) ; chaque fichier produit est relu par un autre programme.
#   boites   : le socle (dépôt, lots, annulation, « Continuer avec… ») et les
#              boîtes « Lettres et le néant » et « Imagie-noire », par les gestes.
#   reprises : les contrôles repris des sondes de l'Atelier de Marabook 2.0.0.
#   --visible : dans une vraie fenêtre, avec le focus (elle prend l'écran).
#
# À donner :
#   MARABOOK_PDFIUM_NUPKG  l'archive NuGet de PDFium pour ce système
#                          (adresse et empreinte : src/Toolbox.Core/Pdf/PdfiumPackage.cs)
# Facultatif :
#   MARABOOK_PDFPIG_FOLDER les six DLL de PdfPig (lib/net8.0 de son paquet) :
#                          sans elles, « PDF vers Word » n'est pas joué
#   TOOLBOX_PDFX           un PDF/X-1a exporté par Marabook (un BAT)
#   TOOLBOX_ESSAIS_BIN     où trouver qpdf, pdfinfo, pdftotext, pdfimages
#   MARABOOK               le dépôt de Marabook, bâti en Release (défaut : ../marabook)
set -e
racine="$(cd "$(dirname "$0")/.." && pwd)"
[ -n "$1" ] || { echo "usage : essais/jouer.sh <dossier de travail> [parcours|reprises|boites|skins|tout] [--visible]" >&2; exit 2; }
travail="$1"; quoi="${2:-tout}"; [ "$quoi" = "tout" ] && quoi=""
marabook="${MARABOOK:-$racine/../marabook}"
rm -rf "$travail"; mkdir -p "$travail/reglages" "$travail/dlc" "$travail/captures" "$travail/sorties"
travail="$(cd "$travail" && pwd)"
"$racine/outils/fabriquer.sh" "$travail" > "$travail/fabrique.txt"
TOOLBOX_ESSAIS="$quoi" TOOLBOX_ESSAIS_OUTILS="$racine/essais" TOOLBOX_ESSAIS_SORTIES="$travail/sorties" TOOLBOX_FICHIERS="$racine/tests/fichiers" \
MARABOOK_DLC_ROOT="$travail/dlc" MARABOOK_MODULE_MDLC="$travail/toolbox.mdlc" \
MARABOOK_PROBE_SHOTS="$travail/captures" MARABOOK_PROBE_ONLY=module:toolbox \
dotnet "$marabook/dotnet/Marabook.App/bin/Release/net8.0/Marabook.dll" --probe $3 --settings "$travail/reglages/s.json" > "$travail/essai.txt" 2>&1 || true
grep -E "ÉCHEC|SONDE|absent|Pas essayé" "$travail/essai.txt" || true
echo "Le détail : $travail/essai.txt ; les captures : $travail/captures ; les fichiers produits : $travail/sorties"
grep -q "^SONDE OK" "$travail/essai.txt"
