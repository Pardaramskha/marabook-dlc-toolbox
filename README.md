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
| **PDFaah** | Les outils PDF | 13 outils, repris de Marabook 2.0.0 ; quatre travaillent par lots |
| **Lettres et le néant** | Convertir et ranger des textes | 4 outils |
| **Imagie-noire** | Convertir et préparer des images | 4 outils |

Dans tous les outils : le fichier se donne par le bouton ou par glisser-déposer,
un lot traite ses fichiers un à un (un fichier refusé n'arrête pas les autres,
et le bilan dit pourquoi), le travail en cours s'annule sans rien laisser de
tronqué, et le résultat s'ouvre, se montre dans son dossier ou passe à un
autre outil (« Continuer avec… »). `F1` ouvre l'aide de la boîte, à l'étape de
l'outil affiché.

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

### Lettres et le néant

Lit `.docx`, `.odt`, `.rtf`, `.md`, `.txt` ; écrit `.docx`, `.odt`, `.md`,
`.txt`, `.html`. Le RTF ne s'écrit pas.

| Outil | Ce qu'il fait |
| --- | --- |
| Convertir un texte | Changer le format d'un ou de plusieurs textes |
| Fusionner des textes | Mettre plusieurs textes bout à bout, avec ou sans saut de page |
| Découper un manuscrit | Un fichier par chapitre : coupe à chaque titre de premier niveau |
| Nettoyer la typographie | Espaces, apostrophes, guillemets, tirets, points de suspension |

Ce qui suit d'un format à l'autre : titres, gras, italique, barré, listes,
notes, citations, images. **Ce qui ne suit pas** : la grille des tableaux (le
texte reste, une ligne par rangée, cellules séparées par des tabulations) et
l'adresse des liens (le texte reste). Vers le texte brut, seuls les mots
suivent. L'outil l'annonce, fichier par fichier, avant de convertir.

### Imagie-noire

Lit ce que Marabook lit : JPEG, PNG, GIF, BMP, TIFF, WebP, SVG, et HEIC et AVIF
avec le décodeur du système. Écrit JPEG, PNG, WebP et PDF.

| Outil | Ce qu'il fait |
| --- | --- |
| Convertir une image | JPEG, PNG ou WebP, à la qualité voulue ; photo redressée, couleurs en sRVB |
| Redimensionner | En pixels, en pourcentage, ou en centimètres à 300 ppp ; jamais d'agrandissement sans le demander |
| Effacer les données cachées | Lieu, appareil, date, auteur : retirés sans recompresser l'image (JPEG, PNG, WebP) |
| Images vers PDF | Une image par page, en A4, en A5 ou à la taille de l'image |

## Le dépôt

| Dossier | Contenu |
| --- | --- |
| `module.json`, `VERSION` | Le manifeste du module et sa version (les deux doivent s'accorder) |
| `src/Toolbox.Core` | Les opérations, sans interface : PDF (verrou, compacteur, plages de pages, contrôle d'impression, paquet PDFium), `Lettres` (conversions, fusion, découpe, nettoyage), `Images` (données cachées, tailles, images vers PDF), `Socle` (écriture sûre, lots) |
| `src/Toolbox.Marabook` | Le module que Marabook charge : le socle des écrans (`Socle/`), les trois boîtes, l'aide (`Aide/`), et les essais à l'écran (`Essais/`) |
| `tests` | Les tests console des opérations, et les fichiers d'essai (`tests/fichiers`) |
| `essais` | Le script qui joue les essais du module dans Marabook, et le contrôleur d'images (Pillow) |
| `outils` | La fabrique du paquet, et `verifier.sh` : le workflow rejoué en local avant de pousser |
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
tests contrôlent aussi l'archive : 278 tests au lieu de 275.

Avant de pousser, `outils/verifier.sh` rejoue les étapes du workflow sur une
copie neuve de ce qui est commité (et de la branche de Marabook que le workflow
prend) : ce qui manque au commit s'y voit avant GitHub. Il ne rejoue que ce
système ; Windows et Linux ne se vérifient que sur GitHub.

## Essayer

```sh
MARABOOK_PDFIUM_NUPKG=<archive> essais/jouer.sh <dossier de travail> [parcours|reprises|boites|skins|tout] [--visible]
```

Le script fabrique le paquet, l'installe dans un dossier de DLC temporaire par
le vrai installateur de Marabook, puis joue l'essai du module. Il ne lit ni vos
réglages ni vos DLC installés. Les parcours cliquent sur les vrais boutons et
tapent dans les vrais champs ; chaque fichier produit est relu par un autre
programme (`qpdf`, `pdfinfo`, `pdftotext`, `pdfimages`, LibreOffice, Pillow),
qui doit être installé sur la machine d'essai. `skins` ne juge rien : il écrit
la capture de sept écrans sous chaque skin, en clair et en sombre, à regarder.
Le détail est dans `ESSAIS.md`.

## Installer à la main

Dans Marabook : Préférences › DLC › « Installer depuis un fichier .mdlc… »,
puis choisissez `toolbox.mdlc`. Le paquet s'installe sans redémarrage.

## Les moteurs

Le DLC n'embarque aucun moteur, et n'ajoute aucune dépendance : les textes et
les images passent par ce que Marabook porte déjà (ses lecteurs et ses
écrivains de documents, SkiaSharp, le décodeur d'images du système). Ceux dont un outil a besoin se téléchargent à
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

Les textes de référence (`reference.*`, depuis `sources/reference.fodt`,
LibreOffice 24.2) portent chacun des titres, du gras, de l'italique, du barré,
des listes, une note, une citation, un tableau, un lien et une image. Les
images de `tests/fichiers/images` sont synthétiques, fabriquées par
`sources/fabriquer-images.py` (Pillow, et `sips` sur Mac pour le HEIC et le
JPEG en Display P3) : 22 « photos de téléphone » avec orientation EXIF,
position, appareil, date et auteur, un PNG transparent, un WebP, un GIF, un
BMP, deux TIFF (RVB et CMJN), un SVG, un JPEG abîmé, un PNG vide.

Il manque de vrais fichiers, que personne n'a encore donnés : un `.docx` écrit
par Word, un `.docx` de Pandoc, un HEIC sorti d'un téléphone, un PDF
d'imprimeur, un BAT PDF/X-1a exporté par Marabook.

## Licence

GPL version 3 ou ultérieure : voir `LICENSE`.
