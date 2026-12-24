# Approvisionnement du DLC « Toolbox »

Ce que le DLC fait venir d'ailleurs, d'où, et comment c'est vérifié. Le paquet
`toolbox.mdlc` n'embarque aucun moteur : il ne porte que ses deux bibliothèques.

Ce relevé a été fait dans le dépôt de Marabook, quand les outils PDF y étaient
(21 novembre 2026). Il est repris ici tel quel avec le déménagement des outils
(24 décembre 2026) ; la sonde citée est devenue l'essai du module
(`essais/jouer.sh`). Rien n'a été relevé de nouveau à cette occasion, sinon
l'empreinte de l'archive macOS, revérifiée le 24/12.

PdfPig (« PDF vers Word ») est installé et tenu par Marabook : son relevé est
dans l'`APPROVISIONNEMENT.md` de Marabook.

## PDFium, dépendance téléchargée à la demande (relevé du 21 novembre 2026)

- **N'est PAS livré avec le DLC, ni avec Marabook.** PDFaah le télécharge la première fois qu'un outil en a
  besoin, ou quand l'auteur clique « Installer », après son accord, dans `<données>/dependances/pdfium-160.0.8165/`.
  Il se retire de la même page (« Désinstaller »).
- **Ce que c'est** : le moteur PDF de Chromium (Google, BSD-3-Clause), compilé et publié chaque semaine par Benoît Blanchon
  (`github.com/bblanchon/pdfium-binaries`, commit `83c18af693945b735503665259b728ba7d409fd0` d'après le nuspec ; binaires
  sous Apache-2.0). Version `160.0.8165` = Chromium 8165, publiée sur NuGet le 16/11/2026.
- **Source unique** : le dépôt officiel NuGet, un paquet par système —
  `https://api.nuget.org/v3-flatcontainer/bblanchon.pdfium.{win32|linux|macos}/160.0.8165/…nupkg`.
- **Empreintes SHA-512 des archives** (base64), recoupées avec le `packageHash` du catalogue NuGet de chacune :
  - `bblanchon.pdfium.win32` — 11 367 600 octets — `bf5UskRyHdeDXnRX1h5MStuab1U8c4r2vd7JfY6OYn2cJvV/CMVfSknEO7qqmA5anGxQiAVVGEMhvdgNNjfsqw==`
    (`catalog0/data/2026.11.16.17.42.29/bblanchon.pdfium.win32.160.0.8165.json`)
  - `bblanchon.pdfium.linux` — 43 492 415 octets — `UeHyeQHanssVVZmIHa4XTCvUCfHTt4043LODXv4+BTJqPDvvftr6vOVji/2x3ENKfFMZeawEbsiYARfdHhV4jQ==`
    (`catalog0/data/2026.11.16.17.48.40/bblanchon.pdfium.linux.160.0.8165.json`)
  - `bblanchon.pdfium.macos` — 7 353 296 octets — `zwfBKEC/VaZOe5lj4iW8vNRItxpwwnT2lYaHhQ7CF+ySn+ndM4u5Cj/9cGoUNQ4CAPe5muCDZQavmqgASFAmgQ==`
    (`catalog0/data/2026.11.16.17.41.15/bblanchon.pdfium.macos.160.0.8165.json`)
- **Ce qui en est tiré** : UN fichier, la bibliothèque native du système et du processeur en cours
  (`runtimes/<système>/native/…`), à son SHA-256 :
  - `win-x64/pdfium.dll` — `31d249b8535dd5f351ae7f4b714dc4bb1d76b6069b321a309bc99271dd65f566`
  - `win-arm64/pdfium.dll` — `9b1eb281e6f8b2da9f54fc71619198c90142adab2f57f5251a4824a08da621b3`
  - `linux-x64/libpdfium.so` — `63b70290e3e88eff6b236a4c87cb58461b4fe9fae56217314eeda31aff741479`
  - `linux-arm64/libpdfium.so` — `963309fe119e4614afb750bc6a4e35272bd5b8bad61fb84df282c9c821f7de8b`
  - `osx-x64/libpdfium.dylib` — `fcbfee9dc7f895289fbfb8f7d1f0d5d643f60fcb790708425daaa0cfa64f330d`
  - `osx-arm64/libpdfium.dylib` — `d421e426bd487de02fa3bd1f2aeaf56947261f790e6116951e26f729ced1b018`
- **Second recoupement** : le `pdfium.dll` de `win-x64` a la même empreinte que celui de l'archive
  `pdfium-win-x64.tgz` de la publication GitHub `chromium/8165` du même projet (deux canaux, un seul fichier).
  Les cinq autres n'ont été recoupés qu'avec NuGet.
- **Ce qui n'a PAS été fait** : aucun des six fichiers n'a été compilé ici, ni passé à un antivirus tiers ; seul
  `win-x64` a été chargé et exercé (sonde `MARABOOK_PROBE_ONLY=atelier`). La version a cinq jours au moment du relevé.
- **Garde-fous** (`src/Toolbox.Core/Pdf/PdfiumPackage.cs`, `src/Toolbox.Marabook/Pdf/Pdfium.cs`) : hôte et version en dur, HTTPS, aucune
  redirection suivie ; taille et SHA-512 de l'archive vérifiés avant toute écriture ; un seul fichier extrait, vérifié ;
  revérifié à CHAQUE chargement, et chargé par son chemin complet (jamais cherché dans le système). Rien des fichiers de
  l'auteur ne part : PDFium travaille en local. Monter de version = changer ces constantes après avoir refait ce relevé.
