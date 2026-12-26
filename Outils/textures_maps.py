"""Peint les textures du décor des maps, sans aucune image de départ.

Usage : python Outils/textures_maps.py [dossier de sortie]
Par défaut : Assets/_Projet/Modeles/Maps/Textures. Toujours le même résultat pour une même version du script.
Demande numpy et Pillow. Lancer ensuite Tools/Projet/Générer les pièces de map dans Unity.

Cinq ensembles :
- MapDecor : un seul atlas de 4 x 4 m (512 pixels par mètre) pour le bois, la toile, les sacs et le métal,
  donc un seul matériau. Les bandes se répètent horizontalement. RVB : couleur, A : lissage.
- MapDecor_Grain : fibres très fines, répétées tous les 25 cm sur l'atlas, pour rester net de près.
- MapTerre : la terre, qui se répète tous les 2 m, avec une variation à grande échelle.
- MapLueur : en haut, le verre d'une lanterne allumée ; en bas, des braises.
- MapFlamme : quatre langues de feu, pour les braseros. A : opacité.
La disposition de l'atlas est reprise dans Assets/_Projet/Editor/Maps/Atlas.cs.
"""
import os
import sys

import numpy as np
from PIL import Image

LARGEUR = 2048


def bruit(h, w, graine, ly, lx, pente=3.0):
    """Bruit périodique : du bruit blanc filtré. ly et lx : taille des formes, en pixels."""
    f = np.fft.rfft2(np.random.default_rng(graine).standard_normal((h, w)))
    fy = np.fft.fftfreq(h)[:, None] * ly
    fx = np.fft.rfftfreq(w)[None, :] * lx
    f *= (1.0 + (2 * np.pi) ** 2 * (fy ** 2 + fx ** 2)) ** (-pente / 2)
    f[0, 0] = 0
    n = np.fft.irfft2(f, s=(h, w))
    return n / n.std()


def lisse(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def melange(a, b, t):
    return a + (b - a) * t[..., None]


def couleur(r, v, b):
    return np.array([r, v, b], dtype=float) / 255.0


def bords(h, w):
    """Distance en pixels aux bords haut et bas."""
    y = np.arange(h)[:, None] + 0.5
    return np.broadcast_to(np.minimum(y, h - y), (h, w))


class Bande:
    """Morceau d'atlas : couleur, relief en millimètres et lissage."""

    def __init__(self, h, w):
        self.rvb = np.zeros((h, w, 3))
        self.relief = np.zeros((h, w))
        self.lissage = np.full((h, w), 0.15)


def planche(graine, teinte, usure):
    h, w = 128, LARGEUR
    b = Bande(h, w)
    onde = bruit(h, w, graine, 40, 420) * 9 + bruit(h, w, graine + 1, 12, 150) * 2.0
    y = np.arange(h)[:, None] + onde
    x = np.arange(w)[None, :]

    # Nœuds : les cernes s'écartent autour.
    alea = np.random.default_rng(graine + 2)
    noeuds = np.zeros((h, w))
    for _ in range(alea.integers(3, 6)):
        cx, cy, r = alea.uniform(0, w), alea.uniform(28, h - 28), alea.uniform(5, 10)
        dx = (x - cx + w / 2) % w - w / 2
        d = np.sqrt((dx / 2.0) ** 2 + (np.arange(h)[:, None] - cy) ** 2)
        y = y + np.sign(np.arange(h)[:, None] - cy) * r * 1.6 * np.exp(-(d / (r * 2.6)) ** 2)
        noeuds = np.maximum(noeuds, lisse(d, r * 1.15, r * 0.55))

    cernes = 0.5 + 0.5 * np.sin(y * 2 * np.pi / alea.uniform(9, 14) + bruit(h, w, graine + 3, 30, 600))
    fil = bruit(h, w, graine + 4, 1.1, 130, 2.2)
    fentes = lisse(bruit(h, w, graine + 5, 1.6, 170, 2.6), 2.0, 2.9)
    grisaille = lisse(bruit(h, w, graine + 6, 60, 260), -0.8, 1.6) * usure
    taches = bruit(h, w, graine + 7, 34, 90)

    clair, sombre = teinte
    rvb = melange(sombre, clair, np.clip(0.52 + 0.20 * fil + 0.22 * (cernes - 0.5), 0, 1))
    rvb = melange(rvb, couleur(112, 107, 98), grisaille * 0.55)
    rvb = rvb * (1 + 0.07 * taches)[..., None]
    rvb = melange(rvb, sombre * 0.45, np.clip(noeuds * 0.75 + fentes * 0.85, 0, 1))

    d = bords(h, w) + bruit(h, w, graine + 8, 4, 30) * 0.8
    b.rvb = rvb * (0.42 + 0.58 * lisse(d, 0, 7))[..., None]
    b.relief = 0.28 * fil + 0.35 * cernes - 2.2 * fentes - 0.5 * noeuds - 2.5 * (1 - lisse(d, 0, 6))
    b.lissage = np.clip(0.17 + 0.03 * fil - 0.1 * fentes, 0.03, 0.4)
    return b


def rondin(graine, ecorce):
    """Tronc : périodique dans les deux sens, car il fait le tour."""
    h, w = 256, LARGEUR
    b = Bande(h, w)
    sillons = np.abs(bruit(h, w, graine, 7, 95, 2.6))
    plaques = bruit(h, w, graine + 1, 16, 60)
    fil = bruit(h, w, graine + 2, 1.2, 90, 2.0)
    creux = lisse(sillons, 0.42, 0.0)
    nu = lisse(bruit(h, w, graine + 3, 46, 330), ecorce, ecorce + 0.35)  # écorce arrachée
    mousse = lisse(bruit(h, w, graine + 4, 50, 160), 0.9, 2.2)

    peau = melange(couleur(52, 42, 33), couleur(98, 82, 66), np.clip(0.5 + 0.22 * plaques + 0.12 * fil, 0, 1))
    peau = melange(peau, couleur(24, 19, 15), creux * 0.85)
    peau = melange(peau, couleur(66, 70, 48), mousse * 0.45)
    bois = melange(couleur(104, 82, 58), couleur(146, 122, 92), np.clip(0.5 + 0.24 * fil + 0.1 * plaques, 0, 1))
    b.rvb = melange(peau, bois, nu)
    lisere = np.clip(nu * (1 - nu) * 4, 0, 1)
    b.rvb = b.rvb * (1 - 0.45 * lisere)[..., None]
    b.relief = (1 - nu) * (2.6 - 3.4 * creux + 0.7 * plaques) + 0.22 * fil
    b.lissage = 0.09 + 0.10 * nu
    return b


def toile(graine):
    """Laize de tente : une couture sur chaque bord."""
    h, w = 256, LARGEUR
    b = Bande(h, w)
    trame = 0.6 * bruit(h, w, graine, 0.7, 14, 2.0) + 0.6 * bruit(h, w, graine + 1, 14, 0.7, 2.0)
    plis = bruit(h, w, graine + 2, 60, 26, 3.4)
    salete = bruit(h, w, graine + 3, 90, 170)
    aureoles = bruit(h, w, graine + 4, 55, 75)
    cerne = np.exp(-((aureoles - 0.9) / 0.10) ** 2) * 0.5 + lisse(aureoles, 0.9, 1.3) * 0.35

    rvb = melange(couleur(118, 111, 90), couleur(158, 150, 125), np.clip(0.55 + 0.12 * trame + 0.16 * salete + 0.06 * plis, 0, 1))
    rvb = melange(rvb, couleur(88, 78, 58), np.clip(cerne, 0, 1) * 0.6)

    d = bords(h, w)
    ourlet = lisse(d, 15, 12)
    x = np.arange(w)[None, :]
    points = np.zeros((h, w))
    for ligne in (4.5, 10.5):
        points = np.maximum(points, np.exp(-((d - ligne) / 1.1) ** 2) * (np.sin(x * 2 * np.pi / 8.0) > -0.25))
    rvb = rvb * (1 - 0.10 * ourlet - 0.30 * np.exp(-((d - 14) / 1.8) ** 2) - 0.45 * lisse(d, 3, 0))[..., None]
    b.rvb = melange(rvb, couleur(66, 58, 44), points * 0.8)
    b.relief = 0.16 * trame + 0.9 * plis + 0.8 * ourlet - 0.7 * points
    b.lissage = np.full((h, w), 0.10) + 0.05 * lisse(aureoles, 0.9, 1.3)
    return b


def sac(graine):
    """Face d'un sac de sable : le bas et les bouts sont à l'ombre des voisins."""
    h, w = 128, 256
    b = Bande(h, w)
    alea = np.random.default_rng(graine)
    trame = bruit(h, w, graine + 1, 0.8, 9, 1.8) + bruit(h, w, graine + 2, 9, 0.8, 1.8)
    y, x = np.mgrid[0:h, 0:w]
    grille = np.sin(x * 2 * np.pi / 4.0) * np.sin(y * 2 * np.pi / 4.0)
    taches = bruit(h, w, graine + 3, 30, 44)
    plis = bruit(h, w, graine + 4, 26, 7, 3.2)
    bout = np.minimum(x, w - 1 - x)
    serre = lisse(bout, 46, 6)

    teinte = [couleur(133, 114, 84), couleur(118, 104, 82), couleur(142, 126, 98), couleur(110, 98, 72)][alea.integers(4)]
    rvb = teinte * (1 + 0.075 * trame + 0.05 * grille + 0.10 * taches)[..., None] * alea.uniform(0.88, 1.08)
    rvb = melange(rvb, couleur(70, 58, 42), lisse(bruit(h, w, graine + 5, 34, 50), 0.35, 1.7) * 0.55)

    couture = np.exp(-((x - 14) / 1.6) ** 2) * (np.sin(y * 2 * np.pi / 7.0) > -0.2)
    rvb = melange(rvb, couleur(48, 40, 30), couture * 0.75)
    ombre = 0.38 + 0.62 * lisse(h - 1 - y + bruit(h, w, graine + 6, 6, 20), 0, 26)
    ombre = ombre * (0.45 + 0.55 * lisse(bout, 0, 13))
    b.rvb = rvb * ombre[..., None]
    b.relief = 0.32 * trame + 0.3 * grille + 1.7 * plis * serre + 0.5 * plis - 1.2 * couture
    b.lissage = np.full((h, w), 0.07)
    return b


def metal(graine):
    h, w = 128, LARGEUR
    b = Bande(h, w)
    rouille = lisse(bruit(h, w, graine, 26, 40, 2.4), -0.35, 0.9)
    grain = bruit(h, w, graine + 1, 1.6, 1.6, 2.0)
    coulures = bruit(h, w, graine + 2, 3, 60, 2.6)
    ecailles = lisse(bruit(h, w, graine + 3, 9, 13, 2.8), 0.7, 1.1)

    fer = couleur(58, 58, 58) * (1 + 0.06 * grain + 0.07 * coulures)[..., None]
    roux = melange(couleur(64, 43, 32), couleur(108, 72, 50), np.clip(0.45 + 0.25 * grain + 0.2 * coulures, 0, 1))
    b.rvb = melange(fer, roux, rouille) * (1 - 0.35 * ecailles * rouille)[..., None]
    b.relief = 0.25 * grain * rouille - 0.7 * ecailles * rouille
    b.lissage = np.clip(0.42 - 0.32 * rouille + 0.02 * grain, 0.05, 0.5)
    return b


def coupe(graine):
    """Bout d'un tronc scié : cernes et fentes."""
    n = 128
    b = Bande(n, n)
    y, x = np.mgrid[0:n, 0:n] - (n - 1) / 2.0
    alea = np.random.default_rng(graine)
    x = x + alea.uniform(-7, 7)
    y = y + alea.uniform(-7, 7)
    r = np.hypot(x, y) + bruit(n, n, graine + 1, 26, 26) * 2.4
    angle = np.arctan2(y, x)
    cernes = 0.5 + 0.5 * np.sin(r * 2 * np.pi / 5.2 + 0.6 * bruit(n, n, graine + 2, 14, 14))
    grain = bruit(n, n, graine + 3, 1.2, 9, 2.0)
    fentes = np.zeros((n, n))
    for _ in range(4):
        a = alea.uniform(-np.pi, np.pi)
        ecart = np.abs((angle - a + np.pi) % (2 * np.pi) - np.pi) * r
        fentes = np.maximum(fentes, lisse(ecart, 1.6, 0.4) * lisse(r, 4, 14) * lisse(r, alea.uniform(40, 62), 26))
    rvb = melange(couleur(96, 72, 48), couleur(150, 122, 88), np.clip(0.30 + 0.42 * cernes + 0.10 * grain, 0, 1))
    rvb = melange(rvb, couleur(30, 22, 16), fentes * 0.85)
    b.rvb = rvb * (0.55 + 0.45 * lisse(r, 66, 50))[..., None]
    b.relief = 0.3 * cernes + 0.25 * grain - 1.8 * fentes
    b.lissage = np.full((n, n), 0.12)
    return b


def osier():
    """Clayonnage : 0,5 x 0,25 m, périodique dans les deux sens."""
    h, w = 128, 256
    b = Bande(h, w)
    y, x = np.mgrid[0:h, 0:w]
    alea = np.random.default_rng(900)
    brin = 16
    rang = y // brin
    # Chaque brin passe devant un montant sur deux, et ondule un peu.
    devant = np.cos(x * 2 * np.pi / 64.0 + np.pi * (rang % 2))
    dans = ((y % brin + 0.5) / brin * 2 - 1) * (1.12 - 0.12 * devant)
    rond = np.sqrt(np.clip(1 - dans ** 2, 0, 1))
    ecorce = bruit(h, w, 901, 0.8, 26, 1.8)
    teintes = alea.uniform(0.72, 1.18, h // brin)[rang]
    pele = alea.uniform(0, 1, h // brin)[rang] > 0.72
    rvb = np.where(pele[..., None], couleur(136, 112, 78), couleur(92, 70, 49)) * (teintes * (1 + 0.13 * ecorce))[..., None]
    lumiere = lisse(rond, 0.05, 0.75) * (0.50 + 0.50 * lisse(devant, -0.9, 0.4))
    b.rvb = rvb * (0.12 + 0.88 * lumiere)[..., None]
    b.relief = 5.5 * rond * (0.6 + 0.4 * devant) + 0.35 * ecorce
    b.lissage = np.full((h, w), 0.14)
    return b


def corde():
    """Corde torsadée, dans le sens de la longueur : 0,5 m."""
    h, w = 128, 256
    b = Bande(h, w)
    y, x = np.mgrid[0:h, 0:w]
    torons = np.sin((x + y) * 2 * np.pi / 32.0)
    fil = bruit(h, w, 911, 2, 5, 2.0)
    b.rvb = melange(couleur(66, 54, 38), couleur(148, 128, 94), np.clip(0.5 + 0.42 * torons + 0.12 * fil, 0, 1))
    b.relief = 1.6 * torons + 0.25 * fil
    b.lissage = np.full((h, w), 0.08)
    return b


def panneau_peint():
    """Planche peinte en vert militaire, écaillée : 0,5 x 0,25 m."""
    h, w = 128, 512
    b = planche(931, (couleur(140, 116, 84), couleur(84, 64, 44)), 0.3)
    r = Bande(h, w)
    ecaille = lisse(bruit(h, w, 932, 4, 14, 2.4), 1.5, 2.1)
    ecaille = np.maximum(ecaille, lisse(bords(h, w) + bruit(h, w, 933, 8, 18) * 3, 6, 1))
    grain = bruit(h, w, 934, 1.4, 50, 2.0)
    peinture = couleur(84, 81, 62) * (1 + 0.05 * grain + 0.08 * bruit(h, w, 935, 40, 80))[..., None]
    r.rvb = melange(peinture, b.rvb[:, :w], ecaille) * (0.5 + 0.5 * lisse(bords(h, w), 0, 5))[..., None]
    r.relief = b.relief[:, :w] * 0.5 + 0.8 * (1 - ecaille)
    r.lissage = 0.28 - 0.14 * ecaille
    return r


def normales(relief, metres_par_pixel, periodique_y):
    """Carte de normales (rouge vers la droite, vert vers le haut) d'après un relief en millimètres."""
    h = relief / 1000.0 / metres_par_pixel
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    if periodique_y:
        dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2
    else:
        p = np.pad(h, ((1, 1), (0, 0)), mode="edge")
        dy = (p[:-2] - p[2:]) / 2
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n


def octets(a):
    return (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)


def decor(dossier):
    vieux = (couleur(126, 104, 78), couleur(70, 54, 39))
    gris = (couleur(122, 112, 97), couleur(66, 58, 48))
    roux = (couleur(128, 101, 74), couleur(70, 51, 37))
    lignes = [
        [planche(100, vieux, 0.6)], [planche(120, gris, 0.9)], [planche(140, roux, 0.35)],
        [planche(160, vieux, 1.0)], [planche(180, gris, 0.5)], [planche(200, roux, 0.7)],
        [rondin(300, 1.1)], [rondin(340, 0.1)],
        [toile(400)],
        [sac(500 + 10 * i) for i in range(8)], [sac(600 + 10 * i) for i in range(8)],
        [metal(700)],
        [coupe(800), coupe(810), coupe(820), coupe(830), osier(), corde(), panneau_peint(), panneau_peint()],
    ]
    rvb, relief, lissage = [], [], []
    normale = []
    for ligne in lignes:
        rvb.append(np.hstack([b.rvb for b in ligne]))
        lissage.append(np.hstack([b.lissage for b in ligne]))
        tour = ligne[0].relief.shape[0] == 256 and len(ligne) == 1
        normale.append(np.hstack([normales(b.relief, 1 / 512.0, tour) for b in ligne]))
    rvb, lissage, normale = np.vstack(rvb), np.vstack(lissage), np.vstack(normale)
    assert rvb.shape == (LARGEUR, LARGEUR, 3), rvb.shape
    enregistrer(dossier, "MapDecor_Couleur.png", np.dstack([octets(rvb), octets(lissage)]))
    enregistrer(dossier, "MapDecor_Normale.png", octets(normale * 0.5 + 0.5))


def grain(dossier):
    """Fibres couchées dans la longueur des bandes. Moyenne neutre : au loin, le grain s'efface sans changer les teintes."""
    n = 512
    fibres = 0.55 * bruit(n, n, 1300, 0.6, 26, 2.2) + 0.45 * bruit(n, n, 1301, 1.6, 70, 2.4)
    pores = lisse(bruit(n, n, 1302, 0.7, 14, 2.6), 1.5, 2.6)
    tons = np.clip(1 + 0.17 * fibres + 0.05 * bruit(n, n, 1303, 0.8, 0.8) - 0.4 * pores, 0.25, 1.75)
    # Le matériau double cette valeur, lue comme une couleur : 0,5 après conversion ne change rien.
    enregistrer(dossier, "MapDecor_Grain.png", octets((0.5 * tons / tons.mean()) ** (1 / 2.2)))


def terre(dossier):
    n = 1024
    grand = bruit(n, n, 1000, 90, 90, 3.0)
    moyen = bruit(n, n, 1001, 22, 22, 2.8)
    fin = bruit(n, n, 1002, 2.2, 2.2, 2.2)
    # Les creux gardent l'eau : plus sombres, plus lisses, sans grain.
    humide = lisse(-(grand + 0.35 * moyen), 1.0, 2.2)
    relief = 5.0 * grand + (2.6 * moyen + 0.45 * fin) * (1 - 0.85 * humide)
    sable = lisse(bruit(n, n, 1003, 60, 60, 2.6) + 0.35 * moyen, 0.2, 1.7)
    rvb = melange(couleur(74, 62, 48), couleur(104, 90, 70), np.clip(0.5 + 0.20 * moyen + 0.10 * fin, 0, 1))
    rvb = melange(rvb, couleur(132, 117, 92), sable * 0.62)

    rvb = rvb * (1 - 0.30 * humide)[..., None]
    lissage = 0.09 + 0.24 * humide

    # Cailloux, posés du plus gros au plus petit.
    alea = np.random.default_rng(1010)
    rayons = np.sort(np.concatenate([alea.uniform(9, 17, 26), alea.uniform(4, 9, 170), alea.uniform(2, 4, 900)]))[::-1]
    for r in rayons:
        cx, cy = alea.integers(0, n, 2)
        angle, aplati = alea.uniform(0, np.pi), alea.uniform(0.6, 0.95)
        m = int(r * 1.9) + 2
        yy, xx = np.mgrid[-m:m + 1, -m:m + 1]
        u = xx * np.cos(angle) + yy * np.sin(angle)
        v = (-xx * np.sin(angle) + yy * np.cos(angle)) / aplati
        d = np.sqrt(u * u + v * v) * (1 + 0.10 * np.sin(3 * np.arctan2(v, u) + angle * 7)) / r
        iy, ix = (cy + yy) % n, (cx + xx) % n
        pierre = lisse(d, 1.0, 0.86)
        dome = np.sqrt(np.clip(1 - d * d, 0, 1))
        ombre = lisse(d, 1.7, 0.9) * (1 - pierre)
        gris = alea.uniform(0.75, 1.15)
        teinte = [couleur(112, 104, 92), couleur(96, 86, 74), couleur(124, 112, 94), couleur(84, 82, 80)][alea.integers(4)] * gris
        fond = rvb[iy, ix] * (1 - 0.38 * ombre)[..., None]
        rvb[iy, ix] = melange(fond, teinte * (0.72 + 0.34 * dome)[..., None], pierre)
        relief[iy, ix] = relief[iy, ix] + pierre * dome * r * 1.25 - 1.0 * ombre
        lissage[iy, ix] = lissage[iy, ix] * (1 - pierre) + 0.20 * pierre

    # Brindilles et paille piétinées.
    for _ in range(150):
        x, y, a = alea.uniform(0, n), alea.uniform(0, n), alea.uniform(0, 2 * np.pi)
        clair = alea.uniform(0.6, 1.0)
        for _ in range(int(alea.uniform(18, 60))):
            x, y, a = x + np.cos(a), y + np.sin(a), a + alea.normal(0, 0.03)
            iy, ix = int(y) % n, int(x) % n
            rvb[iy, ix] = rvb[iy, ix] * 0.35 + couleur(134, 116, 82) * clair * 0.65
            relief[iy, ix] += 1.6
    enregistrer(dossier, "MapTerre_Couleur.png", np.dstack([octets(rvb), octets(lissage)]))
    enregistrer(dossier, "MapTerre_Normale.png", octets(normales(relief, 2.0 / n, True) * 0.5 + 0.5))

    # Variation sur 16 m, autour de 0,5 : casse la répétition de la terre.
    m = 256
    tons = 0.5 + 0.10 * bruit(m, m, 1100, 34, 34, 2.6) + 0.045 * bruit(m, m, 1101, 7, 7, 2.4)
    chaud = 0.012 * bruit(m, m, 1102, 40, 40, 2.8)
    enregistrer(dossier, "MapTerre_Variation.png", octets(np.dstack([tons + chaud, tons, tons - chaud])))


def lueur(dossier):
    n = 128
    y, x = np.mgrid[0:n, 0:n]
    # Verre : clair autour de la flamme, plus sombre et enfumé vers le haut.
    v = 1 - (y + 0.5) / n
    clarte = np.exp(-((v - 0.36) / 0.30) ** 2)
    suie = lisse(v + 0.05 * bruit(n, n, 1200, 10, 24), 0.62, 1.05)
    verre = melange(couleur(196, 92, 26), couleur(255, 226, 150), clarte) * (1 - 0.75 * suie)[..., None]
    # Braises : fissures incandescentes entre des croûtes de cendre.
    croute = np.abs(bruit(n, n, 1210, 7, 7, 2.6))
    feu = lisse(croute, 0.75, 0.05)
    cendre = melange(couleur(38, 20, 14), couleur(92, 62, 48), np.clip(0.5 + 0.25 * bruit(n, n, 1211, 3, 3), 0, 1))
    braises = melange(cendre, melange(couleur(206, 52, 10), couleur(255, 190, 84), lisse(croute, 0.32, 0.0)), feu)
    enregistrer(dossier, "MapLueur.png", octets(np.vstack([verre, braises])))


def flammes(dossier):
    n = 128
    y, x = np.mgrid[0:n, 0:n]
    v = 1 - (y + 0.5) / n
    images = []
    for i in range(4):
        # Trois langues de hauteurs différentes, qui ondulent d'autant plus qu'elles montent.
        alea = np.random.default_rng(1300 + i)
        force = np.zeros((n, n))
        for pied, haut, large in ((0.0, 0.94, 0.40), (-0.26, 0.62, 0.26), (0.25, 0.70, 0.25)):
            haut *= alea.uniform(0.85, 1.05)
            axe = pied * (1 - 0.5 * v) + 0.13 * v * np.sin(v * alea.uniform(5, 8) + alea.uniform(0, 6))
            t = np.clip(v / haut, 0, 1)
            demi = large * np.sqrt(np.clip(t / 0.18, 0, 1)) * (1 - t) ** 0.75 + 1e-3
            u = ((x + 0.5) / n - 0.5) * 2
            force = np.maximum(force, np.clip(1 - np.abs(u - axe) / demi, 0, 1) * (t < 1))
        effiloche = bruit(n, n, 1320 + i, 5, 16, 2.4) * 0.16 * v * lisse(force, 0, 0.15)
        force = lisse(force + effiloche, 0.02, 0.75) * lisse(v, 0.0, 0.08)
        rvb = melange(couleur(255, 66, 10), couleur(255, 206, 112), lisse(force * (1.2 - v), 0.25, 1.0))
        images.append(np.dstack([rvb, force * (1 - 0.45 * v)]))
    enregistrer(dossier, "MapFlamme.png", octets(np.vstack([np.hstack(images[:2]), np.hstack(images[2:])])))


def enregistrer(dossier, nom, pixels):
    chemin = os.path.join(dossier, nom)
    Image.fromarray(pixels).save(chemin, optimize=True)
    print(f"{nom} : {pixels.shape[1]} x {pixels.shape[0]}, {os.path.getsize(chemin) / 1048576:.1f} Mo")


if __name__ == "__main__":
    racine = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    sortie = sys.argv[1] if len(sys.argv) > 1 else os.path.join(racine, "Assets", "_Projet", "Modeles", "Maps", "Textures")
    os.makedirs(sortie, exist_ok=True)
    decor(sortie)
    grain(sortie)
    terre(sortie)
    lueur(sortie)
    flammes(sortie)
