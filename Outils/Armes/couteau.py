"""Couteau de tranchée taillé dans une baïonnette de Mauser ottoman : lame raccourcie, garde à quillon recourbé.

Dessin : +z vers la pointe, tranchant vers le bas (−y), z = 0 à la garde. Millimètres.
"""
import math

import forge as f
from cuisson import Modele

LAME = 188.0
MANCHE = -118.0
TRIANGLES_LOINTAIN = 420


def section_lame(z):
    """Dos plat, gorge sur les flancs, tranchant en bas."""
    t = max(0.0, (z - 118.0) / (LAME - 118.0))
    # La pointe est au tiers haut : le dos plonge un peu, le tranchant remonte.
    dos = 11.2 - 6.6 * t ** 2.6
    fil = -13.2 + 17.6 * t ** 1.9
    demi = 2.45 * (1 - 0.72 * t ** 1.5)
    haut = dos - fil
    gorge = demi - 1.35 * min(1.0, max(0.0, (z - 6) / 6)) * max(0.0, 1 - max(0.0, (z - 128) / 16)) ** 0.7
    droite = [(0.22, fil), (demi * 0.62, fil + haut * 0.17), (demi, fil + haut * 0.42), (gorge, fil + haut * 0.50),
              (gorge, fil + haut * 0.77), (demi, fil + haut * 0.85), (demi * 0.92, dos)]
    return [(x, y, z) for x, y in droite + [(-x, y) for x, y in reversed(droite)]]


def lame():
    stations = [-6, 0, 6, 9, 12, 45, 85, 118, 130, 138, 144, 152, 161, 170, 178, 184]
    corps = f.loft([section_lame(z) for z in stations] + [[(0.0, 4.5, LAME)]], "acier_lame")
    return [corps]


def garde():
    """Croisière d'acier : quillon recourbé dessous, bague de canon sciée et limée dessus."""
    contour = f.spline([(-8.5, 12.0), (-5.0, 15.0), (0.0, 15.6), (5.0, 15.0), (8.5, 12.0), (9.2, 0.0), (8.6, -13.0), (6.0, -20.0), (4.6, -27.0),
                        (4.0, -34.0), (0.0, -37.6), (-4.0, -34.0), (-4.6, -27.0), (-6.0, -20.0), (-8.6, -13.0), (-9.2, 0.0)], 2, ferme=True)
    croisiere = f.galet(contour, -6.4, 0.6, "acier_bleui", 1.3, 1, plan="xy")
    # Le quillon revient vers la lame.
    f.deformer(croisiere, lambda x, y, z: (x, y, z + (max(0.0, -16.0 - y) / 21.0) ** 1.6 * 13.0))
    bouton = f.tour([(0, 0), (0.6, 2.6), (2.4, 4.4), (4.8, 5.0), (7.2, 4.4), (9.0, 2.6), (9.6, 0)], 12, "acier_bleui")
    f.deplacer(bouton, 0, -37.0, 5.6)
    return [croisiere, bouton]


def manche():
    """Plaquettes de noyer rivetées de chaque côté de la soie, pommeau d'acier."""
    haut = [(-6.0, 11.0), (-30.0, 10.4), (-60.0, 11.6), (-86.0, 11.2), (-97.0, 11.8)]
    bas = [(-97.0, -14.0), (-84.0, -11.6), (-58.0, -13.6), (-30.0, -11.4), (-6.0, -12.4)]
    contour = f.spline(haut, 3)[:-1] + [haut[-1]] + f.spline(bas, 3)[:-1] + [bas[-1]]
    soie = f.galet(contour, -2.6, 2.6, "acier_bleui", 0.3, 1)
    coques = [soie]
    for cote in (1, -1):
        coques.append(f.galet(contour, 2.2 * cote, 10.2 * cote, "bois", 5.4, 3, cotes=(False, True)))
        for z in (-26.0, -72.0):
            rivet = f.tour([(0, 4.4), (1.0, 4.4), (1.6, 3.6), (1.9, 0)], 14, "laiton")
            f.tourner(rivet, 90 * cote, "Y")
            coques.append(f.deplacer(rivet, 9.0 * cote, -0.6, z))
    tete = f.spline([(-96.0, 12.6), (-104.0, 14.0), (-113.0, 14.6), (-117.6, 11.4), (-118.0, 2.0), (-117.0, -9.0), (-112.0, -17.0), (-104.0, -19.6),
                     (-98.0, -16.6)], 2) + [(-96.0, -14.6)]
    coques.append(f.galet(tete, -9.6, 9.6, "acier_bleui", 2.2, 2))
    # Rainure du tenon de baïonnette et son poussoir.
    f.couper(coques[-1], f.boite(-3.4, 3.4, 7.0, 30.0, -130.0, -100.0, "acier_bleui"))
    coques.append(f.cylindre((9.0, 1.5, -107.5), (12.0, 1.5, -107.5), 3.4, "acier_blanc", 12, 0.6))
    return coques


def construire():
    m = Modele("Couteau", 1024, arrondi=0.30, occlusion=9.0)
    m.origine = (0, 0, -52.0)
    m.piece("Corps", lame() + garde() + manche())
    # Tenu comme un marteau : la lame sort du côté du pouce, penchée de 25° vers l'avant, tranchant devant les phalanges.
    m.repere("prise", *m.origine, 90 - 25, 0, 0)
    m.repere("pointe", 0, 4.5, LAME)
    m.repere("baseLame", 0, 0, 1.0)
    return m


VUES = [((0, 0, 35), 160, 0, -90), ((0, 0, 35), 160, 0, 90), ((0, 0, -40), 95, 18, 225), ((0, 0, 120), 90, 25, 215), ((0, -5, -100), 60, 25, 40)]
