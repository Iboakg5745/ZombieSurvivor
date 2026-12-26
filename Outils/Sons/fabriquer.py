"""Tous les sons du jeu. Les plus importants partent de vrais enregistrements (prises.py), les autres sont calculés.

    python Outils/Sons/fabriquer.py            tout
    python Outils/Sons/fabriquer.py zombie     seulement les fichiers dont le nom contient ce mot

Chaque son a sa propre graine : en modifier un ne change pas les autres. Ensuite, dans Unity :
Tools/Projet/Générer les armes, les effets et les sons.
"""
import os
import sys
import zlib

import numpy as np

import prises
from synthese import *  # noqa: F403 : bibliothèque écrite pour ce fichier

SORTIE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Projet", "Sons")
SONS = {}


def son(nom, variantes=1):
    """Enregistre une recette. Elle reçoit un hasard à elle et le numéro de la variante."""
    def noter(recette):
        for i in range(variantes):
            SONS[f"{nom}{i + 1}" if variantes > 1 else nom] = (recette, i)
        return recette
    return noter


# === Armes =======================================================================================================

def detonation(h, souffle, corps, claque, grave, dose, traine):
    """Coup de feu : onde de choc, claquement large, corps grave, puis l'écho du terrain."""
    duree = 0.45
    t = temps(duree)
    onde = (1 - t / souffle) * np.exp(-1.4 * t / souffle) * np.minimum(t / 0.00006, 1)
    fendu = bas(haut(blanc(h, duree), 700), 9000) * (chute(duree, claque, 0.0001) + 0.30 * chute(duree, claque * 5, 0.001))
    gaz = bande(blanc(h, duree), 140, 1700) * chute(duree, corps, 0.0012)
    poussee = sinus(grave * (1 + 2.6 * np.exp(-t / 0.014))) * chute(duree, corps * 1.25, 0.002)
    sec = saturer(2.2 * onde + 1.1 * fendu + 1.9 * gaz + 0.75 * poussee, 1.5)
    return dans_l_espace(sec, plein_air(h, **traine), dose)


@son("Armes/BrowningTir")
def browning_tir(h, _):
    x = detonation(h, 0.0011, 0.034, 0.0050, 92, 0.42, dict(duree=1.0, chute_grave=0.24, chute_aigu=0.09,
                   echos=[(0.23, 0.35, 1100), (0.41, 0.2, 700)]))
    glissiere = acier(h, 0.9, 0.7) * 0.10  # la culasse claque juste après
    return finir(poser(x, glissiere, 0.045), -10, 0.00005, 0.15)


@son("Armes/MauserTir")
def mauser_tir(h, _):
    x = detonation(h, 0.0019, 0.062, 0.0075, 64, 0.60, dict(duree=2.3, chute_grave=0.55, chute_aigu=0.16,
                   echos=[(0.31, 0.5, 1000), (0.62, 0.4, 700), (1.05, 0.25, 500)]))
    return finir(x, -8, 0.00005, 0.4)


@son("Armes/BrowningVide")
def browning_vide(h, _):
    x = assembler(0.16, (acier(h, 0.62, 0.55), 0.004, 0.9), (acier(h, 1.0, 0.4, grave=210), 0.0065, 0.5))
    return finir(x, -21)


@son("Armes/MauserVide")
def mauser_vide(h, _):
    ressort = frottement(h, 0.05, 1800, 5200, 400) * 0.12
    x = assembler(0.24, (ressort, 0, 1), (acier(h, 1.15, 0.8, grave=170), 0.012, 1), (acier(h, 0.7, 0.6), 0.018, 0.4))
    return finir(x, -19)


@son("Armes/BrowningEjection")
def browning_ejection(h, _):
    x = assembler(0.42, (acier(h, 0.75, 0.6), 0.005, 0.6), (frottement(h, 0.15, 1400, 6500, 190), 0.045, 0.55),
                  (acier(h, 0.95, 0.9), 0.052, 0.25), (acier(h, 1.3, 0.8, grave=260), 0.19, 0.34))
    return finir(x, -20)


@son("Armes/BrowningInsertion")
def browning_insertion(h, _):
    x = assembler(0.44, (acier(h, 1.1, 0.5), 0.004, 0.22), (frottement(h, 0.13, 1100, 5200, 170), 0.02, 0.5),
                  (acier(h, 1.25, 0.9, grave=150), 0.152, 1.0), (acier(h, 0.68, 0.7), 0.163, 0.5))
    return finir(x, -18.5)


@son("Armes/BrowningOuverture")
def browning_ouverture(h, _):
    ressort = frottement(h, 0.11, 900, 4200, 260)
    x = assembler(0.34, (acier(h, 0.8, 0.4), 0.003, 0.3), (ressort, 0.01, 0.6), (acier(h, 1.1, 0.8, grave=190), 0.108, 0.85))
    return finir(x, -19)


@son("Armes/BrowningFermeture")
def browning_fermeture(h, _):
    ressort = frottement(h, 0.05, 1500, 6000, 300)
    x = assembler(0.34, (acier(h, 0.8, 0.4), 0.002, 0.25), (ressort, 0.004, 0.5),
                  (acier(h, 1.2, 1.1, grave=140), 0.045, 1.2), (acier(h, 0.72, 0.8), 0.052, 0.45))
    return finir(x, -17)


@son("Armes/MauserOuverture")
def mauser_ouverture(h, _):
    leve = frottement(h, 0.09, 700, 3400, 150)
    tire = frottement(h, 0.17, 800, 4600, 210)
    x = assembler(0.62, (leve, 0.0, 0.45), (acier(h, 1.5, 1.0, grave=150), 0.082, 0.7), (tire, 0.13, 0.7),
                  (acier(h, 1.6, 1.3, grave=120), 0.288, 1.1), (acier(h, 0.9, 1.0), 0.296, 0.35),
                  (tintement(h, 0.28), 0.33, 0.16))
    return finir(x, -17.5)


@son("Armes/MauserFermeture")
def mauser_fermeture(h, _):
    pousse = frottement(h, 0.16, 800, 4300, 200)
    baisse = frottement(h, 0.07, 700, 3200, 160)
    x = assembler(0.62, (pousse, 0.0, 0.7), (acier(h, 1.05, 0.7), 0.075, 0.22), (acier(h, 1.7, 1.2, grave=125), 0.158, 1.1),
                  (baisse, 0.19, 0.45), (acier(h, 1.35, 1.2, grave=170), 0.262, 0.9))
    return finir(x, -17.5)


@son("Armes/MauserInsertion")
def mauser_insertion(h, _):
    x = np.zeros(n(0.85))
    poser(x, acier(h, 0.9, 0.7), 0.01, 0.55)  # la lame se pose
    poser(x, frottement(h, 0.30, 1300, 5600, 90), 0.14, 0.45)
    for i in range(5):  # cinq cartouches descendent, de plus en plus serrées
        poser(x, acier(h, 1.0 + 0.09 * i, 0.55, grave=230 - 14 * i), 0.17 + 0.052 * i + h.uniform(-0.006, 0.006), 0.45 + 0.07 * i)
    poser(x, tintement(h, 0.35), 0.52, 0.2)  # la lame vide saute
    return finir(x, -19)


def tintement(h, duree):
    """Laiton ou tôle mince qui sonne un instant."""
    modes = [(f * h.uniform(0.97, 1.03), tau, a) for f, tau, a in
             [(3150, 0.05, 0.6), (4870, 0.04, 0.5), (7320, 0.028, 0.35), (9900, 0.018, 0.2)]]
    x = choc(h, modes, duree, 9000)
    return poser(x, choc(h, modes, duree * 0.6, 9000), duree * 0.35, 0.4)


# === Zombies : une gorge abîmée ====================================================================================

A = [(690, 130, 1.0), (1130, 150, 0.55), (2350, 260, 0.20), (3300, 380, 0.09)]
O = [(470, 100, 1.0), (840, 130, 0.50), (2250, 260, 0.12), (3150, 380, 0.06)]
E = [(530, 110, 1.0), (1540, 180, 0.45), (2380, 260, 0.22), (3350, 380, 0.10)]
U = [(330, 90, 1.0), (760, 130, 0.35), (2150, 280, 0.07), (3000, 400, 0.04)]


def gueule(x, h, dose=0.5):
    """Un peu de saturation, du mouillé dans la gorge, et le voisinage des tranchées."""
    duree = len(x) / FE
    x = x / (np.max(np.abs(x)) + 1e-9)
    glaires = grains(h, duree, 38, 500, 1900, 0.004, np.abs(bas(np.abs(x), 12)) * 3)
    x = saturer(x + 0.10 * glaires, 1.5 + dose)
    x = bas(x, 5200)
    return dans_l_espace(x, plein_air(h, 0.5, 0.13, 0.05), 0.22)


@son("Zombies/Rale", 8)
def rale(h, i):
    duree = [2.0, 1.6, 2.4, 1.4, 2.1, 1.8, 2.6, 1.5][i]
    base = [82, 104, 68, 92, 74, 118, 62, 88][i]
    voyelles = [(O, A, O), (E, A, U), (U, O, O), (A, E, E), (O, O, U), (U, E, A), (U, A, O), (A, O, U)][i]
    f = base * courbe(duree, (0, 0.86), (duree * 0.3, 1.10), (duree * 0.6, 1.0), (duree, 0.72))
    x = gorge(h, duree, f, [(0, voyelles[0]), (duree * 0.45, voyelles[1]), (duree * 0.95, voyelles[2])],
              souffle=courbe(duree, (0, 0.75), (duree * 0.3, 0.35), (duree * 0.7, 0.45), (duree, 0.95)),
              rudesse=h.uniform(0.55, 0.95), grondement=h.uniform(0.35, 0.75), instabilite=0.07, tension=0.35)
    x *= courbe(duree, (0, 0), (duree * 0.18, 0.75), (duree * 0.42, 1), (duree * 0.72, 0.62), (duree, 0))
    x *= 1 + 0.25 * lent(h, duree, 4)
    if i % 3 == 0:  # inspiration sifflante avant le râle
        d = 0.5
        air = gorge(h, d, 150, [(0, E), (d, U)], 1.0, 1.0, 0.5, 0.1) * courbe(d, (0, 0), (0.3, 1), (d, 0))
        air *= 0.45 * np.max(np.abs(x)) / np.max(np.abs(air))
        x = assembler(duree + d, (air, 0, 1), (x, d * 0.92, 1))
    return finir(gueule(x, h, 0.4), -19, 0.01, 0.12)


@son("Zombies/Attaque", 5)
def attaque(h, i):
    duree = [0.85, 0.95, 0.75, 1.05, 0.9][i]
    base = [128, 105, 150, 95, 138][i]
    voyelles = [(U, A, E), (O, A, A), (E, A, O), (O, E, A), (A, A, U)][i]
    f = base * courbe(duree, (0, 0.7), (duree * 0.25, 1.35), (duree * 0.55, 1.2), (duree, 0.65))
    x = gorge(h, duree, f, [(0, voyelles[0]), (duree * 0.3, voyelles[1]), (duree * 0.9, voyelles[2])],
              souffle=courbe(duree, (0, 0.5), (duree * 0.3, 0.3), (duree, 0.85)), rudesse=h.uniform(0.7, 1.0),
              grondement=h.uniform(0.55, 0.85), instabilite=0.09, tension=0.8)
    x *= courbe(duree, (0, 0), (0.09, 0.8), (duree * 0.35, 1), (duree * 0.7, 0.55), (duree, 0))
    return finir(gueule(x, h, 1.6), -15, 0.004, 0.08)


@son("Zombies/Mort", 5)
def mort(h, i):
    duree = [1.3, 1.7, 1.1, 1.5, 1.9][i]
    base = [120, 96, 140, 108, 84][i]
    voyelles = [(A, O, U), (E, O, U), (A, E, U), (O, A, U), (A, O, O)][i]
    f = base * courbe(duree, (0, 1.35), (duree * 0.25, 1.05), (duree, 0.42))
    x = gorge(h, duree, f, [(0, voyelles[0]), (duree * 0.35, voyelles[1]), (duree, voyelles[2])],
              souffle=courbe(duree, (0, 0.35), (duree * 0.5, 0.6), (duree, 1.0)), rudesse=courbe(duree, (0, 0.6), (duree, 1.0)),
              grondement=courbe(duree, (0, 0.4), (duree, 0.95)), instabilite=0.10, tension=0.55)
    x *= courbe(duree, (0, 0), (0.05, 1), (duree * 0.4, 0.7), (duree * 0.8, 0.3), (duree, 0))
    x = gueule(x, h, 1.0)
    chute_corps = assembler(0.5, (sinus(58 + 40 * np.exp(-temps(0.3) / 0.02)) * chute(0.3, 0.07, 0.004), 0, 0.55),
                            (bas(blanc(h, 0.3), 420) * chute(0.3, 0.05, 0.003), 0, 0.7), (grains(h, 0.35, 160, 700, 4000), 0.02, 0.05))
    total = np.zeros(max(len(x), n(duree * 0.72 + 0.55)))
    poser(total, x, 0)
    poser(total, chute_corps, duree * 0.72, 0.8 * np.max(np.abs(x)))
    return finir(total, -17, 0.003, 0.1)


# === Joueur ======================================================================================================

@son("Joueur/Pas", 6)
def pas(h, i):
    duree = 0.34
    talon = sinus(74 + 60 * np.exp(-temps(duree) / 0.012)) * chute(duree, 0.032, 0.004)
    semelle = bas(blanc(h, duree), 650) * chute(duree, 0.026, 0.003)
    ecart = h.uniform(0.06, 0.085)
    pointe = bas(blanc(h, duree), 900) * chute(duree, 0.022, 0.006)
    enveloppe = courbe(duree, (0, 0), (0.012, 1), (0.055, 0.35), (ecart + 0.02, 0.85), (0.2, 0.2), (duree, 0))
    gravier = grains(h, duree, 420, 1300, 6800, 0.0011, enveloppe)
    terre = bande(blanc(h, duree), 500, 3600) * enveloppe
    x = assembler(duree, (talon, 0.002, 0.9), (semelle, 0.002, 0.8), (pointe, ecart, 0.42), (gravier, 0, 0.16), (terre, 0, 0.13))
    return finir(x, -24, 0.002, 0.06)


@son("Joueur/Blessure", 4)
def blessure(h, i):
    duree = [0.42, 0.5, 0.36, 0.55][i]
    base = [165, 142, 180, 150][i]
    voyelles = [(A, O), (E, U), (O, U), (A, E)][i]
    f = base * courbe(duree, (0, 0.9), (duree * 0.2, 1.2), (duree, 0.68))
    x = gorge(h, duree, f, [(0, voyelles[0]), (duree * 0.8, voyelles[1])],
              souffle=courbe(duree, (0, 0.4), (duree * 0.4, 0.3), (duree, 0.95)), rudesse=0.22, grondement=0.12,
              instabilite=0.03, tension=0.7)
    x *= courbe(duree, (0, 0), (0.03, 1), (duree * 0.45, 0.6), (duree, 0))
    x = saturer(x / np.max(np.abs(x)), 1.3)
    coup = bas(blanc(h, 0.12), 500) * chute(0.12, 0.022, 0.002) + sinus(85, 0.12) * chute(0.12, 0.03, 0.002)
    total = np.zeros(n(duree + 0.05))
    poser(total, coup, 0, 0.45)
    poser(total, bas(x, 5500), 0.03)
    return finir(total, -18, 0.001, 0.05)


def coeur(force=1.0):
    d = 0.2
    t = temps(d)
    return force * sinus(52 + 34 * np.exp(-t / 0.018)) * np.minimum(t / 0.008, 1) * np.exp(-t / 0.05)


@son("Joueur/ATerre")
def a_terre(h, _):
    duree = 3.6
    x = np.zeros(n(duree))
    poser(x, bas(blanc(h, 0.4), 380) * chute(0.4, 0.06, 0.003), 0.02, 1.0)
    poser(x, sinus(55 + 45 * np.exp(-temps(0.5) / 0.03)) * chute(0.5, 0.12, 0.004), 0.02, 1.1)
    poser(x, grains(h, 0.6, 190, 700, 4200), 0.05, 0.05)
    for i, instant in enumerate([0.75, 1.62, 2.55]):  # le cœur ralentit
        poser(x, coeur(), instant, 1.0 - 0.18 * i)
        poser(x, coeur(), instant + 0.24, 0.62 - 0.12 * i)
    # Les oreilles sifflent, très bas, sous un voile sourd.
    voile = bas(blanc(h, duree), 260, 2) * courbe(duree, (0, 0), (0.5, 1), (duree, 0)) * 0.3
    oreilles = (sinus(2310, duree) + 0.6 * sinus(2323, duree)) * courbe(duree, (0, 0), (0.25, 1), (duree * 0.8, 0.15), (duree, 0)) * 0.018
    return finir(x + voile + oreilles, -17, 0.002, 0.3)


@son("Joueur/Releve")
def releve(h, _):
    duree = 1.7
    air = gorge(h, 0.75, 170, [(0, U), (0.75, A)], 1.0, 0.3, 0.0, 0.03) * courbe(0.75, (0, 0), (0.5, 1), (0.75, 0))
    air /= np.max(np.abs(air))
    tissu = frottement(h, 0.5, 400, 3800, 34)
    x = assembler(duree, (air, 0.0, 0.55), (tissu, 0.42, 0.35))
    for i, f in enumerate([146.8, 220.0, 293.7]):  # une quinte qui remonte, douce
        voix = (sinus(f, duree) + 0.35 * sinus(2 * f + 0.7, duree) + 0.12 * sinus(3 * f, duree))
        x += voix * courbe(duree, (0, 0), (0.45 + 0.12 * i, 0), (0.75 + 0.12 * i, 1), (duree, 0)) * 0.13
    poser(x, coeur(), 0.62, 0.5)
    poser(x, coeur(), 0.86, 0.35)
    return finir(x, -19, 0.004, 0.2)


# === Couteau et impacts ============================================================================================

@son("Combat/CouteauVide", 3)
def couteau_vide(h, i):
    duree = [0.26, 0.23, 0.29][i]
    sommet = duree * 0.42
    x = blanc(h, duree)
    centre = [1500, 1750, 1300][i]

    def fente(t, taille):
        f = centre * (0.42 + 0.75 * np.exp(-((t - sommet) / (duree * 0.2)) ** 2))
        return reponse("bande", f, 1.5, taille) + 0.3 * reponse("bande", f * 2.7, 2.2, taille)

    x = filtrer_variable(x, fente, 0.006) * np.exp(-((temps(duree) - sommet) / (duree * 0.17)) ** 2)
    manche = bande(blanc(h, duree), 250, 900) * courbe(duree, (0, 0), (0.05, 0.5), (duree, 0)) * 0.15
    return finir(x + manche, -22, 0.008, 0.05)


def mouille(h, duree, force=1.0):
    """Chair : claquement mat, puis bulles et déchirures."""
    mat = bas(blanc(h, duree), 900) * chute(duree, 0.018, 0.0008)
    creux = sinus(105 + 130 * np.exp(-temps(duree) / 0.010)) * chute(duree, 0.034, 0.0012)
    enveloppe = courbe(duree, (0, 1), (duree * 0.35, 0.5), (duree, 0))
    bulles = grains(h, duree, 210 * force, 420, 2300, 0.0045, enveloppe)
    dechire = bande(blanc(h, duree), 1200, 5200) * np.clip(lent(h, duree, 120), 0, 1) * enveloppe
    return mat * 1.0 + creux * 0.9 + bulles * 0.13 * force + dechire * 0.22 * force


@son("Combat/CouteauTouche", 3)
def couteau_touche(h, _):
    x = assembler(0.4, (frottement(h, 0.05, 2400, 8000, 300), 0, 0.35), (mouille(h, 0.34, 1.3), 0.022, 1.0))
    return finir(x, -17, 0.001, 0.07)


@son("Combat/ImpactChair", 4)
def impact_chair(h, i):
    x = assembler(0.32, (bas(blanc(h, 0.03), 3800) * chute(0.03, 0.003, 0.0001), 0, 0.6), (mouille(h, 0.3, [0.9, 1.2, 0.7, 1.0][i]), 0.001, 1.0))
    return finir(x, -16, 0.0002, 0.06)


@son("Combat/ImpactDecor", 5)
def impact_decor(h, i):
    duree = 0.6
    x = np.zeros(n(duree))
    poser(x, bas(blanc(h, 0.1), [5200, 3600, 6500, 4200, 5000][i]) * chute(0.1, 0.004, 0.0001), 0, 1.1)
    poser(x, bas(blanc(h, 0.3), 700) * chute(0.3, 0.024, 0.001), 0, 1.0)
    poser(x, sinus(130 + 150 * np.exp(-temps(0.2) / 0.008)) * chute(0.2, 0.02, 0.001), 0, 0.7)
    poser(x, grains(h, 0.5, 260, 900, 6000, 0.0013, courbe(0.5, (0, 1), (0.1, 0.5), (0.5, 0))), 0.012, 0.17)
    if i in (1, 3):  # bois : quelques modes creux
        poser(x, choc(h, [(310, 0.03, 0.8), (690, 0.02, 0.5), (1240, 0.013, 0.35)], 0.25, 3000), 0, 0.6)
    if i == 4:  # ricochet discret
        d = 0.42
        siffle = sinus(np.linspace(2500, 1250, n(d)) * (1 + 0.012 * np.sin(2 * np.pi * 48 * temps(d))))
        siffle = (siffle + 0.8 * bande(blanc(h, d), 1200, 2600)) * courbe(d, (0, 0), (0.05, 1), (d, 0)) ** 1.6
        poser(x, siffle, 0.02, 0.13)
    return finir(x, -17, 0.0002, 0.12)


# === Interface et rounds, en stéréo ================================================================================

def large(x, h, dose=0.25, duree=0.9, grave=0.35, aigu=0.16):
    """Ouvre un son sur deux oreilles : une traîne différente de chaque côté."""
    cotes = [dans_l_espace(x, plein_air(h, duree, grave, aigu), dose) for _ in range(2)]
    return np.array(cotes)


@son("Interface/Survol")
def survol(h, _):
    x = choc(h, [(820, 0.008, 0.6), (1730, 0.005, 0.3)], 0.07, 2600)
    return finir(np.array([x, x]), -31, 0.0006, 0.02)


@son("Interface/Clic")
def clic(h, _):
    x = assembler(0.16, (choc(h, [(520, 0.016, 0.8), (1180, 0.010, 0.4), (2300, 0.006, 0.2)], 0.12, 3400, 180), 0, 1),
                  (acier(h, 0.8, 0.5, 0.1), 0.028, 0.22))
    return finir(large(x, h, 0.12, 0.2, 0.06, 0.03), -23, 0.0004, 0.05)


@son("Interface/Achat")
def achat(h, _):
    x = np.zeros(n(1.0))
    poser(x, choc(h, [(260, 0.03, 0.8), (540, 0.02, 0.5), (1150, 0.01, 0.3)], 0.2, 2600, 120), 0, 0.9)  # tiroir en bois
    for instant, force in [(0.09, 0.5), (0.135, 0.36), (0.20, 0.42), (0.265, 0.25), (0.35, 0.16)]:  # pièces
        modes = [(f * h.uniform(0.96, 1.05), tau, a) for f, tau, a in
                 [(2650, 0.10, 0.5), (4300, 0.08, 0.45), (6150, 0.05, 0.3), (8200, 0.03, 0.15)]]
        poser(x, choc(h, modes, 0.4, 7000), instant, force)
    return finir(large(x, h, 0.2, 0.5, 0.14, 0.08), -22, 0.0004, 0.15)


@son("Interface/Refus")
def refus(h, _):
    coup = choc(h, [(185, 0.05, 1.0), (372, 0.03, 0.5), (640, 0.016, 0.25)], 0.22, 1500, 90)
    x = assembler(0.42, (coup, 0, 1), (coup, 0.13, 0.8))
    return finir(large(x, h, 0.15, 0.3, 0.1, 0.05), -21, 0.0006, 0.08)


def cuivre(h, f, duree, enveloppe, eclat=1.0):
    """Cor lointain : les harmoniques s'ouvrent avec la force du souffle."""
    vibrato = 1 + 0.004 * lent(h, duree, 5)
    phase = 2 * np.pi * np.cumsum(f * vibrato) / FE
    x = np.zeros(len(phase))
    for k in range(1, 15):
        x += np.sin(k * phase + h.uniform(0, 6)) * enveloppe ** (1 + 0.16 * k / eclat) / k ** 0.9
    return x


def tambour(h, f=62, force=1.0):
    d = 1.1
    t = temps(d)
    peau = sinus(f * (1 + 0.9 * np.exp(-t / 0.02))) * np.exp(-t / 0.28) + 0.5 * sinus(f * 1.59, d) * np.exp(-t / 0.14)
    return force * (peau * np.minimum(t / 0.002, 1) + 0.5 * bas(blanc(h, d), 900) * chute(d, 0.02, 0.0008))


@son("Rounds/DebutRound")
def debut_round(h, _):
    duree = 5.2
    x = np.zeros(n(duree))
    for instant, force in [(0, 1.0), (0.42, 0.55), (0.84, 0.9), (2.1, 1.1)]:
        poser(x, tambour(h, 58, force), instant, 0.9)
    souffle = courbe(duree, (0, 0), (0.7, 0.35), (2.1, 1), (2.9, 0.8), (duree, 0))
    accord = sum(cuivre(h, f, duree, souffle) for f in (73.4, 110.0, 116.5, 146.8))  # demi-ton volontaire : la menace
    x += bas(accord, 1300) * 0.17
    # Sifflet de tranchée, porté par le vent.
    d = 1.5
    bille = 1 + 0.030 * np.sign(np.sin(2 * np.pi * 26 * temps(d) + 2 * lent(h, d, 6)))
    sifflet = sinus(2050 * bas(bille, 60)) + 0.5 * bande(blanc(h, d), 1700, 2500)
    sifflet *= courbe(d, (0, 0), (0.06, 1), (1.0, 0.85), (d, 0)) * (1 + 0.3 * lent(h, d, 26))
    poser(x, bas(sifflet, 2600), 0.95, 0.055)
    return finir(large(x, h, 0.6, 2.2, 0.8, 0.3), -16, 0.001, 0.8)


@son("Rounds/FinRound")
def fin_round(h, _):
    duree = 4.2
    x = tambour(h, 55, 0.8)
    x = np.r_[x, np.zeros(n(duree) - len(x))]
    for f, debut, force in [(146.8, 0.0, 1.0), (110.0, 0.35, 0.9), (87.3, 0.9, 0.9), (73.4, 1.5, 1.1)]:
        souffle = courbe(duree, (0, 0), (debut + 0.01, 0), (debut + 0.5, 0.75), (debut + 1.3, 0.5), (duree, 0))
        x += bas(cuivre(h, f, duree, souffle, 0.7), 1000) * 0.17 * force
    x += bande(blanc(h, duree), 200, 900) * courbe(duree, (0, 0), (1.5, 1), (duree, 0)) * 0.05
    return finir(large(x, h, 0.5, 2.0, 0.7, 0.25), -19, 0.001, 0.8)


@son("Rounds/FinPartie")
def fin_partie(h, _):
    duree = 8.0
    x = np.zeros(n(duree))
    cloche = [(0.5, 2.6, 0.5), (1.0, 1.9, 1.0), (1.19, 1.5, 0.7), (1.5, 1.1, 0.35), (2.0, 0.9, 0.5), (2.66, 0.5, 0.25), (3.9, 0.3, 0.12)]
    for instant, force in [(0.0, 1.0), (2.6, 0.75), (5.2, 0.5)]:
        coup = choc(h, [(131 * r, tau, a) for r, tau, a in cloche], 3.0, 1500, etalement=0.0005)
        coup[-n(0.5):] *= np.linspace(1, 0, n(0.5))
        poser(x, coup, instant, force * 0.55)
        poser(x, tambour(h, 46, force), instant, 0.7)
    souffle = courbe(duree, (0, 0), (2.2, 0.8), (4.6, 0.95), (duree, 0))
    glisse = courbe(duree, (0, 1), (4.0, 1), (duree, 0.89))
    x += bas(sum(cuivre(h, f * glisse, duree, souffle, 0.7) for f in (65.4, 98.0, 103.8, 155.6)), 850) * 0.13
    return finir(large(x, h, 0.6, 2.4, 0.9, 0.3), -17, 0.001, 1.2)


# === Map =========================================================================================================

def grincement(h, duree, f1, f2):
    """Bois forcé : la fibre accroche et lâche, chaque lâcher excite la planche."""
    f = np.interp(temps(duree), [0, duree * 0.6, duree], [f1, f2, f1 * 0.8]) * (1 + 0.16 * lent(h, duree, 11))
    phase = np.cumsum(f) / FE
    lachers = np.diff(np.floor(phase), prepend=0) * h.uniform(0.4, 1.0, n(duree))
    x = 0.0
    for centre, q, force in [(410, 9, 1.0), (930, 11, 0.8), (1720, 12, 0.5), (2850, 10, 0.25)]:
        x = x + force * filtrer(lachers, ("bande", centre * h.uniform(0.9, 1.1), q))
    return x / np.max(np.abs(x)) * courbe(duree, (0, 0), (duree * 0.2, 0.8), (duree * 0.7, 1), (duree, 0))


@son("Map/Porte")
def porte(h, _):
    duree = 2.7
    x = np.zeros(n(duree))
    poser(x, grincement(h, 0.62, 62, 118), 0, 0.55)
    poser(x, grincement(h, 0.42, 95, 66), 0.42, 0.35)
    for instant, force in [(0.62, 1.0), (0.80, 0.55), (0.93, 0.75), (1.17, 0.5), (1.42, 0.32), (1.60, 0.2)]:  # planches
        g = h.uniform(0.8, 1.25)
        modes = [(175 * g, 0.055, 1.0), (395 * g, 0.035, 0.7), (810 * g, 0.02, 0.45), (1490 * g, 0.012, 0.25)]
        poser(x, choc(h, modes, 0.35, 2600, 78), instant, force)
    poser(x, bas(blanc(h, 0.8), 320) * chute(0.8, 0.16, 0.01), 0.63, 0.8)
    poser(x, grains(h, 1.5, 210, 500, 4800, 0.002, courbe(1.5, (0, 0.3), (0.15, 1), (0.6, 0.4), (1.5, 0))), 0.6, 0.16)
    return finir(dans_l_espace(x, plein_air(h, 0.7, 0.2, 0.08), 0.35), -15, 0.004, 0.25)


@son("Map/Ambiance")
def ambiance(h, _):
    """Nuit sur la presqu'île : vent, mer, canon au loin. Tout est calculé en rond, donc la boucle n'a pas de couture."""
    fe, duree = 24000, 48.0
    total = int(fe * duree)
    freq = np.fft.rfftfreq(total, 1 / fe)
    t = np.arange(total) / fe

    def tourner(points):
        """Courbe lente et périodique, de 0 à 1."""
        k = np.arange(1, points + 1)
        x = sum(np.sin(2 * np.pi * (i * t / duree + h.random())) / i ** 0.6 for i in k)
        return (x - x.min()) / (x.max() - x.min())

    def souffle(centre, largeur, pente=0.0):
        forme = np.exp(-0.5 * (np.log2(np.maximum(freq, 1) / centre) / largeur) ** 2) * np.maximum(freq, 1) ** pente
        x = np.fft.irfft(np.fft.rfft(h.standard_normal(total)) * forme, total)
        return x / x.std()

    voies = np.zeros((2, total))
    rafales, haute = tourner(9), tourner(14)
    for c in range(2):
        a, b = 0.75 * rafales + 0.25 * tourner(11), 0.7 * haute + 0.3 * tourner(17)
        voies[c] += souffle(230, 0.9) * (0.35 + 0.65 * a) * 0.55
        voies[c] += souffle(620, 0.55) * a ** 2 * 0.34  # le vent force
        voies[c] += souffle(1900, 0.6) * b ** 2.4 * 0.085  # herbes sèches
        voies[c] += souffle(60, 0.6) * (0.4 + 0.6 * a) * 0.35

    # Vagues : cinq dans la boucle, chacune roule puis se retire en chuintant.
    for i in range(5):
        debut = (i + 0.35 * h.random()) * duree / 5
        u = ((t - debut) % duree) / (duree / 5)
        roule = np.where(u < 1.3, np.sin(np.pi * np.clip(u / 1.3, 0, 1)) ** 2.2, 0) * h.uniform(0.7, 1.1)
        retrait = np.where(u < 1.5, np.sin(np.pi * np.clip((u - 0.35) / 1.15, 0, 1)) ** 2, 0)
        cote = h.uniform(0.35, 0.65)
        for c in range(2):
            force = 1.1 * (cote if c else 1 - cote)
            voies[c] += force * (souffle(330, 0.8) * roule * 0.36 + souffle(1500, 0.7) * retrait * 0.085)

    # Canon très lointain : un grondement étalé, sans attaque, puis son roulement.
    for debut, force in [(6.3, 0.8), (7.4, 0.5), (19.0, 1.0), (30.2, 0.55), (31.0, 0.75), (32.3, 0.4), (43.5, 0.9)]:
        u = (t - debut) % duree
        env = np.minimum(u / 0.10, 1) ** 2 * (np.exp(-u / 0.45) + 0.4 * np.exp(-u / 2.0)) * (u < 16)
        cote = h.uniform(0.3, 0.7)
        coup = souffle(66, 0.55) + 0.35 * souffle(150, 0.5)
        for c in range(2):
            decale = np.roll(coup, int((c - 0.5) * 180 * (cote - 0.5)))
            voies[c] += decale * env * force * 1.25 * (cote if c else 1 - cote)

    voies -= voies.mean(axis=1, keepdims=True)
    voies *= 10 ** (-25 / 20) / np.sqrt((voies ** 2).mean())
    return np.tanh(voies * 1.05), fe


# === Explosifs ===================================================================================================

@son("Explosifs/Explosion", 3)
def explosion(h, i):
    duree = 0.9
    t = temps(duree)
    onde = (1 - t / 0.006) * np.exp(-1.2 * t / 0.006) * np.minimum(t / 0.0001, 1)
    boule = bas(blanc(h, duree), [520, 430, 620][i], 2) * chute(duree, 0.16, 0.002)
    fendu = bas(haut(blanc(h, duree), 500), 6500) * chute(duree, 0.02, 0.0002)
    poussee = sinus([46, 41, 52][i] * (1 + 2.4 * np.exp(-t / 0.03))) * chute(duree, 0.22, 0.003)
    sec = saturer(1.8 * onde + 2.2 * boule / np.max(np.abs(boule)) + 0.8 * fendu + 1.3 * poussee, 1.8)
    x = dans_l_espace(sec, plein_air(h, 2.6, 0.7, 0.18, [(0.35, 0.5, 700), (0.8, 0.35, 500), (1.4, 0.2, 380)]), 0.7)
    retombees = courbe(1.8, (0, 0), (0.25, 1), (0.8, 0.5), (1.8, 0))
    poser(x, grains(h, 1.8, 240, 500, 5200, 0.002, retombees), 0.15, 0.12)
    return finir(x, -7, 0.0001, 0.6)


@son("Explosifs/Rebond", 2)
def rebond(h, _):
    x = assembler(0.3, (choc(h, [(520, 0.02, 0.8), (1350, 0.012, 0.4)], 0.2, 2600, 120), 0, 1), (acier(h, 1.4, 0.8), 0.001, 0.4),
                  (grains(h, 0.2, 260, 900, 5000), 0.004, 0.12))
    return finir(x, -21, 0.0002, 0.05)


@son("Explosifs/ObusChute")
def obus_chute(h, _):
    """Sifflement qui descend et grossit : il dit qu'il faut bouger."""
    duree = 1.9
    t = temps(duree)
    f = np.interp(t, [0, duree], [1900, 620]) * (1 + 0.006 * np.sin(2 * np.pi * 31 * t))
    force = (t / duree) ** 2.2
    x = (sinus(f) + 0.35 * sinus(f * 2.01) + 1.1 * filtrer_variable(blanc(h, duree), lambda s, n_: reponse("bande", np.interp(s, [0, duree], [2100, 700]), 5, n_))) * force
    return finir(dans_l_espace(x, plein_air(h, 0.6, 0.2, 0.08), 0.3), -15, 0.05, 0.04)


@son("Explosifs/Mortier")
def mortier(h, _):
    duree = 0.6
    t = temps(duree)
    tube = choc(h, [(118, 0.10, 1.0), (247, 0.07, 0.7), (395, 0.045, 0.4), (702, 0.03, 0.2)], duree, 1600, 62)
    souffle = bas(blanc(h, duree), 900) * chute(duree, 0.05, 0.002)
    pousse = sinus(70 * (1 + 1.8 * np.exp(-t / 0.02))) * chute(duree, 0.12, 0.002)
    x = saturer(0.9 * tube + 1.3 * souffle + 1.2 * pousse, 1.5)
    return finir(dans_l_espace(x, plein_air(h, 1.4, 0.4, 0.12, [(0.4, 0.35, 600)]), 0.5), -11, 0.0002, 0.3)


# === Machines ====================================================================================================

def crepitement(h, duree, densite, enveloppe=None):
    """Arc électrique : petites décharges serrées, au rythme du courant."""
    secteur = np.clip(np.sin(2 * np.pi * 50 * temps(duree)), 0, 1) ** 3
    x = haut(blanc(h, duree), 1800) * secteur * np.clip(lent(h, duree, 18) + 0.3, 0, None)
    x += grains(h, duree, densite, 1800, 9000, 0.0007, enveloppe) * 0.5
    return x * (1 if enveloppe is None else enveloppe)


@son("Machines/Courant")
def courant(h, _):
    duree = 4.2
    x = np.zeros(n(duree))
    poser(x, frottement(h, 0.18, 700, 3600, 160), 0, 0.5)
    poser(x, acier(h, 2.2, 1.6, 0.6, 105), 0.17, 1.3)
    poser(x, crepitement(h, 0.5, 260, courbe(0.5, (0, 1), (0.15, 0.6), (0.5, 0))), 0.18, 0.9)
    monte = courbe(duree, (0, 0), (0.25, 0), (2.4, 1), (3.4, 0.8), (duree, 0))
    f = np.interp(temps(duree), [0, 0.25, 2.6, duree], [18, 18, 50, 50])
    dynamo = sum(sinus(f * k) * a for k, a in [(1, 0.5), (2, 1.0), (3, 0.35), (4, 0.5), (6, 0.22), (8, 0.12)])
    x += (dynamo + 0.6 * bande(blanc(h, duree), 300, 1500) * (0.6 + 0.4 * sinus(f / 2))) * monte * 0.22
    return finir(large(x, h, 0.3, 0.9, 0.3, 0.12), -17, 0.002, 0.4)


@son("Machines/Levier")
def levier(h, _):
    x = assembler(0.7, (frottement(h, 0.2, 600, 3200, 120), 0, 0.5), (acier(h, 1.9, 1.3, 0.4, 130), 0.19, 1.1), (acier(h, 1.1, 0.9), 0.215, 0.4))
    return finir(dans_l_espace(x, plein_air(h, 0.4, 0.12, 0.05), 0.25), -17, 0.001, 0.1)


@son("Machines/CaisseOuverture")
def caisse_ouverture(h, _):
    x = assembler(1.1, (acier(h, 1.2, 0.9), 0.0, 0.6), (acier(h, 0.9, 0.7), 0.09, 0.4), (grincement(h, 0.55, 80, 150), 0.14, 0.6),
                  (choc(h, [(160, 0.05, 1.0), (340, 0.03, 0.6), (720, 0.016, 0.3)], 0.3, 2000, 80), 0.68, 0.9))
    return finir(dans_l_espace(x, plein_air(h, 0.4, 0.12, 0.05), 0.25), -17, 0.001, 0.1)


@son("Machines/CaisseTirage")
def caisse_tirage(h, _):
    """Boîte à musique fatiguée : des notes au hasard, dans une gamme sans demi-ton, de plus en plus espacées."""
    duree = 3.3
    x = np.zeros(n(duree))
    gamme = [587.3, 659.3, 784.0, 880.0, 1046.5, 1174.7, 1318.5, 1568.0]
    instant, pas_ = 0.0, 0.085
    while instant < 2.95:
        f = gamme[h.integers(len(gamme))] * h.uniform(0.994, 1.006)
        lame = choc(h, [(f, 0.22, 1.0), (f * 2.76, 0.07, 0.35), (f * 5.4, 0.03, 0.15)], 0.6, 6000, etalement=0.0005)
        poser(x, lame, instant, h.uniform(0.6, 1.0))
        poser(x, acier(h, 0.6, 0.3, 0.05), instant, 0.08)
        instant += pas_
        pas_ *= 1.045
    return finir(dans_l_espace(x, plein_air(h, 0.8, 0.25, 0.12), 0.3), -19, 0.001, 0.3)


@son("Machines/CaisseArme")
def caisse_arme(h, _):
    x = np.zeros(n(1.6))
    for i, f in enumerate([587.3, 880.0, 1174.7]):
        poser(x, choc(h, [(f, 0.4, 1.0), (f * 2.76, 0.12, 0.3)], 1.2, 5000, etalement=0.0005), 0.05 * i, 0.5)
    poser(x, acier(h, 1.2, 1.0, 0.4, 150), 0.0, 0.9)
    return finir(dans_l_espace(x, plein_air(h, 0.7, 0.25, 0.1), 0.3), -18, 0.0005, 0.3)


@son("Machines/CaisseDepart")
def caisse_depart(h, _):
    """Fusée : elle crache, puis s'éloigne en sifflant."""
    duree = 3.6
    t = temps(duree)
    jet = bande(blanc(h, duree), 250, 4200) * courbe(duree, (0, 0), (0.25, 1), (1.3, 0.8), (duree, 0)) * (1 + 0.4 * lent(h, duree, 40))
    f = np.interp(t, [0, 0.5, duree], [700, 900, 2300]) * (1 + 0.01 * np.sin(2 * np.pi * 17 * t))
    siffle = sinus(f) * courbe(duree, (0, 0), (0.4, 0.6), (1.6, 0.8), (duree, 0)) * 0.35
    x = jet + siffle + sinus(55, duree) * courbe(duree, (0, 0), (0.1, 1), (1.0, 0.3), (duree, 0)) * 0.6
    poser(x, crepitement(h, 0.3, 300), 0, 0.7)
    return finir(dans_l_espace(x, plein_air(h, 1.2, 0.35, 0.12), 0.4), -14, 0.004, 0.5)


@son("Machines/Forge")
def forge(h, _):
    x = np.zeros(n(3.0))
    enclume = [(1480, 0.35, 1.0), (2360, 0.24, 0.6), (3810, 0.14, 0.4), (5470, 0.08, 0.2)]
    for instant, force in [(0.0, 0.9), (0.42, 1.0), (0.84, 1.1)]:
        poser(x, choc(h, enclume, 0.9, 7000, 170), instant, force * 0.6)
        poser(x, grains(h, 0.25, 200, 2500, 9000), instant + 0.01, 0.1)
    trempe = haut(blanc(h, 1.5), 1500) * courbe(1.5, (0, 0), (0.06, 1), (0.5, 0.5), (1.5, 0)) + grains(h, 1.5, 300, 700, 3000, 0.004) * 0.25
    poser(x, trempe, 1.35, 0.35)
    return finir(large(x, h, 0.25, 0.8, 0.25, 0.1), -16, 0.0005, 0.3)


@son("Machines/Piege", 2)
def piege(h, _):
    duree = 2.0
    secteur = sum(sinus(50 * k, duree) * a for k, a in [(1, 0.4), (2, 1.0), (3, 0.5), (4, 0.6), (6, 0.35), (9, 0.2)])
    x = saturer(secteur, 2.0) * 0.35 + crepitement(h, duree, 220) * 1.6
    x *= courbe(duree, (0, 0), (0.05, 1), (duree - 0.1, 1), (duree, 0))
    return finir(dans_l_espace(x, plein_air(h, 0.3, 0.1, 0.05), 0.2), -17, 0.004, 0.08)


@son("Machines/Planche", 3)
def planche(h, i):
    x = np.zeros(n(0.6))
    for instant, force in [(0.0, 0.8), ([0.19, 0.17, 0.21][i], 1.0)]:
        clou = [(2300 * h.uniform(0.9, 1.1), 0.02, 0.5), (3900, 0.012, 0.3)]
        bois = [(210 * h.uniform(0.9, 1.15), 0.04, 1.0), (470, 0.025, 0.6), (980, 0.013, 0.35)]
        poser(x, choc(h, bois, 0.3, 3200, 90), instant, force)
        poser(x, choc(h, clou, 0.15, 8000), instant, force * 0.4)
    return finir(dans_l_espace(x, plein_air(h, 0.4, 0.12, 0.05), 0.25), -16, 0.0004, 0.08)


@son("Machines/PlancheArrachee", 3)
def planche_arrachee(h, i):
    x = np.zeros(n(0.9))
    poser(x, grincement(h, 0.3, [70, 90, 60][i], 160), 0, 0.6)
    poser(x, bas(haut(blanc(h, 0.12), 500), 5200) * chute(0.12, 0.012, 0.0003), 0.27, 1.6)
    poser(x, choc(h, [(260, 0.05, 1.0), (610, 0.03, 0.7), (1350, 0.015, 0.4)], 0.35, 4200, 95), 0.27, 1.0)
    poser(x, grains(h, 0.4, 160, 800, 4200, 0.002, courbe(0.4, (0, 1), (0.4, 0))), 0.29, 0.2)
    poser(x, choc(h, [(190, 0.04, 1.0), (430, 0.025, 0.5)], 0.25, 1800, 70), 0.58, 0.5)
    return finir(dans_l_espace(x, plein_air(h, 0.5, 0.15, 0.06), 0.3), -15, 0.002, 0.1)


@son("Machines/Ramasser")
def ramasser(h, _):
    x = assembler(0.5, (frottement(h, 0.22, 500, 3200, 60), 0, 0.6), (acier(h, 0.8, 0.6), 0.12, 0.35), (acier(h, 1.1, 0.5), 0.2, 0.25))
    return finir(x, -21, 0.002, 0.08)


@son("Machines/Fabriquer")
def fabriquer(h, _):
    x = np.zeros(n(1.5))
    for i in range(6):
        poser(x, acier(h, 0.8 + 0.05 * i, 0.4, 0.1), 0.06 * i, 0.35)
    poser(x, choc(h, [(230, 0.04, 1.0), (520, 0.02, 0.6)], 0.25, 2800, 100), 0.45, 0.8)
    poser(x, frottement(h, 0.25, 700, 3800, 120), 0.6, 0.4)
    poser(x, acier(h, 1.4, 1.2, 0.4, 150), 0.9, 1.1)
    return finir(dans_l_espace(x, plein_air(h, 0.4, 0.12, 0.05), 0.2), -17, 0.0005, 0.15)


@son("Machines/Cable")
def cable(h, _):
    """Poulie sur le câble : un chant de métal qui monte avec la vitesse, puis l'arrêt."""
    duree = 3.0
    t = temps(duree)
    vitesse = np.interp(t, [0, 0.9, 2.4, 2.75, duree], [0.25, 1, 1, 0.2, 0])
    chant = sum(sinus(vitesse * f * (1 + 0.01 * lent(h, duree, 30))) * a for f, a in [(410, 0.7), (823, 0.5), (1290, 0.35), (2110, 0.15)])
    x = (chant * 0.3 + bande(blanc(h, duree), 900, 5200) * 0.7 * (0.6 + 0.4 * sinus(vitesse * 23))) * vitesse
    poser(x, acier(h, 1.6, 1.3, 0.4, 120), 2.7, 0.7)
    return finir(large(x, h, 0.2, 0.5, 0.15, 0.08), -17, 0.02, 0.15)


# === Équipe, en stéréo ===========================================================================================

def clairon(h, notes, duree, douceur=1500):
    """Notes de clairon : (hauteur, instant, durée, force)."""
    x = np.zeros(n(duree))
    for f, instant, longueur, force in notes:
        souffle = courbe(longueur, (0, 0), (min(0.05, longueur * 0.3), 1), (longueur * 0.75, 0.8), (longueur, 0))
        poser(x, bas(cuivre(h, f, longueur, souffle, 1.3), douceur), instant, 0.2 * force)
    return x


@son("Equipe/Atout")
def atout(h, _):
    x = np.zeros(n(2.4))
    bouchon = sinus(420 + 900 * np.minimum(temps(0.09) / 0.05, 1)) * chute(0.09, 0.025, 0.001)
    poser(x, bouchon, 0.0, 0.9)
    poser(x, bas(blanc(h, 0.05), 3000) * chute(0.05, 0.006), 0.01, 0.6)
    for i in range(3):  # trois gorgées
        d = 0.16
        goutte = sinus(np.interp(temps(d), [0, d], [190, 420 + 40 * i])) * courbe(d, (0, 0), (0.04, 1), (d, 0))
        poser(x, goutte + 0.3 * bande(blanc(h, d), 300, 1400) * courbe(d, (0, 0), (0.05, 1), (d, 0)), 0.32 + 0.24 * i, 0.6)
    for i, f in enumerate([196.0, 293.7, 392.0, 493.9]):
        voix = (sinus(f, 1.4) + 0.3 * sinus(2 * f, 1.4)) * courbe(1.4, (0, 0), (0.3 + 0.08 * i, 1), (1.4, 0))
        poser(x, voix, 0.95, 0.12)
    return finir(large(x, h, 0.35, 1.0, 0.4, 0.15), -20, 0.0005, 0.3)


@son("Equipe/Bonus")
def bonus(h, _):
    x = clairon(h, [(293.7, 0.0, 0.16, 0.9), (392.0, 0.15, 0.16, 1.0), (587.3, 0.30, 0.9, 1.1), (392.0, 0.30, 0.9, 0.6)], 1.4)
    poser(x, tambour(h, 78, 0.6), 0.30, 0.8)
    return finir(large(x, h, 0.4, 1.3, 0.45, 0.18), -17, 0.001, 0.4)


@son("Equipe/DefiReussi")
def defi_reussi(h, _):
    notes = [(392.0, 0.0, 0.14, 0.9), (392.0, 0.16, 0.14, 0.9), (493.9, 0.32, 0.14, 1.0), (587.3, 0.48, 1.0, 1.1), (392.0, 0.48, 1.0, 0.7), (293.7, 0.48, 1.0, 0.6)]
    x = clairon(h, notes, 1.7)
    for instant in (0.0, 0.16, 0.32, 0.48):
        poser(x, tambour(h, 82, 0.4), instant, 0.7)
    return finir(large(x, h, 0.4, 1.4, 0.45, 0.18), -17, 0.001, 0.4)


@son("Equipe/DefiManque")
def defi_manque(h, _):
    x = clairon(h, [(293.7, 0.0, 0.35, 0.8), (277.2, 0.34, 0.35, 0.8), (220.0, 0.68, 1.0, 0.9)], 1.9, 900)
    return finir(large(x, h, 0.4, 1.3, 0.45, 0.18), -21, 0.001, 0.4)


@son("Equipe/Marchand")
def marchand(h, _):
    """Grelots d'un attelage qui s'arrête."""
    x = np.zeros(n(2.6))
    for i in range(16):
        instant = 0.02 + 0.13 * i * (1 + 0.012 * i) + h.uniform(-0.012, 0.012)
        modes = [(f * h.uniform(0.97, 1.03), tau, a) for f, tau, a in [(2480, 0.16, 0.8), (3720, 0.11, 0.5), (5650, 0.06, 0.25)]]
        poser(x, choc(h, modes, 0.6, 9000), instant, (0.9 if i % 4 == 0 else 0.5) * (1 - i / 22))
    return finir(large(x, h, 0.3, 0.9, 0.3, 0.14), -22, 0.001, 0.4)


@son("Equipe/Repere")
def repere(h, _):
    d = 0.34
    f = np.interp(temps(d), [0, 0.12, 0.14, d], [1650, 1700, 2250, 2300])
    x = (sinus(f) + 0.2 * bande(blanc(h, d), 1500, 2600)) * courbe(d, (0, 0), (0.02, 1), (0.13, 0.3), (0.16, 1), (d, 0))
    return finir(large(x, h, 0.25, 0.5, 0.15, 0.08), -25, 0.002, 0.08)


@son("Equipe/Brume")
def brume(h, _):
    """Corne de brume, au large."""
    duree = 4.6
    x = np.zeros(n(duree))
    for instant, longueur in [(0.0, 1.5), (1.9, 2.1)]:
        souffle = courbe(longueur, (0, 0), (0.25, 1), (longueur - 0.4, 0.9), (longueur, 0))
        poser(x, bas(cuivre(h, 87.3, longueur, souffle, 0.8) + 0.8 * cuivre(h, 116.5, longueur, souffle, 0.8), 620), instant, 0.3)
    return finir(large(x, h, 0.7, 2.0, 0.8, 0.25), -18, 0.004, 0.9)


@son("Equipe/Alerte")
def alerte(h, _):
    """Trois coups de sifflet de tranchée : à couvert."""
    x = np.zeros(n(2.2))
    for instant, d in [(0.0, 0.35), (0.48, 0.35), (0.96, 0.8)]:
        bille = bas(1 + 0.035 * np.sign(np.sin(2 * np.pi * 29 * temps(d) + 2 * lent(h, d, 6))), 60)
        coup = (sinus(2350 * bille) + 0.5 * bande(blanc(h, d), 2000, 2900)) * courbe(d, (0, 0), (0.03, 1), (d * 0.8, 0.9), (d, 0))
        poser(x, bas(coup, 3400), instant, 0.6)
    return finir(large(x, h, 0.5, 1.6, 0.5, 0.2), -19, 0.002, 0.5)


def principal():
    voulu = sys.argv[1].lower() if len(sys.argv) > 1 else ""
    if not prises.installer(SONS):
        sys.exit("Enregistrements introuvables : la variable PRISES doit donner leur dossier (voir prises.py).")
    for nom, (recette, i) in SONS.items():
        if voulu not in nom.lower():
            continue
        h = np.random.default_rng(zlib.crc32(nom.encode()))
        x = recette(h, i)
        x, fe = x if isinstance(x, tuple) else (x, FE)
        ecrire(os.path.join(SORTIE, nom + ".wav"), x, fe, h)
        print(f"{nom:28s} {x.shape[-1] / fe:5.2f} s  crête {20 * np.log10(np.abs(x).max() + 1e-9):6.1f} dB  "
              f"niveau {20 * np.log10(niveau(x, fe) if fe == FE else np.sqrt((x ** 2).mean())):6.1f} dB")


if __name__ == "__main__":
    principal()
