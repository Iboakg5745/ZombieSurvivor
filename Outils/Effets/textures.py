"""Textures des effets de combat, calculées de bout en bout. Deux planches de 4 x 4 vignettes :

- EffetLueurs.png : ce qui éclaire. Couleur vive, intensité dans l'alpha. Rangs : éclairs, éclairs, flammes, puis
  traînée et étincelle.
- EffetMatieres.png : ce qui est éclairé. Teinte claire, opacité dans l'alpha. Rangs : fumée, poussière, sang, puis
  deux trous de balle, un éclat et une goutte.

    python Outils/Effets/textures.py
"""
import os

import numpy as np
from PIL import Image

COTE = 256
SORTIE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Projet", "Materiaux")

_axe = (np.arange(COTE) + 0.5) / COTE * 2 - 1
X, Y = np.meshgrid(_axe, -_axe)  # y vers le haut
R = np.hypot(X, Y)
A = np.arctan2(Y, X)


def lisser(x, bas, haut):
    t = np.clip((x - bas) / (haut - bas), 0, 1)
    return t * t * (3 - 2 * t)


def bruit(hasard, cellules, octaves=4, persistance=0.55, u=None, v=None):
    """Bruit de valeurs, de 0 à 1 environ, moyenne 0,5."""
    u = (X + 1) / 2 if u is None else u
    v = (Y + 1) / 2 if v is None else v
    total, poids, force = 0.0, 0.0, 1.0
    for _ in range(octaves):
        n = int(np.ceil(cellules)) + 2
        grille = hasard.random((n + 1, n + 1))
        x, y = np.clip(u, 0, 1) * cellules, np.clip(v, 0, 1) * cellules
        i, j = np.floor(x).astype(int), np.floor(y).astype(int)
        fx, fy = x - i, y - j
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        total = total + force * ((grille[j, i] * (1 - fx) + grille[j, i + 1] * fx) * (1 - fy)
                                 + (grille[j + 1, i] * (1 - fx) + grille[j + 1, i + 1] * fx) * fy)
        poids += force
        force *= persistance
        cellules *= 2
    return total / poids


def bord(marge=0.06):
    """Ramène tout à zéro au bord de la vignette : rien ne doit baver sur la voisine."""
    return lisser(1 - np.maximum(np.abs(X), np.abs(Y)), 0.0, marge * 2)


def chauffer(intensite):
    """Du rouge sombre au blanc, comme un gaz qui refroidit."""
    t = np.clip(intensite, 0, 1)[..., None]
    paliers = np.array([[1.0, 0.24, 0.05], [1.0, 0.44, 0.12], [1.0, 0.68, 0.30], [1.0, 0.90, 0.66], [1.0, 0.98, 0.92]])
    x = t[..., 0] * (len(paliers) - 1)
    i = np.minimum(x.astype(int), len(paliers) - 2)
    f = (x - i)[..., None]
    return paliers[i] * (1 - f) + paliers[i + 1] * f


# ---------------------------------------------------------------- ce qui éclaire

def eclair(graine, branches, longueur):
    """Étoile irrégulière vue de face, déchirée par les gaz."""
    h = np.random.default_rng(graine)
    total = np.exp(-(R / 0.17) ** 2) * 1.5 + np.exp(-(R / 0.42) ** 2) * 0.38
    depart = h.uniform(0, 2 * np.pi)
    for k in range(branches):
        angle = depart + 2 * np.pi * (k + h.uniform(-0.28, 0.28)) / branches
        portee = longueur * h.uniform(0.55, 1.0)
        largeur = h.uniform(0.055, 0.095)
        le_long = X * np.cos(angle) + Y * np.sin(angle)
        travers = -X * np.sin(angle) + Y * np.cos(angle)
        t = np.clip(le_long / portee, 0, 1)
        profil = largeur * (0.35 + 1.5 * t) * (1 - t) ** 0.8 + 0.006
        total += (le_long > 0) * np.exp(-(travers / profil) ** 2) * (1 - t) ** 1.1 * 0.95
    dechire = bruit(h, 7, 4, 0.6)
    total *= 0.45 + 1.1 * lisser(dechire, 0.28, 0.66) * (0.3 + 0.7 * lisser(R, 0.0, 0.5)) + 0.5 * np.exp(-(R / 0.2) ** 2)
    return total * lisser(1 - R, 0.0, 0.18)


def flamme(graine):
    """Langue de gaz vue de côté : départ étroit à gauche, bout déchiré à droite."""
    h = np.random.default_rng(graine)
    u = (X + 1) / 2
    onde = bruit(h, 5, 4, 0.6)
    axe = (bruit(h, 3, 2) - 0.5) * 0.30 * u
    largeur = 0.10 + 0.52 * u ** 0.75 * (1 - lisser(u, 0.55, 1.02)) + 0.05 * u
    corps = np.exp(-(np.abs(Y - axe) / (largeur * (0.65 + 0.7 * onde))) ** 2.4)
    force = lisser(u, 0.0, 0.05) * (1 - lisser(u + 0.42 * (onde - 0.5), 0.45, 0.98))
    coeur = np.exp(-(np.abs(Y - axe) / (largeur * 0.42)) ** 2) * (1 - lisser(u, 0.15, 0.62)) * 0.9
    return (corps * force * (0.45 + 0.75 * lisser(onde, 0.25, 0.7)) + coeur * lisser(u, 0.0, 0.05)) * bord(0.03)


def trainee():
    """Trait lumineux : tête vive à droite, queue qui s'éteint."""
    u = (X + 1) / 2
    longueur = u ** 1.8 * (1 - lisser(u, 0.965, 1.0))
    return (np.exp(-(Y / 0.20) ** 2) * 0.75 + np.exp(-(Y / 0.55) ** 2) * 0.22) * longueur * lisser(1 - np.abs(Y), 0, 0.3)


def etincelle():
    return (np.exp(-(R / 0.20) ** 2) * 1.2 + np.exp(-(R / 0.5) ** 2) * 0.3) * lisser(1 - R, 0, 0.25)


# ---------------------------------------------------------------- ce qui est éclairé

def bouffee(graine, douceur, cellules):
    """Volute : bords effilochés, creux d'ombre à l'intérieur."""
    h = np.random.default_rng(graine)
    masse = np.zeros_like(R)
    for _ in range(9):
        a, d, r = h.uniform(0, 2 * np.pi), h.uniform(0, 0.40), h.uniform(0.24, 0.42)
        masse = np.maximum(masse, np.exp(-((X - d * np.cos(a)) ** 2 + (Y - d * np.sin(a)) ** 2) / (r * r)))
    grain = bruit(h, cellules, 5, 0.58)
    opacite = lisser(masse + (grain - 0.5) * 1.15, 0.36, 0.36 + douceur) * lisser(1 - R, 0.02, 0.42)
    ombre = 0.62 + 0.38 * lisser(grain + Y * 0.18, 0.30, 0.68)
    return ombre, opacite


def gerbe_sang(graine):
    """Tache centrale et gouttes projetées."""
    h = np.random.default_rng(graine)
    grain = bruit(h, 6, 4, 0.6)
    masse = np.exp(-(R / (0.30 + 0.20 * (grain - 0.5))) ** 2) * 1.1
    opacite = lisser(masse + (grain - 0.5) * 0.8, 0.42, 0.60)
    for _ in range(26):
        a, d = h.uniform(0, 2 * np.pi), h.uniform(0.28, 0.86)
        r = h.uniform(0.012, 0.060) * (1.15 - d)
        le_long = (X - d * np.cos(a)) * np.cos(a) + (Y - d * np.sin(a)) * np.sin(a)
        travers = -(X - d * np.cos(a)) * np.sin(a) + (Y - d * np.sin(a)) * np.cos(a)
        goutte = 1 - np.sqrt((le_long / (r * h.uniform(1.3, 3.2))) ** 2 + (travers / r) ** 2)
        opacite = np.maximum(opacite, lisser(goutte, 0.0, 0.45))
    return 0.70 + 0.30 * lisser(grain, 0.3, 0.7), opacite * lisser(1 - R, 0.0, 0.12)


def trou(graine):
    """Impact de balle dans la pierre : creux sombre, couronne claire et ébréchée."""
    h = np.random.default_rng(graine)
    grain = bruit(h, 9, 4, 0.6)
    dents = bruit(h, 5, 3, 0.6, (np.cos(A) + 1) / 2, (np.sin(A) + 1) / 2)
    couronne = 0.34 + 0.42 * (dents - 0.5) + 0.16 * (grain - 0.5)
    creux = 1 - lisser(R, 0.10, 0.20 + 0.10 * (grain - 0.5))
    clair = 1 - lisser(R, couronne, couronne + 0.10)
    suie = (1 - lisser(R + 0.3 * (grain - 0.5), 0.35, 0.85)) * 0.30
    teinte = 0.62 + 0.38 * grain
    teinte = teinte * (1 - creux) + 0.03 * creux
    teinte = np.where(clair > suie, teinte, 0.16)
    return teinte, np.maximum(np.maximum(clair * 0.80, creux), suie)


def eclat(graine):
    """Fragment de pierre anguleux, éclairé par le haut."""
    h = np.random.default_rng(graine)
    angles = np.sort(h.uniform(0, 2 * np.pi, 7) * 0.35 + np.arange(7) * 2 * np.pi / 7 * 0.98)
    forme = np.full_like(R, 9.0)
    for a in angles:
        forme = np.minimum(forme, h.uniform(0.40, 0.62) - (X * np.cos(a) + Y * np.sin(a)))
    facettes = 0.45 + 0.42 * lisser(Y * 0.9 + X * 0.35 + 0.35 * (bruit(h, 4, 3) - 0.5), -0.35, 0.35)
    return facettes, lisser(forme, 0.0, 0.05)


def goutte():
    """Goutte de sang en vol, avec un reflet en haut."""
    reflet = np.exp(-(((X + 0.18) / 0.22) ** 2 + ((Y - 0.24) / 0.16) ** 2))
    return 0.66 + 0.34 * reflet, 1 - lisser(R, 0.52, 0.74)


# ---------------------------------------------------------------- planches

def planche(vignettes, nom):
    """vignettes : {(ligne, colonne): image RGBA}, ligne 0 en haut."""
    tout = np.zeros((COTE * 4, COTE * 4, 4))
    for (ligne, colonne), image in vignettes.items():
        tout[ligne * COTE:(ligne + 1) * COTE, colonne * COTE:(colonne + 1) * COTE] = image
    chemin = os.path.join(SORTIE, nom)
    Image.fromarray(np.round(np.clip(tout, 0, 1) * 255).astype(np.uint8), "RGBA").save(chemin, optimize=True)
    print(f"{nom} : {os.path.getsize(chemin) / 1e6:.2f} Mo")


def lueur(intensite, chaleur=1.0):
    intensite = np.clip(intensite, 0, 1.6)
    return np.dstack([chauffer(intensite * chaleur), np.clip(intensite, 0, 1)])


def matiere(teinte, opacite):
    return np.dstack([teinte, teinte, teinte, opacite])


def fabriquer():
    os.makedirs(SORTIE, exist_ok=True)
    lueurs = {}
    for i in range(4):
        lueurs[(0, i)] = lueur(eclair(10 + i, 5 + i % 3, 0.86), 0.95)
        lueurs[(1, i)] = lueur(eclair(50 + i, 7 + i % 2, 0.95), 0.90)
        lueurs[(2, i)] = lueur(flamme(30 + i), 0.85)
    lueurs[(3, 0)] = lueur(trainee(), 0.95)
    lueurs[(3, 1)] = lueur(etincelle(), 1.0)
    planche(lueurs, "EffetLueurs.png")

    matieres = {}
    for i in range(4):
        matieres[(0, i)] = matiere(*bouffee(100 + i, 0.75, 4))
        matieres[(1, i)] = matiere(*bouffee(120 + i, 0.40, 7))
        matieres[(2, i)] = matiere(*gerbe_sang(140 + i))
    for i in range(2):
        matieres[(3, i)] = matiere(*trou(160 + i))
    matieres[(3, 2)] = matiere(*eclat(180))
    matieres[(3, 3)] = matiere(*goutte())
    planche(matieres, "EffetMatieres.png")


if __name__ == "__main__":
    fabriquer()
