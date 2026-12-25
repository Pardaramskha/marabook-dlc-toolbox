#!/usr/bin/env python3
# controle-image.py — le CONTRÔLE EXTÉRIEUR des images produites par « Imagie-noire ».
# Un autre programme que le nôtre (Pillow) relit chaque fichier et dit, une ligne par
# fichier : format, taille, position GPS, autres données EXIF, profil de couleur (et son nom), et la
# couleur des coins une fois l'orientation appliquée (les images d'essai portent un carré
# ROUGE en haut à gauche et un BLEU en bas à droite : c'est ainsi qu'on sait qu'une image
# est ressortie droite). Pillow s'installe sur la machine d'essai, jamais dans le DLC.
#   python3 essais/controle-image.py <fichier>…
import hashlib, io, sys
from PIL import Image, ImageCms, ImageOps

def couleur(p):
    r, g, b = p[0], p[1], p[2]
    if r > 170 and g < 110 and b < 110: return "rouge"
    if b > 170 and r < 110 and g < 130: return "bleu"
    if r > 235 and g > 235 and b > 235: return "blanc"
    return "%d,%d,%d" % (r, g, b)

for path in sys.argv[1:]:
    try:
        im = Image.open(path)
        im.load()
        exif = im.getexif()
        gps = 1 if len(exif.get_ifd(0x8825)) > 0 else 0
        autres = len([t for t in exif.keys() if t not in (0x0112, 0x8825, 0x8769)]) + len(exif.get_ifd(0x8769))
        texte = len(getattr(im, "text", {}) or {})
        commentaire = 1 if im.info.get("comment") else 0
        icc = 1 if im.info.get("icc_profile") else 0
        profil = "aucun"
        if icc:
            try: profil = ImageCms.getProfileDescription(ImageCms.ImageCmsProfile(io.BytesIO(im.info["icc_profile"]))).strip().replace(" ", "_") or "sans_nom"
            except Exception: profil = "illisible"
        alpha = 1 if im.mode in ("RGBA", "LA") or "transparency" in im.info else 0
        droit = ImageOps.exif_transpose(im).convert("RGBA")
        w, h = droit.size
        s = max(1, min(w, h) // 10)
        hg = couleur(droit.getpixel((s, s)))
        bd = couleur(droit.getpixel((w - 1 - s, h - 1 - s)))
        centre = droit.getpixel((w // 2, h // 2))
        pixels = hashlib.md5(droit.tobytes()).hexdigest()
        print("ok format=%s largeur=%d hauteur=%d gps=%d exif=%d texte=%d commentaire=%d icc=%d profil=%s alpha=%d hg=%s bd=%s centre=%s pixels=%s" % (
            im.format, w, h, gps, autres, texte, commentaire, icc, profil, alpha, hg, bd, couleur(centre) if centre[3] > 0 else "transparent", pixels))
    except Exception as e:
        print("illisible %s" % type(e).__name__)
