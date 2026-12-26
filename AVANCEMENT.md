# Avancement du DLC « Toolbox »

À relire en premier à chaque reprise. Mis à jour à chaque commit.

## Où on en est

- **Les six phases sont faites** (25/12/2026). Version du module : **1.0.0**.
  Trois boîtes, 21 outils : PDFaah (13), Lettres et le néant (4), Imagie-noire (4).
- Phase 0 (état des lieux), 1 (contrat n° 2, dans `marabook`), 2 (déménager
  PDFaah) : faites le 24/12/2026. Accord de Rémi pour la suite : le 25/12.
- Phase 3 (socle : dépôt, lots, annulation, résultat, « Continuer avec… »),
  4 (Lettres et le néant), 5 (Imagie-noire), 6 (aide, skins, workflow, README) :
  faites le 25/12/2026.
- `feat/toolbox` a été fusionnée dans `feat/2.0.0` de Marabook (25/12) : tout le
  travail côté Marabook se fait désormais sur `feat/2.0.0`.
- Marabook 2.0.0 est sortie le 26/12 : le contrat n° 2 est sur `main`. Les
  workflows et `outils/verifier.sh` prennent désormais `main` de Marabook
  (variable de dépôt `MARABOOK_REF` passée à `main`).
- Rémi a autorisé (message du 24/12) : pousser `marabook` sur la branche de la
  2.0.0, pousser ce dépôt sur `main`, publier la release du DLC.
- Règle de Rémi (25/12) : dans Marabook, **sondes ciblées seulement**
  (`MARABOOK_PROBE_ONLY=clé,clé`) ; la sonde complète est réservée à la fusion
  dans `dev`. Et rejouer les workflows en local avant de pousser
  (`outils/verifier.sh`).

## Ce qui reste

- **Windows** : les tests console passent sur GitHub (275, 0 échec, 25/12) ;
  aucun écran n'y a été essayé.
- **Linux** : tests console 275, 0 échec ; essai à l'écran dans une vraie
  fenêtre 417 constats, 0 échec (`essais-ecran.yml`, lancé une fois, le 25/12).
  « PDF vers Word » et le HEIC n'y sont pas joués.
- **Publié** : release `v1.0.0`, asset `toolbox.mdlc` (408 546 octets, SHA-256
  `9668da72…8a43`), le paquet fabriqué par le workflow. Ce paquet-là a repassé
  l'essai complet sur Mac (424 constats). L'installation EN LIGNE depuis le
  magasin de Marabook n'a pas été jouée ; le téléchargement public de l'asset
  rend bien le même fichier.
- **Le niveau « système »** (vrais sélecteurs de fichiers, vrai glisser depuis
  le Finder) : marche à suivre dans `ESSAIS.md`, à jouer par Rémi.
- **Fichiers réels à demander** : `.docx` de Word, `.docx` de Pandoc, HEIC d'un
  téléphone, PDF d'imprimeur, BAT PDF/X-1a de Marabook.
- **Skins** : 126 captures écrites, trois planches regardées sur quatorze.
- **Icônes** : huit emprunts à redessiner, listés dans `IDEES.md`.
- Disque plein et fichier déplacé pendant le travail : pas essayés.
- Dans Marabook : la sonde complète n'a pas été rejouée depuis la fusion de
  `feat/toolbox` (elle attend la fusion dans `dev`).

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
  essais/jouer.sh <dossier de travail> [parcours|reprises|boites|skins|tout] [--visible]
dotnet run --project tests -c Release
outils/verifier.sh            # le workflow rejoué en local, avant de pousser
```

Autres variables de l'essai : `TOOLBOX_PDF_500` (un PDF de 500 pages ou plus,
fabriqué avec qpdf, pour la mesure), `TOOLBOX_PDFX` (un BAT PDF/X-1a),
`TOOLBOX_ESSAIS_BIN` (où trouver qpdf et Poppler). Sondes ciblées de Marabook :

```sh
MARABOOK_PROBE_ONLY=atelier,modules,lot30,aide dotnet …/Marabook.dll --probe --settings <tmp>/s.json
```

Les six DLL de PdfPig : `lib/net8.0/` du paquet
`https://api.nuget.org/v3-flatcontainer/pdfpig/0.1.16/pdfpig.0.1.16.nupkg`
(empreinte dans `PdfPigPackage.cs` de Marabook), sans `DocumentLayoutAnalysis`.

## Ce qui manquait à la fin de la phase 2 (réglé depuis, sauf mention dans « Ce qui reste »)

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
- L'application locale de Rémi n'a pas été redéployée pendant le chantier : elle
  aurait perdu les outils PDF tant que le DLC n'était pas publié. Elle l'est à
  la fin de la phase 6, avec la release 1.0.0.

## Chiffres après la phase 6 (macOS, 25/12/2026)

| Mesure | Fin de phase 2 | Fin de phase 6 |
| --- | --- | --- |
| Tests du cœur de Marabook | 6 460 | 6 570 |
| Tests de ce dépôt | 105 (108 avec l'archive PDFium) | 275 (278) |
| Sondes ciblées de Marabook `atelier,modules,lot30,aide,revue2412` | | 201, 0 échec |
| Sondes ciblées `atelier,modules,lot30,export,images,relectures,revue2412` | | 707, 0 échec (avant l'aide des modules) |
| Essai du module, tout | 254 | 424, sans écran et fenêtre visible |
| Essai `skins` | | 126 captures |

## Décisions prises aux phases 3 à 6

Socle (phase 3) :
- Un lot écrit chaque fichier sous un nom provisoire (`.<nom>.partiel`) puis le
  renomme : une annulation ou une panne ne laisse rien de tronqué.
- Un nom déjà pris n'est jamais écrasé : « nom (2).pdf ».
- Un refus attendu (accès refusé, fichier vide, déjà au bon format) est dit à
  l'écran et n'écrit pas de rapport de plantage ; une erreur inattendue en écrit un.
- Des fichiers déposés qu'un outil n'accepte pas lui sont donnés quand même : il
  les refuse par un message, au lieu qu'ils disparaissent en silence.
- `Ctrl+Z` : les raccourcis de menu de Marabook passent avant le contrôle qui a
  le focus. Marabook demande donc à l'outil (`IToolUndo`, facultatif) s'il a
  quelque chose à annuler. Seul Chop-Chop le porte.
- Pivoter, Filigrane, Compresser et Verrouiller prennent des lots.

Lettres et le néant (phase 4) :
- Aucune dépendance : les lecteurs et les écrivains sont ceux de Marabook. Le
  RTF se lit et ne s'écrit pas (l'écrivain RTF de Marabook n'est pas branché).
- Les pertes sont annoncées avant d'écrire, fichier par fichier. Deux choses ne
  suivent jamais : la grille des tableaux, l'adresse des liens.
- Quatre pertes du document pivot ont été corrigées **dans Marabook** (titres
  natifs de Word et d'ODT, vraies listes, citations, tableaux en lignes), parce
  que l'import et l'export de Marabook en profitaient aussi.
- Découper coupe aux titres de premier niveau, pas ailleurs.
- Nettoyer reprend les règles de la correction de Marabook, en trois réglages.

Imagie-noire (phase 5) :
- Aucune dépendance : SkiaSharp et le décodeur d'images de Marabook. HEIC et
  AVIF dépendent du décodeur du système.
- Une image convertie est redressée (orientation EXIF appliquée) et ramenée en
  sRVB. Vers le JPEG, la transparence est posée sur du blanc, et c'est dit.
- « Effacer les données cachées » ne recompresse pas : il retire des blocs du
  fichier. Il garde le profil de couleur et l'orientation.
- Redimensionner n'agrandit jamais sans la case.
- « Images vers PDF » écrit lui-même un PDF 1.4 minimal, une image JPEG par page.

Finitions (phase 6) :
- **Version 1.0.0** pour la première release.
- L'aide : une interface facultative de plus dans Marabook, `IModuleHelp`. Le
  module apporte ses sujets (écrits comme `Aide.md`) et ses images, dans sa DLL.
  Un sujet par boîte, une étape par outil ; `F1` sur un outil ouvre le sujet à
  son étape. Les trois images sont tirées de l'essai `boites`
  (`aide-boite-<clé>.png`, recadrées).
- `ITrialContext` a gagné `HelpShown`, `CloseHelp`, `Skins`, `SetLook`.
- Workflow : macOS retiré de la matrice (deux runs annulés faute de runner).
  `outils/verifier.sh` rejoue le workflow en local sur une copie neuve.
- Les essais à l'écran sous Linux sont un workflow à part, manuel.
- `.gitattributes` : les fichiers d'essai ne sont jamais convertis (CRLF).

## Mesures (macOS 27.2, arm64, 25/12/2026)

| Travail | Temps |
| --- | --- |
| Ouvrir un PDF de 504 pages dans Chop-Chop | environ 375 ms |
| Pivoter ses 504 pages et écrire le fichier | environ 380 ms |
| Compresser un lot de 20 PDF | 360 ms |
| Convertir 36 images en JPEG | 326 ms |
| Effacer les données de 29 images | 23 ms |

Le lot d'images d'essai compte 36 fichiers (le cahier en demandait 30).

## Blocages

(aucun)
