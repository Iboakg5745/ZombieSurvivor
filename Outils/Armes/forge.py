"""Formes de base pour dessiner les armes par script dans Blender.

Repère de dessin : celui d'Unity, en millimètres. x vers la droite, y vers le haut, z vers la bouche du canon.
La conversion vers le repère de Blender se fait à la création du maillage. Chaque forme est une coque fermée :
les pièces se composent en les emboîtant, sans souder les coques entre elles.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

MM = 0.001
ANGLE_VIF = math.radians(58)  # au-delà, l'arête reste vive ; en dessous, l'éclairage est lissé

_VERS_BLENDER = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))


def vers_blender(p):
    return (-p[0], -p[2], p[1])


def vers_unity(v):
    return (-v[0], v[2], -v[1])


# ---------------------------------------------------------------- objets

def matiere(nom):
    return bpy.data.materials.get(nom) or bpy.data.materials.new(nom)


def objet(sommets, faces, nom_matiere, nom="forme"):
    """Coque fermée, normales vers l'extérieur."""
    maillage = bpy.data.meshes.new(nom)
    maillage.from_pydata([vers_blender(p) for p in sommets], [], faces)
    bm = bmesh.new()
    bm.from_mesh(maillage)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(maillage)
    bm.free()
    maillage.materials.append(matiere(nom_matiere))
    o = bpy.data.objects.new(nom, maillage)
    bpy.context.scene.collection.objects.link(o)
    return o


def supprimer(*objets):
    for o in objets:
        maillage = o.data
        bpy.data.objects.remove(o)
        if maillage.users == 0:
            bpy.data.meshes.remove(maillage)


def transformer(o, matrice):
    """Applique une matrice 4x4 exprimée dans le repère de dessin."""
    c = _VERS_BLENDER.to_4x4()
    o.data.transform(c @ matrice @ c.inverted())
    if matrice.determinant() < 0:
        o.data.flip_normals()
    o.data.update()
    return o


def deformer(o, fonction):
    """Déplace chaque sommet : fonction(x, y, z) renvoie sa nouvelle place."""
    for v in o.data.vertices:
        v.co = vers_blender(fonction(*vers_unity(v.co)))
    o.data.update()
    return o


def deplacer(o, x=0.0, y=0.0, z=0.0):
    return transformer(o, Matrix.Translation((x, y, z)))


def tourner(o, degres, axe, centre=(0, 0, 0)):
    c = Matrix.Translation(centre)
    return transformer(o, c @ Matrix.Rotation(math.radians(degres), 4, axe) @ c.inverted())


def miroir_x(o):
    return transformer(o, Matrix.Diagonal((-1, 1, 1, 1)))


def copier(o):
    c = o.copy()
    c.data = o.data.copy()
    bpy.context.scene.collection.objects.link(c)
    return c


def peindre(o, nom_matiere, condition):
    """Donne une autre matière aux faces dont le centre vérifie la condition(x, y, z)."""
    if nom_matiere not in [m.name for m in o.data.materials]:
        o.data.materials.append(matiere(nom_matiere))
    indice = [m.name for m in o.data.materials].index(nom_matiere)
    for f in o.data.polygons:
        if condition(*vers_unity(f.center)):
            f.material_index = indice
    return o


def joindre(objets, nom):
    """Réunit des coques dans un seul objet, chacune gardant sa matière."""
    matieres = []
    bm = bmesh.new()
    for o in objets:
        indices = []
        for m in o.data.materials:
            if m not in matieres:
                matieres.append(m)
            indices.append(matieres.index(m))
        debut = len(bm.faces)
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        for f in bm.faces[debut:]:
            f.material_index = indices[f.material_index]
    maillage = bpy.data.meshes.new(nom)
    bm.to_mesh(maillage)
    bm.free()
    for m in matieres:
        maillage.materials.append(m)
    supprimer(*objets)
    resultat = bpy.data.objects.new(nom, maillage)
    bpy.context.scene.collection.objects.link(resultat)
    return resultat


# ---------------------------------------------------------------- courbes et sections

def arc(cx, cy, rayon, debut, fin, n, rayon_y=None):
    """Points d'un arc, angles en degrés, extrémités comprises."""
    ry = rayon if rayon_y is None else rayon_y
    angles = [math.radians(debut + (fin - debut) * i / (n - 1)) for i in range(n)]
    return [(cx + rayon * math.cos(a), cy + ry * math.sin(a)) for a in angles]


def bezier(p0, p1, p2, p3, n):
    """Courbe de Bézier, extrémités comprises, en 2 ou 3 dimensions."""
    points = []
    for i in range(n):
        t = i / (n - 1)
        a, b, c, d = (1 - t) ** 3, 3 * (1 - t) ** 2 * t, 3 * (1 - t) * t * t, t ** 3
        points.append(tuple(a * u + b * v + c * w + d * x for u, v, w, x in zip(p0, p1, p2, p3)))
    return points


def spline(points, par_segment, ferme=False):
    """Courbe Catmull-Rom qui passe par tous les points."""
    n = len(points)
    sortie = []
    segments = n if ferme else n - 1

    def pt(i):
        return points[i % n] if ferme else points[max(0, min(n - 1, i))]

    for i in range(segments):
        p0, p1, p2, p3 = pt(i - 1), pt(i), pt(i + 1), pt(i + 2)
        for k in range(par_segment):
            t = k / par_segment
            sortie.append(tuple(
                0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                for a, b, c, d in zip(p0, p1, p2, p3)))
    if not ferme:
        sortie.append(tuple(points[-1]))
    return sortie


def interpoler(table, z):
    """Valeurs d'une table [(z, a, b, ...)] à l'abscisse z, par interpolation monotone lissée (Hermite)."""
    table = sorted(table)
    if z <= table[0][0]:
        return table[0][1:]
    if z >= table[-1][0]:
        return table[-1][1:]
    i = max(k for k in range(len(table) - 1) if table[k][0] <= z)
    z0, z1 = table[i][0], table[i + 1][0]
    t = (z - z0) / (z1 - z0)
    valeurs = []
    for c in range(1, len(table[0])):
        def pente(k):
            if k <= 0 or k >= len(table) - 1:
                return 0.0
            a = (table[k][c] - table[k - 1][c]) / (table[k][0] - table[k - 1][0])
            b = (table[k + 1][c] - table[k][c]) / (table[k + 1][0] - table[k][0])
            return 0.0 if a * b <= 0 else 2 * a * b / (a + b)
        y0, y1 = table[i][c], table[i + 1][c]
        m0, m1 = pente(i) * (z1 - z0), pente(i + 1) * (z1 - z0)
        t2, t3 = t * t, t * t * t
        valeurs.append((2 * t3 - 3 * t2 + 1) * y0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * y1 + (t3 - t2) * m1)
    return tuple(valeurs)


def rectangle(x0, x1, y0, y1, rayons=0.0, n=3):
    """Contour d'un rectangle aux coins arrondis. rayons : un nombre, ou (bas gauche, bas droite, haut droite, haut gauche)."""
    r = (rayons,) * 4 if isinstance(rayons, (int, float)) else rayons
    coins = ((x0, y0, 180, 270, r[0], 1, 1), (x1, y0, 270, 360, r[1], -1, 1),
             (x1, y1, 0, 90, r[2], -1, -1), (x0, y1, 90, 180, r[3], 1, -1))
    points = []
    for x, y, a0, a1, rc, sx, sy in coins:
        if rc <= 1e-6:
            points.append((x, y))
        else:
            points += arc(x + sx * rc, y + sy * rc, rc, a0, a1, n)
    return points


def superellipse(cx, cy, a, b, exposant, n, exposant_bas=None):
    """Contour ovale : exposant 2 pour une ellipse, plus grand pour des flancs plus droits."""
    points = []
    for i in range(n):
        t = 2 * math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        e = 2 / (exposant if s >= 0 or exposant_bas is None else exposant_bas)
        points.append((cx + a * math.copysign(abs(c) ** e, c), cy + b * math.copysign(abs(s) ** e, s)))
    return points


# ---------------------------------------------------------------- volumes

def loft(anneaux, nom_matiere, nom="loft", bouts=(True, True), boucle=False):
    """Peau tendue sur des anneaux [(x, y, z)] de même nombre de points. Un anneau d'un seul point forme une pointe."""
    sommets, debuts = [], []
    for a in anneaux:
        debuts.append(len(sommets))
        sommets += a
    faces = []
    suite = list(range(len(anneaux))) + ([0] if boucle else [])
    for i, j in zip(suite, suite[1:]):
        a, b = anneaux[i], anneaux[j]
        n = max(len(a), len(b))
        for k in range(n):
            q = [debuts[i] + k % len(a), debuts[i] + (k + 1) % len(a), debuts[j] + (k + 1) % len(b), debuts[j] + k % len(b)]
            q = list(dict.fromkeys(q))
            if len(q) >= 3:
                faces.append(q)
    if not boucle:
        if bouts[0] and len(anneaux[0]) > 2:
            faces.append([debuts[0] + k for k in reversed(range(len(anneaux[0])))])
        if bouts[1] and len(anneaux[-1]) > 2:
            faces.append([debuts[-1] + k for k in range(len(anneaux[-1]))])
    return objet(sommets, faces, nom_matiere, nom)


def prisme(contour, z0, z1, nom_matiere, chanfrein=0.0, nom="prisme"):
    """Section constante (x, y) le long de z, extrémités chanfreinées."""
    if chanfrein <= 0:
        anneaux = [(z0, 0.0), (z1, 0.0)]
    else:
        anneaux = [(z0, chanfrein), (z0 + chanfrein, 0.0), (z1 - chanfrein, 0.0), (z1, chanfrein)]
    return loft([[(x, y, z) for x, y in retrait(contour, e)] for z, e in anneaux], nom_matiere, nom)


def tour(profil, segments, nom_matiere, centre=(0.0, 0.0), nom="tour", boucle=False, phase=0.0):
    """Révolution autour d'un axe parallèle à z. profil : [(z, rayon)]."""
    anneaux = []
    for z, r in profil:
        if r < 1e-6:
            anneaux.append([(centre[0], centre[1], z)])
        else:
            anneaux.append([(centre[0] + r * math.cos(2 * math.pi * (i + phase) / segments),
                             centre[1] + r * math.sin(2 * math.pi * (i + phase) / segments), z) for i in range(segments)])
    return loft(anneaux, nom_matiere, nom, boucle=boucle)


def _aire(contour):
    return 0.5 * sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(contour, contour[1:] + contour[:1]))


def _bords(valeur, n):
    """Une distance par point, sous la forme (arête d'avant, arête d'après)."""
    liste = [valeur] * n if isinstance(valeur, (int, float)) else valeur
    return [v if isinstance(v, tuple) else (v, v) for v in liste]


def retrait(contour, distance):
    """Contour rétréci vers l'intérieur, ou élargi si la distance est négative. distance : un nombre, ou un par
    point ; un couple (avant, après) donne un retrait différent aux deux arêtes d'un angle vif."""
    n = len(contour)
    d = _bords(distance, n)
    if not any(avant or apres for avant, apres in d):
        return list(contour)
    signe = 1 if _aire(contour) > 0 else -1
    sortie = []
    for i in range(n):
        a, b, c = Vector(contour[i - 1]), Vector(contour[i]), Vector(contour[(i + 1) % n])
        u, v = (b - a), (c - b)
        u = u.normalized() if u.length > 1e-9 else v.normalized()
        v = v.normalized() if v.length > 1e-9 else u
        nu, nv = Vector((-u.y, u.x)) * signe, Vector((-v.y, v.x)) * signe
        avant, apres = d[i]
        determinant = nu.x * nv.y - nu.y * nv.x
        if abs(determinant) > 0.26:  # angle franc : intersection des deux arêtes décalées
            dx = (avant * nv.y - apres * nu.y) / determinant
            dy = (nu.x * apres - nv.x * avant) / determinant
            decalage = Vector((dx, dy))
            limite = 3 * max(abs(avant), abs(apres))
            if decalage.length > limite:
                decalage *= limite / decalage.length
            sortie.append(tuple(b + decalage))
            continue
        bis = nu + nv
        bis = bis.normalized() if bis.length > 1e-6 else nu
        sortie.append(tuple(b + bis * ((avant + apres) / 2 / max(0.35, bis.dot(nu)))))

    # Dans un angle plus serré que le retrait, les arêtes se retournent : leurs deux bouts se rejoignent.
    for _ in range(4 * n):
        retournees = [i for i in range(n) if (Vector(sortie[(i + 1) % n]) - Vector(sortie[i])).dot(
            Vector(contour[(i + 1) % n]) - Vector(contour[i])) < -1e-9]
        if not retournees:
            break
        for i in retournees:
            j = (i + 1) % n
            sortie[i] = sortie[j] = tuple((u + v) / 2 for u, v in zip(sortie[i], sortie[j]))
    return sortie


_PLANS = {
    "zy": lambda u, v, w: (w, v, u),  # vu de côté, épaisseur selon x
    "xz": lambda u, v, w: (u, w, v),  # vu de dessus, épaisseur selon y
    "xy": lambda u, v, w: (u, v, w),  # vu de face, épaisseur selon z
}


def galet(contour, w0, w1, nom_matiere, rayon=0.0, segments=1, plan="zy", cotes=(True, True), champ=None, nom="galet"):
    """Silhouette extrudée dont le pourtour est chanfreiné (1 segment) ou arrondi. rayon : comme dans retrait.
    champ : (marge, matière, saillie), zone d'une autre matière sur le plat du côté w1."""
    place = _PLANS[plan]
    n = len(contour)
    demi = abs(w1 - w0) / (2 if all(cotes) else 1) * 0.98
    r = [(min(a, demi), min(b, demi)) for a, b in _bords(rayon, n)]
    sens1 = 1 if w1 > w0 else -1
    niveaux = []
    for cote, w, sens in ((0, w0, sens1), (1, w1, -sens1)):
        if cotes[cote] and max(max(v) for v in r) > 0:
            anneau = []
            for k in range(segments + 1):
                a = math.pi / 2 * k / segments
                inset = retrait(contour, [(u * (1 - math.sin(a)), v * (1 - math.sin(a))) for u, v in r])
                anneau.append([place(p[0], p[1], w + sens * max(v) * (1 - math.cos(a))) for p, v in zip(inset, r)])
        else:
            anneau = [[place(p[0], p[1], w) for p in contour]]
        niveaux.append(anneau)
    anneaux = niveaux[0] + niveaux[1][::-1]
    if champ:
        marge, matiere_champ, saillie = champ
        plat = retrait(contour, r) if cotes[1] else contour
        dehors, dedans = retrait(plat, marge), retrait(plat, marge + abs(saillie))
        anneaux += [[place(p[0], p[1], w1) for p in dehors], [place(p[0], p[1], w1 + sens1 * saillie) for p in dedans]]
    o = loft(anneaux, nom_matiere, nom)
    if champ:
        o.data.materials.append(matiere(matiere_champ))
        cible = place(0, 0, w1 + sens1 * saillie)
        axe = {"zy": 0, "xz": 1, "xy": 2}[plan]
        for f in o.data.polygons:
            if all(abs(vers_unity(o.data.vertices[i].co)[axe] - cible[axe]) < 1e-3 for i in f.vertices):
                f.material_index = 1
    return o


def boite(x0, x1, y0, y1, z0, z1, nom_matiere, chanfrein=0.0, nom="boite"):
    return galet([(z0, y0), (z1, y0), (z1, y1), (z0, y1)], x0, x1, nom_matiere, chanfrein, nom=nom)


def balayage(chemin, section, nom_matiere, haut=(1, 0, 0), ferme=False, echelles=None, nom="balayage"):
    """Section (u, v) promenée le long d'un chemin 3D. u suit `haut`, v est perpendiculaire au chemin."""
    pts = [Vector(p) for p in chemin]
    n = len(pts)
    h = Vector(haut).normalized()
    anneaux = []
    for i, p in enumerate(pts):
        avant = pts[(i + 1) % n] if ferme or i < n - 1 else p
        arriere = pts[i - 1] if ferme or i > 0 else p
        t = (avant - arriere).normalized()
        u = (h - t * h.dot(t)).normalized()
        v = t.cross(u)
        e = (1.0, 1.0) if echelles is None else echelles[i]
        anneaux.append([tuple(p + u * (a * e[0]) + v * (b * e[1])) for a, b in section])
    return loft(anneaux, nom_matiere, nom, boucle=ferme)


def vis(x, y, z, rayon, hauteur, nom_matiere, cote=1, angle_fente=30.0, fente=0.9, segments=16):
    """Tête de vis bombée et fendue, posée sur une face perpendiculaire à x. cote : 1 à droite, -1 à gauche."""
    tete = tour([(-1.0, rayon), (hauteur * 0.55, rayon), (hauteur, rayon * 0.72), (hauteur * 1.08, 0)], segments, nom_matiere)
    lame = boite(-rayon * 1.2, rayon * 1.2, -fente / 2, fente / 2, hauteur * 0.25, hauteur * 2, nom_matiere)
    tourner(lame, angle_fente, "Z")
    couper(tete, lame)
    tourner(tete, 90 * cote, "Y")
    return deplacer(tete, x, y, z)


def cylindre(p0, p1, rayon, nom_matiere, segments=12, chanfrein=0.0, nom="cylindre"):
    """Cylindre plein entre deux points quelconques."""
    a, b = Vector(p0), Vector(p1)
    longueur = (b - a).length
    c = chanfrein
    profil = [(0, rayon), (longueur, rayon)] if c <= 0 else \
        [(0, rayon - c), (c, rayon), (longueur - c, rayon), (longueur, rayon - c)]
    o = tour(profil, segments, nom_matiere, nom=nom)
    rotation = Vector((0, 0, 1)).rotation_difference(b - a).to_matrix().to_4x4()
    return transformer(o, Matrix.Translation(a) @ rotation)


# ---------------------------------------------------------------- opérations

def _modifier(o, type_, **reglages):
    m = o.modifiers.new("m", type_)
    for cle, valeur in reglages.items():
        setattr(m, cle, valeur)
    graphe = bpy.context.evaluated_depsgraph_get()
    graphe.update()
    neuf = bpy.data.meshes.new_from_object(o.evaluated_get(graphe), preserve_all_data_layers=True, depsgraph=graphe)
    o.modifiers.clear()
    ancien = o.data
    o.data = neuf
    if ancien.users == 0:
        bpy.data.meshes.remove(ancien)
    return o


def _booleen(o, outil, operation, solveur):
    attendu = {"DIFFERENCE": "retirer", "UNION": "ajouter", "INTERSECT": "garder"}[operation]
    # Les faces nées de la coupe prennent la matière de l'outil : l'intérieur d'un puits peut être en acier dans du bois.
    _modifier(o, "BOOLEAN", object=outil, operation=operation, solver=solveur, material_mode="TRANSFER")
    if len(o.data.polygons) == 0:
        raise RuntimeError(f"Booléen vide en voulant {attendu} {outil.name} de {o.name}")
    supprimer(outil)


def couper(o, *outils, solveur="EXACT"):
    """Retire des volumes. Les outils sont supprimés."""
    for outil in outils:
        _booleen(o, outil, "DIFFERENCE", solveur)
    return nettoyer(o)


def unir(o, *autres, solveur="EXACT"):
    for autre in autres:
        _booleen(o, autre, "UNION", solveur)
    return nettoyer(o)


def garder(o, outil, solveur="EXACT"):
    """Ne garde que la partie commune."""
    _booleen(o, outil, "INTERSECT", solveur)
    return nettoyer(o)


def nettoyer(o):
    """Retire les éclats laissés par les booléens."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=5e-3)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=5e-3)
    bm.to_mesh(o.data)
    bm.free()
    return o


def biseau(o, largeur, segments=1, angle=40.0):
    """Chanfreine les arêtes plus vives que l'angle donné."""
    return _modifier(o, "BEVEL", width=largeur, segments=segments, limit_method="ANGLE",
                     angle_limit=math.radians(angle), use_clamp_overlap=True, miter_outer="MITER_ARC",
                     harden_normals=False)


def retirer_faces_cachees(o, marge=0.05):
    """Supprime les faces enfouies dans une autre coque du même objet : elles prendraient de la texture pour rien."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.faces.ensure_lookup_table()
    coque = [-1] * len(bm.faces)
    coques = []
    for f in bm.faces:
        if coque[f.index] >= 0:
            continue
        pile, membres = [f], []
        coque[f.index] = len(coques)
        while pile:
            g = pile.pop()
            membres.append(g)
            for e in g.edges:
                for voisine in e.link_faces:
                    if coque[voisine.index] < 0:
                        coque[voisine.index] = len(coques)
                        pile.append(voisine)
        coques.append(membres)

    arbres = []
    for membres in coques:
        petit = bmesh.new()
        correspondance = {}
        for f in membres:
            sommets = []
            for v in f.verts:
                if v.index not in correspondance:
                    correspondance[v.index] = petit.verts.new(v.co)
                sommets.append(correspondance[v.index])
            try:
                petit.faces.new(sommets)
            except ValueError:
                pass
        bmesh.ops.recalc_face_normals(petit, faces=petit.faces)
        fermee = all(len(e.link_faces) == 2 for e in petit.edges)
        xs = [v.co for v in petit.verts]
        bornes = ([min(c[i] for c in xs) for i in range(3)], [max(c[i] for c in xs) for i in range(3)])
        arbres.append((BVHTree.FromBMesh(petit) if fermee else None, bornes))
        petit.free()

    directions = [Vector(d).normalized() for d in ((0.31, 0.87, 0.38), (-0.73, 0.21, -0.65), (0.12, -0.55, 0.83))]

    def dedans(p, arbre, bornes):
        if any(p[i] < bornes[0][i] or p[i] > bornes[1][i] for i in range(3)):
            return False
        votes = 0
        for d in directions:
            nombre, origine = 0, p
            while nombre < 64:
                touche = arbre.ray_cast(origine, d)
                if touche[0] is None:
                    break
                nombre += 1
                origine = touche[0] + d * 1e-3
            votes += nombre % 2
        if votes < 2:
            return False
        proche = arbre.find_nearest(p)
        return proche[0] is not None and proche[3] > marge

    a_retirer = []
    for f in bm.faces:
        centre = f.calc_center_median()
        points = [centre] + [centre.lerp(v.co, 0.97) for v in f.verts] + \
                 [centre.lerp((e.verts[0].co + e.verts[1].co) / 2, 0.97) for e in f.edges]
        for i, (arbre, bornes) in enumerate(arbres):
            if i != coque[f.index] and arbre is not None and all(dedans(p, arbre, bornes) for p in points):
                a_retirer.append(f)
                break
    bmesh.ops.delete(bm, geom=a_retirer, context="FACES")
    bm.to_mesh(o.data)
    bm.free()
    return len(a_retirer)


def finir(o):
    """Arêtes vives, normales pondérées par la taille des faces, puis triangles : le maillage tel qu'il sera exporté."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < ANGLE_VIF
    bm.to_mesh(o.data)
    bm.free()
    _modifier(o, "WEIGHTED_NORMAL", mode="FACE_AREA_WITH_ANGLE", weight=60, keep_sharp=True)
    _modifier(o, "TRIANGULATE", quad_method="SHORTEST_DIAGONAL", ngon_method="BEAUTY", keep_custom_normals=True)
    return o


def triangles(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)
