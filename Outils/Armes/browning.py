"""Pistolet FN Browning 1903, calibre 9 mm Browning long : 205 mm de long, canon fixe de 127 mm, culasse non calée.

Dessin : z = 0 à l'arrière de la glissière, z = 205 à la bouche, y = 0 dans l'axe du canon.
Aucune marque : le médaillon des plaquettes est vide.
"""
import math

import forge as f
from cuisson import Modele

LONGUEUR = 205.0
CULASSE = 77.5        # face avant de la culasse, glissière fermée
COURSE = -43.0        # recul de la glissière : une cartouche de 28 mm doit passer
JOINT = -9.5          # ligne entre la glissière et la carcasse
BAS = -106.6          # dessous de la poignée
VISEE = 14.7          # hauteur de la ligne de mire
PENTE = 10.5          # inclinaison de la poignée, en degrés
TRIANGLES_LOINTAIN = 1300

HAUT_CHARGEUR = (0.0, -10.4, 50.4)  # milieu de la cartouche du haut


def le_long_du_puits(distance):
    """Point de l'axe du chargeur, à cette distance sous la cartouche du haut."""
    a = math.radians(PENTE)
    return (0.0, HAUT_CHARGEUR[1] - distance * math.cos(a), HAUT_CHARGEUR[2] - distance * math.sin(a))


def _dans_le_puits(o):
    """Place une forme dessinée debout, le haut à y = 0, dans l'axe du puits de chargeur."""
    f.tourner(o, PENTE, "X")
    return f.deplacer(o, *HAUT_CHARGEUR)


# ---------------------------------------------------------------- glissière

def section_glissiere(z):
    """Dessus arrondi, flancs plats ; l'arrière retombe en quart d'ellipse."""
    if z < 20:
        haut = -4.0 + 15.5 * math.sqrt(max(0.0, 1 - ((20 - z) / 20) ** 2))
        demi = 12.0 - 3.6 * (1 - min(z, 7) / 7) ** 2.4
    else:
        haut, demi = 11.5, 12.0
    if z > LONGUEUR - 1.6:
        retrait = (z - (LONGUEUR - 1.6)) * 0.75
        haut, demi = haut - retrait, demi - retrait
    pied = min(-1.0, haut - 1.5)
    droite = [(demi - 0.7, JOINT), (demi, JOINT + 0.7), (demi, -7.2), (demi, pied)]
    for angle in (16, 32, 48, 64, 78):
        a = math.radians(angle)
        droite.append((demi * math.cos(a) ** 0.88, pied + (haut - pied) * math.sin(a) ** 0.88))
    points = droite + [(0.0, haut)] + [(-x, y) for x, y in reversed(droite)]
    return [(x, y, z) for x, y in points]


def glissiere():
    stations = [0.0, 0.5, 1.6, 3.4, 6.0, 9.5, 14.0, 20.0, 31.5, 52.0, CULASSE, 110.0, 150.0, LONGUEUR - 1.6, LONGUEUR]
    corps = f.loft([section_glissiere(z) for z in stations], "acier_bleui")

    # Logement du canon, ouvert dessous, fermé devant par la bague et le tenon du ressort.
    f.couper(corps, f.tour([(CULASSE, 8.3), (199.0, 8.3)], 24, "acier_bleui"),
             f.tour([(190.0, 7.55), (220.0, 7.55)], 24, "acier_bleui"),
             f.boite(-8.3, 8.3, -20, 0, CULASSE, 199.0, "acier_bleui"))
    # Passage des lèvres du chargeur sous la culasse.
    f.couper(corps, f.boite(-6.6, 6.6, -20, -5.0, 6.0, CULASSE + 1, "acier_bleui"))
    # Fenêtre d'éjection, à droite et en haut.
    fenetre = f.galet(f.rectangle(79.0, 109.0, -2.2, 8.9, 2.4, 3), 2.6, 20, "acier_bleui")
    f.couper(corps, fenetre)
    # Crans du verrou, sur le bord inférieur gauche.
    for z, r in ((71.0, 2.3), (30.0, 1.9)):
        f.couper(corps, f.cylindre((-20, JOINT - 0.4, z), (-9.8, JOINT - 0.4, z), r, "acier_bleui", 10))
    f.peindre(corps, "acier_strie", lambda x, y, z: 20.5 < z < 51.5 and y > -8 and abs(x) > 2.5)

    tenon = f.galet(f.rectangle(-6.3, 6.3, -21.6, -8.0, (6.0, 6.0, 0, 0), 5), 199.4, LONGUEUR - 0.4, "acier_bleui", 0.7, plan="xy",
                    cotes=(False, True))
    bague = f.tour([(202.0, 7.5), (LONGUEUR + 0.55, 7.5), (LONGUEUR + 0.75, 7.8), (LONGUEUR + 0.75, 9.7), (LONGUEUR + 0.3, 10.2),
                    (202.0, 10.2)], 24, "acier_blanc", boucle=True)
    bouchon = f.tour([(LONGUEUR - 1.5, 3.3), (LONGUEUR + 0.1, 3.3), (LONGUEUR + 0.45, 2.9), (LONGUEUR + 0.45, 0)], 14, "acier_blanc",
                     centre=(0, -15.6))

    # Guidon en demi-lune et hausse en queue d'aronde.
    lune = [(187.0, 10.0)] + f.arc(194.0, 10.2, 6.9, 180, 0, 9, VISEE - 10.2) + [(201.0, 10.0)]
    guidon = f.galet(lune, -1.25, 1.25, "acier_bleui", 0.25)
    f.peindre(guidon, "craie", lambda x, y, z: z < 193.0 and y > 11.8 and abs(x) < 1.2)  # pour le tir de nuit
    pied_guidon = f.galet(f.superellipse(0, 194.0, 2.9, 9.0, 2.4, 14), 10.4, 11.95, "acier_bleui", 0.4, plan="xz", cotes=(False, True))
    hausse = f.galet([(-7.6, 10.0), (7.6, 10.0), (7.0, 12.4), (4.9, VISEE), (1.5, VISEE), (1.5, VISEE - 1.9), (-1.5, VISEE - 1.9),
                      (-1.5, VISEE), (-4.9, VISEE), (-7.0, 12.4)], 24.2, 29.8, "acier_bleui", 0.3, plan="xy")

    extracteur = f.tourner(f.boite(11.2, 12.45, -2.4, 2.4, 54.0, CULASSE + 1.4, "acier_blanc", 0.4), 13, "Z")
    percuteur = f.tour([(CULASSE - 0.5, 0.95), (CULASSE + 0.05, 0.95), (CULASSE + 0.05, 0)], 8, "acier_noir")
    return [corps, tenon, bague, bouchon, guidon, pied_guidon, hausse, extracteur, percuteur]


# ---------------------------------------------------------------- carcasse

def silhouette_carcasse():
    """Vue de côté (z, y) et rayon d'arrondi de chaque point."""
    avant = 199.2
    suite = [((-1.2, JOINT), (0.6, 3.2))]
    for p in f.bezier((-1.2, JOINT), (-5.4, -12.0), (-6.8, -16.6), (-2.6, -18.6), 6)[1:]:
        suite.append((p, 3.2))
    for p in f.bezier((-2.6, -18.6), (6.5, -20.8), (13.0, -26.0), (14.2, -36.0), 7)[1:]:
        suite.append((p, 5.0))
    for p in f.spline([(14.2, -36.0), (12.8, -50.0), (10.0, -66.0), (8.0, -82.0), (7.4, -98.0)], 2)[1:]:
        suite.append((p, 7.2))
    suite += [((8.2, -103.6), 5.0), ((10.6, BAS), (3.0, 0.8)), ((47.8, BAS), (0.8, 3.0)), ((51.2, -103.8), 5.0)]
    for p in f.spline([(52.0, -99.0), (54.4, -86.0), (57.8, -69.0), (60.8, -54.0), (62.6, -43.0)], 2):
        suite.append((p, 7.6))
    for p in f.bezier((62.6, -43.0), (63.9, -34.0), (65.0, -25.0), (75.5, -25.0), 7)[1:]:
        suite.append((p, 7.6))
    suite += [((96.0, -25.0), 8.6), ((avant, -25.0), (10.4, 0.9)), ((avant, JOINT), (0.9, 0.6))]
    return [p for p, _ in suite], [r for _, r in suite]


def carcasse():
    contour, rayons = silhouette_carcasse()
    corps = f.galet(contour, -11.6, 11.6, "acier_bleui", rayons, 3)
    # La queue s'affine vers l'arrière pour ne pas blesser la main.
    f.deformer(corps, lambda x, y, z: (x * (1 - 0.34 * min(1.0, max(0.0, (9 - z) / 15)) ** 1.7) if y > -26 else x, y, z))
    # Puits du chargeur, de part en part, et canal du ressort récupérateur.
    f.couper(corps, _dans_le_puits(f.boite(-6.7, 6.7, -130, 30, -15.6, 15.6, "acier_bleui")),
             f.galet(f.rectangle(-6.9, 6.9, -21.9, 0, (6.4, 6.4, 0, 0), 4), 118.0, 230, "acier_bleui", plan="xy"))
    # Logement des plaquettes : le métal caché dessous disparaît du modèle.
    logement = f.retrait(contour_plaquette(), 1.3)
    f.couper(corps, f.galet(logement, 10.4, 20, "acier_bleui"), f.galet(logement, -20, -10.4, "acier_bleui"))
    coques = [corps]

    # Pontet rond, d'une seule venue avec la carcasse.
    chemin = f.spline([(0, -21.0, 113.2), (0, -29.5, 113.4), (0, -39.0, 110.6), (0, -46.4, 104.0), (0, -49.9, 94.0), (0, -50.3, 82.0),
                       (0, -47.4, 71.5), (0, -41.0, 63.6), (0, -35.0, 58.0)], 3)
    n = len(chemin) - 1
    echelles = [(1.0 + 0.55 * max(0, 1 - i / 4) + 0.35 * max(0, (i - n + 5) / 5), 1.0 + 0.7 * max(0, 1 - i / 4)) for i in range(n + 1)]
    coques.append(f.balayage(chemin, f.rectangle(-4.9, 4.9, -1.55, 1.55, 1.2, 2), "acier_bleui", echelles=echelles))

    # Sécurité de poignée : lame bombée qui dépasse du dos.
    dos = f.spline([(15.0, -35.5), (11.4, -42.0), (8.0, -52.0), (6.6, -62.0), (7.6, -72.0), (10.0, -79.0)], 2)
    coques.append(f.galet(dos + [(18.0, -78.0), (22.0, -55.0), (22.0, -36.0)], -5.0, 5.0, "acier_bleui", 1.7, 2))

    # Arrêtoir de chargeur, au talon.
    coques.append(f.galet([(9.4, -103.7), (7.6, -108.2), (9.0, -110.6), (12.6, -110.4), (15.4, -108.8), (15.6, -103.7)],
                          -4.6, 4.6, "acier_strie", 0.8, 1))

    # Sécurité au pouce, à gauche : pivot, bras, poussoir quadrillé.
    bras = [(19.0, -16.6)] + f.arc(21.6, -13.9, 3.4, 250, 80, 6) + [(33.6, -11.4)] + f.arc(35.6, -13.6, 3.3, 75, -80, 6) + [(33.6, -16.4)]
    coques.append(f.galet(bras, -11.3, -13.4, "acier_bleui", 0.45, 1, cotes=(False, True)))
    coques.append(f.tourner(f.tour([(0, 3.1), (1.5, 3.1), (1.9, 2.7), (1.9, 0)], 14, "acier_pointe"), -90, "Y"))
    f.deplacer(coques[-1], -13.2, -13.7, 35.4)
    # Arrêtoir de glissière, à droite.
    levier = [(43.0, -15.4), (43.0, -11.6), (57.0, -11.6), (61.4, -12.6), (61.4, -15.4), (56.0, -16.4)]
    coques.append(f.galet(levier, 11.3, 12.75, "acier_bleui", 0.35, 1, cotes=(False, True)))
    # Goupilles traversantes.
    for z, y, r in ((66.5, -18.6, 1.7), (31.5, -13.4, 1.6), (47.0, -13.6, 1.2)):
        coques.append(f.cylindre((-11.9, y, z), (11.9, y, z), r, "acier_blanc", 10, 0.25))

    # Anneau de dragonne, à gauche au bas de la poignée.
    coques.append(f.cylindre((-11.0, -99.0, 13.4), (-14.6, -99.0, 13.4), 2.2, "acier_bleui", 10, 0.4))
    anneau = [(-14.0 - 1.4 * math.sin(a), -104.5 + 5.6 * math.cos(a), 13.4 + 5.6 * math.sin(a)) for a in
              [2 * math.pi * i / 14 for i in range(14)]]
    coques.append(f.balayage(anneau, f.superellipse(0, 0, 1.05, 1.05, 2, 6), "acier_bleui", ferme=True))
    return coques


def contour_plaquette():
    return f.spline([(20.0, -20.2), (30.0, -18.0), (49.0, -18.0), (56.8, -21.2), (58.6, -30.0), (55.8, -46.0), (51.5, -68.0),
                     (47.8, -87.0), (45.6, -98.0), (42.0, -103.2), (30.0, -103.6), (17.6, -103.2), (14.0, -98.6), (14.4, -86.0),
                     (16.4, -69.0), (19.2, -52.0), (20.6, -39.0), (18.6, -28.0)], 3, ferme=True)


def plaquettes():
    """Corne noire quadrillée, médaillon lisse en haut, une vis de chaque côté."""
    contour = contour_plaquette()
    coques = []
    for cote in (1, -1):
        coques.append(f.galet(contour, 9.6 * cote, 15.9 * cote, "corne", 2.7, 2, cotes=(False, True),
                              champ=(1.3, "corne_quadrillee", 0.12)))
        medaillon = [(38.4 + 10.6 * math.cos(a), -28.2 + 6.6 * math.sin(a)) for a in [2 * math.pi * i / 20 for i in range(20)]]
        coques.append(f.galet(medaillon, 15.4 * cote, 16.65 * cote, "corne", 0.55, 1, cotes=(False, True), champ=(1.0, "corne", -0.22)))
        coques.append(f.vis(16.0 * cote, -66.0, 35.6, 3.5, 0.55, "acier_bleui", cote, 35 if cote > 0 else -20, 0.95, 14))
    return coques


def canon():
    """Fixe dans la carcasse : il apparaît quand la glissière recule."""
    corps = f.tour([(CULASSE + 0.6, 4.9), (CULASSE + 0.6, 7.6), (98.0, 7.6), (99.5, 7.15), (LONGUEUR - 0.9, 7.15), (LONGUEUR + 0.2, 6.2),
                    (LONGUEUR + 0.2, 5.2), (LONGUEUR - 0.6, 4.6), (LONGUEUR - 26, 4.55), (LONGUEUR - 26, 0)], 22, "acier_blanc")
    f.peindre(corps, "acier_noir", lambda x, y, z: math.hypot(x, y) < 4.7 and z > 170)
    chambre = f.tour([(CULASSE + 0.4, 5.05), (CULASSE + 0.4, 5.3), (94.0, 5.3), (94.0, 4.9), (CULASSE + 0.9, 4.9)], 16, "acier_noir", boucle=True)
    talon = f.boite(-6.6, 6.6, -13.0, -4.0, 80.0, 116.0, "acier_blanc", 0.6)
    return [corps, chambre, talon]


# ---------------------------------------------------------------- détente et chargeur

PIVOT_DETENTE = (0.0, -21.5, 82.5)


def detente():
    """Face avant creusée, un peu plus large que le doigt n'en a besoin, comme sur l'original."""
    face = f.bezier((87.6, -21.0), (84.6, -30.0), (83.4, -36.0), (87.4, -43.6), 7)
    dos = f.bezier((85.2, -44.8), (80.6, -41.0), (78.6, -33.0), (78.8, -21.0), 7)
    return [f.galet(face + dos, -3.1, 3.1, "acier_bleui", 0.9, 2)]


def chargeur():
    """Boîtier à une colonne, percé de trous témoins. Les cartouches viennent du modèle des munitions."""
    section = f.rectangle(-6.35, 6.35, -15.2, 15.2, (1.8, 1.8, 5.0, 5.0), 3)
    c = 0.5
    anneaux = [[(x, y, z) for x, z in f.retrait(section, e)] for y, e in ((-99.0, 0), (4.2, 0), (4.6, c))]
    boitier = f.loft(anneaux, "tole_bleuie")
    interieur = f.rectangle(-5.5, 5.5, -14.5, 14.5, (1.0, 1.0, 4.3, 4.3), 2)
    f.couper(boitier, f.loft([[(x, y, z) for x, z in interieur] for y in (-82.0, 20.0)], "tole_bleuie"))
    # Le devant s'abaisse pour laisser partir la balle.
    f.couper(boitier, f.tourner(f.boite(-20, 20, 0, 30, -40, 40, "tole_bleuie"), 14, "X", (0, 0, 0)))
    trous = [f.cylindre((-20, -14.0 - 11.0 * i, -6.4), (20, -14.0 - 11.0 * i, -6.4), 2.1, "tole_bleuie", 10) for i in range(6)]
    f.couper(boitier, *trous)
    levres = []
    for cote in (1, -1):
        levre = f.boite(-0.45, 0.45, -1.6, 1.6, -14.6, 3.0, "tole_bleuie", 0.2)
        f.tourner(levre, 32 * cote, "Z")
        levres.append(f.deplacer(levre, 5.3 * cote, 4.4, 0))
    planchette = f.boite(-5.2, 5.2, -75.5, -73.0, -13.8, 13.2, "acier_blanc", 0.4)

    coques = [_dans_le_puits(o) for o in [boitier, planchette] + levres]
    bas = le_long_du_puits(98.0)
    semelle = [(x, z) for x, z in f.rectangle(-8.9, 8.9, bas[2] - 13.2, bas[2] + 20.0, (2.0, 2.0, 5.0, 5.0), 3)]
    coques.append(f.galet(semelle, -109.6, -106.7, "tole_bleuie", 0.7, 1, plan="xz"))
    return coques


def construire():
    m = Modele("BrowningM1903", 2048, arrondi=0.40, occlusion=10.0)
    m.origine = (0, -54.0, 32.0)  # milieu de la poignée
    m.piece("Corps", carcasse() + plaquettes() + canon())
    m.piece("Culasse", glissiere())
    m.piece("Detente", detente(), PIVOT_DETENTE)
    m.piece("Chargeur", chargeur(), le_long_du_puits(50.0), densite=0.85)

    a = math.radians(PENTE)
    m.repere("prise", *m.origine)
    m.repere("priseAvant", -20.0, -62.0, 44.0, 18, 8, 0)
    m.repere("bouche", 0, 0, LONGUEUR + 1)
    m.repere("visee", 0, VISEE, 27.0 - 400.0)
    m.repere("ejection", 12.0, 5.0, 94.0, 0, 12, 38)
    m.repere("priseCulasse", 0, 2.0, 34.0)
    m.repere("cartouche", 0, 0, CULASSE)
    m.repere("courseCulasse", m.origine[0], m.origine[1], m.origine[2] + COURSE)
    m.repere("sortieChargeur", m.origine[0], m.origine[1] - 1000 * math.cos(a), m.origine[2] - 1000 * math.sin(a))
    m.repere("magasin", HAUT_CHARGEUR[0], HAUT_CHARGEUR[1], HAUT_CHARGEUR[2] - 14.0)
    return m


VUES = [((0, -46, 103), 128, 0, -90), ((0, -46, 103), 128, 0, 90), ((0, -46, 103), 122, 18, 215), ((0, -46, 103), 122, 25, 35),
        ((0, -5, 40), 52, 28, 60), ((0, -20, 170), 60, 15, 205)]
OUVERT = {"Culasse": lambda o: f.deplacer(o, z=COURSE),
          "Chargeur": lambda o: f.deplacer(o, *(b - a for a, b in zip(le_long_du_puits(0), le_long_du_puits(75.0))))}
VUES_OUVERT = [((0, -70, 85), 160, 12, 235), ((0, -5, 60), 55, 48, 250), ((0, -90, 20), 90, 20, 200)]


def garnir_apercu():
    """Cartouches ajoutées à l'aperçu ; dans le jeu, c'est le prefab qui les place."""
    import munitions  # ici seulement : ce module se sert aussi du chargeur du pistolet

    lot = []
    for i in range(7):
        x, y, z = le_long_du_puits(9.95 * i)
        lot += [f.deplacer(o, x, y, z - 14.0) for o in munitions.cartouche("9", 12)]
    return {"Chargeur": lot}
