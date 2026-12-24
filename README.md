# Toolbox, un DLC de Marabook

Des boîtes à outils pour l'Atelier de [Marabook](https://github.com/Pardaramskha/marabook).
Le module s'installe depuis Préférences › DLC, ou depuis la tuile « Installer la
Toolbox » de l'Atelier. Il demande Marabook 2.0.0 ou plus récent (contrat des
modules n° 2).

Chaque outil travaille sur un fichier de votre disque et en écrit un autre :
l'original ne bouge jamais. Rien ne passe par un service en ligne.

## Les boîtes

| Boîte | Sous-titre | État |
| --- | --- | --- |
| **PDFaah** | Les outils PDF | 13 outils, repris tels quels de Marabook 2.0.0 |
| **Lettres et le néant** | Convertir et ranger des textes | à venir |
| **Imagie-noire** | Convertir et préparer des images | à venir |

### PDFaah

| Outil | Ce qu'il fait |
| --- | --- |
| Chop-Chop | Voir les pages d'un PDF, en retirer, les réordonner, y ajouter un autre PDF |
| Scinder | Couper un PDF en deux, après la page de votre choix |
| Fusionner | Mettre plusieurs PDF bout à bout, dans l'ordre voulu |
| Pages blanches | Glisser des pages blanches dans un PDF |
| Pivoter | Remettre d'aplomb des pages couchées ou à l'envers |
| Filigrane | Écrire « BROUILLON », « Épreuve », un nom, en travers ou en marge |
| Signer | Apposer une signature manuscrite : une image, ou tracée à la main |
| Compresser | Alléger un PDF, sans perte ou en réduisant ses images |
| Convertir | Un PDF en images JPEG, ou son texte en document Word |
| Verrouiller | Protéger un PDF par un mot de passe (AES 128 bits) |
| Unlocker | Une copie sans verrou d'un PDF verrouillé |
| Contrôle d'impression | Fonds perdus, taille des pages, homogénéité, polices, résolution |
| Contrôle PDF/X | Le fichier est-il conforme à PDF/X-1a:2003 ? |

## Le dépôt

| Dossier | Contenu |
| --- | --- |
| `module.json`, `VERSION` | Le manifeste du module et sa version (les deux doivent s'accorder) |
| `src/Toolbox.Core` | Les opérations, sans interface : verrou, compacteur, plages de pages, contrôle d'impression, paquet PDFium |
| `src/Toolbox.Marabook` | Le module que Marabook charge : les écrans, PDFium, et les essais à l'écran (`Essais/`) |
| `tests` | Les tests console des opérations, et les fichiers d'essai (`tests/fichiers`) |
| `essais` | Le script qui joue les essais du module dans Marabook |
| `outils` | La fabrique du paquet |
| `AVANCEMENT.md`, `ESSAIS.md`, `IDEES.md` | Le carnet de bord, le tableau des essais, ce qui n'est pas fait |

## Compiler

Le module se compile **contre** Marabook : il lui faut le dépôt `marabook` à
côté de celui-ci, bâti en Release (ou la variable `MARABOOK_DLL`, qui désigne
`Marabook.dll`). .NET 8 est requis.

```sh
# 1. Marabook, une fois (et à chaque changement de son contrat)
dotnet build ../marabook/dotnet/Marabook.App -c Release

# 2. Les tests des opérations
dotnet run --project tests -c Release

# 3. Le paquet : sortie/toolbox.mdlc
outils/fabriquer.sh                 # macOS, Linux
powershell -File outils\fabriquer.ps1   # Windows
```

Le paquet ne porte que `module.json`, `Toolbox.Marabook.dll` et
`Toolbox.Core.dll`. Avalonia, SkiaSharp et Marabook viennent de l'application.

Avec `MARABOOK_PDFIUM_NUPKG` (l'archive NuGet de PDFium pour le système), les
tests contrôlent aussi l'archive : 108 tests au lieu de 105.

## Essayer

```sh
MARABOOK_PDFIUM_NUPKG=<archive> essais/jouer.sh <dossier de travail> [parcours|reprises|tout] [--visible]
```

Le script fabrique le paquet, l'installe dans un dossier de DLC temporaire par
le vrai installateur de Marabook, puis joue l'essai du module. Il ne lit ni vos
réglages ni vos DLC installés. Les parcours cliquent sur les vrais boutons et
tapent dans les vrais champs ; chaque fichier produit est relu par un autre
programme (`qpdf`, `pdfinfo`, `pdftotext`, `pdfimages`, LibreOffice ou `pandoc`),
qui doit être installé sur la machine d'essai. Le détail est dans `ESSAIS.md`.

## Installer à la main

Dans Marabook : Préférences › DLC › « Installer depuis un fichier .mdlc… »,
puis choisissez `toolbox.mdlc`. Le paquet s'installe sans redémarrage.

## Les moteurs

Le DLC n'embarque aucun moteur. Ceux dont un outil a besoin se téléchargent à
la demande, après un oui, depuis le dépôt officiel NuGet, et leur empreinte est
vérifiée avant l'installation.

| Moteur | Sert à | Version | Licence | Source |
| --- | --- | --- | --- | --- |
| PDFium | Lire, dessiner et récrire les PDF (onze outils) | 160.0.8165 | BSD-3-Clause (PDFium), Apache-2.0 (binaires) | paquets `bblanchon.PDFium` sur api.nuget.org |
| PdfPig | Lire le texte d'un PDF (« PDF vers Word ») | 0.1.16 | Apache-2.0 | paquet `PdfPig` sur api.nuget.org ; installé et tenu par Marabook |

## Les fichiers d'essai

Tous fabriqués pour ce dépôt, le 24/12/2026 ; leurs sources sont dans
`tests/fichiers/sources`.

| Fichier | Ce que c'est | Fabriqué avec |
| --- | --- | --- |
| `libreoffice-8-pages.pdf` | Huit pages A4 de texte ; chacune porte la marque `TOOLBOX-PAGE-n` | LibreOffice 24.2, depuis `libreoffice-8-pages.html` |
| `libreoffice-photo.pdf` | Trois pages, deux photos à 300 ppp dont une sur deux pages | LibreOffice 24.2, depuis `libreoffice-photo.html` ; images tirées par un script (Pillow) |
| `restreint-qpdf.pdf` | Le premier, avec des interdictions (mot de passe propriétaire, AES 256) | qpdf 12 |
| `secret-qpdf.pdf` | Le premier, qui demande le mot de passe `sesame` à l'ouverture | qpdf 12 |
| `signature.png` | Une signature tracée, sur fond transparent | Pillow |

## Licence

GPL version 3 ou ultérieure : voir `LICENSE`.
