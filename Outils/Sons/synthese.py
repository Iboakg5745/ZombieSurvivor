"""Boîte à outils de synthèse sonore : numpy seul, tout est calculé, aucun enregistrement n'est utilisé."""
import os
import wave

import numpy as np

FE = 44100  # échantillons par seconde


def n(duree):
    return int(round(duree * FE))


def temps(duree):
    return np.arange(n(duree)) / FE


# --- Sources -----------------------------------------------------------------------------------------------------

def blanc(h, duree):
    return h.standard_normal(n(duree))


def lent(h, duree, frequence, fe=FE):
    """Hasard doux entre -1 et 1 environ, qui change `frequence` fois par seconde."""
    total = int(round(duree * fe))
    points = h.uniform(-1, 1, int(np.ceil(duree * frequence)) + 4)
    x = np.arange(total) / fe * frequence
    i = x.astype(int)
    t = x - i
    a, b, c, d = points[i], points[i + 1], points[i + 2], points[np.minimum(i + 3, len(points) - 1)]
    return b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)))


def sinus(frequence, duree=None):
    """Fréquence fixe ou courbe de fréquences."""
    f = np.full(n(duree), float(frequence)) if np.isscalar(frequence) else frequence
    return np.sin(2 * np.pi * np.cumsum(f) / FE)


# --- Filtres : réponse exacte de filtres récursifs, appliquée par transformée de Fourier ---------------------------

def _biquad(sorte, f0, q):
    w = 2 * np.pi * min(f0, FE * 0.49) / FE
    alpha, c = np.sin(w) / (2 * q), np.cos(w)
    a = (1 + alpha, -2 * c, 1 - alpha)
    b = {
        "bas": ((1 - c) / 2, 1 - c, (1 - c) / 2),
        "haut": ((1 + c) / 2, -(1 + c), (1 + c) / 2),
        "bande": (alpha, 0, -alpha),
    }[sorte]
    return b, a


def reponse(sorte, f0, q, taille):
    b, a = _biquad(sorte, f0, q)
    z = np.exp(-2j * np.pi * np.arange(taille // 2 + 1) / taille)
    return (b[0] + b[1] * z + b[2] * z * z) / (a[0] + a[1] * z + a[2] * z * z)


def _puissance2(x):
    return 1 << int(np.ceil(np.log2(max(x, 2))))


def filtrer(x, *etages):
    """Étages (sorte, fréquence, q). La sortie a la longueur de l'entrée."""
    taille = _puissance2(len(x) + n(0.3))
    spectre = np.fft.rfft(x, taille)
    for sorte, f0, q in etages:
        spectre = spectre * reponse(sorte, f0, q, taille)
    return np.fft.irfft(spectre, taille)[:len(x)]


def bas(x, f, ordre=1):
    return filtrer(x, *[("bas", f, 0.707)] * ordre)


def haut(x, f, ordre=1):
    return filtrer(x, *[("haut", f, 0.707)] * ordre)


def bande(x, f1, f2):
    return haut(bas(x, f2), f1)


def filtrer_variable(x, reglage, pas=0.010):
    """Filtre qui bouge : `reglage(t)` donne la réponse à appliquer autour de l'instant t, d'après une taille."""
    p = n(pas)
    fenetre = 0.5 - 0.5 * np.cos(np.pi * np.arange(2 * p) / p)
    taille = _puissance2(2 * p + n(0.06))
    source = np.concatenate([np.zeros(p), x, np.zeros(2 * p)])
    sortie = np.zeros(len(source) + taille)
    for debut in range(0, len(source) - 2 * p, p):
        h = reglage(debut / FE, taille)
        sortie[debut:debut + taille] += np.fft.irfft(np.fft.rfft(source[debut:debut + 2 * p] * fenetre, taille) * h, taille)
    return sortie[p:p + len(x)]


def convoluer(x, r):
    taille = _puissance2(len(x) + len(r))
    return np.fft.irfft(np.fft.rfft(x, taille) * np.fft.rfft(r, taille), taille)[:len(x) + len(r) - 1]


# --- Enveloppes et mélange ---------------------------------------------------------------------------------------

def chute(duree, constante, attaque=0.0003):
    t = temps(duree)
    return np.minimum(t / attaque, 1) * np.exp(-t / constante)


def courbe(duree, *points):
    """Enveloppe par points (instant, valeur), adoucie."""
    t = temps(duree)
    instants, valeurs = zip(*points)
    i = np.clip(np.searchsorted(instants, t, side="right") - 1, 0, len(points) - 2)
    debut, fin = np.array(instants)[i], np.array(instants)[i + 1]
    k = np.clip((t - debut) / np.maximum(fin - debut, 1e-6), 0, 1)
    k = k * k * (3 - 2 * k)
    v = np.array(valeurs, float)
    return v[i] * (1 - k) + v[i + 1] * k


def poser(fond, son, instant, force=1.0):
    """Ajoute un son à un instant, en coupant ce qui dépasse."""
    i = n(instant)
    m = min(len(son), len(fond) - i)
    if m > 0:
        fond[i:i + m] += son[:m] * force
    return fond


def assembler(duree, *sons):
    fond = np.zeros(n(duree))
    for son, instant, force in sons:
        poser(fond, son, instant, force)
    return fond


def saturer(x, force):
    return np.tanh(x * force) / np.tanh(force)


# --- Matières ----------------------------------------------------------------------------------------------------

def choc(h, modes, duree=0.35, durete=6000, grave=0.0, etalement=0.004):
    """Coup sur un objet : un bruit très bref excite des modes (fréquence, durée de chute, force)."""
    t = temps(duree)
    son = np.zeros(len(t))
    for f, tau, force in modes:
        f *= h.uniform(1 - etalement * 4, 1 + etalement * 4)
        son += force * np.sin(2 * np.pi * f * t + h.uniform(0, 0.6)) * np.exp(-t / tau)
    son *= np.minimum(t / 0.0002, 1)
    son += bas(blanc(h, duree), durete) * chute(duree, 0.0018, 0.0001) * 0.9
    if grave:
        son += sinus(grave * (1 + 0.6 * np.exp(-t / 0.012))) * chute(duree, 0.016, 0.0015) * 0.9
    return son


def acier(h, taille=1.0, tenue=1.0, duree=0.35, grave=0.0):
    """Pièce d'acier tenue en main : beaucoup de modes, vite étouffés."""
    base = np.array([1150, 1890, 2640, 3710, 4950, 6400, 8300]) / taille
    modes = [(f * h.uniform(0.94, 1.06), tenue * 0.022 * (1150 / taille / f) ** 0.6 * h.uniform(0.7, 1.4),
              0.5 / (1 + i * 0.45) * h.uniform(0.6, 1.2)) for i, f in enumerate(base)]
    return choc(h, modes, duree, 9000 / taille ** 0.5, grave)


def frottement(h, duree, f1, f2, grain=140, force=None):
    """Métal ou tissu qui glisse : bruit dont l'intensité accroche par petits à-coups."""
    accroche = np.clip(0.55 + 0.6 * lent(h, duree, grain), 0, None) ** 1.6
    enveloppe = courbe(duree, (0, 0), (duree * 0.15, 0.8), (duree * 0.7, 1), (duree, 0)) if force is None else force
    return bande(blanc(h, duree), f1, f2) * accroche * enveloppe


def grains(h, duree, densite, f1, f2, chute_grain=0.0016, enveloppe=None):
    """Graviers, terre, débris : une pluie de tout petits chocs de hauteurs différentes."""
    son = np.zeros(n(duree) + n(0.03))
    for _ in range(h.poisson(densite * duree)):
        instant = h.uniform(0, duree)
        force = h.exponential(1.0)
        if enveloppe is not None:
            force *= enveloppe[min(n(instant), len(enveloppe) - 1)]
        f = np.exp(h.uniform(np.log(f1), np.log(f2)))
        d = min(0.03, 8 * chute_grain * (3000 / f) ** 0.5)
        t = temps(d)
        poser(son, np.sin(2 * np.pi * f * t + h.uniform(0, 6)) * np.exp(-t / (chute_grain * (3000 / f) ** 0.5)) * np.minimum(t / 0.0002, 1),
              instant, force)
    return son[:n(duree)]


# --- Espace ------------------------------------------------------------------------------------------------------

def _doser(r, force):
    """Règle une réponse pour que son passage 200-2000 Hz ait la force voulue, le son direct valant 1."""
    spectre = np.abs(np.fft.rfft(r))
    f = np.fft.rfftfreq(len(r), 1 / FE)
    return r * force / np.sqrt((spectre[(f > 200) & (f < 2000)] ** 2).mean())


def plein_air(h, duree, chute_grave, chute_aigu, echos=()):
    """Réponse d'un lieu ouvert : réflexions proches sur la tranchée, puis une traîne qui s'assombrit."""
    t = temps(duree)
    proches = np.zeros(len(t))
    for _ in range(14):
        poser(proches, bas(np.r_[1.0, np.zeros(200)], h.uniform(1500, 6000)), h.uniform(0.006, 0.085), h.uniform(-1, 1))
    traine = np.zeros(len(t))
    limites = [60, 180, 450, 1100, 2600, 7000]
    for i, force in enumerate([0.30, 0.8, 1.0, 0.75, 0.40]):
        tau = chute_grave + (chute_aigu - chute_grave) * i / 4
        traine += bande(blanc(h, duree), limites[i], limites[i + 1]) * np.exp(-t / tau) * force
    r = _doser(proches, 0.6) + _doser(traine * np.minimum(t / 0.03, 1), 1.0)
    for instant, force, coupure in echos:  # versants lointains
        d = 0.35
        bouffee = haut(bas(blanc(h, d), coupure), 110) * courbe(d, (0, 0), (0.05, 1), (d, 0)) ** 1.5
        poser(r, _doser(bouffee, force), instant)
    return r


def dans_l_espace(x, r, dose):
    y = convoluer(x, r)
    sec = np.zeros(len(y))
    sec[:len(x)] = x
    return sec + y * dose


# --- Voix : une gorge simulée --------------------------------------------------------------------------------------

def gorge(h, duree, hauteur, formants, souffle, rudesse, grondement=0.0, instabilite=0.05, tension=0.5):
    """
    Cordes vocales abîmées puis conduit vocal.
    hauteur, souffle, rudesse, grondement : courbes ou nombres. formants : liste de (instant, [(fréquence, largeur, force)...]).
    """
    total = n(duree)

    def suite(v):
        return np.full(total, float(v)) if np.isscalar(v) else v[:total]

    hauteur, souffle, rudesse, grondement = map(suite, (hauteur, souffle, rudesse, grondement))
    derive = 1 + instabilite * (lent(h, duree, 5) + 0.7 * lent(h, duree, 23))
    f = hauteur * derive

    # Impulsions des cordes, une par une : durée et force irrégulières, une sur deux plus faible quand la voix se casse.
    source = np.zeros(total + 4000)
    position, rang = 0.0, 0
    while position < total:
        i = int(position)
        r = rudesse[i]
        periode = FE / f[i] * (1 + r * 0.13 * h.standard_normal())
        periode = max(periode, FE / 600)
        force = (1 - r * 0.62 * (rang % 2)) * (1 + 0.35 * r * h.standard_normal())
        ouvert = max(int(periode * (0.62 - 0.25 * tension)), 8)
        t = np.arange(ouvert) / ouvert
        onde = t * t * (1 - t) * 6.75  # ouverture lente, fermeture brusque
        source[i:i + ouvert] += force * onde
        position += periode
        rang += 1
    source = np.diff(source, prepend=0)[:total] * 30

    # Le souffle passe surtout quand les cordes s'ouvrent.
    battement = np.abs(source)
    battement = bas(battement, 160) / (np.max(np.abs(battement)) + 1e-9)
    air = haut(blanc(h, duree), 350) * (0.35 + 1.6 * np.clip(battement * 4, 0, 1)) * 0.42
    x = source * (1 - 0.55 * souffle) + air * souffle

    # Fausses cordes : un battement grave et irrégulier.
    if np.any(grondement > 0):
        g = np.sin(2 * np.pi * np.cumsum(27 * (1 + 0.28 * lent(h, duree, 9))) / FE)
        x *= 1 - grondement * (0.5 + 0.5 * np.tanh(3 * g))

    instants = [p[0] for p in formants]
    tables = np.array([p[1] for p in formants], float)
    tremble = [lent(h, duree + 0.2, 7) for _ in range(tables.shape[1])]

    def conduit(t, taille):
        reglages = [[np.interp(t, instants, tables[:, k, c]) for c in range(3)] for k in range(tables.shape[1])]
        total_h = 0.02
        for k, (centre, largeur, force) in enumerate(reglages):
            centre *= 1 + 0.035 * tremble[k][min(int(t * FE), len(tremble[k]) - 1)]
            total_h = total_h + force * (-1) ** k * reponse("bande", centre, centre / largeur, taille)
        return total_h

    return filtrer_variable(x, conduit)


# --- Finition ----------------------------------------------------------------------------------------------------

def niveau(x, fe=FE):
    """Intensité perçue du passage le plus fort, sur 60 ms, en ignorant l'extrême grave."""
    y = x if x.ndim == 1 else x.mean(axis=0)
    y = haut(y, 180) + 0.25 * y
    m = max(int(0.06 * fe), 1)
    energie = np.convolve(y * y, np.ones(m) / m, mode="same")
    return float(np.sqrt(energie.max()))


def finir(x, cible_db, montee=0.0008, descente=0.02, plafond_db=-1.0):
    """Retire le continu, adoucit les bords, règle le niveau, puis arrondit les crêtes qui dépassent."""
    x = np.atleast_2d(np.asarray(x, float))
    x = np.array([haut(c, 28) for c in x])
    x *= 10 ** (cible_db / 20) / (niveau(x if len(x) > 1 else x[0]) + 1e-12)
    plafond = 10 ** (plafond_db / 20)
    seuil = plafond * 0.7
    forts = np.abs(x) > seuil
    x[forts] = np.sign(x[forts]) * (seuil + (plafond - seuil) * np.tanh((np.abs(x[forts]) - seuil) / (plafond - seuil)))
    a, b = n(montee), n(descente)
    x[:, :a] *= np.linspace(0, 1, a)
    x[:, -b:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, b))
    return x


def ecrire(chemin, x, fe=FE, hasard=None):
    """WAV 16 bits, avec un bruit d'arrondi inaudible qui évite le grésillement des fins très faibles."""
    x = np.atleast_2d(x)
    h = hasard or np.random.default_rng(1)
    valeurs = x * 32767 + (h.random(x.shape) - h.random(x.shape)) * (np.abs(x) > 0)
    os.makedirs(os.path.dirname(chemin), exist_ok=True)
    with wave.open(chemin, "wb") as w:
        w.setnchannels(len(x))
        w.setsampwidth(2)
        w.setframerate(fe)
        w.writeframes(np.clip(np.round(valeurs), -32768, 32767).astype("<i2").T.tobytes())
