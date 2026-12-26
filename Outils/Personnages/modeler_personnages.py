"""
Modèle le soldat de 1915, son équipement et ses coiffes sur le corps du pack npc_casual_set_00.

blender --background --factory-startup --python modeler_personnages.py -- <Tiers/NpcCasualSet00> <pièces.fbx> <triangles.npz>

Le FBX contient une pièce par objet, déjà pesée sur les os du pack et dépliée dans un atlas commun.
Le fichier npz sert ensuite à peindre l'atlas : voir peindre_personnages.py.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from maillage import Corps, Piece, angle, anneau, base, enveloppe, lire_pack, lisse, longueurs, melange  # noqa: E402

# Zones de teinte, lues par le shader dans la partie entière de l'UV horizontale.
EQUIPEMENT, TISSU, PEAU, BRASSARD, VISAGE = 0, 1, 2, 3, 4

# Articulations du corps du pack, côté gauche (+X), en mètres.
EPAULE = Vector((0.184, 0.018, 1.493))
COUDE = Vector((0.459, 0.006, 1.402))
POIGNET = Vector((0.643, -0.202, 1.351))
GENOU = Vector((0.137, 0.014, 0.546))
CHEVILLE = Vector((0.152, 0.050, 0.132))
AXE_BRAS = (COUDE - EPAULE).normalized()
AXE_AVANT_BRAS = (POIGNET - COUDE).normalized()

HAUT_CEINTURE, BAS_CEINTURE = 1.088, 1.040
COUPE_TAILLE = 1.185
BAS_PANTALON = 0.478
MARGE = 0.0022  # bord libre autour de chaque îlot, en fraction de l'atlas
COUPE_MANCHE = 0.095  # distance à l'épaule où la manche prolonge le t-shirt


def miroir(p, cote):
    return Vector((p.x * cote, p.y, p.z))


def cercle(n):
    return [2.0 * math.pi * i / n for i in range(n)]


class Atelier:
    def __init__(self, dossier):
        lire = lambda nom: lire_pack(os.path.join(dossier, nom + ".fbx"))
        self.nu = lire("npc_hmn_01m")
        self.ref = Corps(self.nu)
        self.chemise = lire("npc_csl_tshirt_00m")
        self.pantalon = lire("npc_csl_pants_00m")
        self.chaussures = lire("npc_csl_shoe_02")
        self.pieces = []

    def poser(self, piece):
        self.pieces.append(piece)
        return piece

    # ----- Tunique

    def tunique(self):
        t = self.chemise.copier("tunique", TISSU)
        t.couper(lambda p: p.z - COUPE_TAILLE)  # le bas du t-shirt est trop flou pour une tunique
        for cote in (1, -1):
            e, a = miroir(EPAULE, cote), miroir(AXE_BRAS, cote)
            t.couper(lambda p: COUPE_MANCHE - (p - e).dot(a) if p.z > 1.30 else 1.0)
        t.couper(lambda p: math.hypot(p.x, (p.y - 0.022) * 1.05) - 0.092 if p.z > 1.44 else 1.0)
        orphelins = [v for v in t.bm.verts if not v.link_faces]
        bmesh.ops.delete(t.bm, geom=orphelins, context="VERTS")
        t.lisser(1, 0.35)
        t.gonfler(lambda p: 0.004 + 0.006 * lisse(1.20, 1.40, p.z))
        self.manches = {}
        for cote in (1, -1):
            self.manche(t, cote)
        self.basque(t)
        self.arbre_torse = BVHTree.FromBMesh(t.copier("torse").garder(lambda c: abs(c.x) < 0.20 and c.z > BAS_CEINTURE).bm)
        self.col(t)
        for f in t.bm.faces:
            f.smooth = True
        return self.poser(t)

    def chemin_bras(self, cote):
        """Centres et directions des anneaux de la manche, coude arrondi."""
        e, c, p = (miroir(x, cote) for x in (EPAULE, COUDE, POIGNET))
        a1, a2 = (c - e).normalized(), (p - c).normalized()
        long1, long2 = (c - e).length, (p - c).length
        etapes = [(e + a1 * s, a1) for s in (COUPE_MANCHE, 0.135, 0.18, 0.225)]
        debut, fin = c - a1 * 0.045, c + a2 * 0.045
        for k in (0.0, 0.33, 0.67, 1.0):
            etapes.append((debut.lerp(c, k).lerp(c.lerp(fin, k), k), a1.lerp(a2, k).normalized()))
        etapes += [(c + a2 * s, a2) for s in (0.085, 0.135, 0.185, 0.235, long2 - 0.006)]
        return etapes, long1, long2

    def manche(self, t, cote):
        boucle = t.bords(lambda p: p.x * cote > 0.20)[0]
        etapes, _, _ = self.chemin_bras(cote)
        centre, axe = etapes[0]
        u, w = base(axe, Vector((0, 0, 1)))
        angles = [angle(v.co - centre, u, w) for v in boucle]
        depart = [(v.co - centre).length for v in boucle]
        us = longueurs([v.co for v in boucle])
        parcouru, precedent = 0.0, centre
        trace = []
        for k, (centre, axe) in enumerate(etapes):
            u = (u - axe * u.dot(axe)).normalized()
            w = axe.cross(u)
            if k == 0:
                continue
            distance = parcouru + (centre - precedent).length
            aisance = 0.017 if k < 7 else 0.015
            serre = k == len(etapes) - 1
            points = []
            for i, a in enumerate(angles):
                d = u * math.cos(a) + w * math.sin(a)
                r = self.ref.rayon(centre, d, 0.045) + (0.010 if serre else aisance)
                # Plis du coude : la manche bouffe un peu dehors et se tasse dedans.
                if 3 <= k <= 9:
                    r += 0.0025 * math.sin(k * 2.4 + 2.0 * math.sin(a + 0.6 * k))
                r = depart[i] + (r - depart[i]) * lisse(0, 3, k)
                points.append(centre + d * r)
            boucle = anneau(t, boucle, points, [self.ref.poids_en(p) for p in points], uvs=(us, parcouru, distance))
            trace.append((centre, axe, points))
            parcouru, precedent = distance, centre
        # Revers : ferme l'espace entre le tissu et le poignet.
        centre = centre - axe * 0.012
        points = [centre + (p - centre - axe * 0.012).normalized() * (self.ref.rayon(centre, (p - centre - axe * 0.012).normalized(), 0.03) + 0.002)
                  for p in trace[-1][2]]
        anneau(t, boucle, points, [self.ref.poids_en(p) for p in points], uvs=(us, parcouru, parcouru + 0.012))
        self.manches[cote] = trace

    def bassin(self, z, aisance, n=72):
        """Rayon convexe autour du bassin à cette hauteur, comme une fonction de l'angle."""
        centre = Vector((0.0, -0.004, z))
        angles = cercle(n)
        brut = [enveloppe(self.arbre_taille, centre, Vector((math.cos(a), math.sin(a), 0)), 0.0) for a in angles]
        appui = [max(r * math.cos(a - b) for r, b in zip(brut, angles)) for a in angles]

        def rayon(a):
            return min(h / math.cos(a - b) for h, b in zip(appui, angles) if math.cos(a - b) > 0.25) + aisance
        return centre, rayon

    def basque(self, t):
        """Taille serrée par la ceinture, puis basques jusqu'en haut des cuisses."""
        habille = self.pantalon.copier("habille").ajouter(self.nu.copier("torse").garder(lambda c: abs(c.x) < 0.22 and c.z > 0.9))
        self.arbre_taille = BVHTree.FromBMesh(habille.bm)
        boucle = t.bords(lambda p: p.z < COUPE_TAILLE + 0.02 and abs(p.x) < 0.25)[0]
        angles = [math.atan2(v.co.y + 0.004, v.co.x) for v in boucle]
        us = longueurs([v.co for v in boucle])
        gauche, droite = Piece.os("LeftUpLeg"), Piece.os("RightUpLeg")
        parcouru, z0 = 0.0, COUPE_TAILLE
        depart = [math.hypot(v.co.x, v.co.y + 0.004) for v in boucle]
        for z, aisance in ((1.150, 0.022), (1.115, 0.021), (HAUT_CEINTURE, 0.014), (1.064, 0.010), (BAS_CEINTURE, 0.013), (0.995, 0.022), (0.945, 0.026), (0.895, 0.031), (0.840, 0.036)):
            centre, rayon = self.bassin(z, aisance)
            points = []
            for i, a in enumerate(angles):
                onde = 0.0035 * math.sin(a * 9.0) * lisse(1.02, 0.88, z)
                voulu = depart[i] + (rayon(a) - depart[i]) * lisse(COUPE_TAILLE, 1.10, z)
                points.append(centre + Vector((math.cos(a), math.sin(a), 0)) * (voulu + onde))
            poids = []
            for p in points:
                part = 0.72 * lisse(1.02, 0.85, p.z)
                cuisse = lisse(-0.075, 0.075, p.x)
                poids.append(melange(self.ref.poids_en(Vector((p.x, p.y, max(p.z, 1.0)))), {gauche: cuisse, droite: 1.0 - cuisse}, part))
            boucle = anneau(t, boucle, points, poids, uvs=(us, parcouru, parcouru + z0 - z))
            parcouru, z0 = parcouru + z0 - z, z
        # Ourlet rentré, pour ne pas voir le vide par dessous.
        centre, rayon = self.bassin(0.862, 0.012)
        points = [centre + Vector((math.cos(a), math.sin(a), 0)) * rayon(a) for a in angles]
        poids = [{g: w for g, w in v[t.poids].items()} for v in boucle]
        anneau(t, boucle, points, poids, uvs=(us, parcouru, parcouru + 0.03))

    def col(self, t):
        """Col rabattu : monte le long du cou puis retombe."""
        boucle = t.bords(lambda p: p.z > 1.46 and abs(p.x) < 0.15)[0]
        us = longueurs([v.co for v in boucle])
        axe = lambda z: Vector((0.0, 0.025 - 0.018 * (z - 1.565) / 0.102, z))
        infos = []
        for v in boucle:
            c = axe(1.60)
            d = Vector((v.co.x - c.x, v.co.y - c.y, 0)).normalized()
            avant = lisse(0.45, 1.0, -d.y)
            infos.append((d, self.ref.rayon(axe(1.622), d, 0.062), 1.586 - 0.044 * avant, avant))

        def tour(hauteur, ecart):
            return [axe(z) + d * (cou + ecart) for d, cou, z in ((d, cou, b + hauteur * (1.0 - 0.15 * avant)) for d, cou, b, avant in infos)]

        def peser(points):
            return [self.ref.poids_en(Vector((p.x, p.y, min(p.z, 1.56)))) for p in points]
        # L'encolure se referme contre le cou, sous le col.
        points = tour(0.004, 0.008)
        anneau(t, boucle, points, peser(points), uvs=(us, 0.0, 0.03))

        # Pan intérieur contre le cou, pli, puis pan extérieur : une bande à part, dont l'endroit est toujours visible.
        points = tour(-0.045, 0.006)
        depart = [t.bm.verts.new(p) for p in points]
        for v, w in zip(depart, peser(points)):
            t.peser(v, w)
        boucle, v0 = depart, 0.05
        for hauteur, ecart, pas in ((0.038, 0.004, 0.038), (0.042, 0.009, 0.007), (0.036, 0.017, 0.010), (0.001, 0.030, 0.036), (0.002, 0.022, 0.008)):
            points = tour(hauteur, ecart)
            boucle = anneau(t, boucle, points, peser(points), uvs=(us, v0, v0 + pas))
            v0 += pas
        t.bm.normal_update()
        haut = boucle[0].link_faces[0]
        if haut.normal.dot(infos[0][0]) > 0:  # la dernière bande regarde le cou
            bande = set(depart)
            pile = list(depart)
            while pile:
                for e in pile.pop().link_edges:
                    for v in e.verts:
                        if v not in bande:
                            bande.add(v)
                            pile.append(v)
            bmesh.ops.reverse_faces(t.bm, faces=[f for f in t.bm.faces if f.verts[0] in bande])

        # Fond sombre sous le col : vu d'en haut par le joueur lui-même, dont la tête n'est pas dessinée.
        fond = t.bm.faces.new(depart)
        fond.normal_update()
        if fond.normal.z < 0:
            fond.normal_flip()
        for l in fond.loops:
            l[t.uv].uv = (l.vert.co.x + 5.0, l.vert.co.y)

    # ----- Jambes

    def jambes(self):
        """Pantalon du pack jusqu'au genou, puis bandes molletières ou jambe ample, et chaussures."""
        p = self.pantalon.copier("pantalon", TISSU)
        p.couper(lambda q: 0.985 - q.z)
        p.couper(lambda q: q.z - BAS_PANTALON)
        for v in p.bm.verts:
            cote = 1 if v.co.x > 0 else -1
            c = self.axe_jambe(v.co.z, cote)
            d = Vector((v.co.x - c.x, v.co.y - c.y, 0))
            bouffant = lisse(0.62, 0.52, v.co.z) * 0.012
            if bouffant > 0.0 and d.length > 1e-4:
                v.co += d.normalized() * bouffant
        for f in p.bm.faces:
            f.smooth = True
        self.poser(p)

        bandes = Piece("molletieres", TISSU)
        ample = Piece("jambe_ample", TISSU)
        etages = ((0.462, 0.017), (0.446, 0.0085), (0.40, 0.0095), (0.35, 0.0095), (0.30, 0.0095), (0.25, 0.0095), (0.20, 0.0095), (0.16, 0.0100), (0.130, 0.0080))
        for boucle in p.bords(lambda q: q.z < BAS_PANTALON + 0.01):
            cote = 1 if boucle[0].co.x > 0 else -1
            self.jambe(bandes, p, boucle, cote, etages)
            if cote < 0:
                self.jambe(ample, p, boucle, cote, ((0.42, 0.027), (0.37, 0.026), (0.32, 0.028), (0.27, 0.031)))
        self.vers_dehors(bandes)
        self.vers_dehors(ample)
        self.poser(bandes)
        self.poser(ample)

        b = self.chaussures.copier("chaussures", EQUIPEMENT)
        for f in b.bm.faces:
            f.smooth = True
        self.poser(b)

    @staticmethod
    def axe_jambe(z, cote):
        return miroir(GENOU.lerp(CHEVILLE, (GENOU.z - z) / (GENOU.z - CHEVILLE.z)), cote)

    def jambe(self, piece, pantalon, modele, cote, etages):
        """Prolonge le bas du pantalon par des anneaux autour du mollet."""
        c = self.axe_jambe(BAS_PANTALON, cote)
        directions = [Vector((v.co.x - c.x, v.co.y - c.y, 0)).normalized() for v in modele]
        us = longueurs([v.co for v in modele])
        boucle = [piece.bm.verts.new(v.co) for v in modele]
        for neuf, v in zip(boucle, modele):
            for g, w in v[pantalon.poids].items():
                neuf[piece.poids][g] = w
        parcouru, z0 = 0.0, BAS_PANTALON
        for z, aisance in etages:
            c = self.axe_jambe(z, cote)
            points = [Vector((c.x, c.y, z)) + d * (self.ref.rayon(c, d, 0.05) + aisance) for d in directions]
            boucle = anneau(piece, boucle, points, [self.ref.poids_en(q) for q in points], uvs=(us, parcouru, parcouru + z0 - z))
            parcouru, z0 = parcouru + z0 - z, z

    # ----- Peau

    def peau(self):
        tete = self.nu.copier("tete", VISAGE)
        tete.garder(lambda c: c.z > 1.52 and math.hypot(c.x, c.y - 0.02) < 0.088 or c.z > 1.60)
        for v in tete.bm.verts:
            # Le bas du cou reste droit et descend sous le col, sans s'évaser vers les épaules.
            if v.co.z < 1.612:
                c = Vector((0, 0.025 - 0.018 * (v.co.z - 1.565) / 0.102, v.co.z))
                d = Vector((v.co.x - c.x, v.co.y - c.y, 0))
                cou = self.ref.rayon(Vector((0, 0.0167, 1.612)), d.normalized(), 0.062) - 0.001
                v.co = c + d.normalized() * min(d.length, cou)
                v.co.z -= 0.02 * lisse(1.57, 1.53, v.co.z)
        self.poser(tete)
        for cote, nom in ((1, "main_gauche"), (-1, "main_droite")):
            p, a = miroir(POIGNET, cote), miroir(AXE_AVANT_BRAS, cote)
            main = self.nu.copier(nom, PEAU, 1.5)
            main.garder(lambda c: c.x * cote > 0.4 and (c - p).dot(a) > -0.05)
            self.poser(main)
        # Sous les vêtements déchirés des zombies.
        bras = self.nu.copier("bras_nus", PEAU, 0.8)
        bras.garder(lambda c: abs(c.x) > 0.33 and (c - miroir(POIGNET, 1 if c.x > 0 else -1)).dot(miroir(AXE_AVANT_BRAS, 1 if c.x > 0 else -1)) <= -0.05)
        self.poser(bras)
        jambe = self.nu.copier("jambe_nue", PEAU, 0.8)
        jambe.garder(lambda c: c.x < 0 and 0.10 < c.z < 0.47)
        self.poser(jambe)
        for f in [f for x in self.pieces[-5:] for f in x.bm.faces]:
            f.smooth = True

    # ----- Équipement

    def ceinture(self):
        c = Piece("ceinture", EQUIPEMENT)
        n = 28
        angles = cercle(n)
        profils = ((BAS_CEINTURE + 0.002, 0.010), (BAS_CEINTURE + 0.001, 0.0195), (HAUT_CEINTURE - 0.001, 0.0195), (HAUT_CEINTURE - 0.002, 0.010))
        boucle, v0 = None, 0.0
        for z, aisance in profils:
            centre, large = self.bassin(1.064, aisance)
            _, juste = self.bassin(z, aisance - 0.003)
            points = []
            for a in angles:
                r = max(large(a), juste(a)) if aisance > 0.015 else juste(a)
                points.append(Vector((centre.x + math.cos(a) * r, centre.y + math.sin(a) * r, z)))
            poids = [self.ref.poids_en(p) for p in points]
            if boucle is None:
                boucle = [c.bm.verts.new(p) for p in points]
                for v, w in zip(boucle, poids):
                    c.peser(v, w)
                us, precedent = longueurs(points), points
                continue
            pas = max((points[0] - precedent[0]).length, 0.004)
            boucle = anneau(c, boucle, points, poids, uvs=(us, v0, v0 + pas))
            v0, precedent = v0 + pas, points
        self.vers_dehors(c)
        self.poser(c)

        sac = Piece("cartouchieres", EQUIPEMENT)
        for degres in (-90 - 30, -90 - 62, -90 + 30, -90 + 62):
            self.cartouchiere(sac, math.radians(degres))
        self.poser(sac)
        boucle = Piece("boucle", EQUIPEMENT, 1.4)
        centre, rayon = self.bassin(1.064, 0.021)
        a = math.radians(-90)
        self.boite(boucle, Vector((centre.x, centre.y - rayon(a), 1.064)), a, (0.052, 0.006, 0.044), 0.0)
        self.poser(boucle)

    def cartouchiere(self, piece, a):
        centre, rayon = self.bassin(1.064, 0.016)
        d = Vector((math.cos(a), math.sin(a), 0))
        self.boite(piece, Vector((centre.x, centre.y, 1.046)) + d * (rayon(a) + 0.015), a, (0.074, 0.034, 0.082), 0.10)

    def boite(self, piece, centre, a, taille, bombe):
        """Boîte arrondie posée contre le corps, d'un seul poids pour rester rigide."""
        d = Vector((math.cos(a), math.sin(a), 0))
        repere = Matrix((Vector((-d.y, d.x, 0)), d, Vector((0, 0, 1)))).transposed()
        x, y, z = (t / 2 for t in taille)
        poids = self.ref.poids_en(centre)
        profil = [(-y, -z), (y * (1 - bombe * 2), -z), (y, -z * 0.55), (y, z * 0.35), (y * 0.72, z * 0.85), (-y, z)]
        cotes = []
        for sx in (-1, 1):
            cotes.append([piece.bm.verts.new(centre + repere @ Vector((sx * x * (1.0 if 0 < i < 5 else 0.97), py, pz))) for i, (py, pz) in enumerate(profil)])
        for v in cotes[0] + cotes[1]:
            piece.peser(v, poids)
        n = len(profil)
        long = [0.0]
        for i in range(1, n):
            long.append(long[-1] + math.dist(profil[i], profil[i - 1]))
        for i in range(n - 1):
            f = piece.bm.faces.new((cotes[0][i], cotes[1][i], cotes[1][i + 1], cotes[0][i + 1]))
            for l, uv in zip(f.loops, ((-x, long[i]), (x, long[i]), (x, long[i + 1]), (-x, long[i + 1]))):
                l[piece.uv].uv = (uv[0] + 10 * centre.x + 5, uv[1])
        for cote, decalage in ((cotes[0][::-1], 0.3), (cotes[1], 0.6)):
            f = piece.bm.faces.new(cote)
            for l in f.loops:
                q = repere.transposed() @ (l.vert.co - centre)
                l[piece.uv].uv = (q.y + decalage + 10 * centre.x, q.z + 2)
        bmesh.ops.recalc_face_normals(piece.bm, faces=piece.bm.faces)

    def bandouliere(self):
        """Courroie de musette, de l'épaule droite à la hanche gauche, plaquée sur la tunique."""
        b = Piece("bandouliere", EQUIPEMENT)
        haut, bas = Vector((-0.138, 0.03, 1.585)), Vector((0.172, 0.0, 1.085))
        centre = (haut + bas) / 2
        long_axe = (haut - bas).normalized()
        n, demi = 30, 0.021
        normale = long_axe.cross(Vector((0, 1, 0))).normalized()  # perpendiculaire au plan de la courroie
        directions = [(long_axe * math.cos(a) + Vector((0, 1, 0)) * math.sin(a)).normalized() for a in cercle(n)]
        rayons = [[self.dehors(centre + normale * (s * demi), d) for d in directions] for s in (-1, 1)]
        # La courroie est tendue : elle passe au-dessus des creux du tissu.
        for ligne in rayons:
            for _ in range(3):
                ligne[:] = [max(r, (ligne[i - 1] + ligne[(i + 1) % n]) / 2) for i, r in enumerate(ligne)]
        lignes = [[centre + normale * (s * demi) + d * (max(rayons[0][i], rayons[1][i]) * 0.6 + rayons[k][i] * 0.4 + 0.005)
                   for k, s in enumerate((-1, 1))] for i, d in enumerate(directions)]
        milieux = [(a + c) / 2 for a, c in lignes]
        long = longueurs(milieux)
        sommets = []
        for rang in lignes:
            poids = self.ref.poids_en((rang[0] + rang[1]) / 2)
            ligne = [b.bm.verts.new(p) for p in rang]
            for v in ligne:
                b.peser(v, poids)
            sommets.append(ligne)
        for i in range(n):
            j = (i + 1) % n
            f = b.bm.faces.new((sommets[i][0], sommets[j][0], sommets[j][1], sommets[i][1]))
            for l, uv in zip(f.loops, ((long[i], 0), (long[i + 1], 0), (long[i + 1], 2 * demi), (long[i], 2 * demi))):
                l[b.uv].uv = uv
            f.smooth = True
        self.vers_dehors(b)
        self.poser(b)

    def dehors(self, origine, direction):
        """Distance de la tunique depuis l'intérieur du torse."""
        return enveloppe(self.arbre_torse, origine, direction, 0.0)

    def brassard(self):
        """Bande de couleur autour du bras gauche, par-dessus la manche."""
        b = Piece("brassard", BRASSARD)
        trace = self.manches[1]
        boucle, v0 = None, 0.0
        for part, ecart in ((0.0, 0.0015), (0.02, 0.0055), (1.05, 0.0055), (1.07, 0.0015)):
            c0, axe, bas = trace[0]
            c1, _, haut = trace[1]
            points = []
            for p, q in zip(bas, haut):
                m = p.lerp(q, part)
                c = c0.lerp(c1, part)
                points.append(m + (m - c).normalized() * ecart)
            poids = [self.ref.poids_en(p) for p in points]
            if boucle is None:
                boucle = [b.bm.verts.new(p) for p in points]
                for v, w in zip(boucle, poids):
                    b.peser(v, w)
                us, precedent = longueurs(points), points
                continue
            pas = (points[0] - precedent[0]).length
            boucle = anneau(b, boucle, points, poids, uvs=(us, v0, v0 + pas))
            v0, precedent = v0 + pas, points
        self.vers_dehors(b)
        self.poser(b)

    # ----- Coiffes

    def crane(self, z):
        """Rayon du crâne à cette hauteur, selon l'angle."""
        c = Vector((0.0, 0.012, z))
        return c, lambda a: self.ref.rayon(c, Vector((math.cos(a), math.sin(a), 0)), 0.08)

    def coiffe(self, nom, anneaux, n=22, zone=TISSU, ferme=True, tour=1.785):
        """
        Surface de révolution déformée autour du crâne. Un anneau : (hauteur, écart) ou une fonction de l'angle
        qui les renvoie ; l'écart s'ajoute au tour de tête mesuré au bandeau.
        """
        p = Piece(nom, zone, 1.1)
        c, crane = self.crane(tour)
        angles = cercle(n)
        tour_tete = [crane(a) for a in angles]
        moyen = sum(tour_tete) / n
        boucle, v0 = None, 0.0
        for ligne in anneaux:
            points = []
            for a, r in zip(angles, tour_tete):
                z, ecart = ligne(a) if callable(ligne) else ligne
                rayon = r + ecart if ecart > -moyen else 0.0
                rayon = max(rayon, 0.0)
                points.append(Vector((c.x + math.cos(a) * rayon, c.y + math.sin(a) * rayon, z)))
            if boucle is None:
                boucle = [p.bm.verts.new(q) for q in points]
                self.tete_seule(p, boucle)
                us, precedent = longueurs(points), points
                continue
            pas = max(sum((q - o).length for q, o in zip(points, precedent)) / n, 0.003)
            boucle = anneau(p, boucle, points, [{Piece.os("Head"): 1.0}] * n, uvs=(us, v0, v0 + pas))
            v0, precedent = v0 + pas, points
        if ferme:
            f = p.bm.faces.new(boucle)
            f.smooth = True
            for l in f.loops:
                l[p.uv].uv = (l.vert.co.x + 3.0, l.vert.co.y)
        bmesh.ops.remove_doubles(p.bm, verts=p.bm.verts, dist=2e-4)
        bmesh.ops.recalc_face_normals(p.bm, faces=p.bm.faces)
        return p

    def tete_seule(self, piece, sommets):
        for v in sommets:
            piece.peser(v, {Piece.os("Head"): 1.0})

    def visiere(self, nom, z, longueur, chute, ecart=0.004):
        """Demi-lune de cuir au-dessus du front, avec un dessous."""
        p = Piece(nom, EQUIPEMENT, 1.1)
        c, crane = self.crane(1.785)
        n = 9
        rangs = []
        for part, dz in ((0.0, 0.0), (0.55, -0.35), (1.0, -1.0), (0.98, -1.12), (0.0, -0.12)):
            rang = []
            for i in range(n):
                a = math.radians(-90 + 68 * (2 * i / (n - 1) - 1))
                avance = math.cos((a + math.pi / 2) / math.radians(68) * math.pi / 2) ** 0.6 if 0 < i < n - 1 else 0.0
                r = crane(a) + ecart + longueur * avance * part
                rang.append(p.bm.verts.new((c.x + math.cos(a) * r, c.y + math.sin(a) * r, z + chute * dz * avance)))
            self.tete_seule(p, rang)
            rangs.append(rang)
        for k in range(len(rangs) - 1):
            for i in range(n - 1):
                f = p.bm.faces.new((rangs[k][i], rangs[k][i + 1], rangs[k + 1][i + 1], rangs[k + 1][i]))
                f.smooth = True
                for l, (x, y) in zip(f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))):
                    l[p.uv].uv = (x * 0.02, y * 0.025)
        bmesh.ops.remove_doubles(p.bm, verts=p.bm.verts, dist=2e-4)
        bmesh.ops.recalc_face_normals(p.bm, faces=p.bm.faces)
        return p

    def coiffes(self):
        """Six coiffes simples, d'après les formes portées en 1915, sans insigne."""
        avant = lambda a: max(0.0, -math.sin(a))
        arriere = lambda a: max(0.0, math.sin(a))
        flanc = lambda a: abs(math.cos(a))

        def bord(a, ecart, dz):
            return 1.792 - 0.030 * avant(a) ** 2 - 0.052 * arriere(a) ** 1.5 - 0.012 * flanc(a) + dz, 0.022 + ecart * (0.050 + 0.018 * avant(a) + 0.036 * arriere(a))
        casque = self.coiffe("coiffe_casque", [
            (1.790, 0.004), lambda a: bord(a, 0.0, 0.004), lambda a: bord(a, 1.0, -0.004), lambda a: bord(a, 1.03, 0.001),
            lambda a: bord(a, 0.45, 0.013), (1.803, 0.019), (1.826, 0.020), (1.852, 0.016), (1.880, 0.006),
            (1.903, -0.012), (1.919, -0.036), (1.926, -0.060), (1.928, -0.072), (1.937, -0.074)])
        self.poser(casque)

        kepi = self.coiffe("coiffe_kepi", [
            (1.782, 0.002), (1.781, 0.008), (1.812, 0.009), lambda a: (1.888 - 0.014 * avant(a) + 0.008 * arriere(a), 0.004),
            lambda a: (1.894 - 0.015 * avant(a) + 0.008 * arriere(a), -0.003), lambda a: (1.889 - 0.014 * avant(a) + 0.007 * arriere(a), -0.014)])
        kepi.ajouter_zone = self.visiere("visiere_kepi", 1.784, 0.050, 0.016, 0.008)
        self.poser(kepi)
        self.poser(kepi.ajouter_zone)

        casquette = self.coiffe("coiffe_casquette", [
            (1.782, 0.002), (1.781, 0.008), (1.818, 0.009), lambda a: (1.858 + 0.012 * avant(a), 0.034 - 0.008 * arriere(a)),
            lambda a: (1.869 + 0.013 * avant(a), 0.030 - 0.008 * arriere(a)), lambda a: (1.884 + 0.006 * avant(a), -0.004)])
        self.poser(casquette)
        self.poser(self.visiere("visiere_casquette", 1.783, 0.048, 0.022, 0.008))

        bonnet = self.coiffe("coiffe_bonnet", [
            (1.776, 0.003), (1.774, 0.012), (1.800, 0.015), (1.806, 0.009), (1.838, 0.008), (1.866, -0.002), (1.887, -0.022), (1.899, -0.052)], n=18)
        self.poser(bonnet)

        def aile(a, part, dz):
            releve = max(0.0, math.cos(a)) ** 2  # bord relevé à gauche
            ecart = 0.012 + part * 0.066 * (1.0 - 0.72 * releve)
            return 1.795 + dz - 0.012 * part * (avant(a) + arriere(a)) + part * 0.075 * releve, ecart
        chapeau = self.coiffe("coiffe_chapeau", [
            (1.790, 0.003), lambda a: aile(a, 0.0, -0.004), lambda a: aile(a, 0.55, -0.004), lambda a: aile(a, 1.0, -0.003),
            lambda a: aile(a, 1.0, 0.002), lambda a: aile(a, 0.5, 0.003), (1.800, 0.010), (1.822, 0.010), (1.862, 0.003),
            lambda a: (1.898 - 0.010 * flanc(a), -0.010), lambda a: (1.904 - 0.012 * flanc(a), -0.022), (1.884, -0.055)])
        self.poser(chapeau)

        # Casque de toile enroulée : pointes devant et derrière, bourrelets en travers.
        def pointe(a, z, ecart, pli):
            return z + 0.010 * (avant(a) ** 3 + arriere(a) ** 3), ecart + 0.014 * (avant(a) ** 4 + arriere(a) ** 4) + pli * 0.004
        toile = self.coiffe("coiffe_toile", [
            (1.776, 0.004), lambda a: pointe(a, 1.772, 0.014, 1), lambda a: pointe(a, 1.792, 0.018, 1), lambda a: pointe(a, 1.798, 0.015, -1),
            lambda a: pointe(a, 1.820, 0.018, 1), lambda a: pointe(a, 1.827, 0.014, -1), lambda a: pointe(a, 1.850, 0.012, 1),
            lambda a: pointe(a, 1.858, 0.007, -1), lambda a: pointe(a, 1.882, -0.004, 1), lambda a: (1.905, -0.026 + 0.010 * (avant(a) + arriere(a))),
            lambda a: (1.915, -0.055 + 0.016 * (avant(a) + arriere(a)))])
        self.poser(toile)

    def vers_dehors(self, piece):
        """Tourne les faces à l'opposé de l'axe du corps ou du bras."""
        bmesh.ops.recalc_face_normals(piece.bm, faces=piece.bm.faces)
        piece.bm.normal_update()
        centre = sum((v.co for v in piece.bm.verts), Vector()) / len(piece.bm.verts)
        if sum(f.normal.dot(f.calc_center_median() - centre) * f.calc_area() for f in piece.bm.faces) < 0:
            bmesh.ops.reverse_faces(piece.bm, faces=piece.bm.faces)


def dechirer(pieces):
    """Copies déchirées et visage creusé des zombies. Elles gardent les UV des pièces d'origine."""
    par_nom = {p.nom: p for p in pieces}

    def dents(x, graine):
        return 0.5 * math.sin(x * 2.0 + graine) + 0.35 * math.sin(x * 5.0 + 1.7 * graine) + 0.3 * math.sin(x * 9.0 + 0.6 * graine)

    tunique = par_nom["tunique"].copier("tunique_dechiree")
    for cote, limite, graine in ((1, 0.13, 0.4), (-1, 0.02, 2.1)):
        c, a = miroir(COUDE, cote), miroir(AXE_AVANT_BRAS, cote)
        u, w = base(a, Vector((0, 0, 1)))
        tunique.couper(lambda p: limite + 0.030 * dents(angle(p - c, u, w), graine) - (p - c).dot(a) if p.x * cote > 0.36 else 1.0)
    tunique.couper(lambda p: p.z - 0.885 - 0.028 * dents(math.atan2(p.y, p.x) * 1.5, 1.0) if p.z < 1.0 and abs(p.x) < 0.3 else 1.0)

    pantalon = par_nom["jambe_ample"].copier("jambe_dechiree")
    c = Atelier.axe_jambe(0.32, -1)
    pantalon.couper(lambda p: p.z - 0.325 - 0.030 * dents(math.atan2(p.y - c.y, p.x - c.x), 3.0))
    bande = par_nom["molletieres"].copier("molletiere_gauche").garder(lambda c: c.x > 0)

    tete = par_nom["tete"].copier("tete_zombie")
    charniere = Vector((0.0, -0.005, 1.690))
    for v in tete.bm.verts:
        x, y, z = abs(v.co.x), v.co.y, v.co.z
        if z < 1.60:
            continue
        # Joues et tempes creuses, orbites enfoncées.
        joue = math.exp(-((x - 0.052) / 0.018) ** 2 - ((z - 1.678) / 0.022) ** 2) * lisse(0.0, -0.05, y)
        tempe = math.exp(-((x - 0.066) / 0.02) ** 2 - ((z - 1.762) / 0.022) ** 2) * lisse(0.01, -0.04, y)
        orbite = math.exp(-((x - 0.032) / 0.015) ** 2 - ((z - 1.741) / 0.012) ** 2) * lisse(-0.05, -0.08, y)
        cote = 1 if v.co.x > 0 else -1
        v.co += Vector((-cote * (0.010 * joue + 0.006 * tempe), 0.007 * joue + 0.007 * orbite, 0.0))
        # Mâchoire ouverte, plus d'un côté que de l'autre.
        largeur = 0.024 * lisse(0.018, 0.046, x)
        ouverture = lisse(1.6672 + largeur, 1.6630 - largeur, z) * lisse(0.012, -0.045, y) * lisse(1.600, 1.622, z)
        a = math.radians(14.0 + 60.0 * max(-0.03, min(0.03, v.co.x))) * ouverture
        d = v.co - charniere
        v.co = charniere + Vector((d.x, d.y * math.cos(a) - d.z * math.sin(a), d.y * math.sin(a) + d.z * math.cos(a)))
    return [tunique, pantalon, bande, tete]


def deplier(pieces):
    """
    Range tous les îlots dans un atlas : visages dans une case du bas (deux autres visages suivent, à un quart
    d'atlas chacun), peau dans la dernière case, vêtements et équipement au-dessus.
    """
    lots = [([p for p in pieces if p.zone == VISAGE], (0.0, 0.0, 0.25, 0.25)),
            ([p for p in pieces if p.zone == PEAU], (0.75, 0.0, 0.25, 0.25)),
            ([p for p in pieces if p.zone not in (VISAGE, PEAU)], (0.0, 0.25, 1.0, 0.75))]
    for p in pieces:
        p.creer_atlas()  # avant de parcourir les faces : ajouter une couche invalide les références
    for lot, (x0, y0, largeur, hauteur) in lots:
        morceaux = [m for p in lot for m in ilots(p)]
        bas, haut = 0.01, 10.0
        for _ in range(24):
            echelle = math.sqrt(bas * haut)
            if ranger(morceaux, echelle, largeur, hauteur) is None:
                haut = echelle
            else:
                bas = echelle
        for (piece, boucles, points, (w, h)), (x, y, tourne) in zip(morceaux, ranger(morceaux, bas, largeur, hauteur)):
            for l, (u, v) in zip(boucles, points):
                u, v = (v, w - u) if tourne else (u, v)
                l[piece.atlas].uv = (x0 + x + MARGE + u * bas, y0 + y + MARGE + v * bas)
        print(f"ATLAS {largeur} x {hauteur} : {len(morceaux)} îlots, {bas * 2048:.0f} pixels par mètre")


def ilots(piece):
    """Îlots d'UV de la pièce, ramenés à l'échelle du monde et tournés pour tenir dans le plus petit rectangle."""
    uv = piece.uv
    for f in piece.bm.faces:
        f.tag = False
    resultat = []
    for depart in piece.bm.faces:
        if depart.tag:
            continue
        depart.tag, pile, faces = True, [depart], []
        while pile:
            f = pile.pop()
            faces.append(f)
            for l in f.loops:
                o = l.link_loop_radial_next
                if o.face.tag:
                    continue
                if (o.link_loop_next[uv].uv - l[uv].uv).length < 1e-4 and (o[uv].uv - l.link_loop_next[uv].uv).length < 1e-4:
                    o.face.tag = True
                    pile.append(o.face)
        boucles = [l for f in faces for l in f.loops]
        plat = sum(abs(aire_uv(f, uv)) for f in faces)
        echelle = math.sqrt(sum(f.calc_area() for f in faces) / max(plat, 1e-10)) * piece.densite
        bruts = [(l[uv].uv.x * echelle, l[uv].uv.y * echelle) for l in boucles]
        meilleur = None
        for degres in range(0, 90, 3):
            c, s = math.cos(math.radians(degres)), math.sin(math.radians(degres))
            points = [(x * c - y * s, x * s + y * c) for x, y in bruts]
            x0, y0 = min(p[0] for p in points), min(p[1] for p in points)
            w, h = max(p[0] for p in points) - x0, max(p[1] for p in points) - y0
            if meilleur is None or w * h < meilleur[0] * 0.985:
                meilleur = (w * h, [(x - x0, y - y0) for x, y in points], (w, h))
        resultat.append((piece, boucles, meilleur[1], meilleur[2]))
    return resultat


def aire_uv(face, uv):
    points = [l[uv].uv for l in face.loops]
    return 0.5 * sum(a.x * b.y - b.x * a.y for a, b in zip(points, points[1:] + points[:1]))


def ranger(morceaux, echelle, largeur, hauteur):
    """Place des rectangles au plus bas possible, les plus hauts d'abord. None si cela ne tient pas."""
    places = [None] * len(morceaux)
    ligne = [(0.0, 0.0, largeur)]  # (x, hauteur occupée, largeur)
    tailles = [(m[3][0] * echelle + 2 * MARGE, m[3][1] * echelle + 2 * MARGE) for m in morceaux]
    for i in sorted(range(len(morceaux)), key=lambda k: -max(tailles[k])):
        meilleur = None
        for tourne in (False, True):
            w, h = tailles[i][::-1] if tourne else tailles[i]
            for k, (x, _, _) in enumerate(ligne):
                if x + w > largeur + 1e-9:
                    break
                y, reste, j = 0.0, w, k
                while reste > 1e-9:
                    y = max(y, ligne[j][1])
                    reste -= ligne[j][2]
                    j += 1
                if y + h <= hauteur + 1e-9 and (meilleur is None or (y + h, x) < meilleur[0]):
                    meilleur = ((y + h, x), x, y, w, h, tourne)
        if meilleur is None:
            return None
        _, x, y, w, h, tourne = meilleur
        places[i] = (x, y, tourne)
        neuve = [(x, y + h, w)]
        for a, b, c in ligne:
            if a < x:
                neuve.append((a, b, min(c, x - a)))
            if a + c > x + w:
                debut = max(a, x + w)
                neuve.append((debut, b, a + c - debut))
        ligne = sorted(s for s in neuve if s[2] > 1e-9)
    return places


def occulter(pieces):
    """Occultation ambiante de chaque sommet, coiffes à part : elles changent d'un soldat à l'autre."""
    couvre = lambda p: p.nom.startswith(("coiffe", "visiere"))
    decor = Piece("decor")
    for p in pieces:
        if not couvre(p) and p.nom not in ("bras_nus", "jambe_nue", "jambe_ample"):
            decor.ajouter(p)
    arbre = BVHTree.FromBMesh(decor.bm)
    tirage = np.random.default_rng(1915)
    z = np.sqrt(tirage.random(56))
    a = tirage.random(56) * 2 * math.pi
    rayons = [Vector((math.sqrt(1 - k * k) * math.cos(t), math.sqrt(1 - k * k) * math.sin(t), k)) for k, t in zip(z, a)]
    resultat = {}
    for p in pieces:
        p.bm.normal_update()
        arbre_piece = BVHTree.FromBMesh(p.bm) if couvre(p) else arbre
        valeurs = []
        for v in p.bm.verts:
            u, w = base(v.normal, Vector((0.31, 0.47, 0.83)))
            origine = v.co + v.normal * 0.006
            clair = 0.0
            for d in rayons:
                touche = arbre_piece.ray_cast(origine, u * d.x + w * d.y + v.normal * d.z, 0.30)
                clair += 1.0 if touche[0] is None else min(touche[3] / 0.30, 1.0)
            valeurs.append(clair / len(rayons))
        resultat[p.nom] = valeurs
    return resultat


def triangles(pieces, clarte):
    """Tableaux pour le peintre : une ligne par triangle, trois coins."""
    colonnes = {k: [] for k in ("piece", "matiere", "position", "normale", "atlas", "source", "clarte")}
    for i, p in enumerate(pieces):
        p.bm.verts.index_update()
        for coins in p.bm.calc_loop_triangles():
            colonnes["piece"].append(i)
            colonnes["matiere"].append(coins[0].face.material_index)
            colonnes["position"].append([tuple(l.vert.co) for l in coins])
            colonnes["normale"].append([tuple(l.vert.normal if l.face.smooth else l.face.normal) for l in coins])
            colonnes["atlas"].append([tuple(l[p.atlas].uv) for l in coins])
            colonnes["source"].append([tuple(l[p.uv].uv) for l in coins])
            colonnes["clarte"].append([clarte[p.nom][l.vert.index] for l in coins])
    return {k: np.array(v, np.int32 if k in ("piece", "matiere") else np.float32) for k, v in colonnes.items()}


def construire(dossier):
    a = Atelier(dossier)
    a.tunique()
    a.jambes()
    a.peau()
    a.ceinture()
    a.bandouliere()
    a.brassard()
    a.coiffes()
    return a.pieces


def en_objets(pieces, armature=None):
    """Objets Blender, liés à l'armature du pack. L'UV finale porte la zone dans sa partie entière."""
    objets = []
    for p in pieces:
        maillage = bpy.data.meshes.new(p.nom)
        copie = p.copier(p.nom)
        for f in copie.bm.faces:
            f.material_index = 0
            for l in f.loops:
                l[copie.uv].uv = (l[copie.atlas].uv.x + p.zone, l[copie.atlas].uv.y)
        copie.bm.to_mesh(maillage)
        maillage.uv_layers.remove(maillage.uv_layers["atlas"])
        objet = bpy.data.objects.new(p.nom, maillage)
        bpy.context.scene.collection.objects.link(objet)
        for nom in Piece.OS:
            objet.vertex_groups.new(name=nom)
        objet["zone"] = p.zone
        if armature is not None:
            objet.parent = armature
            objet.matrix_parent_inverse = armature.matrix_world.inverted()
            objet.modifiers.new("Armature", "ARMATURE").object = armature
        objets.append(objet)
    return objets


def armature_du_pack(dossier):
    bpy.ops.wm.fbx_import(filepath=os.path.join(dossier, "npc_hmn_01m.fbx"))
    armature = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o.type == "MESH":
            bpy.data.objects.remove(o)
    return armature


if __name__ == "__main__":
    dossier, sortie, donnees = sys.argv[sys.argv.index("--") + 1:][:3]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pieces = construire(dossier)
    deplier(pieces)
    np.savez_compressed(donnees, noms=[p.nom for p in pieces], zones=[p.zone for p in pieces], **triangles(pieces, occulter(pieces)))
    pieces += dechirer(pieces)
    for p in pieces:
        print(f"PIECE {p.nom:20} zone {p.zone} sommets {len(p.bm.verts):5} triangles {sum(len(f.verts) - 2 for f in p.bm.faces):5}")
    armature = armature_du_pack(dossier)
    en_objets(pieces, armature)
    if sortie.endswith(".blend"):
        bpy.ops.wm.save_as_mainfile(filepath=sortie)
    else:
        bpy.ops.export_scene.fbx(filepath=sortie, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False,
                                 mesh_smooth_type="OFF", use_custom_props=False, path_mode="STRIP")
