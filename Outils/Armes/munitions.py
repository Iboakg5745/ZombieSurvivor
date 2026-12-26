"""Cartouches et étuis des deux calibres, et lame-chargeur de cinq cartouches."""
import math

import browning
import cuisson
import forge
from cuisson import Modele

# Demi-profils (z depuis le culot, rayon), en millimètres.
ETUI_9 = [(0.0, 4.75), (0.35, 5.15), (1.15, 5.15), (1.35, 4.45), (2.0, 4.45), (2.6, 4.86), (20.2, 4.80)]
BALLE_9 = [(20.2, 4.52), (22.6, 4.48), (24.8, 4.05), (26.6, 3.05), (27.6, 1.75), (28.0, 0.0)]
ETUI_765 = [(0.0, 5.45), (0.4, 5.98), (1.2, 5.98), (1.45, 5.15), (2.7, 5.15), (3.4, 5.94), (42.9, 5.46), (45.9, 4.34),
            (53.2, 4.27)]
BALLE_765 = [(53.2, 3.96), (58.0, 3.92), (63.5, 3.45), (68.5, 2.55), (72.8, 1.35), (75.4, 0.0)]
AMORCE = {"9": 2.25, "765": 2.65}

PAS_LAME = 11.95  # écart entre deux cartouches dans la lame


def etui(profil, rayon_amorce, segments, matiere="laiton"):
    """Étui plein, avec son amorce légèrement en creux."""
    fond = [(0.18, 0.0), (0.18, rayon_amorce), (0.0, rayon_amorce + 0.12)]
    corps = forge.tour(fond + profil + [(profil[-1][0], 0.0)], segments, matiere)
    amorce = forge.tour([(0.05, 0.0), (0.05, rayon_amorce - 0.15), (0.5, rayon_amorce - 0.1), (0.5, 0.0)], segments, "amorce")
    return [corps, amorce]


def cartouche(calibre, segments=14):
    profil, balle = (ETUI_9, BALLE_9) if calibre == "9" else (ETUI_765, BALLE_765)
    pointe = forge.tour([(balle[0][0] - 1.0, 0.0), (balle[0][0] - 1.0, balle[0][1])] + balle, segments, "maillechort")
    return etui(profil, AMORCE[calibre], segments) + [pointe]


def douille(calibre, segments=14):
    """Étui tiré : ouvert, noirci à la bouche."""
    profil = ETUI_9 if calibre == "9" else ETUI_765
    z, r = profil[-1]
    profondeur = 14.0 if calibre == "9" else 7.0
    fond = [(0.18, 0.0), (0.18, AMORCE[calibre]), (0.0, AMORCE[calibre] + 0.12)]
    dehors = forge.tour(fond + profil + [(z, r - 0.32), (z - profondeur, r - 0.36), (z - profondeur, 0.0)], segments, "laiton")
    dehors.data.materials.append(forge.matiere("culot_brule"))
    for f in dehors.data.polygons:
        c = [forge.vers_unity(dehors.data.vertices[i].co) for i in f.vertices]
        if max(math.hypot(p[0], p[1]) for p in c) <= r - 0.30 and min(p[2] for p in c) > 2.0:
            f.material_index = 1
    amorce = forge.tour([(0.05, 0.0), (0.05, AMORCE[calibre] - 0.15), (0.5, AMORCE[calibre] - 0.1), (0.5, 0.0)], segments, "amorce")
    return [dehors, amorce]


def lame():
    """Tôle pliée en C qui tient les culots. Les cartouches s'empilent vers le haut."""
    e, demi, haut = 0.7, 6.9, 5 * PAS_LAME + 2.0
    section = [(-demi, -e), (demi, -e), (demi, 2.3), (demi - 1.5, 2.3), (demi - 1.5, 1.75), (demi - e, 1.55),
               (demi - e, 0.0), (-demi + e, 0.0), (-demi + e, 1.55), (-demi + 1.5, 1.75), (-demi + 1.5, 2.3), (-demi, 2.3)]
    bas = -PAS_LAME / 2 - 1.0
    c = 0.8
    anneaux = []
    for y, s in ((bas, 0.94), (bas + c, 1.0), (bas + haut - c, 1.0), (bas + haut, 0.94)):
        anneaux.append([(x * s, y, z) for x, z in section])
    corps = forge.loft(anneaux, "acier_blanc")
    nervure = forge.galet(forge.rectangle(-2.2, 2.2, bas + 6, bas + haut - 6, 2.1, 4), -e - 0.55, -e + 0.2, "acier_blanc",
                          0.4, plan="xy", cotes=(True, False))
    return [corps, nervure]


def cartouche_simple(calibre):
    """Pour les cartouches presque cachées dans un chargeur."""
    profil = [(0, 0), (0, 5.1), (20.2, 4.8), (20.2, 4.5), (24.8, 4.0), (28.0, 0)] if calibre == "9" else \
        [(0, 0), (0, 5.95), (42.9, 5.5), (45.9, 4.3), (53.2, 4.2), (63.0, 3.4), (75.4, 0)]
    corps = forge.tour(profil, 8, "laiton")
    return [forge.peindre(corps, "maillechort", lambda x, y, z: z > (20.3 if calibre == "9" else 53.3))]


def construire():
    m = Modele("Munitions", 1024, arrondi=0.12, occlusion=6.0)
    m.piece("Cartouche9", cartouche("9"))
    m.piece("Douille9", douille("9"))
    m.piece("Cartouche765", cartouche("765"), densite=0.8)
    m.piece("Douille765", douille("765"), densite=0.8)
    m.piece("Lame", lame())
    m.piece("Simple9", cartouche_simple("9"), densite=0.6)
    m.piece("Simple765", cartouche_simple("765"), densite=0.5)
    return m


def colonne_browning(rang):
    """Place d'une cartouche du chargeur par rapport à celle du haut."""
    return tuple(a - b for a, b in zip(browning.le_long_du_puits(9.95 * rang), browning.le_long_du_puits(0)))


def quinconce_mauser(rang):
    """Cartouches sur deux rangs, la plus haute contre le verrou."""
    return (4.7 if rang % 2 == 0 else -4.7, -14.4 - 7.4 * rang, 0)


def completer(modele, pieces):
    """Assemblages faits de copies : ils partagent la texture des cartouches simples."""
    def empiler(nom, modeles, place):
        copies = [forge.deplacer(forge.copier(pieces[m]), *place(i)) for i, m in enumerate(modeles)]
        return cuisson.reunir(copies, nom)

    colonne = empiler("ColonneBrowning", ["Cartouche9"] * 2 + ["Simple9"] * 5, colonne_browning)
    magasin = empiler("MagasinMauser", ["Cartouche765"] * 2 + ["Simple765"], quinconce_mauser)
    garnie = empiler("LameGarnie", ["Lame"] + ["Cartouche765"] * 5, lambda i: (0, max(0, i - 1) * PAS_LAME, 0))
    for nom in ("Lame", "Simple9", "Simple765"):  # n'existent que dans les assemblages
        forge.supprimer(pieces.pop(nom))
    for o in (colonne, magasin, garnie):
        pieces[o.name] = o


ETALAGE = (17, 0, 0)  # pièces côte à côte dans l'aperçu
VUES = [((36, 12, 28), 62, 32, 205), ((36, 12, 28), 62, 25, 20), ((8, 0, 8), 18, 20, 30)]
