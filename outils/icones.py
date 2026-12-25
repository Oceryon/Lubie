"""Dessine les icônes de Thymos : un soleil au-dessus de l'horizon. Demande Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

RACINE = Path(__file__).resolve().parent.parent
HAUT, MILIEU, BAS = (38, 44, 92), (125, 91, 143), (240, 165, 130)


def melange(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def dessiner(taille, part=1.0, fond=True):
    """part : place du dessin dans l'image, pour les icônes que le système découpe."""
    n = 1024
    image = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    if fond:
        trait = ImageDraw.Draw(image)
        for y in range(n):
            t = y / n
            couleur = melange(HAUT, MILIEU, t / .5) if t < .5 else melange(MILIEU, BAS, (t - .5) / .3) if t < .8 else BAS
            trait.line([(0, y), (n, y)], fill=couleur + (255,))
    c, r = n / 2, 190 * part
    y = n / 2 - 60 * part
    halo = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    ImageDraw.Draw(halo).ellipse([c - r * 1.5, y - r * 1.5, c + r * 1.5, y + r * 1.5], fill=(255, 209, 102, 110))
    image.alpha_composite(halo.filter(ImageFilter.GaussianBlur(50 * part)))
    trait = ImageDraw.Draw(image)
    trait.ellipse([c - r, y - r, c + r, y + r], fill=(255, 209, 102, 255))
    if fond:
        h = n / 2 + 190 * part
        trait.polygon([(0, h + 30), (n * .3, h - 20), (n * .6, h + 25), (n, h - 15), (n, n), (0, n)], fill=(23, 27, 61, 255))
    return image.resize((taille, taille), Image.LANCZOS)


def arrondir(image, rayon=.22):
    n = image.width * 4
    masque = Image.new("L", (n, n), 0)
    ImageDraw.Draw(masque).rounded_rectangle([0, 0, n - 1, n - 1], n * rayon, fill=255)
    image.putalpha(masque.resize(image.size, Image.LANCZOS))
    return image


web = RACINE / "src/Thymos.Web/wwwroot"
arrondir(dessiner(192, 1.2)).save(web / "icone-192.png", optimize=True)
arrondir(dessiner(512, 1.2)).save(web / "icone-512.png", optimize=True)
dessiner(512, .95).convert("RGB").save(web / "icone-masque-512.png", optimize=True)
