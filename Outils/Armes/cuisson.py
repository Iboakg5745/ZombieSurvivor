"""Du dessin au fichier de jeu : dépliage, cuisson des textures, modèle allégé et export FBX."""
import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import forge
import matieres


ECART_PIECES = 3000.0  # millimètres entre deux pièces pendant la cuisson


class Modele:
    """Un modèle du jeu : des pièces mobiles, chacune avec son pivot, et des repères."""

    def __init__(self, nom, taille_texture, arrondi=0.35, occlusion=11.0):
        self.nom = nom
        self.taille = taille_texture
        self.arrondi = arrondi
        self.occlusion = occlusion
        self.pieces = {}
        self.pivots = {}
        self.densites = {}
        self.densite_zone = lambda z: 1.0  # finesse de la texture selon la place sur l'arme
        self.hors_lointain = set()
        self.reperes = {}
        self.origine = (0, 0, 0)  # point du dessin placé à la racine du prefab

    def piece(self, nom, coques, pivot=(0, 0, 0), densite=1.0, lointain=True):
        """lointain : faux pour ce qui ne se voit pas à distance, absent du modèle allégé."""
        o = forge.joindre(coques, nom)
        caches = forge.retirer_faces_cachees(o)
        forge.finir(o)
        self.pieces[nom], self.pivots[nom], self.densites[nom] = o, pivot, densite
        if not lointain:
            self.hors_lointain.add(nom)
        print(f"  {nom} : {forge.triangles(o)} triangles, {caches} faces cachées retirées")
        return o

    def repere(self, nom, x, y, z, rx=0.0, ry=0.0, rz=0.0):
        """Position en millimètres et angles d'Euler d'Unity, en degrés."""
        self.reperes[nom] = ((x, y, z), (rx, ry, rz))


# ---------------------------------------------------------------- outils numpy

def _positions(maillage):
    v = np.empty(len(maillage.vertices) * 3, np.float32)
    maillage.vertices.foreach_get("co", v)
    return v.reshape(-1, 3)


def _attribut(maillage, nom, type_, domaine, valeurs):
    a = maillage.attributes.get(nom) or maillage.attributes.new(nom, type_, domaine)
    a.data.foreach_set("vector" if type_ == "FLOAT_VECTOR" else "value", np.asarray(valeurs).ravel())


def activer(*objets):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objets:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objets[0]


def noter_origine(o):
    """Garde la position de dessin de chaque sommet : les matières en dépendent, même si la pièce est déplacée."""
    p = _positions(o.data)
    _attribut(o.data, "origine", "FLOAT_VECTOR", "POINT", np.stack([-p[:, 0], p[:, 2], -p[:, 1]], 1))


# ---------------------------------------------------------------- dépliage

def _visibilite(maillage):
    """Part du ciel vue depuis chaque face : proche de 0 au fond d'un logement."""
    bm = bmesh.new()
    bm.from_mesh(maillage)
    arbre = BVHTree.FromBMesh(bm)
    vue = np.zeros(len(bm.faces))
    angle_or = math.pi * (3 - math.sqrt(5))
    rayons = []
    for i in range(28):  # demi-sphère, davantage de rayons autour de la normale
        r = math.sqrt((i + 0.5) / 28)
        rayons.append((r * math.cos(i * angle_or), r * math.sin(i * angle_or), math.sqrt(1 - r * r)))
    for f in bm.faces:
        n = f.normal
        u = n.orthogonal().normalized()
        v = n.cross(u)
        depart = f.calc_center_median() + n * 0.03
        libres = sum(arbre.ray_cast(depart, u * x + v * y + n * z, 400.0)[0] is None for x, y, z in rayons)
        vue[f.index] = libres / len(rayons)
    bm.free()
    return vue


def _ilots(maillage, uv):
    """Numéro d'îlot de chaque triangle : deux triangles se suivent s'ils partagent une arête dans la nappe."""
    n = len(maillage.polygons)
    boucles = np.empty(n * 3, np.int32)
    maillage.loops.foreach_get("vertex_index", boucles)
    parent = list(range(n))

    def racine(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    cles = np.round(uv.reshape(-1, 2) * 65536).astype(np.int64)
    vues = {}
    for f in range(n):
        for k in range(3):
            a, b = f * 3 + k, f * 3 + (k + 1) % 3
            bout_a, bout_b = (boucles[a], *cles[a]), (boucles[b], *cles[b])
            arete = (bout_a, bout_b) if bout_a < bout_b else (bout_b, bout_a)
            if arete in vues:
                parent[racine(f)] = racine(vues[arete])
            else:
                vues[arete] = f
    return np.unique([racine(i) for i in range(n)], return_inverse=True)[1]


def _lire_uv(maillage):
    uv = np.empty(len(maillage.loops) * 2, np.float32)
    maillage.uv_layers.active.data.foreach_get("uv", uv)
    return uv.reshape(-1, 2)


def deplier(o, densites_faces, longueur_ilot, marge):
    """Îlots découpés selon l'angle des faces, puis selon la longueur : un canon d'un seul tenant imposerait
    une texture floue à toute l'arme. Les recoins presque invisibles reçoivent peu de pixels."""
    maillage = o.data
    if not maillage.uv_layers:
        maillage.uv_layers.new(name="UV")
    n = len(maillage.polygons)
    centres = np.empty(n * 3, np.float32)
    maillage.polygons.foreach_get("center", centres)
    z = -centres.reshape(-1, 3)[:, 1]
    pieces = np.empty(n, np.int32)
    maillage.attributes["piece"].data.foreach_get("value", pieces)
    groupes = {}
    for p in np.unique(pieces):
        faces = np.nonzero(pieces == p)[0]
        bas, haut = z[faces].min(), z[faces].max()
        troncons = max(1, math.ceil((haut - bas) / longueur_ilot))
        rang = np.minimum(((z[faces] - bas) / max(haut - bas, 1e-6) * troncons).astype(int), troncons - 1)
        for t in range(troncons):
            groupes[(p, t)] = faces[rang == t]

    activer(o)
    bpy.context.scene.tool_settings.mesh_select_mode = (False, False, True)
    for faces in groupes.values():
        if len(faces) == 0:
            continue
        choix = np.zeros(n, bool)
        choix[faces] = True
        maillage.vertices.foreach_set("select", np.zeros(len(maillage.vertices), bool))
        maillage.edges.foreach_set("select", np.zeros(len(maillage.edges), bool))
        maillage.polygons.foreach_set("select", choix)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.uv.smart_project(angle_limit=forge.ANGLE_VIF - math.radians(2), island_margin=0.0, area_weight=0.0,
                                 correct_aspect=True, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")

    def tout_editer(*operations):
        maillage.polygons.foreach_set("select", np.ones(n, bool))
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        for operation in operations:
            operation()
        bpy.ops.object.mode_set(mode="OBJECT")

    tout_editer(bpy.ops.uv.average_islands_scale)
    uv = _lire_uv(maillage)
    ilots = _ilots(maillage, uv)
    aires = np.empty(n, np.float32)
    maillage.polygons.foreach_get("area", aires)
    aire_ilots = np.maximum(np.bincount(ilots, aires), 1e-9)
    vue = np.bincount(ilots, _visibilite(maillage) * aires) / aire_ilots
    densites = np.bincount(ilots, np.asarray(densites_faces) * aires) / aire_ilots
    part = np.clip((vue - 0.04) / 0.26, 0, 1)
    visible = 0.28 + 0.72 * part * part * (3 - 2 * part)
    facteur = (densites * visible)[ilots]
    uv *= np.repeat(facteur, 3)[:, None]
    maillage.uv_layers.active.data.foreach_set("uv", uv.astype(np.float32).ravel())

    tout_editer(lambda: bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", scale=True, margin_method="FRACTION",
                                                margin=marge, shape_method="CONCAVE"))
    uv = _lire_uv(maillage).reshape(-1, 3, 2)
    a, b = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    surfaces = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]) / 2
    montre = visible[ilots] > 0.8
    return surfaces.sum(), math.sqrt(surfaces[montre].sum() / aires[montre].sum()), ilots.max() + 1


# ---------------------------------------------------------------- cuisson

def _carte_graphique():
    reglages = bpy.context.preferences.addons["cycles"].preferences
    for type_ in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
        try:
            reglages.compute_device_type = type_
        except TypeError:
            continue
        reglages.get_devices()
        choisis = [d for d in reglages.devices if d.type == type_]
        if choisis:
            for d in reglages.devices:
                d.use = d.type == type_
            return "GPU"
    return "CPU"


def preparer_cycles(echantillons):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = _carte_graphique()
    scene.cycles.samples = echantillons
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.use_denoising = False


def _remplir(image, masque):
    """Étend les couleurs hors des îlots, de plus en plus floues : aucune couture n'apparaît de loin."""
    niveaux = [(image * masque[..., None], masque.astype(np.float32))]
    while niveaux[-1][0].shape[0] > 1:
        c, m = niveaux[-1]
        c = c[0::2, 0::2] + c[1::2, 0::2] + c[0::2, 1::2] + c[1::2, 1::2]
        m = m[0::2, 0::2] + m[1::2, 0::2] + m[0::2, 1::2] + m[1::2, 1::2]
        plein = np.maximum(m, 1e-6)[..., None]
        niveaux.append((c / plein * (m > 0)[..., None], (m > 0).astype(np.float32)))
    couleur = niveaux[-1][0]
    for c, m in reversed(niveaux[:-1]):
        grand = couleur.repeat(2, 0).repeat(2, 1)
        couleur = np.where(m[..., None] > 0, c, grand)
    return couleur


def cuire(o, taille, arrondi, occlusion, echantillons=96):
    """Renvoie couleur (sRGB), masque (métal, occlusion, lissage) et normale, entre 0 et 1."""
    preparer_cycles(echantillons)
    image = bpy.data.images.new("cuisson", taille, taille, alpha=True, float_buffer=True, is_data=True)
    choix = {}
    for m in o.data.materials:
        choix[m] = matieres.preparer(m, arrondi, occlusion)
        cible = m.node_tree.nodes.new("ShaderNodeTexImage")
        cible.image = image
        m.node_tree.nodes.active = cible

    activer(o)
    resultats = {}
    for passe in ("couverture", "couleur", "masque", "normale"):
        for choisir in choix.values():
            choisir(passe)
        image.pixels.foreach_set(np.zeros(taille * taille * 4, np.float32))
        bpy.ops.object.bake(type="NORMAL" if passe == "normale" else "EMIT", margin=0, use_clear=True,
                            normal_space="TANGENT", target="IMAGE_TEXTURES", save_mode="INTERNAL")
        pixels = np.empty(taille * taille * 4, np.float32)
        image.pixels.foreach_get(pixels)
        resultats[passe] = pixels.reshape(taille, taille, 4)
    bpy.data.images.remove(image)

    couvert = resultats["couverture"][..., 0] > 0.5
    couleur = _remplir(np.clip(resultats["couleur"][..., :3], 0, 1), couvert)
    couleur = np.where(couleur <= 0.0031308, couleur * 12.92, 1.055 * np.power(np.maximum(couleur, 1e-8), 1 / 2.4) - 0.055)
    masque = _remplir(np.clip(resultats["masque"][..., :3], 0, 1), couvert)
    masque[..., 2] = 1 - masque[..., 2]  # Unity attend un lissage, pas une rugosité
    normale = _remplir(resultats["normale"][..., :3], couvert)
    vecteur = normale * 2 - 1
    vecteur /= np.maximum(np.linalg.norm(vecteur, axis=2, keepdims=True), 1e-6)
    return couleur, masque, vecteur * 0.5 + 0.5, couvert


def reduire(image, facteur):
    t = image.shape[0] // facteur
    return image.reshape(t, facteur, t, facteur, -1).mean((1, 3))


def enregistrer(image, chemin, alpha=None, qualite=None):
    """PNG, ou JPEG si une qualité est donnée. Les valeurs sont écrites telles quelles."""
    taille = image.shape[0]
    pixels = np.ones((taille, taille, 4), np.float32)
    pixels[..., :3] = image
    if alpha is not None:
        pixels[..., 3] = alpha
    b = bpy.data.images.new("sortie", taille, taille, alpha=alpha is not None, is_data=True)
    b.alpha_mode = "CHANNEL_PACKED"
    b.pixels.foreach_set(np.round(np.clip(pixels, 0, 1) * 255).astype(np.float32).ravel() / 255)
    b.filepath_raw = chemin
    b.file_format = "JPEG" if qualite else "PNG"
    if qualite:
        b.save(quality=qualite)
    else:
        b.save()
    bpy.data.images.remove(b)
    print(f"  {os.path.basename(chemin)} : {os.path.getsize(chemin) / 1e6:.2f} Mo")


# ---------------------------------------------------------------- assemblage

def assembler(modele, longueur_ilot=330.0, marge=0.0022):
    """Une seule nappe de texture pour toutes les pièces, écartées les unes des autres pour que l'ombre d'une pièce
    mobile ne reste pas imprimée sur sa voisine."""
    noms = list(modele.pieces)
    for i, nom in enumerate(noms):
        o = modele.pieces[nom]
        noter_origine(o)
        _attribut(o.data, "piece", "INT", "FACE", np.full(len(o.data.polygons), i, np.int32))
        o.data.transform(Matrix.Translation((ECART_PIECES * i, 0, 0)))
    activer(*modele.pieces.values())
    bpy.ops.object.join()
    tout = bpy.context.object
    tout.name = modele.nom

    pieces = np.empty(len(tout.data.polygons), np.int32)
    tout.data.attributes["piece"].data.foreach_get("value", pieces)
    centres = np.empty(len(tout.data.polygons) * 3, np.float32)
    tout.data.polygons.foreach_get("center", centres)
    densites = np.array([modele.densites[n] for n in noms])[pieces]
    densites *= np.vectorize(modele.densite_zone)(-centres.reshape(-1, 3)[:, 1])
    couverture, echelle, ilots = deplier(tout, densites, longueur_ilot, marge)
    print(f"  {ilots} îlots, nappe remplie à {couverture:.0%}, {echelle * modele.taille:.1f} pixels par millimètre visible en moyenne")
    return tout


def separer(modele, tout):
    """Reprend chaque pièce depuis l'ensemble déplié, remise à sa place."""
    noms = list(modele.pieces)
    resultat = {}
    for i, nom in enumerate(noms):
        o = forge.copier(tout)
        o.name = nom
        garder_pieces(o, {i})
        o.data.transform(Matrix.Translation((-ECART_PIECES * i, 0, 0)))
        o.data.update()
        resultat[nom] = o
    return resultat


def garder_pieces(o, indices):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    couche = bm.faces.layers.int["piece"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[couche] not in indices], context="FACES")
    bm.to_mesh(o.data)
    bm.free()


def reunir(objets, nom):
    """Fond des copies dans un seul maillage, avec leur texture."""
    activer(*objets)
    if len(objets) > 1:
        bpy.ops.object.join()
    bpy.context.object.name = nom
    return bpy.context.object


def alleger(modele, pieces, cible):
    """Modèle lointain : tout en un seul maillage, avec la même texture."""
    o = reunir([forge.copier(p) for nom, p in pieces.items() if nom not in modele.hors_lointain], "Lointain")
    retires = forge.retirer_faces_cachees(o)
    depart = forge.triangles(o)
    forge._modifier(o, "DECIMATE", ratio=min(1.0, cible / depart), use_collapse_triangulate=True)
    forge.finir(o)
    print(f"  Lointain : {forge.triangles(o)} triangles (depuis {depart}, {retires} faces cachées retirées)")
    return o


def exporter(modele, objets, chemin):
    """Un maillage par pièce, son pivot à l'origine, en mètres. Le générateur Unity remonte l'arme avec les repères."""
    for o in list(bpy.context.scene.collection.objects):
        if o not in objets.values():
            bpy.data.objects.remove(o)
    echelle = forge.MM
    for nom, o in objets.items():
        pivot = Vector(forge.vers_blender(modele.pivots.get(nom, (0, 0, 0))))
        o.data.transform(Matrix.Scale(echelle, 4) @ Matrix.Translation(-pivot))
        for a in [a for a in o.data.attributes if a.name in ("origine", "piece", "frottement")]:
            o.data.attributes.remove(a)
        o.data.materials.clear()
        o.data.name = nom
        o.name = nom
        o.data.update()
    activer(*objets.values())
    bpy.ops.export_scene.fbx(filepath=chemin, use_selection=True, object_types={"MESH"}, mesh_smooth_type="FACE",
                             use_tspace=False, use_triangles=True, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", bake_anim=False,
                             add_leaf_bones=False, use_custom_props=False, use_metadata=False, path_mode="STRIP")
    print(f"  {os.path.basename(chemin)} : {os.path.getsize(chemin) / 1e6:.2f} Mo")


def ecrire_reperes(modele, noms, chemin):
    """Pivots et repères en mètres, dans le repère d'Unity, lus par le générateur du projet."""
    def m(p):
        return {axe: round((v - o) * forge.MM, 6) for axe, v, o in zip("xyz", p, modele.origine)}

    def d(a):
        return {"x": a[0], "y": a[1], "z": a[2]}

    donnees = {
        "pieces": [{"nom": n, "position": m(modele.pivots.get(n, (0, 0, 0)))} for n in noms],
        "reperes": [{"nom": n, "position": m(p), "angles": d(a)} for n, (p, a) in modele.reperes.items()],
    }
    with open(chemin, "w", encoding="utf-8", newline="\n") as f:
        json.dump(donnees, f, ensure_ascii=False, indent=2)
        f.write("\n")


# ---------------------------------------------------------------- aperçu

def photographier(chemin, vues, objets=None, taille=(1600, 900), echantillons=48, lumiere=1.0):
    """Rendu de contrôle. vues : [(centre, rayon, tangage, lacet)], angles d'Unity en degrés, lacet 90 = vu de la droite vers la gauche."""
    preparer_cycles(echantillons)
    scene = bpy.context.scene
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = taille
    scene.view_settings.view_transform = "AgX"
    monde = scene.world or bpy.data.worlds.new("monde")
    scene.world = monde
    fond = monde.node_tree.nodes.get("Background")
    fond.inputs[0].default_value = (0.32, 0.34, 0.37, 1)
    fond.inputs[1].default_value = 0.55 * lumiere
    temporaires = []
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    temporaires.append(cam)
    scene.camera = cam
    cam.data.lens = 85
    sorties = []
    for i, (centre, rayon, tangage, lacet) in enumerate(vues):
        t, l = math.radians(tangage), math.radians(lacet)
        avant = Vector((math.sin(l) * math.cos(t), -math.sin(t), math.cos(l) * math.cos(t)))
        champ = 2 * math.atan(36 / 2 / 85)
        distance = rayon / math.sin(champ / 2)
        position = Vector(centre) - avant * distance
        cam.location = forge.vers_blender(position)
        cam.rotation_euler = Vector(forge.vers_blender(avant)).to_track_quat("-Z", "Y").to_euler()
        cam.data.clip_start, cam.data.clip_end = distance * 0.02, distance * 4
        lampes = []
        for dx, dy, force, cote in ((-0.7, 1.1, 5.0, 1.2), (1.2, 0.35, 2.2, 1.6), (0.1, -0.9, 0.7, 2.0)):
            droite = avant.cross(Vector((0, 1, 0))).normalized() * -1
            haut = Vector((0, 1, 0))
            p = Vector(centre) + (droite * dx + haut * dy - avant * 0.9) * rayon * 2.2
            lampe = bpy.data.objects.new("lampe", bpy.data.lights.new("lampe", "AREA"))
            lampe.data.energy = force * rayon * rayon * 26 * lumiere
            lampe.data.size = rayon * cote
            lampe.location = forge.vers_blender(p)
            lampe.rotation_euler = Vector(forge.vers_blender(Vector(centre) - p)).to_track_quat("-Z", "Y").to_euler()
            scene.collection.objects.link(lampe)
            lampes.append(lampe)
        nom = f"{chemin}_{i}.png"
        scene.render.filepath = nom
        bpy.ops.render.render(write_still=True)
        sorties.append(nom)
        for lampe in lampes:
            bpy.data.objects.remove(lampe)
    for o in temporaires:
        bpy.data.objects.remove(o)
    return sorties
