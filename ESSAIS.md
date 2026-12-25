# Essais de bout en bout

Une ligne par outil et par système. Trois niveaux :

1. **Opération** : tests console sur `Toolbox.Core`, sans interface.
2. **Écran** : Marabook lancé avec `--probe` (ou `--probe --visible`) et le vrai `.mdlc`, l'essai clique sur les vrais boutons.
3. **Système** : un parcours complet avec de vrais événements du système, sélecteur de fichiers compris.

« Pas essayé » est une réponse valable. « Devrait marcher » ne l'est pas.

## Résultat du 25/12/2026 (fin de la phase 6)

- Tests console : **275, 0 échec** (278 avec l'archive PDFium), sur macOS.
- Essai du module dans Marabook, paquet 1.0.0 installé par le vrai installateur :
  **424 constats, 0 échec**, joué deux fois : sans écran, puis **fenêtre visible**.
  3 constats pour l'installation, 109 pour les reprises des sondes de Marabook
  2.0.0, 142 pour les parcours des 13 outils PDF, 170 pour le socle, l'aide et
  les deux nouvelles boîtes.
- Essai `skins` : 126 captures (sept écrans, neuf skins, clair et sombre), sans
  écran. Regardées en planches : l'accueil, « Convertir un texte » et « Effacer
  les données cachées ». Les autres planches n'ont pas été regardées une à une.
- Machine : macOS 27.2 (arm64). PDFium 160.0.8165, PdfPig 0.1.16, qpdf 12.4,
  Poppler (Homebrew), LibreOffice 24.2, Python 3 avec Pillow 11.3.
- **Linux** (GitHub, `ubuntu-latest`, 25/12) : tests console **275, 0 échec** ;
  essai du module **dans une vraie fenêtre** (`xvfb-run`, Openbox, `--visible`,
  workflow `essais-ecran.yml`, run 51758703909) : **417 constats, 0 échec**.
  Sept constats de moins que sur Mac : « PDF vers Word » n'y est pas joué
  (PdfPig n'est pas donné), ni la mesure du PDF de 500 pages. Le HEIC ne s'y
  décode pas : l'essai vérifie qu'il est refusé avec le conseil de Marabook.
  Une capture regardée (« Effacer les données cachées ») ; les 44 autres ne
  l'ont pas été.
- **Windows** (GitHub, `windows-latest`, 25/12) : tests console **275, 0 échec**.
  Aucun écran n'y a été essayé.

| Outil | Système | Opération | Écran | Système | Contrôlé avec | Date | Résultat |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Chop-Chop | macOS 27 (arm64) | OK (assemblage, plan) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Chop-Chop | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Chop-Chop | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Scinder | macOS 27 (arm64) | OK (plages de pages) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Scinder | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Scinder | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Fusionner | macOS 27 (arm64) | OK (assemblage) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Fusionner | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Fusionner | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Pages blanches | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Pages blanches | Windows | Pas essayé (pas de test console (PDFium)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Pages blanches | Linux | Pas essayé (pas de test console (PDFium)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Pivoter | macOS 27 (arm64) | OK (plages de pages) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Pivoter | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Pivoter | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Filigrane | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Filigrane | Windows | Pas essayé (pas de test console (PDFium)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Filigrane | Linux | Pas essayé (pas de test console (PDFium)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdftotext | 25/12/2026 | OK |
| Signer | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdfimages | 25/12/2026 | OK |
| Signer | Windows | Pas essayé (pas de test console (PDFium)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Signer | Linux | Pas essayé (pas de test console (PDFium)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdfimages | 25/12/2026 | OK |
| Compresser | macOS 27 (arm64) | OK (compacteur) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdfimages, pdftotext | 25/12/2026 | OK |
| Compresser | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Compresser | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf, pdfimages, pdftotext | 25/12/2026 | OK |
| Convertir (JPEG) | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | file | 25/12/2026 | OK |
| Convertir (JPEG) | Windows | Pas essayé (pas de test console (PDFium)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Convertir (JPEG) | Linux | Pas essayé (pas de test console (PDFium)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | file | 25/12/2026 | OK |
| Convertir (Word) | macOS 27 (arm64) | Dans Marabook (`PdfImport`) | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2 | 25/12/2026 | OK |
| Convertir (Word) | Windows | Pas essayé (dans Marabook (`PdfImport`)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Convertir (Word) | Linux | Pas essayé (dans Marabook (`PdfImport`)) | Pas essayé (PdfPig n'est pas donné) | Pas essayé | | 25/12/2026 | Pas essayé |
| Verrouiller | macOS 27 (arm64) | OK (chiffrement) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Verrouiller | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Verrouiller | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Unlocker | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Unlocker | Windows | Pas essayé (pas de test console (PDFium)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Unlocker | Linux | Pas essayé (pas de test console (PDFium)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | pdfinfo, qpdf | 25/12/2026 | OK |
| Contrôle d'impression | macOS 27 (arm64) | OK | OK, sans écran et fenêtre visible | Pas essayé | rien à relire : l'outil n'écrit pas de fichier | 25/12/2026 | OK |
| Contrôle d'impression | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Contrôle d'impression | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | rien à relire : l'outil n'écrit pas de fichier | 25/12/2026 | OK |
| Contrôle PDF/X | macOS 27 (arm64) | Dans Marabook (`PdfXInspector`) | OK, sans écran et fenêtre visible | Pas essayé | rien à relire ; aucun vrai PDF/X-1a donné | 25/12/2026 | OK |
| Contrôle PDF/X | Windows | Pas essayé (dans Marabook (`PdfXInspector`)) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Contrôle PDF/X | Linux | Pas essayé (dans Marabook (`PdfXInspector`)) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | rien à relire ; aucun vrai PDF/X-1a donné | 25/12/2026 | OK |
| Convertir un texte | macOS 27 (arm64) | OK (chaque couple entrée × sortie, table des pertes) | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2 (relit .docx, .odt, .html) | 25/12/2026 | OK |
| Convertir un texte | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Convertir un texte | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | LibreOffice (relit .docx, .odt, .html) | 25/12/2026 | OK |
| Fusionner des textes | macOS 27 (arm64) | OK | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2 | 25/12/2026 | OK |
| Fusionner des textes | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Fusionner des textes | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | LibreOffice | 25/12/2026 | OK |
| Découper un manuscrit | macOS 27 (arm64) | OK | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2 | 25/12/2026 | OK |
| Découper un manuscrit | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Découper un manuscrit | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | LibreOffice | 25/12/2026 | OK |
| Nettoyer la typographie | macOS 27 (arm64) | OK | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2, comparaison de texte | 25/12/2026 | OK |
| Nettoyer la typographie | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Nettoyer la typographie | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | LibreOffice, comparaison de texte | 25/12/2026 | OK |
| Convertir une image | macOS 27 (arm64) | OK pour ce qui est sans interface ; le décodage est dans le module | OK, sans écran et fenêtre visible | Pas essayé | Pillow 11.3 (format, taille, coins, profil) | 25/12/2026 | OK |
| Convertir une image | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Convertir une image | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | Pillow (format, taille, coins, profil) | 25/12/2026 | OK |
| Redimensionner | macOS 27 (arm64) | OK (calcul des tailles) | OK, sans écran et fenêtre visible | Pas essayé | Pillow 11.3 | 25/12/2026 | OK |
| Redimensionner | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Redimensionner | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | Pillow | 25/12/2026 | OK |
| Effacer les données cachées | macOS 27 (arm64) | OK (JPEG, PNG, WebP, octet pour octet) | OK, sans écran et fenêtre visible | Pas essayé | Pillow 11.3 (EXIF, GPS, texte, empreinte des pixels) | 25/12/2026 | OK |
| Effacer les données cachées | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Effacer les données cachées | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | Pillow (EXIF, GPS, texte, empreinte des pixels) | 25/12/2026 | OK |
| Images vers PDF | macOS 27 (arm64) | OK (écrivain PDF) | OK, sans écran et fenêtre visible | Pas essayé | qpdf, pdfinfo, pdfimages | 25/12/2026 | OK |
| Images vers PDF | Windows | OK sur GitHub (25/12) | Pas essayé | Pas essayé | | 25/12/2026 | Pas essayé à l'écran |
| Images vers PDF | Linux | OK sur GitHub (25/12) | OK, fenêtre visible (xvfb, Openbox) | Pas essayé | qpdf, pdfinfo, pdfimages | 25/12/2026 | OK |

## Ce que les parcours à l'écran prouvent

| Preuve demandée | État |
| --- | --- |
| S'ouvre depuis l'accueil de l'Atelier (clics sur les tuiles) | OK, les 21 outils |
| S'ouvre depuis la recherche rapide (raccourci, nom tapé, Entrée) | OK, les 21 |
| Fichier donné par le bouton | OK, les 21. Le sélecteur du système est remplacé par le crochet de test de `IToolHost` |
| Fichier donné par glisser-déposer | OK : sur l'accueil (menu des outils qui l'acceptent), sur un outil ouvert, plusieurs fichiers à la fois. Le dépôt est celui de Marabook, déclenché par l'essai ; un vrai glisser depuis le Finder n'a pas été joué |
| Chaque réglage changé au moins une fois | OK pour les listes, cases, champs et curseurs. Les pastilles de couleur du Filigrane sont changées au clic seulement |
| Résultat relu par un autre programme | OK, voir la colonne « Contrôlé avec » |
| Capture regardée | OK : les écrans des outils, et le rendu Poppler ou LibreOffice de fichiers produits |
| Original inchangé (même SHA-256) | OK, les 21 |
| Nom à accents, espaces, signes et emoji | OK. L'emoji s'affiche en case vide dans l'outil |
| Fichier vide, abîmé, d'un autre type | OK : refusé avec sa raison, le lot continue (textes, images, PDF) |
| Fichier illisible (droits retirés), dossier en lecture seule | OK pour les lots de textes et d'images : refus dit (« l'accès est refusé »), rien d'écrit, pas de rapport de plantage. Pas essayé sur les outils PDF à un seul fichier |
| Fichier énorme | PDF de 504 pages : ouvert en 0,4 s, pivoté en 0,4 s. Pas d'image énorme essayée |
| Disque plein, fichier déplacé pendant le travail | Pas essayé |
| Annuler au milieu | OK sur un lot de 20 PDF : le lot s'arrête, aucun fichier `.partiel` ne reste, les fichiers déjà écrits sont entiers |
| Quitter avec du travail non enregistré | OK pour Chop-Chop et pour un lot en cours (on est prévenu ; « Non » garde le travail) |
| Annuler et rétablir | OK dans Chop-Chop (`Ctrl+Z`, `Ctrl+Maj+Z`, menu Édition). Les autres outils n'ont rien à défaire avant d'écrire |
| Tout au clavier | Tab atteint les boutons et le bouton principal agit à la barre d'espace, sur les 21. **Souris seulement** : pastilles de couleur, choix des pages dans Chop-Chop, placement de la signature |
| Un nom pour les lecteurs d'écran | OK : aucun bouton visible sans nom |
| Aide | OK : `F1` sur une boîte ouvre son sujet, `F1` sur un outil l'ouvre à l'étape de l'outil (sept écrans essayés) ; les 21 outils ont leur étape |

## Mesures (macOS 27.2, arm64, 25/12/2026)

| Travail | Temps |
| --- | --- |
| Ouvrir un PDF de 504 pages dans Chop-Chop | environ 375 ms |
| Pivoter ses 504 pages et écrire le fichier | environ 380 ms |
| Compresser un lot de 20 PDF (10 allégés, 10 refusés car déjà légers) | 360 ms |
| Convertir 36 images en JPEG (33 écrites, 3 refusées) | 326 ms |
| Effacer les données de 29 images (26 écrites, 3 refusées) | 23 ms |

Les lots traitent un fichier à la fois, en tâche de fond.

## Le niveau « système » : à jouer à la main

Pas essayé. Les essais à l'écran envoient les clics et la frappe à la fenêtre de
Marabook, pas au système, et le sélecteur de fichiers est remplacé par un
crochet. Marche à suivre, le DLC installé dans Marabook :

1. Ouvrir l'Atelier, une boîte, puis un outil.
2. Cliquer le bouton de choix du fichier ; dans le sélecteur de macOS, choisir
   un fichier de `tests/fichiers` (PDF : `libreoffice-8-pages.pdf` ; textes :
   `reference.docx` ; images : `images/photo-01-orientation-6.jpg`).
3. Changer un réglage, puis presser le bouton principal ; dans le sélecteur
   d'enregistrement, garder le nom proposé et choisir le Bureau.
4. Ouvrir le fichier écrit (Aperçu, Word, Pages), et vérifier que l'original n'a
   pas bougé (date de modification inchangée).
5. Glisser un fichier depuis le Finder sur l'accueil de l'Atelier : le menu des
   outils qui l'acceptent doit s'ouvrir. Le glisser sur un outil ouvert : il doit
   s'ajouter.
6. Refaire l'ouverture par la recherche rapide (`Cmd+,`), en tapant le nom de
   l'outil. Presser `F1` sur l'outil : son aide s'ouvre.

Sous Linux, le workflow manuel `essais-ecran.yml` joue les essais à l'écran dans
une vraie fenêtre (`xvfb-run`, Openbox, `--visible`) : la fenêtre est réelle,
mais les clics et la frappe restent ceux de l'essai, pas ceux de `xdotool`, et
les sélecteurs de fichiers sont toujours remplacés par le crochet.

## Fichiers d'essai qui manquent

À demander à Rémi : un `.docx` écrit par Word, un `.docx` de Pandoc, un HEIC
sorti d'un téléphone, un PDF d'imprimeur (avec TrimBox et fonds perdus), un BAT
PDF/X-1a exporté par Marabook. Faute de ce dernier, le Contrôle PDF/X n'a été
joué que sur un PDF qui n'est pas conforme. Le HEIC et le JPEG Display P3
d'essai sont fabriqués par `sips`, sur Mac ; les textes de référence viennent
tous de LibreOffice.
