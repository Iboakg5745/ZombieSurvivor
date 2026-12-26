"""Outils de maillage pour modeler_personnages.py : lecture du pack, coupes, anneaux, poids des os."""
import math

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def lire_pack(chemin):
    """LOD0 d'un fichier du pack, soudé, en mètres dans le monde de Blender (le personnage regarde -Y)."""
    avant = set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=chemin)
    neufs = [o for o in bpy.data.objects if o not in avant]
    objet = next(o for o in neufs if o.type == "MESH" and o.name.split(".")[0].endswith("_lod0"))
    piece = Piece(objet.name)
    piece.bm.from_mesh(objet.data)
    piece.bm.loops.layers.uv.remove(piece.bm.loops.layers.uv[0])  # la couche vide créée avec la pièce
    while len(piece.bm.loops.layers.uv) > 1:
        piece.bm.loops.layers.uv.remove(piece.bm.loops.layers.uv[1])
    piece.bm.transform(objet.matrix_world)
    piece.adopter_groupes([g.name for g in objet.vertex_groups])
    bmesh.ops.remove_doubles(piece.bm, verts=piece.bm.verts, dist=1e-4)
    piece.bm.normal_update()
    for o in neufs:
        bpy.data.objects.remove(o)
    return piece


class Piece:
    """Un morceau du personnage : maillage, UV, poids par nom d'os, zone de teinte."""

    OS = []  # noms partagés par toutes les pièces, dans l'ordre des groupes de sommets

    def __init__(self, nom, zone=0, densite=1.0):
        self.nom = nom
        self.zone = zone
        self.densite = densite
        self.bm = bmesh.new()
        self.bm.verts.layers.deform.verify()
        self.bm.loops.layers.uv.verify()

    @classmethod
    def os(cls, nom):
        if nom not in cls.OS:
            cls.OS.append(nom)
        return cls.OS.index(nom)

    @property
    def poids(self):
        return self.bm.verts.layers.deform.verify()

    @property
    def uv(self):
        """UV d'origine : celles du pack, ou des mètres pour les pièces modelées."""
        return self.bm.loops.layers.uv[0]

    @property
    def atlas(self):
        """UV finales, rangées par deplier."""
        return self.bm.loops.layers.uv["atlas"]

    def creer_atlas(self):
        self.bm.loops.layers.uv.new("atlas")

    def adopter_groupes(self, noms):
        """Renumérote les groupes de sommets du fichier d'origine vers la liste commune."""
        table = [self.os(n) for n in noms]
        couche = self.poids
        for v in self.bm.verts:
            anciens = dict(v[couche].items())
            v[couche].clear()
            for g, w in anciens.items():
                v[couche][table[g]] = w

    def peser(self, sommet, poids):
        """Garde les quatre os les plus forts, de somme 1."""
        forts = sorted(poids.items(), key=lambda p: -p[1])[:4]
        total = sum(w for _, w in forts) or 1.0
        couche = self.poids
        sommet[couche].clear()
        for g, w in forts:
            if w / total > 0.004:
                sommet[couche][g] = w / total

    def copier(self, nom, zone=None, densite=None):
        copie = Piece(nom, self.zone if zone is None else zone, self.densite if densite is None else densite)
        copie.bm.free()
        copie.bm = self.bm.copy()
        return copie

    def garder(self, critere):
        """Supprime les faces dont le centre ne satisfait pas le critère."""
        jetees = [f for f in self.bm.faces if not critere(f.calc_center_median())]
        bmesh.ops.delete(self.bm, geom=jetees, context="FACES")
        return self

    def couper(self, f):
        """Coupe net le long de la surface f(point) = 0 et ne garde que le côté positif."""
        bm = self.bm
        valeurs = {v: f(v.co) for v in bm.verts}
        for v, x in valeurs.items():
            if abs(x) < 1e-5:
                valeurs[v] = 0.0
        for e in list(bm.edges):
            a, b = e.verts
            fa, fb = valeurs[a], valeurs[b]
            if fa * fb < 0.0:
                _, neuf = bmesh.utils.edge_split(e, a, fa / (fa - fb))
                valeurs[neuf] = 0.0
        for face in list(bm.faces):
            zeros = [v for v in face.verts if valeurs[v] == 0.0]
            if len(zeros) == 2 and any(valeurs[v] < 0 for v in face.verts) and any(valeurs[v] > 0 for v in face.verts):
                if not any(set(e.verts) == set(zeros) for e in face.edges):
                    bmesh.utils.face_split(face, zeros[0], zeros[1])
        jetees = [face for face in bm.faces if sum(valeurs[v] for v in face.verts) < 0.0]
        bmesh.ops.delete(bm, geom=jetees, context="FACES")
        return self

    def bords(self, critere=lambda p: True):
        """Boucles de bord ordonnées, comme listes de sommets."""
        # Un dictionnaire garde l'ordre des arêtes : avec un ensemble, chaque lancement donnerait un autre modèle,
        # qui ne correspondrait plus aux textures.
        libres = {e: None for e in self.bm.edges if e.is_boundary and all(critere(v.co) for v in e.verts)}
        boucles = []
        while libres:
            e = next(iter(libres))
            del libres[e]
            # Toujours à rebours de la face voisine : ce qu'on y ajoute est tourné du même côté, à gauche comme à droite.
            coin = e.link_loops[0]
            boucle = [coin.link_loop_next.vert, coin.vert]
            while True:
                suite = next((x for x in boucle[-1].link_edges if x in libres), None)
                if suite is None:
                    break
                del libres[suite]
                v = suite.other_vert(boucle[-1])
                if v is boucle[0]:
                    break
                boucle.append(v)
            boucles.append(boucle)
        return boucles

    def ajouter(self, autre):
        """Copie les faces d'une autre pièce dans celle-ci."""
        table = {}
        for v in autre.bm.verts:
            neuf = self.bm.verts.new(v.co)
            for g, w in v[autre.poids].items():
                neuf[self.poids][g] = w
            table[v] = neuf
        for f in autre.bm.faces:
            neuve = self.bm.faces.new([table[v] for v in f.verts])
            for a, b in zip(neuve.loops, f.loops):
                a[self.uv].uv = b[autre.uv].uv
        return self

    def lisser(self, passes, force=0.5, critere=lambda v: True):
        """Lissage de Laplace, bords fixes."""
        for _ in range(passes):
            cibles = {v: sum((e.other_vert(v).co for e in v.link_edges), Vector()) / len(v.link_edges)
                      for v in self.bm.verts if v.link_edges and not v.is_boundary and critere(v)}
            for v, c in cibles.items():
                v.co = v.co.lerp(c, force)

    def gonfler(self, epaisseur):
        """Écarte la surface le long des normales. epaisseur : nombre ou fonction du point."""
        self.bm.normal_update()
        pas = {v: v.normal * (epaisseur(v.co) if callable(epaisseur) else epaisseur) for v in self.bm.verts}
        for v, d in pas.items():
            v.co += d


class Corps:
    """Corps nu de référence : poids des os et rayon du corps en tout point."""

    def __init__(self, piece):
        self.piece = piece
        bm = piece.bm.copy()
        bmesh.ops.triangulate(bm, faces=bm.faces)
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        self.bm = bm
        self.arbre = BVHTree.FromBMesh(bm)
        self.couche = bm.verts.layers.deform.verify()

    def poids_en(self, point):
        co, _, i, _ = self.arbre.find_nearest(point)
        sommets = self.bm.faces[i].verts
        a, b, c = (v.co for v in sommets)
        n = (b - a).cross(c - a)
        aire = n.length_squared or 1e-12
        coefs = ((c - b).cross(co - b).dot(n) / aire, (a - c).cross(co - c).dot(n) / aire)
        coefs = (*coefs, 1.0 - sum(coefs))
        total = {}
        for v, k in zip(sommets, coefs):
            for g, w in v[self.couche].items():
                total[g] = total.get(g, 0.0) + w * max(k, 0.0)
        return total

    def rayon(self, centre, direction, defaut):
        """Distance de la peau depuis un point intérieur."""
        touche = self.arbre.ray_cast(centre, direction, 0.6)
        return touche[3] if touche[0] is not None else defaut


def enveloppe(arbre, centre, direction, defaut, portee=0.6):
    """Distance de la surface la plus extérieure, vue de loin : englobe les deux jambes."""
    touche = arbre.ray_cast(centre + direction * portee, -direction, portee)
    return portee - touche[3] if touche[0] is not None else defaut


def base(axe, reference):
    """Deux directions perpendiculaires à l'axe, la première du côté de la référence."""
    axe = axe.normalized()
    u = (reference - axe * reference.dot(axe)).normalized()
    return u, axe.cross(u)


def anneau(piece, boucle, points, poids, uvs=None):
    """
    Prolonge une boucle de bord par un anneau de points, avec ses poids. Renvoie la nouvelle boucle.
    uvs : (u de chaque sommet + fermeture, v de l'anneau précédent, v de celui-ci).
    """
    bm = piece.bm
    neufs = [bm.verts.new(p) for p in points]
    for v, w in zip(neufs, poids):
        piece.peser(v, w)
    n = len(boucle)
    # Le sens des nouvelles faces suit celui des faces voisines.
    arete = bm.edges.get((boucle[0], boucle[1]))
    inverse = False
    if arete is not None and arete.link_loops:
        inverse = arete.link_loops[0].vert is boucle[0]
    for i in range(n):
        j = (i + 1) % n
        coins = [(boucle[i], i, 0), (boucle[j], i + 1, 0), (neufs[j], i + 1, 1), (neufs[i], i, 1)]
        if inverse:
            coins.reverse()
        face = bm.faces.new([c[0] for c in coins])
        face.smooth = True
        if uvs is not None:
            us, v0, v1 = uvs
            for boucle_face, (_, k, haut) in zip(face.loops, coins):
                boucle_face[piece.uv].uv = (us[k], v1 if haut else v0)
    return neufs


def longueurs(points):
    """Longueurs cumulées le long d'une boucle fermée, avec le retour au départ."""
    cumul = [0.0]
    for i, p in enumerate(points):
        cumul.append(cumul[-1] + (points[(i + 1) % len(points)] - p).length)
    return cumul


def lisse(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3.0 - 2.0 * t)


def melange(a, b, t):
    """Mélange de deux dictionnaires de poids."""
    total = {g: w * (1.0 - t) for g, w in a.items()}
    for g, w in b.items():
        total[g] = total.get(g, 0.0) + w * t
    return total


def angle(v, u, w):
    return math.atan2(v.dot(w), v.dot(u))
