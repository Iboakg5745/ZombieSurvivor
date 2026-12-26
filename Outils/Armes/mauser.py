"""Fusil Mauser M1903 ottoman, calibre 7,65 x 53 mm : 1240 mm de long, canon de 740 mm, mécanisme du modèle 98.

Dessin : z = 0 au fond de la chambre (face avant du verrou fermé), z = 740 à la bouche, y = 0 dans l'axe du canon.
Le levier est coudé, comme sur les versions courtes : celui du fusil long réglementaire était droit.
"""
import math

import forge as f
from cuisson import Modele

CANON = 740.0
CROSSE = -500.0
COURSE = -108.0        # recul du verrou : la cartouche entière sort de la chambre
RELEVAGE = 90.0        # degrés
VISEE = 24.2           # hauteur de la ligne de mire
PONT = (-140.0, -104.0)
ALESAGE = 11.1         # passage du verrou et de son extracteur
TRIANGLES_LOINTAIN = 2000

# ---------------------------------------------------------------- monture

# z, dessus, dessous, hauteur du plus large, demi-largeur, exposant du haut, exposant du bas
BOIS = [
    (-500, -42.0, -163.0, -97, 21.6, 2.7, 2.7), (-470, -40.4, -153.0, -92, 21.9, 2.6, 2.6),
    (-420, -36.4, -136.8, -84, 21.7, 2.5, 2.5), (-370, -30.8, -120.4, -73, 20.8, 2.4, 2.4),
    (-332, -25.0, -107.6, -63, 19.5, 2.3, 2.3), (-306, -20.6, -98.0, -56, 18.4, 2.2, 2.3),
    (-290, -19.0, -91.6, -51, 17.8, 2.1, 2.25), (-272, -20.4, -86.0, -50, 17.3, 2.1, 2.2),
    (-257, -21.8, -81.6, -49, 17.0, 2.1, 2.2), (-245, -21.4, -76.4, -46, 17.0, 2.1, 2.2),
    (-231, -19.4, -67.0, -41, 17.5, 2.1, 2.2), (-216, -16.4, -57.0, -36, 18.6, 2.2, 2.3),
    (-200, -13.2, -49.2, -31, 20.0, 2.4, 2.5), (-186, -10.2, -45.0, -27, 21.3, 2.8, 2.8),
    (-168, -6.2, -43.6, -23, 22.3, 3.4, 3.0), (-145, -3.6, -43.6, -20, 22.9, 4.2, 3.2),
    (-100, -3.0, -43.6, -19, 23.2, 4.6, 3.2), (-20, -2.2, -43.6, -19, 23.0, 4.6, 3.2),
    (20, -0.8, -42.0, -18, 22.4, 4.6, 3.0), (52, 0.4, -38.0, -16, 21.4, 4.4, 2.7),
    (92, 1.0, -34.8, -14, 20.2, 4.2, 2.5), (140, 1.2, -32.8, -13, 19.3, 4.0, 2.4),
    (240, 1.2, -30.4, -12, 17.8, 4.0, 2.4), (400, 1.0, -27.4, -11, 15.9, 4.0, 2.3),
    (560, 0.6, -25.0, -10, 14.3, 4.0, 2.3), (650, 0.4, -23.6, -10, 13.4, 4.0, 2.3),
]
BOUT_BOIS = 669.2


def section_bois(z, n=20, serre=0.0):
    """Contour (x, y) de la monture. serre : retrait, négatif pour l'entourer d'une bague."""
    haut, bas, milieu, demi, eh, eb = f.interpoler(BOIS, z)
    points = []
    for i in range(n):
        a = 2 * math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        e = 2 / (eh if s >= 0 else eb)
        points.append((demi * math.copysign(abs(c) ** e, c),
                       milieu + ((haut - milieu) if s >= 0 else (milieu - bas)) * math.copysign(abs(s) ** e, s)))
    return f.retrait(points, serre) if serre else points


def _plaque(x, y, z):
    """La plaque de couche n'est pas tout à fait perpendiculaire au canon."""
    return (x, y, z + (-102 - y) * 0.03 if z < -480 else z)


def _rainure(cote):
    """Rainure pour les doigts, le long du fût."""
    anneaux = []
    for i in range(11):
        t = i / 10
        z = 30 + 208 * t
        k = max(0.04, min(1.0, 7 * min(t, 1 - t)) ** 0.5)
        demi = f.interpoler(BOIS, z)[3]
        anneaux.append([(cote * (demi + 1.7 + 4.2 * k * math.cos(2 * math.pi * j / 10)),
                         -11.5 + 6.0 * k * math.sin(2 * math.pi * j / 10), z) for j in range(10)])
    return f.loft(anneaux, "bois")


def monture():
    stations = [-500, -497.5, -440, -385, -340, -312, -294, -278, -264, -252, -240, -226, -211, -196, -180, -160, -100, -20, 20, 52,
                92, 140, 240, 440, 660, 665, 668, BOUT_BOIS]
    anneaux = []
    for z in stations:
        serre = {-500: 1.0, 665: 1.1, 668: 3.0, BOUT_BOIS: 5.0}.get(z, 0.0)
        anneaux.append([(x, y, z) for x, y in section_bois(z, serre=serre)])
    bois = f.loft(anneaux, "bois")

    # Logements : boîtier, passage du verrou derrière le pont, canon.
    f.couper(bois, f.tour([(PONT[0] - 1, 17.9), (18.0, 17.9)], 28, "bois"),
             f.tour([(-207.0, 13.2), (PONT[0] + 1, 13.2)], 20, "bois"),
             f.tour([(17.0, 16.1), (62.0, 15.9), (140.0, 13.4), (470.0, 10.4), (700.0, 9.3)], 20, "bois"))
    # Puits du magasin, garni d'acier.
    f.couper(bois, f.boite(-11.6, 11.6, -41.0, 12.0, -103.0, -21.0, "acier_bleui"))
    # Encoche sous le levier, et rainures pour les doigts.
    f.couper(bois, f.cylindre((14, -1.5, -143.5), (30, -1.5, -143.5), 9.0, "bois", 14))
    f.couper(bois, _rainure(1), _rainure(-1))
    f.deformer(bois, _plaque)
    coques = [bois]

    # Garde-main : demi-tube posé sur le fût.
    anneaux = []
    for z, e in ((137.0, 0.9), (138.5, 0.0), (240.0, 0.0), (340.0, 0.0), (438.0, 0.0), (440.0, 1.1)):
        demi = f.interpoler(BOIS, z)[3] * 0.90 - e
        haut = 16.6 - (z - 137) * 0.0085 - e
        dessus = [(demi * math.cos(a), -2.0 + (haut + 2.0) * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]
        anneaux.append([(x, y, z) for x, y in dessus + [(-demi + 0.4, -6.0), (demi - 0.4, -6.0)]])
    coques.append(f.loft(anneaux, "bois"))

    # Plaque de couche et ses deux vis.
    bout = [[(x, y, z) for x, y in section_bois(-500, serre=e)] for z, e in ((-499.6, 0.5), (-502.6, 0.5), (-504.0, 1.8))]
    coques.append(f.deformer(f.loft(bout, "acier_bleui"), _plaque))
    for y in (-60.0, -143.0):
        tete = f.tourner(f.vis(0, 0, 0, 4.2, 0.6, "acier_bleui", 1, 20 if y > -100 else -50, 1.0, 10), 90, "Y")
        f.deplacer(tete, 0, y, -504.0)
        coques.append(f.deformer(tete, _plaque))
    return coques


# ---------------------------------------------------------------- boîtier et canon

def boitier():
    avant = f.tour([(-22.0, ALESAGE), (-22.0, 17.3), (-21.2, 18.0), (16.4, 18.0), (18.0, 16.8), (18.0, 14.8), (0.6, 14.8),
                    (0.6, ALESAGE)], 24, "acier_bleui", boucle=True)
    pont = f.tour([(PONT[0], ALESAGE), (PONT[0], 16.6), (PONT[0] + 1.0, 17.6), (PONT[1] - 0.8, 17.6), (PONT[1], 16.9),
                   (PONT[1], ALESAGE)], 24, "acier_bleui", boucle=True)
    # Guide de la lame-chargeur, sur le devant du pont.
    guide = f.galet([(-12.4, 9.0)] + [(-12.4, 17.6), (-11.0, 20.6), (-8.6, 21.6), (8.6, 21.6), (11.0, 20.6), (12.4, 17.6), (12.4, 9.0)],
                    -117.0, PONT[1] - 0.2, "acier_bleui", 0.8, 1, plan="xy")
    f.couper(guide, f.boite(-7.3, 7.3, 9.5, 30.0, -108.6, -100.0, "acier_blanc"), f.boite(-5.2, 5.2, 14.0, 30.0, -120.0, -100.0, "acier_bleui"))

    # Flancs de la fenêtre de chargement : le gauche monte plus haut.
    def flanc(cote, haut):
        dehors = f.arc(0, 0, 17.7, math.degrees(math.asin(haut / 17.7)), -50, 8)
        dedans = [(7.4, -13.6), (7.4, -8.2), (9.6, -5.8), (10.4, haut)]
        return f.galet([(x * cote, y) for x, y in dehors + dedans], PONT[1] - 2, -20.0, "acier_bleui", plan="xy")

    gauche, droite = flanc(-1, 8.4), flanc(1, -1.2)
    f.biseau(gauche, 0.7)
    f.biseau(droite, 0.7)
    # Encoche pour le pouce qui pousse les cartouches.
    f.couper(gauche, f.galet(f.rectangle(-101.0, -62.0, 1.8, 30.0, (8.0, 8.0, 0, 0), 5), -30, -6, "acier_bleui"))
    coques = [avant, pont, gauche, droite]
    # Coulisses des tenons, visibles verrou ouvert.
    for o in (avant, pont, gauche):
        f.couper(o, f.boite(-14.2, 14.2, -5.8, 5.8, PONT[0] - 5, -1.0, "acier_bleui"))
    coques.append(guide)

    # Queue de culasse, qui descend dans la poignée, et sa vis.
    anneaux = []
    for z, haut, demi in ((-136, -9.4, 10.4), (-160, -9.4, 9.4), (-182, -10.0, 7.8), (-197, -12.2, 6.8), (-207, -14.4, 5.4), (-211, -15.2, 2.6)):
        anneaux.append([(x, y, z) for x, y in f.rectangle(-demi, demi, haut - 7, haut, (0, 0, 1.1, 1.1), 2)])
    coques.append(f.loft(anneaux, "acier_bleui"))
    tete = f.tourner(f.vis(0, 0, 0, 3.9, 0.4, "acier_bleui", 1, 90, 0.9, 10), 90, "Z")
    coques.append(f.deplacer(f.tourner(tete, -12, "X"), 0, -12.5, -200))

    # Arrêtoir de verrou, à gauche du pont.
    coques.append(f.boite(-23.0, -15.0, -6.6, 4.8, -139.0, -110.0, "acier_bleui", 1.3))
    coques.append(f.boite(-25.6, -20.0, -5.0, 3.2, -118.0, -110.6, "acier_strie", 0.8))
    # Planchette élévatrice du magasin.
    coques.append(f.boite(-10.8, 10.8, -41.0, -37.0, -101.0, -23.0, "acier_blanc", 0.6))
    # Traverse de recul de la monture.
    for cote in (1, -1):
        coques.append(f.vis(22.0 * cote, -27.0, -8.0, 5.2, 1.5, "acier_bleui", cote, 15 * cote, 1.1, 12))
    return coques


def rayon_canon(z):
    return f.interpoler([(18, 15.2), (42, 15.2), (66, 12.6), (300, 10.7), (470, 9.6), (472, 8.9), (CANON, 8.0)], z)[0]


def canon():
    dehors = [(z, rayon_canon(z)) for z in (18, 42, 54, 66, 300, 440, 470, 472)]
    corps = f.tour([(56.0, 0), (56.0, 4.1), (47.0, 4.4), (43.5, 5.6), (0.4, 6.15), (0.4, 14.9), (16.0, 14.9)] + dehors +
                   [(CANON - 1.2, 8.0), (CANON, 7.0), (CANON, 5.0), (CANON - 0.9, 4.0), (CANON - 24, 3.95), (CANON - 24, 0)], 20, "acier_bleui")
    f.peindre(corps, "acier_noir", lambda x, y, z: math.hypot(x, y) < 4.2 and z > CANON - 30)
    f.peindre(corps, "acier_noir", lambda x, y, z: math.hypot(x, y) < 6.3 and 1 < z < 70)
    return [corps]


def hausse():
    """Hausse à lamelle, dont le curseur règle la distance. Le cran est à l'arrière."""
    coques = [f.tour([(47.0, 0), (47.0, 15.9), (48.0, 16.6), (134.0, 14.4), (135.0, 13.6), (135.0, 0)], 18, "acier_bleui")]
    rampe = [(48.0, 9.0), (48.0, 16.3), (62.0, 16.7), (84.0, 17.6), (106.0, 18.5), (124.0, 18.7), (133.5, 17.0), (134.5, 9.0)]
    for cote in (1, -1):
        coques.append(f.galet(rampe, 4.6 * cote, 7.6 * cote, "acier_bleui", 0.5, 1))
    coques.append(f.boite(-5.0, 5.0, 9.0, 15.8, 49.0, 133.0, "acier_bleui", 0.3))
    pente = math.degrees(math.atan2(2.5, 78.0))
    lamelle = f.boite(-6.2, 6.2, -1.15, 1.15, -80.0, 0.0, "acier_gradue", 0.35)
    curseur = f.boite(-9.0, 9.0, -2.0, 2.1, -58.0, -50.0, "acier_bleui", 0.6)
    boutons = [f.cylindre((8.0 * c, 0.0, -54.0), (11.2 * c, 0.0, -54.0), 2.9, "acier_strie", 9, 0.5) for c in (1, -1)]
    axe = f.cylindre((-8.2, 0, 0), (8.2, 0, 0), 1.9, "acier_bleui", 8, 0.3)
    for o in [lamelle, curseur, axe] + boutons:
        coques.append(f.deplacer(f.tourner(o, pente, "X"), 0, 18.4, 129.0))
    cran = f.galet([(-6.2, 19.6), (6.2, 19.6), (6.2, VISEE - 0.9), (5.4, VISEE), (2.7, VISEE), (0.0, VISEE - 3.3), (-2.7, VISEE), (-5.4, VISEE),
                    (-6.2, VISEE - 0.9)], 49.2, 53.0, "acier_bleui", 0.25, 1, plan="xy")
    coques.append(cran)
    return coques


def guidon():
    bague = f.tour([(712.0, 0), (712.0, 9.0), (713.2, 10.0), (731.6, 10.0), (732.8, 9.0), (732.8, 0)], 16, "acier_bleui")
    socle = f.galet([(712.6, 8.5), (716.0, 13.2), (719.5, 15.4), (731.0, 15.4), (732.4, 13.4), (732.4, 8.5)], -3.2, 3.2, "acier_bleui", 0.7)
    # Grain d'orge plus large que l'original, blanchi à la craie : il doit se voir de nuit et dans un casque.
    grain = f.loft([[(-2.3, 14.8, z0), (2.3, 14.8, z0), (1.35, y, z1), (-1.35, y, z1)] for z0, y, z1 in
                    ((718.4, VISEE - 0.5, 721.2), (719.6, VISEE, 722.0), (730.2, VISEE, 729.4))], "acier_bleui")
    f.peindre(grain, "craie", lambda x, y, z: z < 721.5)
    return [bague, socle, grain]


# ---------------------------------------------------------------- garnitures

def bague(z0, z1, epaisseur, contour_haut):
    """Bague autour du bois et de ce qui le surmonte. contour_haut(z) : demi-tour au-dessus de l'axe, de droite à gauche."""
    def contour(z, serre):
        bas = [p for p in section_bois(z) if p[1] < -3.0]
        depart = max(range(len(bas)), key=lambda i: (bas[i][0] < 0, bas[i][1]))
        bas = bas[depart:] + bas[:depart]
        if bas[0][0] > bas[-1][0]:
            bas.reverse()
        return f.retrait(contour_haut(z) + bas, serre)
    c = 0.5
    anneaux = [(z0, -epaisseur + c), (z0 + c, -epaisseur), (z1 - c, -epaisseur), (z1, -epaisseur + c)]
    dehors = [[(x, y, z) for x, y in contour(z, e)] for z, e in anneaux]
    dedans = [[(x, y, z) for x, y in contour(z, 0.4)] for z in (z1, z0)]
    return f.loft(dehors + dedans, "acier_bleui", boucle=True)


def anneau_bretelle(z, y, largeur=21.0, hauteur=13.0):
    """Étrier où passe la bretelle, articulé sous la monture."""
    demi, r = largeur, 3.8
    chemin = [(x, yy, z) for x, yy in f.rectangle(-demi, demi, y - hauteur, y, r, 3)]
    return f.balayage(chemin, f.superellipse(0, 0, 1.75, 1.75, 2, 6), "acier_bleui", haut=(0, 0, 1), ferme=True)


def garnitures():
    coques = []

    def sur_garde_main(z):
        demi, haut = f.interpoler(BOIS, z)[3] * 0.90, 16.6 - (z - 137) * 0.0085
        return [(demi * math.cos(a), -2.0 + (haut + 2.0) * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]

    def sur_canon(z):
        r = rayon_canon(z) + 0.3
        return [(r * math.cos(a) * (1 + 0.36 * max(0, abs(math.cos(a)) - 0.5) * 2), r * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]

    coques.append(bague(398.0, 412.0, 1.5, sur_garde_main))
    coques.append(f.boite(-5.0, 5.0, -33.0, -27.0, 400.5, 409.5, "acier_bleui", 1.2))
    coques.append(anneau_bretelle(405.0, -30.6))
    coques.append(bague(645.0, 658.0, 1.6, sur_canon))
    # Tenon de baïonnette sous l'embouchoir.
    coques.append(f.boite(-4.2, 4.2, -27.0, -21.5, 646.0, 684.0, "acier_bleui", 0.9))
    coques.append(f.boite(-2.2, 2.2, -23.5, -17.0, 658.0, 682.0, "acier_bleui", 0.4))
    # Baguette de nettoyage.
    coques.append(f.tour([(640, 0), (640, 2.7), (720, 2.7), (722, 3.6), (735.5, 3.6), (736.6, 2.6), (736.6, 0)], 10, "acier_blanc", centre=(0, -14.6)))

    # Sous-garde : plaque, pontet, plancher du magasin.
    contour = [(-13.0, -112), (-13.4, -100), (-13.4, -24), (-11.0, -16), (-8.4, -8), (-8.0, 2), (-6.0, 8.6), (0, 11.0)]
    contour += [(-x, z) for x, z in reversed(contour[:-1])]
    contour += [(8.6, -122), (6.6, -132), (6.4, -188), (-6.4, -188), (-6.6, -132), (-8.6, -122)]
    coques.append(f.galet(contour, -44.4, -40.0, "acier_bleui", 0.6, 1, plan="xz", cotes=(True, False)))
    coques.append(f.galet(f.rectangle(-11.0, 11.0, -103.0, -27.0, (3, 3, 3, 3), 3), -45.4, -43.0, "acier_bleui", 0.7, 1, plan="xz", cotes=(True, False)))
    coques.append(f.cylindre((0, -44.6, -107.6), (0, -42.0, -107.6), 1.9, "acier_noir", 8))
    pontet = f.spline([(0, -42.5, -113.0), (0, -51.5, -114.0), (0, -61.5, -118.8), (0, -69.0, -129.0), (0, -72.6, -143.0), (0, -72.2, -159.0),
                       (0, -67.6, -174.0), (0, -58.6, -184.6), (0, -48.8, -190.0), (0, -45.2, -198.0), (0, -51.6, -209.0)], 2)
    n = len(pontet) - 1
    echelles = [(0.80 + 0.36 * math.sin(math.pi * min(1.0, i / (n * 0.78))) ** 1.3, 1.0) for i in range(n + 1)]
    coques.append(f.balayage(pontet, f.rectangle(-6.4, 6.4, -1.45, 1.45, 0.9, 2), "acier_bleui", echelles=echelles))
    for z, y, r, inclinaison in ((2.0, -44.4, 4.6, 0), (-202.0, -48.6, 4.0, 29)):
        tete = f.tourner(f.vis(0, 0, 0, r, 0.5, "acier_bleui", 1, 25, 1.0, 10), -90, "Z")
        coques.append(f.deplacer(f.tourner(tete, inclinaison, "X"), 0, y, z))

    # Étrier arrière.
    dessous = f.interpoler(BOIS, -408)[1]
    coques.append(f.tourner(f.boite(-7.0, 7.0, dessous - 1.6, dessous + 2, -424.0, -392.0, "acier_bleui", 0.9), -18, "X", (0, dessous, -408)))
    coques.append(f.boite(-4.6, 4.6, dessous - 6.6, dessous, -412.5, -403.5, "acier_bleui", 1.4))
    coques.append(anneau_bretelle(-408.0, dessous - 4.6, 19.0, 13.0))
    return coques


# ---------------------------------------------------------------- pièces mobiles

LEVIER = -143.5
POMMEAU = (48.6, -37.6, LEVIER)


def verrou():
    corps = f.tour([(-2.2, 0), (-2.2, 6.3), (-0.6, 6.5), (-0.6, 8.2), (-1.4, 8.8), (-137.0, 8.8), (-137.0, 10.2), (-150.0, 10.2), (-150.0, 0)], 18,
                   "acier_blanc")
    f.peindre(corps, "acier_noir", lambda x, y, z: z > -2.4 and math.hypot(x, y) < 1.0)
    coques = [corps]
    for cote in (1, -1):  # tenons de verrouillage, verticaux verrou fermé
        coques.append(f.galet([(-5.6, 6.0 * cote), (5.6, 6.0 * cote), (5.0, 13.2 * cote), (0, 13.8 * cote), (-5.0, 13.2 * cote)], -13.0, -2.6,
                              "acier_blanc", 0.6, 1, plan="xy"))
    chemin = f.spline([(5.0, 0.4, LEVIER), (14.0, 0.2, LEVIER), (22.0, -1.6, LEVIER), (29.6, -7.2, LEVIER), (36.0, -15.6, LEVIER), (41.6, -25.0, LEVIER),
                       (44.6, -30.6, LEVIER)], 2)
    n = len(chemin) - 1
    echelles = [(1.0 + 0.62 * max(0.0, 1 - i / 4) ** 1.2 - 0.10 * i / n, 1.0 + 0.40 * max(0.0, 1 - i / 4) - 0.12 * i / n) for i in range(n + 1)]
    coques.append(f.balayage(chemin, f.superellipse(0, 0, 4.1, 3.7, 2.4, 10), "acier_blanc", haut=(0, 0, 1), echelles=echelles))
    poire = f.tour([(0, 0), (0, 3.3), (2.4, 4.4), (5.6, 7.0), (9.4, 8.8), (13.4, 9.0), (17.2, 7.4), (19.8, 4.2), (20.6, 0)], 14, "acier_blanc")
    f.tourner(poire, 90, "Y")  # l'axe de la poire passe de z à x
    f.tourner(poire, math.degrees(math.atan2(-0.87, 0.49)), "Z")
    coques.append(f.deplacer(poire, 43.6, -28.8, LEVIER))
    return coques


def noix():
    """Ce qui recule avec le verrou sans tourner : noix, chien, sûreté et long extracteur."""
    coques = [f.tour([(-150.2, 0), (-150.2, 12.6), (-151.0, 13.0), (-153.4, 13.0), (-154.4, 12.0), (-157.0, 10.8), (-172.0, 10.4), (-174.0, 9.6), (-174.0, 0)],
                     18, "acier_blanc")]
    coques.append(f.galet([(-172.6, 8.0), (-172.6, 13.0), (-170.0, 15.6), (-160.0, 15.6), (-156.6, 12.6), (-155.6, 8.0)], -5.4, 5.4, "acier_blanc", 1.4, 2))
    coques.append(f.tour([(-173.5, 8.6), (-175.0, 9.0), (-189.0, 8.8), (-193.0, 7.6), (-195.4, 5.0), (-196.0, 0)], 14, "acier_blanc"))
    coques.append(f.boite(-3.6, 3.6, -12.0, -5.0, -190.0, -172.0, "acier_blanc", 0.6))
    # Sûreté rabattue à gauche : position de tir.
    coques.append(f.cylindre((0, 12.2, -168.0), (0, 12.2, -181.6), 4.3, "acier_blanc", 12, 0.6))
    aile = [(-0.5, 8.2), (-8.0, 8.8), (-15.0, 9.4), (-18.2, 11.6), (-18.0, 14.6), (-14.6, 16.6), (-7.0, 16.6), (-0.5, 16.3)]
    coques.append(f.galet(aile, -182.4, -177.8, "acier_blanc", 0.9, 1, plan="xy"))

    def lame(z, r0, r1, a0, a1):
        dehors, dedans = f.arc(0, 0, r1, a0, a1, 6), f.arc(0, 0, r0, a1, a0, 6)
        return [(x, y, z) for x, y in dehors + dedans]

    anneaux = [lame(z, 8.7, r, m - o, m + o) for z, r, m, o in ((-106, 9.3, 14, 10), (-103, 10.2, 14, 14), (-90, 10.7, 14, 22), (-64, 10.9, 14, 26),
                                                               (-30, 10.9, 14, 27), (-9, 10.9, 12, 26), (-2, 10.7, 11, 21), (-0.4, 9.8, 11, 18))]
    coques.append(f.loft(anneaux, "acier_blanc"))
    coques.append(f.tour([(-66.0, 8.7), (-66.0, 9.5), (-56.0, 9.5), (-56.0, 8.7)], 16, "acier_blanc", boucle=True))
    return coques


PIVOT_DETENTE = (0.0, -38.0, -160.0)


def detente():
    face = f.bezier((-152.6, -40.0), (-157.6, -49.0), (-159.4, -57.0), (-153.0, -66.4), 7)
    dos = f.bezier((-155.4, -67.6), (-163.0, -60.0), (-164.4, -50.0), (-163.0, -40.0), 7)
    return [f.galet(face + dos, -3.3, 3.3, "acier_blanc", 1.0, 1)]


def construire():
    m = Modele("MauserM1903", 2048, arrondi=0.45, occlusion=12.0)
    m.origine = (0, -47.0, -238.0)  # milieu de la poignée
    m.densite_zone = lambda z: 1.4 if -215 < z < 140 else 0.62 if z < -215 else 0.8  # le boîtier passe près de l'œil
    m.piece("Corps", monture() + boitier() + canon() + hausse() + guidon() + garnitures())
    m.piece("Verrou", verrou(), (0, 0, LEVIER), densite=1.25)
    m.piece("Noix", noix(), (0, 0, LEVIER), densite=1.25)
    m.piece("Detente", detente(), PIVOT_DETENTE)

    m.repere("prise", *m.origine, 25, 0, 0)
    m.repere("priseAvant", -6.0, -33.0, 150.0, 0, 30, 70)
    m.repere("bouche", 0, 0, CANON + 1)
    m.repere("visee", 0, VISEE, -330.0)
    m.repere("ejection", 10.0, 9.0, -66.0, 0, 14, 50)
    m.repere("priseCulasse", *POMMEAU)
    m.repere("cartouche", 0, 0, -2.0)
    m.repere("lame", 0, 11.0, -105.4)
    m.repere("magasin", 0, 0, -101.0)
    m.repere("courseCulasse", m.origine[0], m.origine[1], m.origine[2] + COURSE)
    m.repere("sortieChargeur", m.origine[0], m.origine[1] + 1000, m.origine[2])
    return m


VUES = [((0, -45, 120), 640, 0, -90), ((0, -45, 120), 640, 0, 90), ((0, -30, -150), 150, 14, 235), ((0, -30, -150), 150, 30, 40),
        ((0, -10, 80), 110, 28, 225), ((0, -5, 690), 75, 15, 215), ((0, -80, -400), 140, 12, 120)]
OUVERT = {"Verrou": lambda o: f.deplacer(f.tourner(o, RELEVAGE, "Z"), z=COURSE), "Noix": lambda o: f.deplacer(o, z=COURSE)}
VUES_OUVERT = [((0, -10, -130), 140, 22, 235), ((0, 0, -80), 90, 50, 200), ((0, -30, -170), 170, 20, 60)]
