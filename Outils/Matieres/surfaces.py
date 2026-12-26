"""Prépare les surfaces continues du décor à partir de textures des packs de l'utilisateur (voir docs/ASSETS.md).

Usage : python Outils/Matieres/surfaces.py <dossier des textures extraites> [dossier de sortie]
Le dossier contient un sous-dossier par pack : altos, unistorm, pompage, maison, aeroport.
Demande numpy et Pillow. Lancer ensuite Tools/Projet/Générer les pièces de map dans Unity.

Deux planches de 4 x 8 cases de 1024 pixels, lues comme des tableaux de trente-deux textures :
- Surfaces_Couleur : RVB couleur, A hauteur (0 creux, 1 bosse) ;
- Surfaces_Relief : R et V normale, B ombre dans les creux, A rugosité.
L'ordre des cases est repris dans Assets/_Projet/Editor/Maps/Surface.cs.
"""
import os
import sys

import numpy as np
from PIL import Image

C = 1024
Image.MAX_IMAGE_PIXELS = None


# --- Outils -----------------------------------------------------------------

def lineaire(x):
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def ecran(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - 0.055)


def lire(chemin, taille=C, mode='RGB'):
    image = Image.open(chemin)
    if image.mode in ('I;16', 'I'):
        return np.asarray(image.resize((taille, taille), Image.LANCZOS), dtype=np.float32) / 65535.0
    return np.asarray(image.convert(mode).resize((taille, taille), Image.LANCZOS), dtype=np.float32) / 255.0


def lire_normale(chemin, taille=C):
    """Normale dont le bleu est recalculé : certains fichiers ne le remplissent pas."""
    xy = lire(chemin, taille)[..., :2] * 2 - 1
    xy = np.clip(xy - xy.mean((0, 1)), -1, 1)
    z = np.sqrt(np.clip(1 - (xy ** 2).sum(-1), 0.02, 1))
    return np.concatenate([xy, z[..., None]], -1) * 0.5 + 0.5


def flou(x, sigma):
    """Flou gaussien périodique."""
    if x.ndim == 3:
        return np.stack([flou(x[..., i], sigma) for i in range(x.shape[2])], -1)
    fy = np.fft.fftfreq(x.shape[0])[:, None]
    fx = np.fft.rfftfreq(x.shape[1])[None, :]
    return np.fft.irfft2(np.fft.rfft2(x) * np.exp(-2 * (np.pi * sigma) ** 2 * (fx ** 2 + fy ** 2)), s=x.shape)


def bruit(graine, taille, pente=3.0, n=C, ty=None):
    f = np.fft.rfft2(np.random.default_rng(graine).standard_normal((n, n)))
    fy = np.fft.fftfreq(n)[:, None] * (ty or taille)
    fx = np.fft.rfftfreq(n)[None, :] * taille
    f *= (1 + (2 * np.pi) ** 2 * (fx ** 2 + fy ** 2)) ** (-pente / 2)
    f[0, 0] = 0
    x = np.fft.irfft2(f, s=(n, n))
    return x / x.std()


def lisse(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def etendre(x, bas=1, haut=99):
    a, b = np.percentile(x, [bas, haut])
    return np.clip((x - a) / max(b - a, 1e-6), 0, 1)


def raccorder(x, marge=0.18):
    """Rend une image répétable : ses bords sont remplacés par son centre décalé."""
    n = x.shape[0]
    def poids(m):
        d = np.minimum(np.arange(m), np.arange(m)[::-1]) / m
        return lisse(d, 0.0, marge)
    p = np.minimum(poids(n)[:, None], poids(n)[None, :])
    if x.ndim == 3:
        p = p[..., None]
    return x * p + np.roll(x, (n // 2, n // 2), (0, 1)) * (1 - p)


def hauteur_de(normale):
    """Hauteur d'une surface à partir de ses normales : intégration par Fourier."""
    n = normale * 2 - 1
    z = np.clip(n[..., 2], 0.25, 1)
    p, q = -n[..., 0] / z, n[..., 1] / z
    fy = np.fft.fftfreq(p.shape[0])[:, None]
    fx = np.fft.fftfreq(p.shape[1])[None, :]
    d = fx ** 2 + fy ** 2
    d[0, 0] = 1
    h = np.fft.ifft2((-1j * fx * np.fft.fft2(p) - 1j * fy * np.fft.fft2(q)) / (2 * np.pi * d)).real
    return etendre(h, 0.2, 99.8)


def relief(h, force):
    """Normale d'une hauteur entre 0 et 1. force : hauteur totale en pixels."""
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * force
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * force
    l = np.sqrt(gx ** 2 + gy ** 2 + 1)
    return np.stack([-gx / l, gy / l, 1 / l], -1) * 0.5 + 0.5


def melanger_normales(a, b):
    n = np.stack([(a[..., 0] * 2 - 1) + (b[..., 0] * 2 - 1), (a[..., 1] * 2 - 1) + (b[..., 1] * 2 - 1),
                  (a[..., 2] * 2 - 1) * (b[..., 2] * 2 - 1)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True) * 0.5 + 0.5


def creux(h, force=1.0):
    """Ombre dans les creux, à deux échelles."""
    a = np.clip((flou(h, 5) - h) * 2.2, 0, 1)
    b = np.clip((flou(h, 24) - h) * 1.5, 0, 1)
    return np.clip(1 - force * (0.6 * a + 0.7 * b), 0.12, 1)


def teinter(c, cible, saturation=0.6, contraste=1.0):
    """Amène la couleur moyenne à la cible (linéaire), en gardant le détail."""
    l = lineaire(c)
    gris = (l @ np.array([0.2126, 0.7152, 0.0722]))[..., None]
    l = gris + (l - gris) * saturation
    moyenne = l.mean((0, 1))
    l = l / np.maximum(moyenne, 1e-4)
    l = np.maximum(l, 1e-4) ** contraste
    l /= l.mean((0, 1))
    return l * np.array(cible)


class Surface:
    def __init__(self, couleur, h, normale, rugosite, ombre=None):
        self.couleur = couleur            # linéaire
        self.h = np.clip(h, 0, 1)
        self.normale = normale
        self.rugosite = np.clip(rugosite, 0.04, 1)
        self.ombre = creux(self.h) if ombre is None else ombre


# --- Surfaces ---------------------------------------------------------------

def fabriquer(src):
    P = lambda *n: os.path.join(src, *n)
    surfaces = []

    # 0. Boue retournée des tranchées : la vraie boue du pack, sombre et grasse.
    n = lire_normale(P('unistorm', 'Mud_1_Bump.tif'))
    h = hauteur_de(n)
    c = teinter(lire(P('unistorm', 'Mud_1_D.tif')), (0.074, 0.056, 0.041), 0.7, 1.05)
    surfaces.append(Surface(c, h, n, 0.62 + 0.30 * h + 0.03 * bruit(1, 6)))

    # 1. Terre sèche et cailloux.
    n = raccorder(lire_normale(P('unistorm', 'RockyDirt_Bump.tif')))
    h = hauteur_de(n)
    c = teinter(raccorder(lire(P('unistorm', 'RockyDirt_Diffuse.tif'))), (0.128, 0.104, 0.078), 0.6, 1.1)
    surfaces.append(Surface(c, h, n, 0.80 + 0.14 * h))

    # 2. Sable humide de la côte, scanné.
    c = teinter(lire(P('altos', 'coast_sand_01_diff_2k.jpg')), (0.176, 0.148, 0.112), 0.62, 1.15)
    h = etendre(lire(P('altos', 'coast_sand_01_disp_2k.jpg'), mode='L'))
    arm = lire(P('altos', 'coast_sand_01_arm_2k.jpg'))
    surfaces.append(Surface(c, h, relief(flou(h, 0.8), 26), arm[..., 1], arm[..., 0]))

    # 3. Herbe morte, tassée dans la terre.
    c0 = raccorder(lire(P('unistorm', 'Forest_D.png')))
    n = raccorder(lire_normale(P('unistorm', 'Forest_Bump.png')))
    g = c0 @ np.array([0.3, 0.6, 0.1])
    h = etendre(0.6 * etendre(g) + 0.4 * hauteur_de(n))
    paille = teinter(np.repeat(g[..., None], 3, 2), (0.112, 0.094, 0.058), 0, 1.15)
    verte = teinter(c0, (0.066, 0.068, 0.036), 0.45, 1.1)
    t = lisse(bruit(31, 90), -0.4, 1.3)[..., None]
    surfaces.append(Surface(paille * (1 - t) + verte * t, h, n, 0.86 + 0.08 * h))

    # 4. Galets et gravier de la rive.
    c = teinter(lire(P('aeroport', 'gravel.tga')), (0.150, 0.146, 0.138), 0.5, 1.2)
    n = lire_normale(P('aeroport', 'gravel_NM.tga'))
    h = hauteur_de(n)
    surfaces.append(Surface(c, h, n, 0.55 + 0.25 * h))

    # 5. Béton coulé, coulures et trous.
    c1 = lire(P('pompage', 'T_Concrete_wall_basecolor.png'))
    n1 = lire_normale(P('pompage', 'T_Concrete_wall_normal.png'))
    c2 = lire(P('pompage', 'T_Concrete_basecolor.png'))
    n2 = lire_normale(P('pompage', 'T_Concrete_normal.png'))
    m = lire(P('pompage', 'T_Concrete_wall_ORM.png'))
    c = teinter(c1, (0.205, 0.196, 0.178), 0.5, 1.3) * (0.55 + 0.45 * teinter(c2, (1, 1, 1), 0.2, 1.7))
    coulure = lisse(bruit(51, 14, 2.6, ty=240), 0.7, 2.6)[..., None]
    c = c * (1 - 0.5 * coulure)
    n = melanger_normales(n1, n2)
    surfaces.append(Surface(c, hauteur_de(n1), n, 0.42 + 0.5 * m[..., 1]))

    # 6. Roche brute : falaise, tunnels.
    c = teinter(raccorder(lire(P('unistorm', 'Rock_1_D.jpg'))), (0.112, 0.106, 0.096), 0.6, 1.1)
    n = raccorder(lire_normale(P('unistorm', 'Rock_1_Bump.png')))
    h = hauteur_de(n)
    surfaces.append(Surface(c, h, n, 0.70 + 0.2 * h))

    # 7. Roche lisse, mouillée par la mer.
    c = teinter(raccorder(lire(P('unistorm', 'Rock_2_D.tif'))), (0.086, 0.086, 0.084), 0.5, 1.1)
    n = raccorder(lire_normale(P('unistorm', 'Rock_2_Bump.tif')))
    h = hauteur_de(n)
    surfaces.append(Surface(c, h, n, 0.56 + 0.25 * h))

    # 8. Brique ancienne.
    c = teinter(lire(P('pompage', 'T_brick_BaseColor.png')), (0.150, 0.098, 0.074), 0.62, 1.15)
    n = lire_normale(P('pompage', 'T_brick_Normal.png'))
    orm = lire(P('pompage', 'T_brick_ORM.png'))
    surfaces.append(Surface(c * (0.8 + 0.2 * etendre(bruit(81, 60))[..., None]), hauteur_de(n), n, orm[..., 1], orm[..., 0]))

    # 9. Enduit de chaux fendu, taché d'humidité.
    fissure = np.abs(bruit(91, 120, 2.3) + 0.35 * bruit(92, 30, 2.2))
    fissure = 1 - lisse(fissure, 0.0, 0.035)
    fissure *= lisse(bruit(93, 200), 0.1, 0.9)
    grain = bruit(94, 3, 2.0)
    vague = bruit(95, 90)
    h = etendre(0.55 + 0.08 * vague + 0.025 * grain - 0.5 * fissure, 0.1, 99.9)
    tache = lisse(bruit(96, 160, ty=260) + 0.3 * bruit(97, 20), 0.3, 1.8)
    c = np.array([0.36, 0.335, 0.285]) * (1 + 0.05 * grain + 0.08 * vague)[..., None]
    c = c * (1 - tache[..., None] * np.array([0.45, 0.52, 0.62])) * (1 - 0.75 * fissure[..., None])
    surfaces.append(Surface(c, h, relief(h, 9), 0.86 + 0.04 * grain - 0.2 * tache))

    # 10. Pierre de taille du fort : la roche, taillée en blocs irréguliers et jointoyée.
    roche = raccorder(lire(P('unistorm', 'Rock_2_D.tif')))
    rn = raccorder(lire_normale(P('unistorm', 'Rock_2_Bump.tif')))
    r = np.random.default_rng(101)
    y0 = [0, 150, 292, 430, 590, 730, 872, C]
    cc = np.zeros((C, C, 3)); nn = np.zeros((C, C, 3)); bord = np.zeros((C, C)); ton = np.ones((C, C))
    for i in range(len(y0) - 1):
        a, b = y0[i], y0[i + 1]
        x, coupes = r.integers(0, 120), []
        while x < C - 90:
            coupes.append(x); x += r.integers(170, 330)
        coupes = coupes or [0]
        for k, g0 in enumerate(coupes):
            d0 = coupes[(k + 1) % len(coupes)] + (C if k == len(coupes) - 1 else 0)
            xs = np.arange(g0, d0) % C
            dy, dx = r.integers(0, C, 2)
            ys = np.arange(a, b)
            cc[np.ix_(ys, xs)] = roche[np.ix_((ys + dy) % C, (xs + dx) % C)]
            nn[np.ix_(ys, xs)] = rn[np.ix_((ys + dy) % C, (xs + dx) % C)]
            e = np.minimum(np.minimum(np.arange(len(xs)), np.arange(len(xs))[::-1])[None, :],
                           np.minimum(np.arange(b - a), np.arange(b - a)[::-1])[:, None]).astype(float)
            bord[np.ix_(ys, xs)] = e
            ton[np.ix_(ys, xs)] = r.uniform(0.78, 1.22)
    bord = bord + 3.5 * bruit(102, 18) + 1.5 * bruit(103, 5)
    joint = 1 - lisse(bord, 5, 13)
    bombe = lisse(bord, 4, 34)
    h = etendre(0.25 * hauteur_de(nn) + 0.75 * bombe - 0.3 * joint, 0.1, 99.9)
    c = teinter(cc, (0.215, 0.194, 0.158), 0.45, 1.05) * ton[..., None]
    mortier = np.array([0.155, 0.140, 0.115]) * (1 + 0.15 * bruit(104, 4))[..., None]
    c = c * (1 - joint[..., None]) + mortier * joint[..., None]
    surfaces.append(Surface(c, h, melanger_normales(relief(flou(0.75 * bombe, 1.2), 22), nn), 0.78 + 0.12 * h))

    # 11. Tôle ondulée rouillée : ondes verticales de 7,6 cm.
    x = np.arange(C) / C
    onde = 0.5 + 0.5 * np.cos(2 * np.pi * x * 26)[None, :]
    h = np.broadcast_to(onde, (C, C)) * 0.9 + 0.05 * bruit(111, 60) * 0.3
    rouille = lire(P('pompage', 'T_pipe_elements_rusty_2_Basecolor.png'))[:, :, :]
    rouille = raccorder(rouille[100:780, 60:740])
    rouille = np.asarray(Image.fromarray((rouille * 255).astype(np.uint8)).resize((C, C), Image.LANCZOS), dtype=np.float32) / 255
    c = teinter(rouille, (0.118, 0.080, 0.058), 0.75, 1.0)
    zinc = lisse(bruit(112, 40, ty=90) + 0.3 * bruit(113, 8), 0.35, 0.95)
    c = c * (1 - 0.75 * zinc[..., None]) + np.array([0.20, 0.205, 0.205]) * (1 + 0.1 * bruit(114, 12))[..., None] * 0.75 * zinc[..., None]
    c *= (0.72 + 0.28 * h)[..., None]
    surfaces.append(Surface(c, h, melanger_normales(relief(np.broadcast_to(onde, (C, C)), 10.5), relief(etendre(bruit(115, 5)), 2.2)),
                            0.78 - 0.32 * zinc, np.clip(0.55 + 0.45 * h, 0, 1)))

    # 12. Planches brutes, posées à l'horizontale, grises de pluie.
    surfaces.append(planches(P, 121, 8, (0.112, 0.092, 0.070), 0.55))

    # 13. Carrelage d'hôpital : carreaux blancs sales, éclats et joints noirs.
    t = 8
    pas = C // t
    yy, xx = np.mgrid[0:C, 0:C]
    e = np.minimum(np.minimum(xx % pas, pas - 1 - xx % pas), np.minimum(yy % pas, pas - 1 - yy % pas)).astype(float)
    joint = 1 - lisse(e + 0.6 * bruit(131, 4), 1.2, 3.6)
    r = np.random.default_rng(132)
    ton = np.kron(r.uniform(0.86, 1.05, (t, t)), np.ones((pas, pas)))
    casse = np.kron((r.random((t, t)) < 0.17).astype(float), np.ones((pas, pas))) * lisse(bruit(133, 34), -0.2, 0.25)
    sale = lisse(bruit(134, 130) + 0.35 * bruit(135, 22), -0.3, 1.9)
    c = np.array([0.42, 0.42, 0.385]) * ton[..., None]
    c = c * (1 - sale[..., None] * np.array([0.55, 0.62, 0.72]))
    c = c * (1 - casse[..., None]) + np.array([0.13, 0.105, 0.085]) * casse[..., None]
    c = c * (1 - 0.88 * joint[..., None])
    h = np.clip(0.9 - 0.6 * joint - 0.55 * casse + 0.03 * bruit(136, 8) * casse, 0, 1)
    surfaces.append(Surface(c, h, relief(flou(h, 0.9), 7), 0.24 + 0.40 * sale + 0.6 * casse + 0.4 * joint))

    # 14. Vieux plancher d'intérieur.
    surfaces.append(planches(P, 141, 10, (0.098, 0.068, 0.045), 0.42))

    # 15. Métal peint, écaillé jusqu'à la rouille : portes blindées, canons, épaves.
    ecaille = lisse(bruit(151, 46, 2.4) + 0.45 * bruit(152, 9, 2.2), 0.55, 0.75)
    halo = lisse(bruit(151, 46, 2.4) + 0.45 * bruit(152, 9, 2.2), 0.2, 0.75)
    peinture = np.array([0.070, 0.082, 0.078]) * (1 + 0.10 * bruit(153, 70) + 0.03 * bruit(154, 3))[..., None]
    rouge = teinter(rouille, (0.135, 0.062, 0.034), 0.9, 1.1)
    c = peinture * (1 - 0.55 * halo[..., None]) + rouge * 0.35 * halo[..., None]
    c = c * (1 - ecaille[..., None]) + rouge * ecaille[..., None]
    h = etendre(1 - 0.7 * ecaille + 0.06 * bruit(155, 5) * ecaille + 0.04 * bruit(156, 60), 0.1, 99.9)
    surfaces.append(Surface(c, h, relief(flou(h, 0.8), 6), 0.46 + 0.42 * ecaille + 0.12 * halo))
    surfaces += petites_surfaces(P, rouille)
    return surfaces


def cases(n, graine, ecart=0.42, etire=1.0):
    """Cellules périodiques : distance au plus proche centre, au bord, et numéro de la cellule."""
    r = np.random.default_rng(graine)
    ox, oy = r.uniform(-ecart, ecart, (2, n, n))
    y, x = np.mgrid[0:C, 0:C] / C * n
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    d1 = np.full((C, C), 9.0); d2 = np.full((C, C), 9.0); numero = np.zeros((C, C), int)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            jx, jy = (ix + dx) % n, (iy + dy) % n
            d = np.hypot((ix + dx + 0.5 + ox[jy, jx] - x) * etire, iy + dy + 0.5 + oy[jy, jx] - y)
            proche = d < d1
            d2 = np.where(proche, d1, np.minimum(d2, d))
            numero = np.where(proche, jy * n + jx, numero)
            d1 = np.where(proche, d, d1)
    return d1, d2 - d1, numero


def tisser(pas, graine, irregulier=2.0):
    """Hauteur d'une toile : fils croisés, un dessus, un dessous."""
    y, x = np.mgrid[0:C, 0:C].astype(float)
    x = x + irregulier * bruit(graine, 60)
    y = y + irregulier * bruit(graine + 1, 60)
    chaine, trame = np.abs(np.sin(np.pi * x / pas)), np.abs(np.sin(np.pi * y / pas))
    dessus = (np.floor(x / pas) + np.floor(y / pas)) % 2 < 1
    return np.where(dessus, 0.55 + 0.45 * chaine ** 0.7, 0.55 * trame ** 0.7 + 0.12) * np.where(dessus, trame * 0.3 + 0.7, chaine * 0.3 + 0.7)


def petites_surfaces(P, rouille):
    s = []
    y, x = np.mgrid[0:C, 0:C].astype(float)
    bois = lire(P('pompage', 'T_wood_BaseColor.png'), 2048)
    bn = lire_normale(P('pompage', 'T_wood_Normal.png'), 2048)

    # 16. Rondin écorcé, fendu par le soleil. Le fil suit u.
    b = bois[:C, :C]
    fibre = etendre(flou(b @ np.array([0.3, 0.6, 0.1]), 0.8))
    fente = lisse(bruit(161, 260, 2.3, ty=7), 1.0, 2.3)
    noeud = lisse(cases(4, 162, 0.35)[0], 0.16, 0.05)
    h = etendre(0.35 * fibre + 0.25 * bruit(163, 300, ty=26) * 0.3 - 0.75 * fente - 0.3 * noeud, 0.2, 99.8)
    c = teinter(b, (0.104, 0.082, 0.060), 0.4, 1.2) * (1 - 0.85 * fente)[..., None] * (1 - 0.6 * noeud)[..., None]
    c *= (1 + 0.16 * bruit(164, 200, ty=40))[..., None]
    s.append(Surface(c, h, melanger_normales(relief(flou(h, 0.8), 10), bn[:C, :C]), 0.76 + 0.12 * fibre))

    # 17. Bois de bout : quatre coupes de tronc, une par quart.
    c = np.zeros((C, C, 3)); h = np.zeros((C, C)); m = C // 2
    r = np.random.default_rng(171)
    for i in range(4):
        gy, gx = np.mgrid[0:m, 0:m] - m / 2 + 0.5
        gx, gy = gx + r.uniform(-30, 30), gy + r.uniform(-30, 30)
        d = np.hypot(gx, gy) + 9 * bruit(172 + i, 60)[:m, :m]
        a = np.arctan2(gy, gx)
        cerne = 0.5 + 0.5 * np.sin(d / 3.4 + 1.2 * np.sin(d / 23))
        rayon = np.zeros((m, m))
        for k in range(r.integers(4, 8)):
            e = np.angle(np.exp(1j * (a - r.uniform(-np.pi, np.pi) - 0.0012 * d)))
            rayon = np.maximum(rayon, lisse(np.abs(e) * d, 5.5, 1.0) * lisse(d, r.uniform(10, 90), 130))
        scie = 0.5 + 0.5 * np.sin((gx * 0.8 + gy * 0.6) / 2.1)
        case = np.array([0.150, 0.112, 0.074]) * (0.62 + 0.38 * cerne + 0.1 * scie)[..., None] * (1 - 0.88 * rayon)[..., None] * (1 - 0.45 * lisse(d, 150, 250))[..., None]
        place = np.s_[i // 2 * m:i // 2 * m + m, i % 2 * m:i % 2 * m + m]
        c[place] = case
        h[place] = np.clip(0.6 + 0.15 * cerne + 0.08 * scie - 0.6 * rayon, 0, 1)
    s.append(Surface(c, h, relief(flou(h, 0.8), 7), 0.86 + 0 * h))

    # 18. Toile de jute des sacs, tachée de terre.
    h = tisser(8, 181)
    boue = lisse(bruit(183, 170) + 0.4 * bruit(184, 30), -0.2, 1.6)
    c = np.array([0.168, 0.134, 0.086]) * (0.55 + 0.6 * h)[..., None] * (1 + 0.10 * bruit(185, 12))[..., None]
    c = c * (1 - 0.65 * boue[..., None]) + np.array([0.060, 0.046, 0.033]) * 0.65 * boue[..., None]
    s.append(Surface(c, h, relief(h, 2.6), 0.93 + 0 * h))

    # 19. Toile de tente et bâches : la vraie toile du pack, délavée.
    t = raccorder(np.asarray(Image.open(P('tissus', 'T_FabricPack03_AlbedoTransparency.png')).convert('RGB').crop((250, 250, 2250, 2250)).resize((C, C), Image.LANCZOS), dtype=np.float32) / 255)
    tn = Image.open(P('tissus', 'T_FabricPack03_Normal.png')).convert('RGB').crop((250, 250, 2250, 2250)).resize((C, C), Image.LANCZOS)
    tn = raccorder(np.asarray(tn, dtype=np.float32) / 255)
    tn = tn - tn.mean((0, 1)) + np.array([0.5, 0.5, 1.0])
    trame = tisser(4, 191, 1.0)
    c = teinter(t, (0.205, 0.186, 0.142), 0.35, 0.85) * (0.8 + 0.25 * trame)[..., None]
    aureole = lisse(bruit(192, 190), 0.2, 1.7)
    c *= (1 - 0.4 * aureole)[..., None]
    s.append(Surface(c, etendre(0.7 * hauteur_de(tn) + 0.3 * trame), melanger_normales(tn, relief(trame, 0.9)), 0.90 - 0.1 * aureole))

    # 20. Acier brut, noirci et rayé.
    a1, a2 = lire(P('pompage', 'T_MetalBlack_1_basecolor.png')), lire(P('pompage', 'T_MetalBlack_2_basecolor.png'))
    raye = etendre(a2.mean(-1)) * lisse(bruit(201, 90), -0.5, 1.4)
    oxyde = lisse(bruit(202, 70) + 0.4 * bruit(203, 10), 0.7, 1.7)
    c = teinter(a1, (0.20, 0.196, 0.190), 0.2, 1.1) * (0.8 + 0.9 * raye)[..., None]
    c = c * (1 - 0.8 * oxyde[..., None]) + np.array([0.095, 0.045, 0.026]) * 0.8 * oxyde[..., None]
    h = np.clip(0.6 - 0.2 * raye + 0.1 * oxyde * bruit(204, 4), 0, 1)
    s.append(Surface(c, h, relief(flou(h, 0.8), 3), np.clip(0.40 - 0.10 * raye + 0.42 * oxyde + 0.05 * bruit(205, 40), 0.2, 0.95), 1 - 0.2 * oxyde))

    # 21. Moitié haute : corde torsadée ; moitié basse : osier tressé.
    u, v = x / C, y / C
    toron = np.abs(np.sin(np.pi * (u * 16 + v * 4)))
    brin = 0.5 + 0.5 * np.sin(2 * np.pi * (u * 64 - v * 60) + 0.8 * bruit(211, 30))
    corde = 0.75 * toron ** 0.6 + 0.2 * brin
    lx, ly = 64, 32
    sens = np.where((np.floor(x / lx) + np.floor(y / ly)) % 2 < 1, 1.0, -1.0)
    osier = (0.55 + 0.4 * sens * np.cos(np.pi * (x % lx - lx / 2) / lx)) * np.abs(np.sin(np.pi * y / ly)) ** 0.6
    haut = y < C / 2
    h = np.where(haut, corde, osier)
    c = np.where(haut[..., None], np.array([0.150, 0.118, 0.078]), np.array([0.130, 0.088, 0.050])) * (0.35 + 0.75 * h)[..., None]
    s.append(Surface(c * (1 + 0.12 * bruit(212, 40))[..., None], h, relief(flou(h, 0.8), 9), 0.88 + 0 * h))

    # 22. Tuiles canal de terre cuite, moussues et ébréchées.
    nx, ny = 10, 7
    r = np.random.default_rng(221)
    rang = np.floor(y / C * ny).astype(int)
    fy = y / C * ny - rang
    gx = x / C * nx
    col = np.floor(gx).astype(int) % nx
    fx = gx - np.floor(gx)
    casse = r.random((ny, nx)) < 0.12
    longueur = np.where(casse, r.uniform(0.45, 0.85, (ny, nx)), 1.0)[rang, col]
    canal = np.sin(np.pi * np.clip((fx - 0.08) / 0.84, 0, 1)) ** 0.7
    bout = lisse(fy + 0.03 * bruit(222, 16), longueur - 0.02, longueur - 0.05)
    h = etendre(canal * (0.45 + 0.55 * fy) * bout + 0.15 * (1 - canal), 0.1, 99.9)
    ton = r.uniform(0.6, 1.25, (ny, nx))[rang, col]
    c = np.array([0.205, 0.092, 0.052]) * (ton * (0.45 + 0.6 * canal) * (0.6 + 0.4 * bout))[..., None] * (1 + 0.12 * bruit(223, 6))[..., None]
    mousse = lisse(bruit(224, 60) + 0.5 * bruit(225, 9) + 0.8 * (1 - canal), 0.6, 1.8)[..., None]
    c = c * (1 - 0.7 * mousse) + np.array([0.052, 0.056, 0.030]) * 0.7 * mousse
    s.append(Surface(c, h, relief(flou(h, 1.0), 26), 0.86 + 0.06 * mousse[..., 0]))

    # 23. Pavés du village, usés et boueux.
    roche = raccorder(lire(P('unistorm', 'Rock_2_D.tif')))
    rh = hauteur_de(raccorder(lire_normale(P('unistorm', 'Rock_2_Bump.tif'))))
    d, bord, numero = cases(9, 231, 0.26)
    bord = bord + 0.03 * bruit(232, 14)
    r = np.random.default_rng(233)
    ton = r.uniform(0.65, 1.3, 81)[numero]
    dome = lisse(bord, 0.02, 0.45)
    joint = lisse(bord, 0.12, 0.03)
    h = etendre(0.8 * dome + 0.2 * rh - 0.3 * joint, 0.1, 99.9)
    c = teinter(roche, (0.138, 0.128, 0.110), 0.35, 0.95) * ton[..., None]
    c = c * (1 - joint[..., None]) + np.array([0.058, 0.046, 0.034]) * joint[..., None]
    s.append(Surface(c, h, relief(flou(h, 0.9), 30), 0.80 - 0.22 * dome))

    # 24. Fer rongé par la rouille.
    c = teinter(rouille, (0.112, 0.052, 0.029), 0.8, 1.15) * (1 + 0.10 * bruit(241, 5))[..., None]
    sombre = lisse(bruit(242, 60) + 0.4 * bruit(243, 9), 0.2, 1.6)
    c = c * (1 - 0.6 * sombre[..., None])
    h = etendre(0.5 + 0.12 * bruit(244, 4) + 0.12 * bruit(245, 18) - 0.2 * sombre, 0.2, 99.8)
    s.append(Surface(c, h, relief(h, 6), 0.88 - 0.12 * sombre))

    # 25. Coque de navire : tôles qui se chevauchent, rivets et coulures de rouille.
    ph, pw = C // 3, C // 2
    rang = np.minimum(np.floor(y / ph), 2)
    fy = y - rang * ph
    dx = (x + np.where(rang % 2 < 1, 0, pw // 2)) % pw
    marche = 0.75 - 0.35 * fy / ph + 0.12 * lisse(dx, 40, 30)
    ligne = np.zeros((C, C))
    for axe, lib, centre in ((fy, x, 16), (dx, y, 17)):
        q = (lib % 34) - 17
        ligne = np.maximum(ligne, np.sqrt(np.clip(1 - (q ** 2 + (axe - centre) ** 2) / 49.0, 0, 1)))
    h = etendre(marche + 0.3 * ligne + 0.02 * bruit(251, 60) + 0.015 * bruit(252, 5), 0.05, 99.95)
    coule = lisse(bruit(253, 11, 2.6, ty=200) + 0.6 * bruit(254, 80), 0.1, 1.5)
    noir = np.array([0.036, 0.036, 0.038]) * (1 + 0.15 * bruit(255, 50))[..., None]
    c = noir * (1 - coule[..., None]) + teinter(rouille, (0.125, 0.056, 0.030), 0.85, 1.1) * coule[..., None]
    sel = lisse(bruit(256, 40, ty=120), 1.0, 2.4)[..., None] * 0.35
    c = c * (1 - sel) + np.array([0.21, 0.20, 0.185]) * sel
    s.append(Surface(c, h, relief(flou(h, 0.9), 13), 0.56 + 0.34 * coule))

    # 26. Bois brûlé, craquelé en écailles.
    d, bord, numero = cases(20, 261, 0.36, 0.45)
    ecaille = lisse(bord + 0.05 * bruit(262, 8), 0.03, 0.4)
    h = etendre(ecaille + 0.08 * bruit(263, 90, ty=6), 0.1, 99.9)
    cendre = lisse(bruit(264, 26), 0.8, 2.2) * lisse(bord, 0.05, 0.3)
    c = np.array([0.017, 0.015, 0.014]) * (0.5 + 0.9 * ecaille)[..., None] * (1 - cendre[..., None]) + np.array([0.12, 0.115, 0.11]) * cendre[..., None]
    s.append(Surface(c, h, relief(flou(h, 0.9), 13), 0.62 + 0.3 * cendre))

    # 27. Galets roulés par la mer, dans le sable mouillé.
    grand, bg, ng = cases(11, 271, 0.40)
    petit, bp, np_ = cases(27, 272, 0.40)
    r = np.random.default_rng(273)
    prendre = r.random(121)[ng] < 0.72
    dg = lisse(bg, 0.02, 0.55) * prendre
    dp = lisse(bp, 0.04, 0.55) * 0.42
    h = etendre(np.maximum(dg, dp) + 0.02 * bruit(274, 3), 0.1, 99.9)
    gris = r.uniform(0.45, 1.5, (121, 1)) * np.array([[0.112, 0.108, 0.100]]) * (1 + r.uniform(-0.12, 0.12, (121, 3)))
    gris2 = r.uniform(0.45, 1.6, (729, 1)) * np.array([[0.110, 0.102, 0.090]]) * (1 + r.uniform(-0.12, 0.12, (729, 3)))
    c = np.where((dg > dp)[..., None], gris[ng], gris2[np_]) * (0.35 + 0.75 * lisse(h, 0.05, 0.5))[..., None] * (0.9 + 0.2 * roche.mean(-1))[..., None]
    s.append(Surface(c, h, relief(flou(h, 0.9), 24), 0.48 + 0.2 * (1 - h)))

    # 28. Boue détrempée, piétinée : des flaques luisent dans les creux.
    n = raccorder(lire_normale(P('unistorm', 'Mud_2_Bump.tif')))
    hb = hauteur_de(n)
    pas = lisse(bruit(281, 44) + 0.5 * bruit(282, 14), -1.0, 1.4)
    h = etendre(0.5 * hb + 0.6 * pas, 0.2, 99.8)
    c = teinter(raccorder(lire(P('unistorm', 'Mud_2_D.tif'))), (0.054, 0.041, 0.030), 0.6, 1.1) * (0.6 + 0.6 * h)[..., None]
    eau = lisse(h, 0.42, 0.24)
    s.append(Surface(c * (1 - 0.35 * eau)[..., None], np.maximum(h, 0.3), melanger_normales(relief(flou(np.maximum(h, 0.3), 1.0), 20), n * (1 - eau[..., None]) + np.array([0.5, 0.5, 1.0]) * eau[..., None]), 0.62 - 0.52 * eau))

    # 29. Peinture écaillée, grise : la teinte vient de la pièce.
    f = bruit(291, 40, 2.4) + 0.5 * bruit(292, 8, 2.2)
    ecaille, halo = lisse(f, 1.05, 1.2), lisse(f, 0.5, 1.2)
    c = np.array([0.42, 0.42, 0.42]) * (1 + 0.05 * bruit(293, 60) + 0.02 * bruit(294, 3))[..., None] * (1 - 0.45 * halo[..., None])
    c = c * (1 - ecaille[..., None]) + teinter(rouille, (0.11, 0.060, 0.038), 0.8, 1.1) * ecaille[..., None]
    h = etendre(1 - 0.7 * ecaille + 0.06 * bruit(295, 5) * ecaille, 0.1, 99.9)
    s.append(Surface(c, h, relief(flou(h, 0.8), 5), 0.40 + 0.46 * ecaille + 0.15 * halo))

    # 30. Dalles de pierre usées par les pas.
    t = 3
    pas = C / t
    gy, gx = np.floor(y / pas), np.floor((x + np.where(np.floor(y / pas) % 2 < 1, 0, pas / 2)) / pas) % t
    ex, ey = (x + np.where(gy % 2 < 1, 0, pas / 2)) % pas, y % pas
    e = np.minimum(np.minimum(ex, pas - ex), np.minimum(ey, pas - ey)) + 2.5 * bruit(301, 26) + 1.2 * bruit(302, 6)
    joint = lisse(e, 9, 3)
    r = np.random.default_rng(303)
    ton = r.uniform(0.75, 1.2, (t, t))[gy.astype(int), gx.astype(int)]
    lisse_h = lisse(e, 2, 40)
    h = etendre(0.7 * lisse_h + 0.2 * rh - 0.35 * joint, 0.1, 99.9)
    c = teinter(np.roll(roche, 300, 1), (0.158, 0.146, 0.124), 0.3, 0.8) * ton[..., None]
    c = c * (1 - joint[..., None]) + np.array([0.048, 0.040, 0.030]) * joint[..., None]
    c *= (1 - 0.35 * lisse(bruit(304, 120), 0, 1.8))[..., None]
    s.append(Surface(c, h, melanger_normales(relief(flou(h, 0.9), 12), relief(rh, 5)), 0.74 - 0.16 * lisse_h))

    # 31. Linge d'hôpital : drap froissé, taché de sang séché et de boue.
    trame = tisser(4, 311, 1.0)
    pli = np.abs(bruit(312, 90, 2.6)) ** 0.7
    h = etendre(0.8 * pli + 0.12 * trame, 0.2, 99.8)
    c = np.array([0.36, 0.345, 0.305]) * (0.82 + 0.16 * trame)[..., None] * (1 + 0.05 * bruit(313, 40))[..., None]
    f = bruit(314, 110, 2.8) + 0.25 * bruit(315, 14)
    sang, bord = lisse(f, 0.95, 1.25), lisse(f, 0.75, 1.0) * lisse(f, 1.35, 1.1)
    c = c * (1 - 0.9 * sang[..., None]) + np.array([0.075, 0.011, 0.007]) * 0.9 * sang[..., None]
    c *= (1 - 0.55 * bord[..., None] * np.array([0.6, 1.0, 1.0]))
    terre = lisse(bruit(316, 130), 0.5, 1.9)[..., None]
    c = c * (1 - 0.5 * terre) + np.array([0.10, 0.078, 0.052]) * 0.5 * terre
    s.append(Surface(c, h, melanger_normales(relief(flou(h, 1.2), 13), relief(trame, 0.8)), 0.92 - 0.2 * sang))
    return s


def planches(P, graine, nombre, cible, usure):
    """Planches horizontales prises dans une vraie texture de bois, chacune à un autre endroit."""
    bois = lire(P('pompage', 'T_wood_BaseColor.png'), 2048)
    bn = lire_normale(P('pompage', 'T_wood_Normal.png'), 2048)
    r = np.random.default_rng(graine)
    c = np.zeros((C, C, 3)); n = np.zeros((C, C, 3)); bord = np.zeros((C, C)); ton = np.ones((C, C)); fil = np.zeros((C, C))
    limites = np.linspace(0, C, nombre + 1).astype(int)
    for i in range(nombre):
        a, b = limites[i], limites[i + 1]
        dy, dx = r.integers(0, 2048, 2)
        ys, xs = np.arange(a, b), np.arange(C)
        sens = 1 if r.random() < 0.5 else -1
        c[a:b] = bois[np.ix_((ys + dy) % 2048, (sens * xs * 2 + dx) % 2048)]
        n[a:b] = bn[np.ix_((ys + dy) % 2048, (sens * xs * 2 + dx) % 2048)]
        e = np.minimum(ys - a, b - 1 - ys)[:, None].astype(float) + 1.2 * bruit(graine + 3 + i, 50)[a:b]
        joint = r.integers(100, C - 100)
        e = np.minimum(e, np.abs(xs - joint)[None, :] + 0.5)
        bord[a:b] = e
        ton[a:b] = r.uniform(0.72, 1.24)
        ton[a:b, joint:] *= r.uniform(0.85, 1.12)
        for x in (joint - 22, joint + 22):
            for y in (a + (b - a) // 4, b - (b - a) // 4):
                d = np.hypot(np.arange(C)[None, :] - x, np.arange(C)[:, None] - y)
                fil = np.maximum(fil, 1 - lisse(d, 3.2, 5.2))
    gris = c @ np.array([0.3, 0.6, 0.1])
    fibre = etendre(flou(gris, 0.7))
    fente = lisse(bruit(graine + 90, 220, 2.3, ty=5), 1.5, 2.4)
    joint = 1 - lisse(bord, 1.5, 5.5)
    h = etendre(0.30 * fibre + 0.70 * lisse(bord, 1, 14) - 0.55 * fente - 0.2 * fil, 0.1, 99.9)
    couleur = teinter(c, cible, 0.5, 1.25) * ton[..., None]
    pluie = lisse(bruit(graine + 91, 140, ty=60), -0.6, 1.5)[..., None] * usure
    moyen = couleur.mean(-1, keepdims=True)
    couleur = couleur * (1 - pluie) + moyen * np.array([1.05, 1.02, 0.97]) * pluie
    couleur *= (1 - 0.9 * np.maximum(joint, fente * 0.8))[..., None]
    couleur = couleur * (1 - fil[..., None]) + np.array([0.05, 0.030, 0.022]) * fil[..., None]
    normale = melanger_normales(relief(flou(h, 0.8), 9), n)
    return Surface(couleur, h, normale, 0.70 + 0.16 * fibre)


def main():
    src = sys.argv[1]
    dst = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', '_Projet', 'Modeles', 'Maps', 'Textures')
    couleur = np.zeros((8 * C, 4 * C, 4), np.uint8)
    donnees = np.zeros((8 * C, 4 * C, 4), np.uint8)
    for i, s in enumerate(fabriquer(src)):
        y, x = i // 4 * C, i % 4 * C
        octets = lambda v: np.clip(v * 255 + 0.5, 0, 255).astype(np.uint8)
        couleur[y:y + C, x:x + C, :3] = octets(ecran(s.couleur))
        couleur[y:y + C, x:x + C, 3] = octets(s.h)
        donnees[y:y + C, x:x + C, :2] = octets(s.normale[..., :2])
        donnees[y:y + C, x:x + C, 2] = octets(s.ombre)
        donnees[y:y + C, x:x + C, 3] = octets(s.rugosite)
        print(i, 'couleur', np.round(s.couleur.mean((0, 1)), 3), 'rugosité', round(float(s.rugosite.mean()), 2))
    os.makedirs(dst, exist_ok=True)
    Image.fromarray(couleur, 'RGBA').save(os.path.join(dst, 'Surfaces_Couleur.png'), optimize=False, compress_level=6)
    Image.fromarray(donnees, 'RGBA').save(os.path.join(dst, 'Surfaces_Relief.png'), optimize=False, compress_level=6)


if __name__ == '__main__':
    main()
