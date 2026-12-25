#!/usr/bin/env python3
# Fabrique les images d'essai de la boîte « Imagie-noire » (25/12/2026).
# Toutes sont SYNTHÉTIQUES (dessinées ici) : libres de droits par construction.
#   python3 tests/fichiers/sources/fabriquer-images.py   (Pillow requis ; sips, sur Mac, pour le HEIC et le P3)
#
# Chaque image DROITE porte un carré ROUGE en haut à gauche et un carré BLEU en
# bas à droite, sur un dégradé : un essai sait ainsi, en lisant deux pixels,
# si l'image est ressortie droite. Les « photos de téléphone » sont
# enregistrées COUCHÉES, avec l'orientation EXIF qui les redresse — et une
# position GPS, un appareil, une date, un auteur.
import os, subprocess, sys
from PIL import Image, ImageDraw, ImageCms, PngImagePlugin

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(os.path.dirname(here), "images")
os.makedirs(out, exist_ok=True)

def upright(w, h, seed=0, alpha=False):
    im = Image.new("RGBA" if alpha else "RGB", (w, h))
    px = im.load()
    for y in range(h):
        for x in range(w):
            c = (40 + (x * 160 // w + seed * 37) % 200, 60 + (y * 150 // h + seed * 53) % 180, 90 + ((x + y) * 100 // (w + h) + seed * 71) % 150)
            px[x, y] = c + (255,) if alpha else c
    d = ImageDraw.Draw(im)
    s = min(w, h) // 5
    d.rectangle([0, 0, s, s], fill=(230, 20, 20) + ((255,) if alpha else ()))                 # rouge : haut-gauche
    d.rectangle([w - s - 1, h - s - 1, w - 1, h - 1], fill=(20, 40, 230) + ((255,) if alpha else ()))  # bleu : bas-droite
    return im

# Ce qu'il faut faire subir à l'image DROITE pour l'enregistrer couchée sous cette orientation EXIF.
STORE = {1: None, 3: Image.ROTATE_180, 6: Image.ROTATE_90, 8: Image.ROTATE_270, 2: Image.FLIP_LEFT_RIGHT, 4: Image.FLIP_TOP_BOTTOM, 5: Image.TRANSPOSE, 7: Image.TRANSVERSE}

def exif(orientation, gps=True, n=0):
    e = Image.Exif()
    e[0x0112] = orientation
    e[0x010F] = "Fabrique"
    e[0x0110] = "Telephone d'essai %d" % (n % 3 + 1)   # l'EXIF de Pillow est en ASCII : pas d'accent ici
    e[0x0132] = "2026:07:%02d 10:%02d:00" % (n % 27 + 1, n % 60)
    e[0x013B] = "Camille Essai"
    e[0x8298] = "© Camille Essai"
    if gps:
        g = e.get_ifd(0x8825)
        g[1] = "N"; g[2] = (48.0, 51.0, 24.0 + n)   # Paris, à peu près
        g[3] = "E"; g[4] = (2.0, 21.0, 3.0 + n)
    return e

names = []
orientations = [6, 8, 3, 1, 6, 8, 6, 3, 1, 6, 2, 5]
for n in range(22):                                   # 22 « photos de téléphone »
    o = orientations[n % len(orientations)]
    w, h = (640, 480) if n % 3 else (480, 640)
    im = upright(w, h, n)
    if STORE[o] is not None: im = im.transpose(STORE[o])
    name = "photo-%02d-orientation-%d.jpg" % (n + 1, o)
    im.save(os.path.join(out, name), quality=88, exif=exif(o, True, n).tobytes(), comment=b"Photo d'essai")
    names.append(name)

# Un nom qui fâche : accents, espaces, emoji.
upright(600, 400, 30).save(os.path.join(out, "Été à la mer 🌊 nº 1.jpg"), quality=90, exif=exif(1, True, 30).tobytes())

# PNG : transparent, avec des données cachées (auteur, logiciel, date).
png = upright(500, 380, 40, alpha=True)
d = ImageDraw.Draw(png); d.ellipse([150, 100, 350, 280], fill=(0, 0, 0, 0))   # un trou transparent au milieu
meta = PngImagePlugin.PngInfo(); meta.add_text("Author", "Camille Essai"); meta.add_text("Software", "Fabrique 1.0"); meta.add_text("Comment", "Un commentaire caché")
png.save(os.path.join(out, "transparent.png"), pnginfo=meta)
upright(400, 300, 41).save(os.path.join(out, "opaque.png"))

# WebP avec EXIF, GIF, BMP.
upright(520, 390, 42).save(os.path.join(out, "avec-exif.webp"), quality=85, exif=exif(1, True, 42).tobytes())
upright(320, 240, 43).convert("P", palette=Image.ADAPTIVE).save(os.path.join(out, "palette.gif"))
upright(320, 240, 44).save(os.path.join(out, "brut.bmp"))

# TIFF : RVB compressé LZW, et CMJN (ce qu'un imprimeur renvoie).
upright(420, 300, 45).save(os.path.join(out, "rvb-lzw.tif"), compression="tiff_lzw")
upright(420, 300, 46).convert("CMYK").save(os.path.join(out, "cmjn.tif"), compression="tiff_lzw")

# SVG, écrit à la main.
open(os.path.join(out, "dessin.svg"), "w", encoding="utf-8").write(
    '<svg xmlns="http://www.w3.org/2000/svg" width="400" height="300" viewBox="0 0 400 300">'
    '<rect width="400" height="300" fill="#f4e9d8"/><rect width="80" height="60" fill="#e61414"/>'
    '<rect x="320" y="240" width="80" height="60" fill="#1428e6"/><circle cx="200" cy="150" r="70" fill="#2e9e6b"/></svg>\n')

# Un fichier qui se dit image et n'en est pas une ; un fichier vide.
open(os.path.join(out, "abîmée.jpg"), "wb").write(b"\xff\xd8\xff\xe0" + b"ceci n'est pas une image " * 40)
open(os.path.join(out, "vide.png"), "wb").close()

# Sur Mac : un HEIC (encodeur du système) et un JPEG au profil Display P3, par sips.
if sys.platform == "darwin":
    src = os.path.join(out, "photo-04-orientation-1.jpg")
    subprocess.run(["sips", "-s", "format", "heic", src, "--out", os.path.join(out, "telephone.heic")], capture_output=True)
    p3 = "/System/Library/ColorSync/Profiles/Display P3.icc"
    if os.path.exists(p3):
        im = upright(480, 360, 47).transpose(STORE[6])   # couchée, comme une photo de téléphone
        im.save(os.path.join(out, "display-p3.jpg"), quality=90, icc_profile=open(p3, "rb").read(), exif=exif(6, True, 47).tobytes())
print(len(os.listdir(out)), "fichiers dans", out)
