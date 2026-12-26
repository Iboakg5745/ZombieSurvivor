"""
Peint les atlas des personnages à partir des triangles exportés par modeler_personnages.py.

python peindre_personnages.py <triangles.npz> <Textures du pack npc_casual_set_00> <dossier de sortie>

Chaque texel connaît sa place sur le corps : coutures, poches, boue et sang se peignent dans l'espace, sans raccord
visible entre les îlots. Produit deux atlas de couleur (Soldat, Zombie), et des normales et un masque communs.
Masque : R seuil d'apparition du sang, G seuil de la saleté, B lissage.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

N = 2048
ZONES = EQUIPEMENT, TISSU, PEAU, BRASSARD, VISAGE = range(5)
VISAGES_SOLDAT = ("npc_hmn_face_01m_05_01", "npc_hmn_face_01m_03_01", "npc_hmn_face_01m_02_01")
VISAGES_ZOMBIE = ("npc_hmn_face_01m_05_01", "npc_hmn_face_01m_03_01", "npc_hmn_face_01m_04_01")
CHEVEUX = ((0.055, 0.040, 0.030), (0.030, 0.026, 0.024), (0.120, 0.080, 0.045))


# ----- Géométrie

class Toile:
    """Texels couverts : pièce, position, normale, repère tangent, UV d'origine."""

    def __init__(self, chemin):
        d = np.load(chemin)
        self.noms = [str(n) for n in d["noms"]]
        self.zones = d["zones"]
        n = N * N
        self.piece = np.full(n, -1, np.int16)
        self.matiere = np.zeros(n, np.int8)
        champs = {"position": 3, "normale": 3, "source": 2}
        plans = {k: np.zeros((n, c), np.float32) for k, c in champs.items()}
        clarte = np.zeros(n, np.float32)
        tangente, bitangente = np.zeros((n, 3), np.float32), np.zeros((n, 3), np.float32)
        src_t, src_b = np.zeros((n, 3), np.float32), np.zeros((n, 3), np.float32)
        for i in range(len(d["piece"])):
            uv = d["atlas"][i] * N
            x0, y0 = np.floor(uv.min(0) - 1).astype(int)
            x1, y1 = np.ceil(uv.max(0) + 1).astype(int)
            X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
            (ax, ay), (bx, by), (cx, cy) = uv
            aire = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
            if abs(aire) < 1e-6:
                continue
            wb = ((X - ax) * (cy - ay) - (cx - ax) * (Y - ay)) / aire
            wc = ((bx - ax) * (Y - ay) - (X - ax) * (by - ay)) / aire
            wa = 1 - wb - wc
            # Un peu de marge : les texels du bord existent même si leur centre est juste dehors.
            marge = 0.75 / np.sqrt(abs(aire))
            dedans = (wa > -marge) & (wb > -marge) & (wc > -marge)
            strict = (wa >= 0) & (wb >= 0) & (wc >= 0)
            index = (Y[dedans].astype(int) * N + X[dedans].astype(int))
            w = np.stack([wa[dedans], wb[dedans], wc[dedans]], 1).astype(np.float32)
            libre = (self.piece[index] < 0) | strict[dedans]
            index, w = index[libre], w[libre]
            self.piece[index] = d["piece"][i]
            self.matiere[index] = d["matiere"][i]
            for k in champs:
                plans[k][index] = w @ d[k][i]
            clarte[index] = w @ d["clarte"][i]
            tangente[index], bitangente[index] = repere(d["position"][i], uv)
            src_t[index], src_b[index] = repere(d["position"][i], d["source"][i])
        self.index = np.flatnonzero(self.piece >= 0)
        ici = self.index
        self.p, self.n, self.source = (plans[k][ici] for k in ("position", "normale", "source"))
        self.n /= np.maximum(np.linalg.norm(self.n, axis=1, keepdims=True), 1e-6)
        self.clarte = clarte[ici]
        self.t, self.b, self.src_t, self.src_b = tangente[ici], bitangente[ici], src_t[ici], src_b[ici]
        self.id = self.piece[ici]
        self.mat = self.matiere[ici]
        self.zone = self.zones[self.id]

    def est(self, *noms):
        return np.isin(self.id, [i for i, n in enumerate(self.noms) if n in noms])

    def image(self, valeurs, fond=0.0):
        """Replace les texels dans l'atlas et étale les bords pour les mipmaps."""
        c = 1 if valeurs.ndim == 1 else valeurs.shape[1]
        im = np.full((N * N, c), fond, np.float32)
        im[self.index] = valeurs.reshape(-1, c)
        im = im.reshape(N, N, c)
        plein = (self.piece >= 0).reshape(N, N)
        for _ in range(10):
            somme, poids = np.zeros_like(im), np.zeros((N, N, 1), np.float32)
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                v = np.roll(plein, (dy, dx), (0, 1))
                somme += np.roll(im, (dy, dx), (0, 1)) * v[..., None]
                poids += v[..., None]
            neuf = ~plein & (poids[..., 0] > 0)
            im[neuf] = (somme / np.maximum(poids, 1))[neuf]
            plein |= neuf
        return im

    def relief(self, hauteur):
        """Pente d'une hauteur en mètres, dans le repère tangent de l'atlas."""
        champ = np.zeros(N * N, np.float32)
        champ[self.index] = hauteur
        pente = np.zeros((len(self.index), 2), np.float32)
        positions = np.zeros((N * N, 3), np.float32)
        positions[self.index] = self.p
        for axe, pas in ((0, 1), (1, N)):
            avant, apres = (self.index + pas) % (N * N), (self.index - pas) % (N * N)
            bon = (self.piece[avant] == self.id) & (self.piece[apres] == self.id)
            ecart = np.linalg.norm(positions[avant] - positions[apres], axis=1)
            bon &= (ecart > 1e-5) & (ecart < 0.02)
            pente[bon, axe] = (champ[avant] - champ[apres])[bon] / ecart[bon]
        return pente


def repere(p, uv):
    """Directions unitaires de u et de v sur le triangle."""
    e1, e2 = p[1] - p[0], p[2] - p[0]
    (du1, dv1), (du2, dv2) = uv[1] - uv[0], uv[2] - uv[0]
    det = du1 * dv2 - du2 * dv1
    if abs(det) < 1e-12:
        return np.zeros(3), np.zeros(3)
    t, b = (e1 * dv2 - e2 * dv1) / det, (e2 * du1 - e1 * du2) / det
    return t / max(np.linalg.norm(t), 1e-9), b / max(np.linalg.norm(b), 1e-9)


# ----- Outils de peinture

def grain(p, taille, graine, octaves=1):
    """Bruit lisse entre 0 et 1 dans l'espace. taille : longueur d'une ondulation, une valeur ou une par axe."""
    tirage = np.random.default_rng(graine)
    table = tirage.random(256).astype(np.float32)
    perm = np.concatenate([tirage.permutation(256)] * 2)
    total, somme, force = 0.0, 0.0, 1.0
    q = p / np.asarray(taille, np.float32) + 37.0
    for _ in range(octaves):
        i = np.floor(q).astype(np.int32)
        f = q - i
        f = f * f * (3 - 2 * f)
        i &= 255
        v = 0.0
        for dx in (0, 1):
            wx = f[:, 0] if dx else 1 - f[:, 0]
            a = perm[(i[:, 0] + dx) & 255]
            for dy in (0, 1):
                wy = wx * (f[:, 1] if dy else 1 - f[:, 1])
                b = perm[(a + i[:, 1] + dy) & 255]
                for dz in (0, 1):
                    v = v + wy * (f[:, 2] if dz else 1 - f[:, 2]) * table[perm[(b + i[:, 2] + dz) & 255]]
        total = total + v * force
        somme += force
        force *= 0.5
        q = q * 2.03 + 11.7
    return total / somme


def lisse(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def trait(distance, demi):
    """1 au milieu d'une couture, 0 à demi mètre de part et d'autre."""
    return np.clip(1 - np.abs(distance) / demi, 0, 1)


def cadre(x, z, x0, x1, z0, z1, demi):
    """Contour d'une poche."""
    dehors = np.maximum(np.maximum(x0 - x, x - x1), np.maximum(z0 - z, z - z1))
    return trait(dehors, demi)


def meler(couleur, vers, masque):
    m = np.clip(masque, 0, 1)[:, None]
    return couleur * (1 - m) + np.asarray(vers, np.float32) * m


def ton(couleur, mul, desature):
    gris = couleur.mean(1, keepdims=True)
    return (couleur * (1 - desature) + gris * desature) * np.asarray(mul, np.float32)


class Pack:
    def __init__(self, dossier):
        self.dossier = dossier
        self.lues = {}

    def lire(self, nom, uv):
        """Texture du pack échantillonnée aux UV d'origine."""
        if nom not in self.lues:
            self.lues[nom] = np.asarray(Image.open(os.path.join(self.dossier, nom + ".tif")).convert("RGB"), np.float32) / 255
        im = self.lues[nom]
        h, w = im.shape[:2]
        x, y = (uv[:, 0] % 1) * w - 0.5, (1 - uv[:, 1] % 1) * h - 0.5
        x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
        fx, fy = (x - x0)[:, None], (y - y0)[:, None]
        a = im[y0 % h, x0 % w] * (1 - fx) + im[y0 % h, (x0 + 1) % w] * fx
        b = im[(y0 + 1) % h, x0 % w] * (1 - fx) + im[(y0 + 1) % h, (x0 + 1) % w] * fx
        return a * (1 - fy) + b * fy


# ----- Peinture

class Peintre:
    def __init__(self, toile, pack):
        self.t = toile
        self.pack = pack
        n = len(toile.index)
        self.hauteur = np.zeros(n, np.float32)
        self.pente = np.zeros((n, 2), np.float32)
        self.ombre = np.zeros(n, np.float32)
        self.lissage = np.full(n, 0.12, np.float32)
        self.base = np.full((n, 3), 0.5, np.float32)

    def normales_du_pack(self, ou, nom, force):
        """Ajoute une normal map du pack, tournée dans le repère du nouvel atlas."""
        t = self.t
        n = self.pack.lire(nom, t.source[ou]) * 2 - 1
        monde = t.src_t[ou] * n[:, :1] + t.src_b[ou] * n[:, 1:2]
        self.pente[ou, 0] -= (monde * t.t[ou]).sum(1) * force
        self.pente[ou, 1] -= (monde * t.b[ou]).sum(1) * force

    def couture(self, ou, masque, profondeur=0.0012, noir=0.45):
        self.hauteur[ou] -= masque * profondeur
        self.ombre[ou] = np.maximum(self.ombre[ou], masque * noir)

    def tissu(self):
        t = self.t
        ou = t.zone == TISSU
        p = t.p[ou]
        usure = grain(p, 0.09, 1, 4)
        fil = np.random.default_rng(7).random(len(p)).astype(np.float32)
        teinte = np.array((0.70, 0.695, 0.68), np.float32)
        self.base[ou] = teinte * (0.86 + 0.24 * usure + 0.07 * (fil - 0.5))[:, None]
        self.lissage[ou] = 0.10
        # Plis larges puis froissement.
        self.hauteur[ou] += 0.0060 * grain(p, (0.09, 0.09, 0.05), 2, 3) + 0.0008 * grain(p, 0.012, 3)

    def tunique(self):
        t = self.t
        ou = t.est("tunique")
        p, n = t.p[ou], t.n[ou]
        x, y, z = p.T
        devant, derriere = lisse(-0.15, -0.45, n[:, 1]), lisse(0.15, 0.45, n[:, 1])
        torse = (np.abs(x) < 0.21) | (z < 1.2)
        self.normales_du_pack(ou, "npc_csl_tshirt_00m_01_01_n", 0.8 * torse[:, None][:, 0].mean())
        avant = devant * torse
        self.couture(ou, trait(x - 0.024, 0.0035) * avant * (z < 1.555))
        self.couture(ou, trait(x, 0.003) * derriere * torse * (z < 1.55), 0.0008, 0.3)
        self.couture(ou, trait(y - 0.004, 0.003) * lisse(0.75, 0.95, np.abs(n[:, 0])) * torse, 0.0008, 0.3)
        self.couture(ou, trait(np.abs(x) - 0.183 - 0.02 * lisse(1.50, 1.36, z), 0.004) * (z > 1.32), 0.0015, 0.4)
        self.couture(ou, trait(z - 0.857, 0.0025) * (z < 1.0), 0.0006, 0.3)
        ax = np.abs(x)
        for x0, x1, z0, z1, rabat in ((0.052, 0.137, 1.292, 1.402, 1.366), (0.062, 0.160, 0.872, 0.985, 0.945)):
            zone = avant if z0 > 1.1 else lisse(-0.05, -0.3, n[:, 1])
            self.couture(ou, cadre(ax, z, x0, x1, z0, z1, 0.0035) * zone, 0.0016, 0.5)
            dans = (ax > x0) & (ax < x1) & (z > rabat) & (z < z1)
            self.hauteur[ou] += 0.0022 * dans * zone
            self.couture(ou, trait(z - rabat + 0.05 * np.maximum(0, 0.018 - np.abs(ax - (x0 + x1) / 2)), 0.004) * (ax > x0) * (ax < x1) * zone, 0.0015, 0.6)
            self.bouton(ou, np.hypot(ax - (x0 + x1) / 2, z - rabat - 0.010), zone)
        for haut in (1.135, 1.215, 1.295, 1.375, 1.455, 1.525, 0.985):
            self.bouton(ou, np.hypot(x - 0.004, z - haut), avant)
        # Plis des manches, serrés au coude et aux poignets.
        manche = (ax > 0.22) & (z > 1.2)
        coude, poignet = np.array((0.459, 0.006, 1.402)), np.array((0.643, -0.202, 1.351))
        q = np.stack([ax, y, z], 1)
        axe = (poignet - coude) / np.linalg.norm(poignet - coude)
        s = (q - coude) @ axe
        s = np.where(s > 0, s, -np.linalg.norm(np.minimum(q - coude, 0) * (1, 0, 1), axis=1))
        onde = np.sin(s * 165 + 5 * grain(p, 0.06, 21)) * np.exp(-(s / 0.075) ** 2)
        self.hauteur[ou] += 0.0024 * onde * manche * grain(p, 0.05, 22)
        self.couture(ou, trait(s - 0.215, 0.0035) * manche * (ax > 0.5), 0.0012, 0.4)

    def bouton(self, ou, distance, zone, rayon=0.0085):
        disque = lisse(rayon + 0.0008, rayon - 0.0008, distance) * (zone > 0.4)
        self.hauteur[ou] += disque * 0.002
        couleur = self.base[ou]
        self.base[ou] = meler(couleur, (0.30, 0.26, 0.18), disque)
        self.lissage[ou] = self.lissage[ou] * (1 - disque) + 0.55 * disque
        self.ombre[ou] = np.maximum(self.ombre[ou], trait(distance - rayon - 0.001, 0.002) * (zone > 0.4) * 0.5)

    def jambes(self):
        t = self.t
        ou = t.est("pantalon", "jambe_ample")
        p, n = t.p[ou], t.n[ou]
        self.base[ou] *= 0.93
        self.normales_du_pack(t.est("pantalon"), "npc_csl_pants_00m_01_01_n", 1.0)
        self.couture(ou, trait(p[:, 1] - 0.012, 0.003) * lisse(0.7, 0.95, np.abs(n[:, 0])), 0.0010, 0.35)
        self.hauteur[ou] += 0.004 * grain(p, (0.10, 0.10, 0.028), 31, 2) * np.exp(-((p[:, 2] - 0.53) / 0.09) ** 2)
        # Genoux usés et terreux.
        genou = np.exp(-((p[:, 2] - 0.56) / 0.07) ** 2) * lisse(-0.2, -0.7, n[:, 1])
        self.base[ou] = meler(self.base[ou], (0.42, 0.37, 0.28), genou * 0.45 * grain(p, 0.03, 32, 2))

        ou = t.est("molletieres")
        p = t.p[ou]
        cote = np.sign(p[:, 0])
        k = (0.546 - p[:, 2]) / (0.546 - 0.132)
        a = np.arctan2(p[:, 1] - 0.014 - 0.036 * k, (np.abs(p[:, 0]) - 0.137 - 0.015 * k))
        tour = (p[:, 2] + 0.012 * np.sin(a)) / 0.047 + a / (2 * np.pi)
        reste = tour - np.floor(tour)
        self.base[ou] *= (0.80, 0.77, 0.72)
        self.base[ou] *= (0.90 + 0.14 * grain(np.stack([np.floor(tour), cote, cote], 1), 1.0, 33))[:, None]
        self.hauteur[ou] += 0.0035 * reste - 0.0055 * grain(p, (0.09, 0.09, 0.05), 2, 3)
        self.ombre[ou] = np.maximum(self.ombre[ou], lisse(0.14, 0.0, reste) * 0.6)

    def brassard(self):
        ou = self.t.zone == BRASSARD
        p = self.t.p[ou]
        self.base[ou] = (0.80 + 0.12 * grain(p, 0.03, 41, 3))[:, None]
        self.hauteur[ou] = 0.003 * grain(p, (0.03, 0.03, 0.06), 42, 2)
        self.lissage[ou] = 0.12

    def cuir(self):
        t = self.t
        ou = t.zone == EQUIPEMENT
        p = t.p[ou]
        usure, veine = grain(p, 0.05, 51, 4), grain(p, 0.006, 52, 2)
        brun = np.array((0.30, 0.185, 0.100), np.float32)
        self.base[ou] = brun * (0.72 + 0.55 * usure + 0.16 * (veine - 0.5))[:, None]
        self.lissage[ou] = 0.28 + 0.16 * usure
        self.hauteur[ou] = 0.0006 * veine
        ceinture = t.est("ceinture")
        z = t.p[ceinture][:, 2]
        self.couture(ceinture, np.maximum(trait(z - 1.047, 0.0014), trait(z - 1.081, 0.0014)), 0.0006, 0.35)
        boites = t.est("cartouchieres")
        z = t.p[boites][:, 2]
        self.couture(boites, trait(z - 1.060, 0.0022), 0.0015, 0.55)
        laiton = t.est("boucle")
        self.base[laiton] = np.array((0.50, 0.40, 0.21), np.float32) * (0.75 + 0.4 * grain(t.p[laiton], 0.012, 53, 2))[:, None]
        self.lissage[laiton] = 0.62
        visiere = t.est("visiere_kepi", "visiere_casquette")
        self.base[visiere] *= 0.55
        self.lissage[visiere] = 0.50
        # Brodequins : semelle, laçage, poussière.
        ou = t.est("chaussures")
        p, n = t.p[ou], t.n[ou]
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
        self.base[ou] *= 0.80
        semelle = lisse(0.026, 0.021, z)
        self.base[ou] = meler(self.base[ou], (0.075, 0.062, 0.050), semelle)
        self.couture(ou, trait(z - 0.024, 0.003), 0.002, 0.6)
        milieu = 0.158 - 0.13 * (y + 0.02)
        lacet = trait(np.sin((z - 0.35 * y) * 2 * np.pi / 0.017), 0.75) * trait(x - milieu, 0.019) * lisse(0.060, 0.075, z) * lisse(-0.02, -0.4, n[:, 1])
        self.base[ou] = meler(self.base[ou], (0.09, 0.07, 0.05), lacet)
        self.hauteur[ou] += 0.002 * lacet
        self.base[ou] = meler(self.base[ou], (0.42, 0.35, 0.25), (grain(p, 0.05, 54, 3) - 0.32) * 1.3 * lisse(0.16, 0.0, z) * (1 - lacet))
        self.lissage[ou] = 0.22

    def coiffes(self):
        t = self.t
        ou = t.est("coiffe_casque")
        p = t.p[ou]
        self.base[ou] *= (1.12, 1.10, 1.04)
        bande = lisse(1.798, 1.801, p[:, 2]) * lisse(1.832, 1.829, p[:, 2])
        a = np.arctan2(p[:, 1] - 0.012, p[:, 0])
        self.hauteur[ou] += bande * (0.002 + 0.0016 * np.abs(np.sin(p[:, 2] * 2 * np.pi / 0.014)))
        self.ombre[ou] = np.maximum(self.ombre[ou], np.maximum(trait(p[:, 2] - 1.800, 0.002), trait(p[:, 2] - 1.831, 0.002)) * 0.5)
        for k in range(6):
            ecart = np.abs((a - k * np.pi / 3 + np.pi) % (2 * np.pi) - np.pi) * 0.1
            self.couture(ou, trait(ecart, 0.0022) * (p[:, 2] > 1.832), 0.0008, 0.3)
        for nom, z0, z1, fonce in (("coiffe_kepi", 1.780, 1.813, 0.72), ("coiffe_casquette", 1.780, 1.818, 0.82), ("coiffe_chapeau", 1.796, 1.822, 0.40)):
            ou = t.est(nom)
            z = t.p[ou][:, 2]
            rayon = np.hypot(t.p[ou][:, 0], t.p[ou][:, 1] - 0.012)
            bande = lisse(z0 - 0.001, z0 + 0.001, z) * lisse(z1 + 0.001, z1 - 0.001, z) * (rayon < 0.115 if nom == "coiffe_chapeau" else 1.0)
            self.base[ou] = meler(self.base[ou], self.base[ou].mean(0) * fonce, bande)
            self.couture(ou, trait(z - z1, 0.0022) * (bande > 0.2), 0.001, 0.5)
        ou = t.est("coiffe_bonnet")
        p = t.p[ou]
        a = np.arctan2(p[:, 1] - 0.012, p[:, 0])
        self.base[ou] *= 0.92
        self.hauteur[ou] += 0.0012 * np.sin(a * 60)
        self.ombre[ou] = np.maximum(self.ombre[ou], 0.22 * (0.5 - 0.5 * np.sin(a * 60)))
        ou = t.est("coiffe_toile")
        p = t.p[ou]
        plis = np.sin((p[:, 2] + 0.02 * np.abs(p[:, 0]) / 0.09) * 2 * np.pi / 0.015)
        self.hauteur[ou] += 0.0014 * plis
        self.ombre[ou] = np.maximum(self.ombre[ou], 0.35 * lisse(-0.4, -1.0, plis))

    def peau(self, zombie):
        """Mains, bras et jambe, plus trois visages : renvoie (couleur de base, trois couleurs de tête, lissage)."""
        t = self.t
        ou = t.zone == PEAU
        couleur = self.pack.lire("npc_hmn_body_01m_01_01_c", t.source[ou])
        p = t.p[ou]
        if zombie:
            couleur = self.pourrir(couleur, p)
            main = lisse(0.62, 0.70, np.abs(p[:, 0]))
            couleur = meler(couleur, (0.085, 0.022, 0.016), main * lisse(0.30, 0.62, grain(p, 0.035, 61, 3)) * 0.85)
            couleur = meler(couleur, (0.05, 0.04, 0.03), lisse(0.725, 0.76, np.abs(p[:, 0])) * 0.6)
        else:
            couleur = couleur * (0.94, 0.92, 0.90)
            couleur = meler(couleur, (0.30, 0.22, 0.15), (grain(p, 0.03, 62, 3) - 0.45) * 1.1)
        tetes = [self.visage(nom, k, zombie) for k, nom in enumerate(VISAGES_ZOMBIE if zombie else VISAGES_SOLDAT)]
        return couleur, tetes

    @staticmethod
    def pourrir(couleur, p):
        couleur = ton(couleur, (0.66, 0.69, 0.57), 0.62)
        couleur = meler(couleur, (0.17, 0.19, 0.145), (grain(p, 0.05, 63, 4) - 0.44) * 2.2)
        veines = trait(grain(p, 0.022, 64, 2) - 0.5, 0.035) * lisse(0.45, 0.6, grain(p, 0.06, 65))
        couleur = meler(couleur, (0.10, 0.09, 0.12), veines * 0.55)
        return meler(couleur, (0.16, 0.035, 0.025), (grain(p, 0.035, 66, 4) - 0.63) * 7)

    def visage(self, nom, k, zombie):
        t = self.t
        ou = t.zone == VISAGE
        p, n, uv = t.p[ou], t.n[ou], t.source[ou]
        face = t.mat[ou] == 1
        couleur = np.where(face[:, None], self.pack.lire(nom + "_c", uv), ton(self.pack.lire("npc_hmn_body_01m_01_01_c", uv), (0.96, 0.93, 0.92), 0.22))
        x, y, z = p.T
        ax = np.abs(x)
        avant = lisse(-0.02, -0.055, y)
        poil = grain(p, (0.004, 0.004, 0.014), 71 + k, 2)
        if zombie:
            couleur = self.pourrir(couleur, p + k * 0.37)
            oeil = np.hypot((ax - 0.032) / 0.021, (z - 1.7415) / 0.015) if face.any() else 0
            creux = np.clip(1.25 - np.hypot((ax - 0.032) / 0.030, (z - 1.742) / 0.024), 0, 1) * avant
            couleur = meler(couleur, (0.055, 0.040, 0.038), creux * 0.95)
            blanc = lisse(0.50, 0.36, oeil) * avant
            couleur = meler(couleur, (0.62, 0.60, 0.50), blanc)
            couleur = meler(couleur, (0.30, 0.31, 0.27), lisse(0.24, 0.17, oeil) * avant)
            couleur = meler(couleur, (0.09, 0.08, 0.07), lisse(0.12, 0.08, oeil) * avant)
            joue = np.exp(-((ax - 0.052) / 0.02) ** 2 - ((z - 1.678) / 0.024) ** 2) * avant
            couleur = meler(couleur, (0.12, 0.105, 0.09), joue * 0.6)
            sale = grain(p, 0.018, 72 + k, 4)
            bouche = np.exp(-(ax / 0.036) ** 2 - ((z - 1.655) / 0.026) ** 2) * avant
            couleur = meler(couleur, (0.17, 0.018, 0.013), bouche * lisse(0.12, 0.5, sale + 0.35 * bouche) * 1.25)
            coule = np.exp(-(ax / 0.030) ** 2) * lisse(1.665, 1.655, z) * lisse(0.42, 0.62, grain(p, (0.006, 0.02, 0.09), 75 + k, 2)) * avant
            couleur = meler(couleur, (0.10, 0.012, 0.010), coule * 0.9)
            # Entre les lèvres : la bande qui s'étire quand la mâchoire s'ouvre. Des dents en haut, puis le noir.
            fond = lisse(0.031, 0.026, ax) * lisse(1.6676, 1.6668, z) * lisse(1.6626, 1.6634, z) * avant
            couleur = meler(couleur, (0.022, 0.006, 0.006), fond)
            dents = fond * lisse(1.6656, 1.6660, z) * lisse(0.022, 0.019, ax) * lisse(0.25, 0.5, np.abs(np.sin(x * np.pi / 0.0062)))
            couleur = meler(couleur, (0.50, 0.44, 0.30), dents)
            densite = 0.75
        else:
            couleur = couleur * (0.93, 0.90, 0.87)
            barbe = lisse(1.676, 1.660, z) * lisse(1.610, 1.630, z) * lisse(0.02, -0.03, y)
            if k == 0:  # moustache large, pointes effilées qui remontent vers les joues
                axe = 1.6795 - 0.30 * ax + 7.5 * np.maximum(ax - 0.018, 0) ** 2 * 2
                epais = 0.0088 * lisse(0.050, 0.010, ax) + 0.0008
                forme = lisse(epais, epais * 0.45, np.abs(z - axe)) * lisse(0.050, 0.042, ax) * lisse(-0.0005, 0.0025, ax) * avant
                couleur = meler(couleur, np.array(CHEVEUX[2]) * (0.8 + 0.6 * poil)[:, None], forme * (0.55 + 0.45 * poil))
            elif k == 1:  # barbe courte
                tour = np.maximum(barbe * lisse(0.012, 0.022, np.hypot(ax * 0.5, z - 1.6665)), lisse(0.034, 0.026, ax) * lisse(1.687, 1.683, z) * lisse(1.672, 1.675, z) * avant)
                couleur = meler(couleur, np.array(CHEVEUX[k]) * 1.6, tour * (0.35 + 0.65 * poil) * 0.9)
            else:
                couleur = meler(couleur, (0.35, 0.27, 0.22), barbe * 0.22)
            couleur = meler(couleur, (0.36, 0.26, 0.17), (grain(p, 0.035, 76 + k, 4) - 0.52) * 1.5)
            densite = 1.0
        # Cheveux courts : au-dessus du front, des tempes et de la nuque.
        ligne = 1.806 - 0.075 * lisse(-0.075, -0.035, y) - 0.012 * lisse(-0.035, 0.0, y) - 0.052 * lisse(0.030, 0.075, y)
        oreille = np.exp(-((y - 0.012) / 0.022) ** 2 - ((z - 1.728) / 0.030) ** 2) * lisse(0.066, 0.074, ax)
        tif = lisse(-0.006, 0.010, z - ligne + 0.012 * (poil - 0.5)) * (1 - np.clip(oreille * 2.2, 0, 1))
        if zombie:
            tif = tif * lisse(0.38, 0.52, grain(p, 0.03, 77 + k, 3))
        return meler(couleur, np.array(CHEVEUX[k]) * (0.7 + 0.8 * poil)[:, None], tif * densite * 0.96)

    def finir(self, sortie):
        t = self.t
        self.tissu()
        self.tunique()
        self.jambes()
        self.brassard()
        self.cuir()
        self.coiffes()
        peau, visage = t.zone == PEAU, t.zone == VISAGE
        self.normales_du_pack(peau, "npc_hmn_body_01m_01_01_n", 1.0)
        for ou, nom in ((visage & (t.mat == 1), "npc_hmn_face_01m_03_01_n"), (visage & (t.mat == 0), "npc_hmn_body_01m_01_01_n")):
            self.normales_du_pack(ou, nom, 1.0)
        self.lissage[peau | visage] = 0.30

        ombre = (0.42 + 0.58 * np.clip(t.clarte * 1.12, 0, 1)) * (1 - self.ombre)
        for nom, zombie in (("Soldat", False), ("Zombie", True)):
            couleur = self.base.copy()
            if zombie:  # tissu fané et boueux, avant même la saleté propre à chacun
                hors = ~(peau | visage)
                couleur[hors] = ton(couleur[hors], (0.86, 0.84, 0.80), 0.15)
                couleur[hors] = meler(couleur[hors], (0.20, 0.165, 0.115), (grain(t.p[hors], 0.13, 81, 4) - 0.44) * 1.5)
            mains, tetes = self.peau(zombie)
            couleur[peau] = mains
            couleur[visage] = tetes[0]
            image = t.image(couleur * ombre[:, None], 0.2)
            pas = N // 4
            for k in (1, 2):
                couleur[visage] = tetes[k]
                image[:pas, k * pas:(k + 1) * pas] = t.image(couleur * ombre[:, None], 0.2)[:pas, :pas]
            enregistrer(image, os.path.join(sortie, f"Personnage_{nom}.jpg"))

        pente = self.pente + t.relief(self.hauteur)
        normale = np.concatenate([-pente, np.ones((len(pente), 1), np.float32)], 1)
        normale /= np.linalg.norm(normale, axis=1, keepdims=True)
        image = t.image(normale * 0.5 + 0.5, 0.5)
        for k in (1, 2):
            image[:pas, k * pas:(k + 1) * pas] = image[:pas, :pas]
        enregistrer(image, os.path.join(sortie, "Personnage_Normales.jpg"))

        # Sang : éclaboussures fines, plus denses sur la poitrine, le col et le bout des bras. Terre : surtout en bas.
        p, z, devant = t.p, t.p[:, 2], lisse(0.2, -0.6, t.n[:, 1])
        poitrine = devant * np.exp(-((z - 1.38) / 0.17) ** 2 - (p[:, 0] / 0.20) ** 2)
        mains = lisse(0.42, 0.66, np.abs(p[:, 0]))
        sang = 0.40 * grain(p, 0.17, 91, 2) + 0.38 * grain(p, 0.045, 93, 4) + 0.22 * grain(p, 0.011, 94, 2) + 0.13 * poitrine + 0.07 * mains
        terre = 0.55 * grain(p, 0.16, 92, 5) + 0.25 * grain(p, 0.03, 95, 3) + 0.30 * lisse(0.75, 0.05, z)
        masque = np.stack([etaler(sang), etaler(terre), self.lissage], 1)
        image = t.image(masque, 0.3)
        for k in (1, 2):
            image[:pas, k * pas:(k + 1) * pas] = image[:pas, :pas]
        enregistrer(image, os.path.join(sortie, "Personnage_Masque.jpg"), N // 2)


def etaler(v):
    """Répartit les valeurs uniformément entre 0 et 1 : le shader peut en garder une part exacte."""
    return np.interp(v, np.quantile(v, np.linspace(0, 1, 129)), np.linspace(0, 1, 129)).astype(np.float32)


def enregistrer(image, chemin, cote=N):
    im = Image.fromarray((np.clip(image[::-1], 0, 1) * 255 + 0.5).astype(np.uint8))
    if cote != N:
        im = im.resize((cote, cote), Image.LANCZOS)
    im.save(chemin, quality=93, subsampling=0)
    print(os.path.basename(chemin), im.size, f"{os.path.getsize(chemin) / 1e6:.2f} Mo")


if __name__ == "__main__":
    triangles, textures, sortie = sys.argv[1:4]
    os.makedirs(sortie, exist_ok=True)
    Peintre(Toile(triangles), Pack(textures)).finir(sortie)
