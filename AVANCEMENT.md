# Avancement du DLC « Toolbox »

À relire en premier à chaque reprise. Mis à jour à chaque commit.

## Où on en est

- **Phase en cours : 1** (le contrat des modules, dans `marabook`, branche `feat/toolbox`).
- Phase 0 (état des lieux) : faite le 24/12/2026.
- Arrêt obligatoire à la fin de la phase 2 : montrer le résultat à Rémi et attendre son accord.

## Dépôts et branches

| Dépôt | Branche | Point de départ |
| --- | --- | --- |
| `marabook` | `feat/toolbox`, partie de `feat/2.0.0` | `5514545` (les neuf correctifs de l'étape 1 y sont) |
| `marabook-dlc-toolbox` | `main` | vide |
| `mental-o` | `main`, lecture seule | `dbbbe07` |

Travail non commité dans `marabook` au départ, laissé tel quel (l'icône du Dock,
en attente de Rémi) : `tools/publish.ps1`, `assets/marabook-mac.png`.

## Chiffres avant toute modification (macOS, 24/12/2026, commit `5514545`)

| Mesure | Résultat |
| --- | --- |
| Tests du cœur | 6 551 tests, 0 échec (6 545 sans EPUBCheck dans le PATH) |
| Sonde complète | 2 924 vérifications, 0 échec |
| Sonde `atelier` avec le vrai PDFium | 44 vérifications, 0 échec |
| Sonde `lot30` avec le vrai PDFium | 118 vérifications, 0 échec |

Les deux dernières valeurs sont celles relevées sous Linux par la revue.

## Commandes pour rejouer

```sh
export DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH DOTNET_ROLL_FORWARD=Major
cd marabook
dotnet run --project dotnet/Marabook.Tests -c Release            # tests du cœur
dotnet build dotnet/Marabook.App -c Release                      # l'application
# la sonde : toujours un fichier de réglages NEUF dans un dossier NEUF
dotnet dotnet/Marabook.App/bin/Release/net8.0/Marabook.dll --probe --settings <tmp>/s.json
# une seule sonde, avec le vrai PDFium
MARABOOK_PROBE_ONLY=atelier MARABOOK_PDFIUM_NUPKG=<archive> dotnet …/Marabook.dll --probe --settings <tmp>/s.json
```

L'archive PDFium : `https://api.nuget.org/v3-flatcontainer/bblanchon.pdfium.macos/160.0.8165/bblanchon.pdfium.macos.160.0.8165.nupkg`
(7 353 296 octets ; l'empreinte SHA-512 est dans `PdfiumPackage.cs`, vérifiée le 24/12).

## Le témoin de compatibilité

`mental-o.mdlc` de la release publiée **v1.0.1** de `Pardaramskha/mental-o`
(216 034 octets, SHA-256 `82227fbeeb5e71f5e437e9db14740db0c2bbf6248eb02b2f45eedbb53e67448d`).
Il doit se charger sans recompilation jusqu'à la fin du chantier. Il n'est pas
versé au dépôt : le retélécharger par `gh release download v1.0.1 -R Pardaramskha/mental-o -p mental-o.mdlc`.

## État des lieux : ce qui tient à l'Atelier hors de ses fichiers

Coquille :
- `MainWindow.cs` : construction de la vue, avertissement à la fermeture
  (`PendingWork`, `LeaveWarning`), sélection, masquage, palette `Ctrl+,`
  (`QuickDestinations` parcourt `AtelierView.Screens`).
- `MainWindow.Atelier.cs`, `MainWindow.Graph.cs`, `MainWindow.Tabs.cs`,
  `MainWindow.Help.cs` (F1 « atelier », tutoriel `nav:atelier`).
- `BinderView.cs` : l'entrée fixe de la section Outils.
- `Dependencies.cs` et Préférences › Dépendances : lignes PdfPig et PDFium,
  crochet `ReleaseFiles`.
- `ConjugatorDialog.cs`, `DialogHelp.cs` (« fenetre-conjugueur »), `AppSettings.UsefulLinks` : WGYC, qui reste.

Textes : `Aide.md` (sujet « L'Atelier », image `at-atelier.jpg`), `Tutoriel.md`
(T23, `t-atelier.jpg`), `FAQ.md` (composants, contrôle du PDF exporté),
`APPROVISIONNEMENT.md` (PdfPig, PDFium). Le README n'en parle pas.

### Ce qui peut partir, ce qui reste

| Type | Sort |
| --- | --- |
| `PdfImages`, `SignaturePadDialog`, `ChopChopView`, la partie PDF d'`AtelierView` | partent : personne d'autre ne s'en sert |
| `PdfLock`, `PdfCompact`, `PdfPages`, `PdfPrintCheck` (avec `PdfPageRef`, `PdfPageRun`, `PdfAssembly`, rangés dans le même fichier) | partent |
| `Pdfium`, `PdfiumPackage` | partent, une fois `Dependencies.cs` ouvert aux modules ; trois sondes d'images relisent leurs PDF exportés avec `Pdfium` |
| `PdfXInspector`, `PdfLite` | **restent** : l'export contrôle son PDF/X avec ; le DLC les appelle (publics) |
| `PdfPigBridge`, `PdfPigPackage`, `PdfImport` | **restent** : l'import d'un PDF dans un projet ; le DLC les appelle pour « PDF vers Word » |

### Tests et sondes à déplacer

- `tests/AtelierTests.cs` (C90, environ 80 contrôles) : tout est PDF.
- `tests/Lot30Tests.cs` (C91) : mixte. Pages, Compact et Lock partent ; Palette et Access restent.
- `ProbesAtelier.cs` : presque tout est PDF. `ProbesLot30.cs` : `ProbeLot30Tools` et une partie de `ProbeLot30Atelier` partent ; le reste (menu, palette, Préférences, WGYC) reste.
- Comptes écrits en dur à revoir : 13 tuiles PDFaah, 2 composants, boîtes « pdfaah wgyc », la palette qui ouvre Chop-Chop par son nom.

## Écarts entre le cahier des charges et le code

- Le cahier parle de `src/Model/MindMapApi.cs` et consorts : `MindMapApi.cs`,
  `CodeModuleHost.cs`, `ModuleStore.cs`, `Updater.cs`, `Dependencies.cs` sont
  dans `dotnet/Marabook.App/`. Seul `Modules.cs` est dans `src/Model/`.

## Outils de contrôle sur la machine d'essai (jamais dans le DLC)

| Outil | État au 24/12 |
| --- | --- |
| `qpdf`, `pdfinfo`, `pdftotext` (poppler) | installation Homebrew lancée |
| LibreOffice, Microsoft Word | présents dans `/Applications` |
| `pandoc`, `exiftool`, ImageMagick | absents : à installer aux phases 4 et 5 |
| EPUBCheck 5.1.0 et un JRE 21 | dans un dossier temporaire, pas installés |

## Décisions prises

(aucune pour l'instant)

## Blocages

(aucun)
