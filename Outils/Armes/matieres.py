"""Matières procédurales des armes, calculées dans le volume de l'objet : le fil du bois traverse la crosse comme
dans une vraie bille de noyer, et l'usure suit les arêtes. Elles ne servent qu'à la cuisson des textures.

Chaque matière renvoie : couleur (linéaire), métal, rugosité, relief en millimètres.
"""
import bpy


class Graphe:
    """Petite écriture de nœuds : un nombre, une couleur ou une sortie de nœud s'utilisent de la même façon."""

    def __init__(self, materiau):
        self.arbre = materiau.node_tree
        self.arbre.nodes.clear()
        self.position = self.attribut("origine", "Vector")

    def noeud(self, type_, *entrees, sortie=0, **reglages):
        n = self.arbre.nodes.new(type_)
        for cle, valeur in reglages.items():
            setattr(n, cle, valeur)
        for i, valeur in enumerate(entrees):
            if valeur is None:
                continue
            entree = n.inputs[i]
            if isinstance(valeur, bpy.types.NodeSocket):
                self.arbre.links.new(valeur, entree)
            elif isinstance(valeur, tuple) and entree.type == "RGBA" and len(valeur) == 3:
                entree.default_value = (*valeur, 1.0)
            else:
                entree.default_value = valeur
        return n.outputs[sortie]

    def attribut(self, nom, sortie="Factor"):
        n = self.arbre.nodes.new("ShaderNodeAttribute")
        n.attribute_name = nom
        return n.outputs[sortie]

    def math(self, operation, *a, borne=False):
        return self.noeud("ShaderNodeMath", *a, operation=operation, use_clamp=borne)

    def plus(self, *a):
        total = a[0]
        for b in a[1:]:
            total = self.math("ADD", total, b)
        return total

    def fois(self, *a):
        total = a[0]
        for b in a[1:]:
            total = self.math("MULTIPLY", total, b)
        return total

    def moins(self, a, b):
        return self.math("SUBTRACT", a, b)

    def lisser(self, x, bas, haut, a=0.0, b=1.0):
        """Passage progressif de a à b quand x va de bas à haut."""
        return self.noeud("ShaderNodeMapRange", x, bas, haut, a, b, interpolation_type="SMOOTHSTEP")

    def melange(self, part, a, b):
        return self.noeud("ShaderNodeMix", part, None, a, b, data_type="FLOAT", clamp_factor=True)

    def teinte(self, part, a, b, mode="MIX"):
        n = self.arbre.nodes.new("ShaderNodeMix")
        n.data_type, n.blend_type, n.clamp_factor = "RGBA", mode, True
        for i, valeur in ((0, part), (6, a), (7, b)):
            if isinstance(valeur, bpy.types.NodeSocket):
                self.arbre.links.new(valeur, n.inputs[i])
            else:
                n.inputs[i].default_value = (*valeur, 1.0) if isinstance(valeur, tuple) else valeur
        return n.outputs[2]

    def etirer(self, x, y, z, vecteur=None):
        return self.noeud("ShaderNodeVectorMath", vecteur or self.position, (x, y, z), operation="MULTIPLY")

    def axe(self, indice, vecteur=None):
        return self.noeud("ShaderNodeSeparateXYZ", vecteur or self.position, sortie=indice)

    def bruit(self, vecteur=None, echelle=1.0, detail=2.0, rugosite=0.5, distorsion=0.0):
        """Bruit centré sur 0,5, rarement hors de 0,2 à 0,8."""
        return self.noeud("ShaderNodeTexNoise", vecteur or self.position, None, echelle, detail, rugosite,
                          2.0, None, None, distorsion)

    def cellules(self, vecteur=None, echelle=1.0, mode="F1"):
        return self.noeud("ShaderNodeTexVoronoi", vecteur or self.position, None, echelle, feature=mode)

    def occlusion(self, distance, dedans=False):
        """1 en surface dégagée. Vers l'intérieur : baisse près des arêtes saillantes."""
        return self.noeud("ShaderNodeAmbientOcclusion", None, distance, sortie=1, inside=dedans, samples=24)

    def arete(self, largeur=1.6):
        return self.moins(1.0, self.occlusion(largeur, True))

    def creux(self, largeur=5.0):
        return self.moins(1.0, self.occlusion(largeur))

    def rayures(self, pas=7.0, largeur=0.07, densite=0.5):
        """Griffures droites : des plans parallèles, tirés au hasard et interrompus, coupent la surface."""
        total = None
        for i, d in enumerate(((0.20, 0.55, 0.81), (0.35, -0.62, 0.70), (0.12, 0.97, 0.22), (-0.50, 0.18, 0.85))):
            u = self.noeud("ShaderNodeVectorMath", self.position, d, operation="DOT_PRODUCT", sortie=1)
            u = self.math("DIVIDE", self.plus(u, 500.0 + 37.0 * i), pas * (1.0 + 0.23 * i))
            rang = self.math("FLOOR", u)
            hasard = self.noeud("ShaderNodeTexWhiteNoise", None, self.plus(rang, 13.7 * i), noise_dimensions="1D")
            ecart = self.math("ABSOLUTE", self.moins(self.moins(u, rang), self.plus(0.2, self.fois(hasard, 0.6))))
            trait = self.moins(1.0, self.lisser(ecart, 0.0, largeur / pas))
            # Chaque plan a sa propre zone : les griffures sont courtes et dispersées.
            decale = self.noeud("ShaderNodeVectorMath", self.position,
                                self.noeud("ShaderNodeCombineXYZ", self.fois(rang, 31.0), self.fois(rang, -17.0), 5.0 * i),
                                operation="ADD")
            zone = self.lisser(self.bruit(decale, 0.055, 1.0), 0.72 - 0.25 * densite, 0.78 - 0.25 * densite)
            part = self.fois(trait, zone)
            total = part if total is None else self.math("MAXIMUM", total, part)
        return total


def _acier_bleui(g, tole=False):
    """tole : paroi mince, où la recherche d'arêtes par l'intérieur trouverait l'autre face partout."""
    large = g.bruit(None, 0.045, 4.0, 0.6)
    moyen = g.bruit(None, 0.35, 3.0, 0.6)
    poli = g.bruit(g.etirer(5.0, 5.0, 0.12), 1.0, 2.0)  # traces de polissage dans la longueur
    griffes = g.rayures(9.0, 0.07, 0.12)
    saillie = g.plus(0.12 if tole else g.fois(g.arete(1.5), 1.9), g.fois(g.moins(large, 0.5), 1.1), g.fois(g.moins(moyen, 0.5), 0.9),
                     g.fois(g.attribut("frottement"), 0.55))
    usure = g.math("MAXIMUM", g.lisser(saillie, 0.34, 0.86), g.fois(griffes, 0.40))
    creux = g.creux(4.0)

    # Plus clair qu'un vrai bleui, et moins métallique : l'arme doit rester lisible sous la lune.
    bleu = g.teinte(g.lisser(large, 0.35, 0.65), (0.050, 0.057, 0.070), (0.078, 0.085, 0.098))
    brun = g.teinte(g.lisser(moyen, 0.52, 0.75, 0.0, 0.5), bleu, (0.092, 0.072, 0.056))
    nu = g.teinte(poli, (0.21, 0.20, 0.185), (0.34, 0.33, 0.31))
    couleur = g.teinte(usure, brun, nu)
    depot = g.fois(g.lisser(creux, 0.25, 0.85), g.lisser(moyen, 0.3, 0.7))
    couleur = g.teinte(g.fois(depot, 0.55), couleur, (0.030, 0.020, 0.013))

    rugosite = g.plus(0.30, g.fois(g.moins(large, 0.5), 0.35), g.fois(g.moins(moyen, 0.5), 0.22),
                      g.fois(g.moins(poli, 0.5), 0.10), g.fois(depot, 0.35))
    rugosite = g.melange(usure, rugosite, g.plus(0.30, g.fois(g.moins(moyen, 0.5), 0.3)))
    metal = g.melange(depot, g.melange(usure, 0.58, 0.92), 0.25)
    return couleur, metal, rugosite, g.fois(griffes, -0.012)


def _acier_strie(g, pas=1.75, profondeur=0.42):
    """Stries verticales de préhension, taillées en travers de la glissière."""
    couleur, metal, rugosite, relief = _acier_bleui(g)
    dent = g.fois(g.math("PINGPONG", g.math("DIVIDE", g.axe(2), pas), 0.5), 2.0)
    crete = g.lisser(dent, 0.62, 0.95)
    couleur = g.teinte(g.fois(crete, 0.38), couleur, (0.20, 0.19, 0.175))
    fond = g.moins(1.0, g.lisser(dent, 0.05, 0.45))
    couleur = g.teinte(g.fois(fond, 0.75), couleur, (0.012, 0.011, 0.011))
    return couleur, metal, g.plus(rugosite, g.fois(fond, 0.2)), \
        g.plus(relief, g.fois(g.math("MINIMUM", dent, 0.8), profondeur))


def _acier_pointe(g):
    """Petit quadrillage d'un poussoir en acier."""
    couleur, metal, rugosite, relief = _acier_bleui(g)
    dents = [g.fois(g.math("PINGPONG", g.math("DIVIDE", g.axe(a), 0.85), 0.5), 2.0) for a in (1, 2)]
    pointe = g.math("MINIMUM", *dents)
    couleur = g.teinte(g.fois(g.lisser(pointe, 0.5, 0.95), 0.5), couleur, (0.24, 0.23, 0.21))
    return couleur, metal, rugosite, g.plus(relief, g.fois(pointe, 0.25))


def _acier_gradue(g, pas=3.1):
    """Lamelle de hausse : traits fins en travers, sans chiffres."""
    couleur, metal, rugosite, relief = _acier_bleui(g)
    trait = g.moins(1.0, g.lisser(g.fois(g.math("PINGPONG", g.math("DIVIDE", g.axe(2), pas), 0.5), pas), 0.12, 0.30))
    trait = g.fois(trait, g.lisser(g.math("ABSOLUTE", g.axe(0)), 1.6, 1.8))
    return g.teinte(g.fois(trait, 0.8), couleur, (0.30, 0.29, 0.27)), metal, rugosite, g.plus(relief, g.fois(trait, -0.08))


def _acier_blanc(g):
    large = g.bruit(None, 0.06, 4.0, 0.6)
    moyen = g.bruit(None, 0.5, 3.0, 0.65)
    poli = g.bruit(g.etirer(6.0, 6.0, 0.10), 1.0, 2.0)
    griffes = g.rayures(5.0, 0.10, 0.55)
    creux = g.lisser(g.creux(4.0), 0.2, 0.8)
    couleur = g.teinte(poli, (0.27, 0.262, 0.245), (0.42, 0.41, 0.385))
    tache = g.lisser(g.plus(large, g.fois(g.moins(moyen, 0.5), 0.5)), 0.52, 0.72)
    couleur = g.teinte(g.fois(tache, 0.45), couleur, (0.155, 0.135, 0.112))
    couleur = g.teinte(g.fois(creux, 0.75), couleur, (0.045, 0.034, 0.026))
    couleur = g.teinte(g.fois(griffes, 0.35), couleur, (0.55, 0.54, 0.52))
    rugosite = g.plus(0.27, g.fois(tache, 0.20), g.fois(creux, 0.25), g.fois(g.moins(poli, 0.5), 0.16))
    return couleur, g.melange(creux, 0.95, 0.5), rugosite, g.fois(griffes, -0.014)


def _acier_lame(g):
    """Acier de lame : terni par le service, avec un fil repassé à la pierre."""
    couleur, metal, rugosite, relief = _acier_blanc(g)
    couleur = g.teinte(0.35, couleur, (0.115, 0.112, 0.108))
    fil = g.fois(g.lisser(g.axe(1), -10.6, -9.6, 1.0, 0.0), g.lisser(g.axe(2), 100.0, 140.0, 1.0, 0.0))
    pointe = g.fois(g.lisser(g.arete(1.4), 0.55, 0.80), g.lisser(g.axe(2), 100.0, 140.0))
    affute = g.math("MAXIMUM", fil, pointe)
    couleur = g.teinte(g.fois(affute, 0.8), couleur, (0.46, 0.455, 0.44))
    return couleur, metal, g.melange(affute, g.plus(rugosite, 0.06), 0.24), relief


def _acier_noir(g):
    """Fond de trou et intérieur de canon."""
    bruit = g.bruit(None, 0.6, 2.0)
    return g.teinte(bruit, (0.006, 0.006, 0.006), (0.014, 0.013, 0.012)), 0.3, 0.72, 0.0


def _craie(g):
    """Craie passée sur le guidon, déjà un peu effacée."""
    grain = g.bruit(None, 1.4, 3.0, 0.65)
    reste = g.lisser(grain, 0.36, 0.52)
    return g.teinte(reste, (0.14, 0.14, 0.135), (0.60, 0.585, 0.54)), 0.0, 0.88, g.fois(grain, 0.05)


def _bois(g):
    p = g.position
    x, y, z = g.axe(0), g.axe(1), g.axe(2)
    # Le fil suit la pente de la poignée : sinon il coupe la crosse et fait placage.
    remous = g.bruit(g.etirer(0.011, 0.011, 0.0032), 1.0, 3.0, 0.55)
    remous2 = g.bruit(g.etirer(0.045, 0.045, 0.010), 1.0, 2.0)
    hauteur = g.plus(y, g.fois(z, 0.045), g.fois(g.moins(remous, 0.5), 74.0), g.fois(g.moins(remous2, 0.5), 9.0))
    cote = g.plus(x, 46.0)
    rayon = g.math("SQRT", g.plus(g.fois(hauteur, hauteur), g.fois(cote, cote)))
    onde = g.math("FRACT", g.math("DIVIDE", rayon, 6.4))
    cerne = g.fois(g.lisser(onde, 0.15, 0.93), g.moins(1.0, g.lisser(onde, 0.93, 1.0)))
    veine = g.bruit(g.etirer(0.75, 0.75, 0.016), 1.0, 4.0, 0.6, 0.4)
    fibre = g.bruit(g.etirer(3.6, 3.6, 0.07), 1.0, 3.0, 0.65)
    pores = g.lisser(g.bruit(g.etirer(4.2, 4.2, 0.13), 1.0, 1.0), 0.615, 0.70)
    pores = g.fois(pores, g.lisser(cerne, 0.0, 0.7, 0.35, 1.0))

    clair = g.teinte(g.lisser(veine, 0.32, 0.68), (0.074, 0.034, 0.0150), (0.128, 0.064, 0.029))
    sombre = g.teinte(g.lisser(veine, 0.32, 0.68), (0.040, 0.0175, 0.0080), (0.074, 0.034, 0.0155))
    couleur = g.teinte(g.fois(cerne, 0.72), clair, sombre)
    couleur = g.teinte(g.lisser(fibre, 0.28, 0.72, 0.0, 0.40), couleur, (0.040, 0.018, 0.0085))
    couleur = g.teinte(g.fois(pores, 0.70), couleur, (0.012, 0.0062, 0.0040))

    creux = g.lisser(g.creux(7.0), 0.10, 0.75)
    sale = g.bruit(None, 0.05, 4.0, 0.6)
    couleur = g.teinte(g.fois(creux, 0.80), couleur, (0.017, 0.010, 0.007))
    couleur = g.teinte(g.fois(g.lisser(sale, 0.54, 0.74), 0.50), couleur, (0.034, 0.017, 0.010))
    arete = g.lisser(g.plus(g.arete(2.6), g.fois(g.moins(sale, 0.5), 0.35)), 0.16, 0.42)
    couleur = g.teinte(g.fois(arete, 0.45), couleur, (0.165, 0.092, 0.047))

    # Coups et entailles, plus sombres et ternes.
    griffes = g.rayures(23.0, 0.26, 0.10)
    coups = g.moins(1.0, g.lisser(g.cellules(g.etirer(0.055, 0.055, 0.020), 1.0), 0.03, 0.10))
    marque = g.math("MAXIMUM", g.fois(griffes, 0.6), g.fois(coups, 0.7))
    couleur = g.teinte(g.fois(marque, 0.55), couleur, (0.022, 0.012, 0.008))

    rugosite = g.plus(0.47, g.fois(g.moins(fibre, 0.5), 0.24), g.fois(pores, 0.20), g.fois(g.moins(sale, 0.5), 0.35),
                      g.fois(arete, -0.08), g.fois(marque, 0.12))
    relief = g.plus(g.fois(pores, -0.055), g.fois(fibre, 0.030), g.fois(griffes, -0.10), g.fois(coups, -0.22))
    return couleur, 0.0, rugosite, relief


def _corne(g, relief=0.0, pointe=None):
    grain = g.bruit(None, 0.9, 4.0, 0.65)
    large = g.bruit(None, 0.05, 3.0)
    creux = g.lisser(g.creux(3.0), 0.15, 0.8)
    arete = g.lisser(g.plus(g.arete(1.6), g.fois(g.moins(large, 0.5), 0.5)), 0.12, 0.42)
    couleur = g.teinte(large, (0.013, 0.011, 0.010), (0.026, 0.022, 0.019))
    couleur = g.teinte(g.fois(arete, 0.45), couleur, (0.070, 0.058, 0.047))
    rugosite = g.plus(0.42, g.fois(g.moins(grain, 0.5), 0.25), g.fois(creux, 0.2))
    if pointe is not None:
        use = g.fois(g.lisser(pointe, 0.55, 1.0), g.lisser(large, 0.35, 0.65))
        couleur = g.teinte(g.fois(use, 0.55), couleur, (0.082, 0.070, 0.058))
        fond = g.moins(1.0, g.lisser(pointe, 0.0, 0.35))
        couleur = g.teinte(g.fois(fond, 0.7), couleur, (0.030, 0.023, 0.016))  # poussière au fond des rainures
        rugosite = g.plus(rugosite, g.fois(fond, 0.22), g.fois(use, -0.08))
    couleur = g.teinte(g.fois(creux, 0.7), couleur, (0.012, 0.009, 0.007))
    return couleur, 0.0, rugosite, relief


def _corne_quadrillee(g, pas=1.55, pente=0.62, profondeur=0.42):
    """Pointes de diamant : deux familles de rainures croisées."""
    y, z = g.axe(1), g.axe(2)
    hauteurs = []
    for signe in (1.0, -1.0):
        u = g.math("DIVIDE", g.plus(z, g.fois(y, signe * pente)), pas)
        triangle = g.fois(g.math("PINGPONG", u, 0.5), 2.0)
        hauteurs.append(triangle)
    pointe = g.math("MINIMUM", *hauteurs)
    return _corne(g, g.fois(g.math("MINIMUM", pointe, 0.82), profondeur), pointe)


def _laiton(g):
    large = g.bruit(None, 0.12, 4.0, 0.6)
    moyen = g.bruit(None, 0.9, 3.0, 0.6)
    tour = g.bruit(g.etirer(0.05, 0.05, 6.0), 1.0, 2.0)  # traces d'usinage autour de l'étui
    creux = g.lisser(g.creux(1.6), 0.15, 0.8)
    couleur = g.teinte(large, (0.50, 0.305, 0.098), (0.64, 0.42, 0.155))
    terni = g.lisser(g.plus(large, g.fois(g.moins(moyen, 0.5), 0.6)), 0.50, 0.78)
    couleur = g.teinte(g.fois(terni, 0.60), couleur, (0.225, 0.118, 0.042))
    couleur = g.teinte(g.fois(creux, 0.75), couleur, (0.060, 0.032, 0.014))
    rugosite = g.plus(0.26, g.fois(terni, 0.24), g.fois(creux, 0.2), g.fois(g.moins(tour, 0.5), 0.18))
    return couleur, g.melange(creux, 0.95, 0.6), rugosite, g.fois(g.moins(tour, 0.5), 0.006)


def _maillechort(g):
    large = g.bruit(None, 0.10, 4.0, 0.6)
    fin = g.bruit(g.etirer(3.0, 3.0, 0.3), 1.0, 2.0)
    couleur = g.teinte(large, (0.36, 0.325, 0.285), (0.52, 0.485, 0.435))
    return couleur, 0.95, g.plus(0.24, g.fois(g.moins(large, 0.5), 0.35), g.fois(g.moins(fin, 0.5), 0.12)), 0.0


def _amorce(g):
    large = g.bruit(None, 0.6, 3.0)
    return g.teinte(large, (0.36, 0.150, 0.070), (0.54, 0.250, 0.120)), 0.95, 0.34, 0.0


def _culot_brule(g):
    """Bouche d'un étui tiré : laiton noirci par la poudre."""
    large = g.bruit(None, 0.5, 3.0)
    return g.teinte(large, (0.020, 0.016, 0.012), (0.095, 0.055, 0.024)), 0.55, 0.62, 0.0


MATIERES = {
    "acier_bleui": _acier_bleui, "tole_bleuie": lambda g: _acier_bleui(g, True), "acier_strie": _acier_strie,
    "acier_pointe": _acier_pointe, "acier_gradue": _acier_gradue,
    "acier_blanc": _acier_blanc, "acier_lame": _acier_lame, "acier_noir": _acier_noir, "craie": _craie, "bois": _bois,
    "corne": _corne, "corne_quadrillee": _corne_quadrillee, "laiton": _laiton, "maillechort": _maillechort,
    "amorce": _amorce, "culot_brule": _culot_brule,
}


def preparer(materiau, rayon_arrondi, distance_occlusion):
    """Construit les nœuds et renvoie une fonction qui choisit ce que la cuisson enregistre."""
    g = Graphe(materiau)
    couleur, metal, rugosite, relief = MATIERES[materiau.name.split(".")[0]](g)
    arbre = g.arbre
    sortie = arbre.nodes.new("ShaderNodeOutputMaterial")
    emission = arbre.nodes.new("ShaderNodeEmission")
    surface = arbre.nodes.new("ShaderNodeBsdfDiffuse")

    normale = g.noeud("ShaderNodeBevel", rayon_arrondi, samples=16)
    if isinstance(relief, bpy.types.NodeSocket):
        normale = g.noeud("ShaderNodeBump", 1.0, 1.0, None, relief, normale)
    arbre.links.new(normale, surface.inputs["Normal"])

    ouverture = g.occlusion(distance_occlusion)
    masque = arbre.nodes.new("ShaderNodeCombineColor")
    for entree, valeur in zip(masque.inputs, (metal, ouverture, rugosite)):
        if isinstance(valeur, bpy.types.NodeSocket):
            arbre.links.new(valeur, entree)
        else:
            entree.default_value = valeur

    def choisir(passe):
        if passe == "normale":
            arbre.links.new(surface.outputs[0], sortie.inputs["Surface"])
            return
        arbre.links.new(emission.outputs[0], sortie.inputs["Surface"])
        if passe == "couverture":
            emission.inputs["Color"].default_value = (1, 1, 1, 1)
        else:
            arbre.links.new({"couleur": couleur, "masque": masque.outputs[0]}[passe], emission.inputs["Color"])

    return choisir


def apercu(materiau, rayon_arrondi=0.35):
    """Même matière, éclairée normalement, pour regarder la forme avant la cuisson."""
    g = Graphe(materiau)
    couleur, metal, rugosite, relief = MATIERES[materiau.name.split(".")[0]](g)
    normale = g.noeud("ShaderNodeBevel", rayon_arrondi, samples=6)
    if isinstance(relief, bpy.types.NodeSocket):
        normale = g.noeud("ShaderNodeBump", 1.0, 1.0, None, relief, normale)
    principal = g.arbre.nodes.new("ShaderNodeBsdfPrincipled")
    for nom, valeur in (("Base Color", couleur), ("Metallic", metal), ("Roughness", rugosite), ("Normal", normale)):
        if isinstance(valeur, bpy.types.NodeSocket):
            g.arbre.links.new(valeur, principal.inputs[nom])
        else:
            principal.inputs[nom].default_value = valeur
    sortie = g.arbre.nodes.new("ShaderNodeOutputMaterial")
    g.arbre.links.new(principal.outputs[0], sortie.inputs["Surface"])
