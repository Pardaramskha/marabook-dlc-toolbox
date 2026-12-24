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

## Imagie-noire

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Préparer une couverture | CMJN FOGRA39, fond perdu, taille finale | M | conversion CMJN |
| Calculer le dos | D'après le nombre de pages et le papier | S | rien |
| Alléger pour le web | Avec aperçu avant et après | S | rien |
| Contrôler la résolution d'un lot | Avant l'impression | S | rien |
| Écriture TIFF | Sortir un .tiff | M | SkiaSharp n'écrit pas le TIFF |
| Recadrer et pivoter | Les retouches de base | S | rien |

## Socle

| Idée | À quoi elle sert | Taille | Ce qui bloque |
| --- | --- | --- | --- |
| Enregistrer une suite d'outils et la rejouer | Refaire le même traitement sur d'autres fichiers | L | rien |
| Surveiller un dossier | Traiter ce qui y arrive | M | rien |

## Icônes à dessiner

Toutes les icônes viennent du jeu de Marabook (Phosphor). Rien n'est encore
dessiné pour la Toolbox : la tuile « Installer la Toolbox » et le module
portent `gear-six-bold`, faute d'une boîte à outils dans le jeu.

| Icône | Pour | Aujourd'hui |
| --- | --- | --- |
| Une boîte à outils | Le module, sa tuile dans l'Atelier | `gear-six-bold` |
