# Idées : ce qu'on n'a pas fait

Aucune de ces idées n'est réalisée sans l'accord de Rémi. Pour chacune : à quoi
elle sert, sa taille (S, M, L), ce qui bloque.

## PDFaah

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Nettoyer les métadonnées | Un envoi anonyme à un comité de lecture | S | rien |
| Comparer deux PDF, page par page | Voir ce qui a bougé entre deux épreuves | M | rien |
| Numéros de page | Paginer un PDF qui ne l'est pas | S | rien |
| Rogner | Retirer les traits de coupe d'un BAT | S | rien |
| Extraire les images d'origine | Récupérer les illustrations sans les recompresser | S | rien |
| Imposer en livret | Imprimer un cahier plié chez soi | M | rien |
| Verrou AES-256 | Un chiffrement plus fort que l'AES-128 actuel | M | rien |
| PDF vers Word : lignes répétées et appels de note | Dire combien de lignes répétées ont été écartées, garder les appels de note | S | rien |

### Découvert pendant les essais de la phase 2 (24/12/2026)

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Pastilles de couleur au clavier (Filigrane) | Choisir la couleur sans souris | S | les pastilles viennent de `ColorMenus` de Marabook, qui ne prend pas le focus |
| Chop-Chop au clavier | Choisir, avancer et reculer des pages sans souris | M | la sélection des vignettes ne se fait qu'au clic |
| Placer la signature au clavier | Poser la signature sans souris (flèches) | S | le placement ne se fait qu'au clic dans la page |
| Compresser : l'image partagée par plusieurs pages | Réduire aussi les autres emplois d'une image déjà réduite sur une page (aujourd'hui : « 2 réduites sur 3 ») | S | à comprendre côté PDFium |
| Fusionner : un nom long touche le nombre de pages | Lire « …été.pdf » et « 8 pages » séparément | S | rien |
| PDF vers Word : titres pris pour des lignes répétées | Ne pas écarter « Chapitre 1 », « Chapitre 2 »… en tête de page (ils ne diffèrent que par un chiffre) | S | la règle des titres courants est dans `PdfImport`, côté Marabook |

## Lettres et le néant

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Écriture RTF | Sortir un .rtf | M | `Rtf.Exporter` n'est branché nulle part dans Marabook |
| Lecture HTML | Convertir une page enregistrée | M | pas de lecteur HTML dans Marabook |
| Vers EPUB depuis un fichier, sans projet | Un livre numérique à partir d'un .docx | M | `Epub` part d'un projet |
| Vers Obsidian | Un dossier Markdown avec ses images | M | rien |
| Tableaux et liens | Ne plus les perdre à la conversion | L | le document pivot de Marabook ne les connaît pas |
| Découper au niveau de titre choisi | Un fichier par titre de niveau 2, 3… | S | rien |

### Découvert pendant les phases 3 et 4 (25/12/2026)

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Markdown aux lignes coupées à 80 colonnes | Recoller en un paragraphe les lignes qui se suivent | S | le lecteur Markdown de Marabook fait d'une ligne un paragraphe ; c'est à lui de changer |
| `###` lu comme un titre de niveau 3 | Garder trois niveaux de titres depuis le Markdown | S | le lecteur de Marabook ramène `###` au niveau 2 |
| Styles « Corps de texte » de Word et de LibreOffice | Les reconnaître quel que soit leur nom dans la langue du fichier | S | à relever sur de vrais fichiers |
| Les tableaux en vrais tableaux | Garder la grille d'un tableau d'un format à l'autre | L | le document pivot de Marabook ne connaît pas les tableaux (ils passent en lignes à tabulations) |
| Nettoyer : choisir règle par règle | Ne corriger que les guillemets, ou que les espaces | S | rien |
| Fusionner : un titre par fichier | Poser le nom du fichier en titre avant chaque texte | S | rien |
| Dernier dossier par outil | Rouvrir le sélecteur là où l'on a travaillé pour CET outil | S | aujourd'hui un seul dernier dossier pour tout l'Atelier ; pas essayé à l'écran |

## Imagie-noire

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Préparer une couverture | CMJN FOGRA39, fond perdu, taille finale | M | conversion CMJN |
| Calculer le dos | D'après le nombre de pages et le papier | S | rien |
| Alléger pour le web | Avec aperçu avant et après | S | rien |
| Contrôler la résolution d'un lot | Avant l'impression | S | rien |
| Écriture TIFF | Sortir un .tiff | M | SkiaSharp n'écrit pas le TIFF |
| Recadrer et pivoter | Les retouches de base | S | rien |

### Découvert pendant la phase 5 (25/12/2026)

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Écriture AVIF et HEIC | Sortir ces formats | M | SkiaSharp ne les écrit pas |
| HEIC et AVIF sans décodeur système | Les lire sous Linux, ou sur un Windows sans l'extension HEIF | M | un moteur à télécharger, donc une dépendance à décider |
| Garder le profil de couleur à la conversion | Ne pas ramener une image Display P3 en sRVB | M | la conversion en sRVB est le choix sûr ; il faudrait un réglage |
| Effacer les données d'un TIFF, d'un HEIC | Aujourd'hui JPEG, PNG et WebP seulement | M | l'écriture sans recompression de ces formats |
| Images vers PDF sans recompresser un PNG | Garder un dessin au trait sans perte | S | l'écrivain PDF ne pose que du JPEG |
| Images vers PDF : marges et plusieurs images par page | Une planche-contact | S | rien |
| Redimensionner : recadrer pour remplir | Une vignette carrée | S | rien |
| Aperçu avant/après du poids | Voir ce qu'on gagne avant d'écrire | S | rien |

## Socle

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Enregistrer une suite d'outils et la rejouer | Refaire le même traitement sur d'autres fichiers | L | rien |
| Surveiller un dossier | Traiter ce qui y arrive | M | rien |

### Découvert pendant la phase 3 (25/12/2026)

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Annuler dans tous les outils | `Ctrl+Z` ne défait aujourd'hui que les gestes de Chop-Chop | M | chaque outil devrait tenir son historique (`IToolUndo`) |
| Reprendre un lot interrompu | Ne refaire que ce qui manque | S | rien |
| Glisser un dossier entier | Traiter tout ce qu'il contient | S | rien |
| Mises en scène d'aide pour les DLC | Laisser la fabrique d'images de Marabook tirer les images d'aide d'un module | M | les images du DLC sont fournies à la main (tirées de l'essai `boites`) |
| Écrans du module dans les sondes de skins de Marabook | Voir un défaut de contraste sans regarder 126 captures | M | l'essai `skins` écrit les captures, personne ne les juge |

## Icônes à dessiner

Toutes les icônes viennent du jeu de Marabook (Phosphor). Rien n'est encore
dessiné pour la Toolbox : la tuile « Installer la Toolbox » et le module
portent `gear-six-bold`, faute d'une boîte à outils dans le jeu.

| Icône | Pour | Aujourd'hui |
| --- | --- | --- |
| Une boîte à outils | Le module, sa tuile dans l'Atelier | `gear-six-bold` |
| Lettres et le néant | La boîte | `article-bold` |
| Imagie-noire | La boîte | `image-square-bold` |
| Convertir un texte, Fusionner, Découper, Nettoyer | Les quatre outils de texte | `file-text-bold`, `list-dashes-bold`, `scissors-bold`, `text-t-bold` : lisibles, à garder ou à redessiner |
| Convertir une image | L'outil | `image-wrap` (un habillage de texte, pas une conversion) |
| Redimensionner | L'outil | `margins` (des marges, pas une taille) |
| Effacer les données cachées | L'outil | `image-exclude` |
| Images vers PDF | L'outil | `document-file` |

Les quatre icônes d'Imagie-noire sont des emprunts qui ne disent pas bien
l'outil : ce sont les premières à dessiner.
