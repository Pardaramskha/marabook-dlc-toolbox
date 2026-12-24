# Essais de bout en bout

Une ligne par outil et par système. Trois niveaux :

1. **Opération** : tests console sur `Toolbox.Core`, sans interface.
2. **Écran** : Marabook lancé avec `--probe --visible` et le vrai `.mdlc`, l'essai clique sur les vrais boutons.
3. **Système** : un parcours complet avec de vrais événements du système, sélecteur de fichiers compris.

« Pas essayé » est une réponse valable. « Devrait marcher » ne l'est pas.

## Résultat du 24/12/2026 (fin de la phase 2)

- Tests console : 108, 0 échec (105 sans l'archive PDFium).
- Essai du module dans Marabook, paquet installé par le vrai installateur :
  254 constats, 0 échec, joué deux fois : sans écran, puis **fenêtre visible**.
  109 constats sont les reprises des sondes de Marabook 2.0.0, 145 les parcours
  par les gestes.
- Machine : macOS 27, arm64. PDFium 160.0.8165, PdfPig 0.1.16, qpdf 12.4,
  Poppler (Homebrew), LibreOffice 24.2.

| Outil | Système | Opération | Écran | Système | Contrôlé avec | Date | Résultat |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Chop-Chop | macOS 27 (arm64) | OK (assemblage, plan) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 24/12/2026 | OK |
| Chop-Chop | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Chop-Chop | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Scinder | macOS 27 (arm64) | OK (plages de pages) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 24/12/2026 | OK |
| Scinder | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Scinder | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Fusionner | macOS 27 (arm64) | OK (assemblage) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 24/12/2026 | OK |
| Fusionner | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Fusionner | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Pages blanches | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 24/12/2026 | OK |
| Pages blanches | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Pages blanches | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Pivoter | macOS 27 (arm64) | OK (plages de pages) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 24/12/2026 | OK |
| Pivoter | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Pivoter | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Filigrane | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdftotext | 24/12/2026 | OK |
| Filigrane | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Filigrane | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Signer | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdfimages | 24/12/2026 | OK |
| Signer | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Signer | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Compresser | macOS 27 (arm64) | OK (compacteur, 7 tests ajoutés) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf, pdfimages, pdftotext | 24/12/2026 | OK |
| Compresser | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Compresser | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Convertir (JPEG) | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | file | 24/12/2026 | OK |
| Convertir (JPEG) | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Convertir (JPEG) | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Convertir (Word) | macOS 27 (arm64) | Dans Marabook (`PdfImport`) | OK, sans écran et fenêtre visible | Pas essayé | LibreOffice 24.2 (pandoc absent) | 24/12/2026 | OK |
| Convertir (Word) | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Convertir (Word) | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Verrouiller | macOS 27 (arm64) | OK (chiffrement) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 24/12/2026 | OK |
| Verrouiller | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Verrouiller | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Unlocker | macOS 27 (arm64) | Pas de test console (PDFium) | OK, sans écran et fenêtre visible | Pas essayé | pdfinfo, qpdf | 24/12/2026 | OK |
| Unlocker | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Unlocker | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Contrôle d'impression | macOS 27 (arm64) | OK | OK, sans écran et fenêtre visible | Pas essayé | rien à relire : l'outil n'écrit pas de fichier ; rapport comparé aux réglages | 24/12/2026 | OK |
| Contrôle d'impression | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Contrôle d'impression | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Contrôle PDF/X | macOS 27 (arm64) | Dans Marabook (`PdfXInspector`) | OK, sans écran et fenêtre visible | Pas essayé | rien à relire ; aucun vrai PDF/X-1a donné (`TOOLBOX_PDFX`) | 24/12/2026 | OK |
| Contrôle PDF/X | Windows | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |
| Contrôle PDF/X | Linux | Pas essayé | Pas essayé | Pas essayé | | | Pas essayé |

## Ce que les parcours à l'écran prouvent, outil par outil

| Preuve demandée | État |
| --- | --- |
| S'ouvre depuis l'accueil de l'Atelier (clics sur les tuiles) | OK, les 13 |
| S'ouvre depuis la recherche rapide (raccourci, nom tapé, Entrée) | OK, les 13 |
| Fichier donné par le bouton | OK, les 13. Le sélecteur du système est remplacé par le crochet de test de `IToolHost` |
| Fichier donné par glisser-déposer | Pas essayé : le glisser-déposer arrive en phase 3 |
| Chaque réglage changé au moins une fois | OK pour les listes, cases, champs et curseurs. Les pastilles de couleur du Filigrane sont changées au clic seulement |
| Résultat relu par un autre programme | OK, voir la colonne « Contrôlé avec » |
| Capture regardée | OK : les 13 écrans, et le rendu Poppler de huit fichiers produits |
| Original inchangé (même SHA-256) | OK, les 13 |
| Nom à accents, espaces, signes et emoji | OK (« Épreuve nº 1 — été 🌞.pdf »). L'emoji s'affiche en case vide dans l'outil |
| Fichier vide, abîmé, énorme, dossier en lecture seule, disque plein, fichier déplacé | Pas essayé par les gestes. Les reprises jouent quelques refus (ce qui n'est pas un PDF, PDF verrouillé donné à un autre outil, mauvais mot de passe) |
| Annuler au milieu | Pas essayé : l'annulation arrive en phase 3 |
| Quitter avec du travail non enregistré | OK pour Chop-Chop (on est prévenu ; « Non » garde le travail) |
| Tout au clavier | Tab atteint les boutons et le bouton principal enregistre à la barre d'espace, sur les 13. **Souris seulement** : pastilles de couleur, choix des pages dans Chop-Chop, placement de la signature |
| Un nom pour les lecteurs d'écran | OK : aucun bouton visible sans nom, sur les 13 |

## Le niveau « système » : à jouer à la main

Pas essayé. Les essais à l'écran envoient les clics et la frappe à la fenêtre de
Marabook, pas au système, et le sélecteur de fichiers est remplacé par un
crochet. Marche à suivre, une fois par outil, le DLC installé dans Marabook :

1. Ouvrir l'Atelier, la boîte PDFaah, puis l'outil.
2. Cliquer le bouton de choix du fichier ; dans le sélecteur de macOS, choisir
   `tests/fichiers/libreoffice-8-pages.pdf` (pour Compresser :
   `libreoffice-photo.pdf` ; pour l'Unlocker : `restreint-qpdf.pdf`).
3. Changer un réglage, puis presser le bouton principal ; dans le sélecteur
   d'enregistrement, garder le nom proposé et choisir le Bureau.
4. Ouvrir le fichier écrit dans Aperçu, et vérifier que l'original n'a pas bougé
   (date de modification inchangée).
5. Refaire l'ouverture par la recherche rapide (`Ctrl+,` ou `Cmd+,`), en tapant
   le nom de l'outil.

## Fichiers d'essai qui manquent

À demander à Rémi : un `.docx` écrit par Word, un HEIC, un PDF d'imprimeur
(avec TrimBox et fonds perdus), un BAT PDF/X-1a exporté par Marabook. Faute de
ce dernier, le Contrôle PDF/X n'a été joué que sur un PDF qui n'est pas
conforme (le rapport lui trouve sept écarts).
