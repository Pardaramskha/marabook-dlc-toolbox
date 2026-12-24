# Avancement du DLC « Toolbox »

À relire en premier à chaque reprise. Mis à jour à chaque commit.

## Où on en est

- **Phase en cours : 2, à son arrêt obligatoire** (24/12/2026). Les 13 outils de
  PDFaah sont dans le module ; Marabook ne les porte plus. On attend l'accord de
  Rémi avant la phase 3.
- Phase 0 (état des lieux) : faite le 24/12/2026.
- Phase 1 (le contrat n° 2 des modules, dans `marabook`) : faite le 24/12/2026.
- Phase 2 (déménager PDFaah) : faite le 24/12/2026, sauf ce que « Ce qui manque
  à la phase 2 » liste plus bas.
- À la fin du chantier, Rémi a autorisé (message du 24/12) : pousser `marabook`
  sur la branche de la 2.0.0, pousser ce dépôt sur `main`, publier les releases.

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
| `qpdf` 12.4, `pdfinfo`, `pdftotext`, `pdfimages`, `pdftoppm` (Poppler) | installés par Homebrew, dans `/opt/homebrew/bin` |
| LibreOffice, Microsoft Word | présents dans `/Applications` |
| `pandoc`, `exiftool`, ImageMagick | absents : à installer aux phases 4 et 5 |
| EPUBCheck 5.1.0 et un JRE 21 | dans un dossier temporaire, pas installés |

## Chiffres après la phase 2 (macOS, 24/12/2026)

| Mesure | Avant | Après |
| --- | --- | --- |
| Tests du cœur de Marabook | 6 551 | 6 460 (98 contrôles partis ici, 7 ajoutés au contrat) |
| Tests de ce dépôt | 0 | 108 avec l'archive PDFium (105 sans) : les 98 venus de Marabook, 3 du contrôle d'impression, 7 nouveaux pour le compacteur |
| Sonde `atelier` de Marabook | 44 | 14 (l'Atelier sans le DLC) |
| Sonde `lot30` de Marabook | 118 | 59 (ce qui reste à Marabook) |
| Sonde `modules` de Marabook | (n'existait pas) | 52 |
| Essai du module, reprises | (dans les deux sondes) | 109 |
| Essai du module, parcours par les gestes | (n'existait pas) | 145 |

Les 162 libellés des deux anciennes sondes se retrouvent dans les 182 de
`atelier` + `lot30` + reprises ; cinq sont reformulés, aucun n'a disparu.

## Rejouer les essais du module

```sh
MARABOOK_PDFIUM_NUPKG=<archive PDFium> MARABOOK_PDFPIG_FOLDER=<les six DLL de PdfPig> \
  essais/jouer.sh <dossier de travail> [parcours|reprises|tout] [--visible]
dotnet run --project tests -c Release
```

Les six DLL de PdfPig : `lib/net8.0/` du paquet
`https://api.nuget.org/v3-flatcontainer/pdfpig/0.1.16/pdfpig.0.1.16.nupkg`
(empreinte dans `PdfPigPackage.cs` de Marabook), sans `DocumentLayoutAnalysis`.

## Ce qui manque à la phase 2

- Rien n'a été essayé sous Windows ni sous Linux.
- Le niveau « système » (vrais événements du système, sélecteur de fichiers
  compris) : voir `ESSAIS.md`.
- Les cas qui fâchent (fichier vide, abîmé, énorme, dossier en lecture seule,
  disque plein, fichier déplacé pendant le travail) ne sont pas joués par les
  gestes ; quelques refus le sont par les reprises.
- Glisser-déposer et annulation en cours de travail : phase 3.
- Fichiers d'essai à demander à Rémi : un `.docx` de Word, un HEIC, un PDF
  d'imprimeur, un BAT PDF/X de Marabook (`TOOLBOX_PDFX`).
- L'installation en ligne depuis le catalogue (release + empreinte) : pas de
  release publiée, donc pas jouée.

## Décisions prises

Contrat (phase 1) :
- Interfaces à part, cherchées par `is` : `IToolProvider`, `IToolBoxExtras`,
  `IDependencyProvider`, `IModuleTrial`. Aucun membre ajouté à `IMarabookModule` ;
  Mental-O 1.0.1 publié se charge toujours (sonde `modules`).
- `module.json` porte `"contract": 2` ; Marabook refuse un module d'un contrat
  plus récent que le sien, avec un message.
- Un outil de module occupe toute la zone sous le fil d'Ariane de l'Atelier.
- `ITool.PendingWork` rend le nom du travail à citer dans l'avertissement.
- Le journal des outils est le dossier des rapports de plantage.
- Mise à jour d'un module chargé : par renommage (`.maj`), appliquée au redémarrage.
- Un paquet dont l'empreinte ne se vérifie pas : on prévient et on demande.
- Le premier module qui déclare une clé d'outil la garde.

Déménagement (phase 2) :
- Le module garde les clés d'outils de Marabook 2.0.0 : onglets, historique et
  palette retrouvent leurs outils.
- Un `PdfaahView` par outil ouvert.
- Sans le DLC, l'Atelier montre WGYC et une tuile « Installer la Toolbox », qui
  ouvre la page du module dans le magasin.
- Les trois sondes d'images de Marabook relisent leurs PDF avec Poppler
  (`MARABOOK_PROBE_POPPLER`) au lieu de PDFium.
- **Boutons au clavier** : `Buttons.cs` de Marabook rend tous ses boutons non
  focalisables (« le clavier reste au texte »). Les outils passent par
  `ToolButtons`, qui les rend atteignables par Tab ; dans Marabook, les tuiles
  de l'Atelier, le bouton de retour et la tuile Toolbox le sont aussi. Le reste
  de Marabook n'est pas touché.
- **Deux corrections faites malgré « uniquement déplacer »**, parce que les
  essais de bout en bout ne passaient pas sans elles ; chacune a son commit :
  1. Compresser : sur un vrai PDF de LibreOffice, la version « allégée » pesait
     plus que l'original (PDFium laisse l'image d'origine dans les ressources de
     la page). Le compacteur retire maintenant des ressources les images qu'une
     page ne dessine plus (`PdfCompact.DropUnusedXObjects`, 7 tests).
  2. Chop-Chop : après « Enregistrer sous… », l'outil prévenait encore d'un
     travail à perdre.
- L'application locale de Rémi n'est pas redéployée pendant le chantier : elle
  perdrait les outils PDF tant que le DLC n'est pas publié.

## Mesures

(à faire en phase 3 : le PDF de 500 pages, les 30 photos)

## Blocages

(aucun)
