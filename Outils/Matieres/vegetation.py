"""Planche découpée par un masque : herbes sèches, broussailles, barbelé, filet, feuilles mortes.

    python Outils/Matieres/vegetation.py <dossier de sortie>

Écrit Vegetation.png, 2048 x 2048. Rangées, de haut en bas : 4 touffes d'herbe ; 2 chardons et 2 broussailles ;
1 brin de barbelé répété en largeur, puis 1 filet de camouflage ; 4 débris (feuilles, paille).
"""
import math
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

COTE = 2048
FIN = 2  # dessiné deux fois plus grand, puis réduit


def melanger(a, b, t):
    return tuple(int(x + (y - x) * t) for x, y in zip(a, b))


def brin(d, h, x0, y0, angle, longueur, largeur, bas, haut, courbure):
    """Un brin d'herbe : une courbe qui s'affine et s'éclaircit vers la pointe."""
    x, y = x0, y0
    pas = 22
    for i in range(pas):
        t = i / pas
        a = angle + courbure * t * t
        x2 = x + math.sin(a) * longueur / pas
        y2 = y - math.cos(a) * longueur / pas
        l = max(1.2, largeur * (1 - t) ** 0.8)
        c = melanger(bas, haut, min(1, t * 1.3))
        cote = (math.cos(a) * l / 2, math.sin(a) * l / 2)
        ombre = melanger(c, (0, 0, 0), 0.35)
        d.polygon([(x - cote[0], y - cote[1]), (x2 - cote[0], y2 - cote[1]), (x2, y2), (x, y)], fill=c + (255,))
        d.polygon([(x, y), (x2, y2), (x2 + cote[0], y2 + cote[1]), (x + cote[0], y + cote[1])], fill=ombre + (255,))
        x, y = x2, y2
    return x, y


def touffe(d, h, x, y, cote, densite):
    for _ in range(densite):
        t = h.random()
        terre = (46 + h.randint(-8, 8), 38 + h.randint(-6, 6), 24)
        paille = melanger((104, 92, 58), (70, 74, 42), h.random())
        brin(d, h, x + cote * (0.5 + h.gauss(0, 0.085)), y + cote * 0.995, h.gauss(0, 0.28), cote * h.uniform(0.45, 0.93),
             cote * h.uniform(0.010, 0.022), terre, melanger(paille, (128, 116, 82), t * 0.6), h.gauss(0, 0.75))


def chardon(d, h, x, y, cote):
    for _ in range(5):
        tige = (62, 50, 34)
        px, py = brin(d, h, x + cote * (0.5 + h.gauss(0, 0.04)), y + cote * 0.995, h.gauss(0, 0.22), cote * h.uniform(0.6, 0.86),
                      cote * 0.020, tige, (92, 78, 54), h.gauss(0, 0.3))
        for _ in range(46):
            a = h.uniform(-math.pi * 0.85, math.pi * 0.85)
            r = cote * h.uniform(0.03, 0.062)
            d.line([(px, py), (px + math.sin(a) * r, py - math.cos(a) * r)], fill=(118 + h.randint(-20, 14), 100, 70, 255), width=5)
        for i in range(9):
            t = h.uniform(0.15, 0.8)
            bx, by = x + cote * 0.5 + (px - x - cote * 0.5) * t, y + cote - (y + cote - py) * t
            brin(d, h, bx, by, h.choice([-1, 1]) * h.uniform(0.7, 1.4), cote * h.uniform(0.07, 0.16), cote * 0.022, tige, (84, 74, 48), 0.6)


def branche(d, h, x, y, a, longueur, largeur, reste):
    c = (52 + h.randint(-10, 10), 42 + h.randint(-8, 8), 32)
    for _ in range(7):
        a += h.gauss(0, 0.13)
        x2, y2 = x + math.sin(a) * longueur / 7, y - math.cos(a) * longueur / 7
        d.line([(x, y), (x2, y2)], fill=c + (255,), width=max(3, int(largeur)))
        x, y = x2, y2
        largeur *= 0.94
        if reste > 0 and h.random() < 0.5:
            branche(d, h, x, y, a + h.choice([-1, 1]) * h.uniform(0.4, 1.0), longueur * h.uniform(0.45, 0.7), largeur * 0.62, reste - 1)


def barbele(d, h, y, haut):
    """Deux fils torsadés et une ronce à quatre pointes tous les douze centimètres."""
    milieu, n = y + haut / 2, COTE * FIN
    for phase, teinte in ((0, (88, 58, 40)), (math.pi, (118, 82, 58))):
        points = [(i, milieu + math.sin(i / n * 2 * math.pi * 40 + phase) * haut * 0.055) for i in range(0, n + 9, 8)]
        d.line(points, fill=teinte + (255,), width=int(haut * 0.075))
    for k in range(16):
        cx = (k + 0.5) * n / 16
        for a in (h.uniform(0.35, 0.7), h.uniform(2.3, 2.8), h.uniform(3.5, 4.0), h.uniform(5.4, 5.9)):
            r = haut * h.uniform(0.38, 0.47)
            px, py = cx + math.cos(a) * r, milieu + math.sin(a) * r
            d.polygon([(cx - haut * 0.04, milieu), (cx + haut * 0.04, milieu), (px, py)], fill=(126, 92, 66, 255))
        d.rectangle([cx - haut * 0.10, milieu - haut * 0.10, cx + haut * 0.10, milieu + haut * 0.10], fill=(96, 64, 44, 255))


def filet(d, h, y, haut):
    n, pas = COTE * FIN, 128
    for i in range(-pas * 6, n + pas * 6, pas):
        for sens in (-1, 1):
            d.line([(i, y), (i + sens * haut, y + haut)], fill=(66, 60, 44, 255), width=9)
    for _ in range(150):
        cx, cy = h.uniform(0, n), h.uniform(y + 60, y + haut - 60)
        c = h.choice([(74, 70, 46), (92, 80, 54), (52, 54, 36)])
        points = [(cx + math.cos(a) * h.uniform(30, 105), cy + math.sin(a) * h.uniform(20, 60)) for a in np.linspace(0, 6.1, 9)]
        d.polygon(points, fill=c + (255,))


def debris(d, h, x, y, cote, nombre):
    for _ in range(nombre):
        cx, cy = x + cote * h.uniform(0.1, 0.9), y + cote * h.uniform(0.1, 0.9)
        a, l, w = h.uniform(0, 6.3), cote * h.uniform(0.03, 0.085), cote * h.uniform(0.006, 0.024)
        c = h.choice([(96, 72, 44), (72, 54, 34), (116, 98, 62), (58, 46, 32)])
        u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        d.polygon([(cx - u[0] * l, cy - u[1] * l), (cx + v[0] * w, cy + v[1] * w), (cx + u[0] * l, cy + u[1] * l),
                   (cx - v[0] * w, cy - v[1] * w)], fill=c + (255,))


def main(sortie):
    h = random.Random(1915)
    image = Image.new("RGBA", (COTE * FIN, COTE * FIN), (0, 0, 0, 0))
    d = ImageDraw.Draw(image)
    cote = COTE * FIN // 4
    for i in range(4):
        touffe(d, h, i * cote, 0, cote, (58, 34, 84, 46)[i])
    chardon(d, h, 0, cote, cote)
    chardon(d, h, cote, cote, cote)
    for i in (2, 3):
        for _ in range(4):
            branche(d, h, (i + 0.5) * cote + h.uniform(-20, 20), cote * 1.995, h.gauss(0, 0.5), cote * h.uniform(0.5, 0.75), 24, 3)
    barbele(d, h, cote * 2 + 24, cote // 4 - 48)
    filet(d, h, cote * 2 + cote // 4 + 24, cote * 3 // 4 - 48)
    for i in range(4):
        debris(d, h, i * cote, cote * 3, cote, (70, 130, 45, 95)[i])

    image = image.resize((COTE, COTE), Image.LANCZOS)
    pixels = np.asarray(image).astype(np.float32)
    alpha = pixels[..., 3:] / 255
    # Sous le vide, la couleur des feuilles voisines : pas de liseré noir quand l'image rapetisse.
    fond, poids = pixels[..., :3] * alpha, alpha.copy()
    voisins = [Image.fromarray(c.astype(np.uint8)) for c in (*np.moveaxis(fond, 2, 0), pixels[..., 3])]
    for rayon in (3, 12, 48):
        flou = [np.asarray(c.filter(ImageFilter.GaussianBlur(rayon))).astype(np.float32) for c in voisins]
        fond += np.stack(flou[:3], 2) * (1 - alpha) * 0.02
        poids += flou[3][..., None] / 255 * (1 - alpha) * 0.02
    couleur = np.where(alpha > 0.98, pixels[..., :3], fond / np.maximum(poids, 1e-5))
    couleur = np.where(poids > 1e-5, couleur, (60, 50, 36))
    grain = np.random.default_rng(3).normal(1, 0.09, couleur.shape[:2])[..., None]
    couleur = np.clip(couleur * grain, 0, 255)
    Image.fromarray(np.concatenate([couleur, pixels[..., 3:]], 2).astype(np.uint8)).save(f"{sortie}/Vegetation.png", optimize=True)


main(sys.argv[1])
