# PDFaah
(clé : toolbox-pdfaah)
(pages : atelier:pdfaah, atelier:chop, atelier:split, atelier:merge, atelier:blank, atelier:rotate, atelier:watermark, atelier:sign, atelier:compress, atelier:convert, atelier:lock, atelier:unlocker, atelier:print, atelier:pdfx)
(résumé : Les outils PDF de la Toolbox : recomposer, retoucher, convertir, protéger, contrôler.)

* Les outils PDF
  * (image tb-pdfaah.jpg)
  * Chaque outil lit le PDF que vous lui donnez et en **écrit un autre** : l'original n'est jamais modifié.
  * Donnez un fichier par le bouton, ou **déposez-le** sur l'outil. Déposé sur l'accueil de l'Atelier, il vous fait choisir l'outil.
  * Pivoter, Filigrane, Compresser et Verrouiller prennent **plusieurs PDF d'un coup** : déposez-les ensemble, réglez une fois, et choisissez le dossier où écrire. Un fichier refusé n'arrête pas les autres ; le bilan donne la raison de chaque refus.
  * Une fois le résultat écrit : **Ouvrir**, **Montrer dans le dossier**, ou **Continuer avec…** pour le donner à un autre outil.
  * La plupart des outils demandent le moteur PDFium, téléchargé une fois, après votre accord. Il se retire depuis Préférences › Dépendances.

* Chop-Chop
  * Ouvrez un PDF pour voir ses pages. Choisissez-en une ou plusieurs, puis retirez-les, avancez-les ou reculez-les. **Ajouter un PDF…** glisse les pages d'un autre fichier après la page choisie.
  * Trois vues : en vis-à-vis, en aperçu, en liste.
  * **Annuler** et **Rétablir** défont et refont vos gestes sur les pages. Rien n'est écrit avant **Enregistrer sous…**.

* Scinder
  * Coupe un PDF en deux fichiers, après la page de votre choix.

* Fusionner
  * Met plusieurs PDF bout à bout, dans l'ordre de la liste, dans un seul fichier. Les flèches changent l'ordre.

* Pages blanches
  * Glisse une ou plusieurs pages blanches dans un PDF : au début, à la fin, ou après une page. Elles prennent la taille des pages du document, ou celle que vous donnez.

* Pivoter
  * Tourne des pages d'un quart ou d'un demi-tour : toutes, les paires, les impaires, ou celles que vous indiquez.

* Filigrane
  * Écrit un texte en travers ou en marge de chaque page : « BROUILLON », « Épreuve », votre nom. Vous réglez sa disposition, sa taille, son opacité, sa couleur, et les pages qui le portent.

* Signer
  * Pose votre signature sur une page : une image, ou un tracé fait à la main. Vous choisissez la page, la largeur et la place de la signature.

* Compresser
  * Allège un PDF. **Sans perte** ne touche pas aux images ; **Équilibré** et **Fort** les réduisent pour l'écran et l'envoi.
  * L'outil dit ce qu'on y gagne avant d'écrire. Un PDF déjà léger est laissé tel quel, et c'est dit.

* Convertir
  * **En images** : une image JPEG par page, à la résolution choisie.
  * **En document Word** : le texte du PDF, paragraphe par paragraphe. La mise en page ne suit pas ; un PDF scanné, sans texte, ne donne rien.

* Verrouiller
  * Écrit une copie qui ne s'ouvre qu'avec un mot de passe. Notez-le : sans lui, la copie ne s'ouvre plus.

* Unlocker
  * Écrit une copie sans verrou d'un PDF verrouillé. Si le fichier demande un mot de passe pour s'ouvrir, il vous est demandé.

* Contrôle d'impression
  * Regarde ce qu'un imprimeur regarde d'abord : taille et homogénéité des pages, fonds perdus, polices incorporées. Rien n'est modifié.

* Contrôle PDF/X
  * Dit si le fichier est conforme à PDF/X-1a:2003, point par point. C'est le contrôle de l'export de Marabook, sur le fichier de votre choix.

# Lettres et le néant
(clé : toolbox-lettres)
(pages : atelier:lettres, atelier:txt-convert, atelier:txt-merge, atelier:txt-split, atelier:txt-clean)
(résumé : Convertir et ranger des textes : changer de format, fusionner, découper, nettoyer la typographie.)

* Convertir et ranger des textes
  * (image tb-lettres.jpg)
  * Ces outils lisent des fichiers Word (.docx), OpenDocument (.odt), RTF, Markdown et texte brut. Ils écrivent en Word, OpenDocument, Markdown, texte brut ou page web. Le RTF se lit, il ne s'écrit pas.
  * Les originaux ne sont jamais modifiés : chaque outil écrit de nouveaux fichiers, là où vous le dites.
  * Suivent d'un format à l'autre : titres, gras, italique, barré, listes, notes, citations, images.
  * **Ne suivent pas** : la grille des tableaux et l'adresse des liens. Un tableau garde son texte, une ligne par rangée ; un lien garde son texte. L'outil le dit avant de convertir, pour chaque fichier.

* Convertir un texte
  * Ajoutez ou déposez des textes, choisissez le format, puis le dossier où écrire. Un fichier déjà au bon format, vide ou abîmé est refusé sans arrêter les autres.
  * Vers le **texte brut**, seuls les mots suivent : ni titres, ni mise en forme, ni images.
  * En **Markdown**, les images sortent dans un dossier à côté du fichier.

* Fusionner des textes
  * Met plusieurs textes bout à bout, dans l'ordre de la liste, dans un seul fichier. Les flèches changent l'ordre.
  * La case **Commencer chaque fichier sur une nouvelle page** pose un saut de page entre eux.

* Découper un manuscrit
  * Écrit un fichier par chapitre : le texte se coupe à chaque **titre de premier niveau**. L'aperçu montre les morceaux, leurs noms et leurs mots avant d'écrire.
  * Sans titre de premier niveau, il n'y a rien à découper : dans Word ou LibreOffice, donnez à vos titres de chapitre le style « Titre 1 ».

* Nettoyer la typographie
  * Remet d'aplomb espaces, apostrophes, guillemets, tirets et points de suspension, avec les règles de la correction de Marabook. L'aperçu montre l'avant et l'après.
  * Trois réglages : typographie française soignée, souple, ou minimale.
  * Chaque texte nettoyé s'écrit à côté, sous un nouveau nom. Un texte déjà propre est laissé tel quel.

# Imagie-noire
(clé : toolbox-images)
(pages : atelier:images, atelier:img-convert, atelier:img-resize, atelier:img-strip, atelier:img-pdf)
(résumé : Convertir et préparer des images, par lots : format, taille, données cachées, PDF.)

* Convertir et préparer des images
  * (image tb-images.jpg)
  * Ces outils lisent les images que Marabook lit : JPEG, PNG, GIF, BMP, TIFF, WebP, HEIC, AVIF et SVG. Tout se fait par lots : une image illisible est refusée, avec la raison, sans arrêter les autres.
  * Les originaux ne sont jamais modifiés : chaque outil écrit de nouveaux fichiers, là où vous le dites.
  * Une photo de téléphone ressort **droite**, et ses couleurs sont converties en sRVB, l'espace que tous les écrans comprennent.
  * Le HEIC et l'AVIF se lisent avec le décodeur de votre système. S'il manque, l'outil le dit et propose quoi faire.

* Convertir une image
  * Écrit vos images en JPEG, PNG ou WebP. La qualité se règle pour le JPEG et le WebP ; le PNG est sans perte.
  * Le JPEG ne connaît pas la transparence : une image transparente y est posée sur un fond blanc, et le bilan le dit.

* Redimensionner
  * Donnez une taille en pixels, en pourcentage, ou en centimètres à 300 ppp (la résolution d'impression). L'image tient dans la boîte demandée, sans être déformée ; laissez une cote vide pour ne fixer que l'autre.
  * Une image n'est **jamais agrandie** sans que vous l'ayez demandé : elle n'y gagnerait aucun détail.

* Effacer les données cachées
  * Une photo dit où elle a été prise, avec quel appareil, quand, parfois par qui. L'outil montre ce que chaque image cache, puis en écrit une copie sans ces données. JPEG, PNG et WebP.
  * L'image n'est **pas recompressée** : elle reste la même au pixel près. Son profil de couleur et son orientation sont gardés.

* Images vers PDF
  * Réunit des images dans un PDF, une par page, dans l'ordre de la liste. Pages en A4, en A5, ou à la taille de chaque image.
  * Chaque image est posée entière et centrée. En A4 ou en A5, la page passe en paysage pour une image en largeur.
