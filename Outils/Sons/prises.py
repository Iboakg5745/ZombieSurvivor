"""Sons bâtis sur de vrais enregistrements : foudre, tonnerre, vent, pluie, grêle, feu, corbeaux, pas.

Les fichiers viennent de packs de l'Asset Store du propriétaire du projet (voir docs/ASSETS.md). Ils ne sont pas dans
le dépôt : la variable PRISES donne le dossier où ils sont extraits (unistorm/, oiseaux/, fusee/). fabriquer.py charge
ce module s'il les trouve, et ces recettes remplacent alors celles du même nom.
"""
import os
import subprocess

import numpy as np

from synthese import *  # noqa: F403

PRISES = os.environ.get("PRISES", "")
_cache = {}


def prise(nom, stereo=False):
    """Enregistrement entier, à la fréquence du jeu, crête à 1."""
    cle = (nom, stereo)
    if cle not in _cache:
        brut = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(PRISES, nom), "-f", "f32le", "-ac", "2" if stereo else "1",
                               "-ar", str(FE), "-"], capture_output=True, check=True).stdout
        x = np.frombuffer(brut, "<f4").astype(float)
        x = x.reshape(-1, 2).T if stereo else x
        _cache[cle] = x / np.abs(x).max()
    return _cache[cle].copy()


def vitesse(x, v):
    """Relit plus lentement ou plus vite, comme une bande. `v` peut être une courbe, par échantillon de sortie."""
    if np.isscalar(v):
        i = np.arange(0, len(x) - 2, v)
    else:
        i = np.cumsum(v)
        i = i[i < len(x) - 2]
    return np.interp(i, np.arange(len(x)), x)


def enveloppe(x, f=30):
    return np.maximum(bas(np.abs(x), f), 0)


def morceaux(x, seuil=0.18, minimum=0.05):
    """Passages forts d'une prise, séparés par des silences."""
    e = enveloppe(x, 25)
    fort = np.r_[False, e > seuil * e.max(), False]
    bords = np.flatnonzero(np.diff(fort.astype(int)))
    return [x[max(a - n(0.01), 0):b + n(0.03)] for a, b in zip(bords[::2], bords[1::2]) if b - a > n(minimum)]


def etirer(h, x, duree, grain=0.09):
    """Allonge sans changer la hauteur, par petits morceaux recollés."""
    g, pas = n(grain), n(grain / 2)
    if len(x) <= g + 2:
        x = np.r_[x, np.zeros(g + 3 - len(x))]
    y = np.zeros(n(duree) + g)
    fenetre = np.hanning(g)
    for debut in range(0, n(duree), pas):
        u = debut / n(duree)
        ou = int(np.clip(u * (len(x) - g) + h.normal(0, g * 0.25), 0, len(x) - g - 1))
        y[debut:debut + g] += x[ou:ou + g] * fenetre
    return y[:n(duree)]


def tranche(h, x, duree, debut=None):
    d = n(duree)
    if debut is None:
        debut = h.integers(0, max(len(x[-1] if x.ndim > 1 else x) - d, 1))
    else:
        debut = n(debut)
    return x[..., debut:debut + d]


def egaliser(x, duree):
    return np.r_[x, np.zeros(max(n(duree) - len(x), 0))][:n(duree)]


def micro(x, force=2.0, pompe=2.5, retour=0.45):
    """Petit micro de caméra : il sature sur le choc, baisse son gain d'un coup, puis le remonte. Voix mince, bosse à 3 kHz."""
    x = x / (np.abs(x).max() + 1e-9)
    e = np.abs(x)
    a = np.exp(-1 / (retour * FE))
    suivi = np.zeros(len(e))
    bloc = 64
    haut_ = 0.0
    for i in range(0, len(e), bloc):
        haut_ = max(e[i:i + bloc].max(), haut_ * a ** bloc)
        suivi[i:i + bloc] = haut_
    y = np.tanh(x * force * 1.6) * 0.75 + np.clip(x * force, -0.9, 0.9) * 0.25
    y = y / (1 + pompe * 0.35 * np.maximum(suivi - e, 0))
    y = bas(haut(y, 70), 11500)
    return y + 0.35 * bande(y, 2300, 4200)


def premier_choc(x):
    """Coupe tout ce qui précède l'attaque."""
    e = np.abs(x)
    return x[max(int(np.argmax(e > 0.35 * e.max())) - 20, 0):]


# === Armes =======================================================================================================

def coup_de_feu(h, onde, corps, grave, reverbere, duree, force):
    """L'attaque vient du calcul (aucun micro ne la rend), le déchirement d'une foudre toute proche, la traîne de vrais tonnerres."""
    t = temps(duree)
    choc_ = (1 - t / onde) * np.exp(-1.3 * t / onde) * np.minimum(t / 0.00005, 1)
    foudre = premier_choc(prise("unistorm/Lightning Strike.wav"))
    dechire = egaliser(vitesse(foudre, h.uniform(2.1, 2.5)), duree) * np.exp(-t / corps)
    grain_ = haut(blanc(h, duree), 900) * (np.exp(-t / 0.0045) + 0.22 * np.exp(-t / (corps * 0.9)))
    poussee = sinus(grave * (1 + 3.2 * np.exp(-t / 0.012))) * np.exp(-t / (corps * 1.9)) * np.minimum(t / 0.001, 1)
    gaz = bande(blanc(h, duree), 120, 1500) * np.exp(-t / (corps * 0.8))
    sec = 2.6 * choc_ + 1.7 * dechire + 0.9 * grain_ + 1.25 * poussee + 1.4 * gaz
    sec = np.tanh(sec * 1.5)
    # Le terrain répond : les parois tout près, puis la presqu'île.
    tonnerre = prise(f"unistorm/Thunder {h.integers(1, 7)}.wav")
    loin = egaliser(vitesse(premier_choc(tonnerre), h.uniform(1.7, 2.2)), duree)
    loin = bas(haut(loin, 130), 3200) * np.exp(-t / reverbere) * np.minimum(t / 0.05, 1)
    y = sec + force * loin / (np.abs(loin).max() + 1e-9)
    parois = np.zeros(len(y))
    for _ in range(9):
        r = h.uniform(0.012, 0.13)
        poser(parois, bas(sec[:n(0.12)], h.uniform(1400, 4200)), r, h.uniform(0.10, 0.34) * np.exp(-r / 0.09))
    return y + parois


def browning_tir(h, _):
    x = coup_de_feu(h, 0.00045, 0.030, 86, 0.34, 1.5, 0.20)
    x = micro(x, 2.6, 2.2)
    return finir(poser(x, acier(h, 0.9, 0.6), 0.055, 0.035), -8, 0.00004, 0.4)


def mauser_tir(h, _):
    x = coup_de_feu(h, 0.0009, 0.052, 58, 0.85, 3.2, 0.34)
    claque = np.zeros(n(0.004))
    claque[:n(0.0012)] = np.linspace(1, -1, n(0.0012))  # la balle passe le mur du son
    poser(x, haut(claque, 900), 0.0, 1.2)
    return finir(micro(x, 3.2, 2.6, 0.7), -6, 0.00004, 0.8)


def mecanique(h, numero, vitesse_, duree=0.42):
    """Vrai bruit de culasse : un des chocs d'une prise de rechargement, avec un peu d'acier autour."""
    chocs = morceaux(haut(prise("fusee/reload.wav"), 150), 0.12, 0.02)
    x = egaliser(vitesse(chocs[numero % len(chocs)], vitesse_), duree)
    return x / (np.abs(x).max() + 1e-9)


def recette_mecanique(numero, vitesse_, taille, cible, frotte=0.0, duree=0.42):
    def recette(h, _):
        x = mecanique(h, numero, vitesse_, duree)
        poser(x, acier(h, taille, 0.7), 0.002, 0.30)
        if frotte:
            x[:n(0.16)] += frottement(h, 0.16, 1400, 5200)[:n(0.16)] * frotte
        return finir(bas(x, 9000), cible, 0.0005, 0.06)
    return recette


def a_vide(h, _):
    x = egaliser(vitesse(prise("fusee/no-ammo.wav"), h.uniform(0.85, 1.0)), 0.2)
    return finir(poser(x, acier(h, 0.7, 0.5), 0.001, 0.12), -24, 0.0003, 0.04)


# === Explosions ==================================================================================================

def explosion(h, i):
    duree = 4.6
    t = temps(duree)
    foudre = premier_choc(prise("unistorm/Lightning Strike.wav"))
    onde = (1 - t / 0.007) * np.exp(-1.2 * t / 0.007) * np.minimum(t / 0.0001, 1)
    dechire = egaliser(vitesse(foudre, [0.95, 0.8, 1.1][i]), duree) * np.exp(-t / 0.22)
    boule = bas(blanc(h, duree), [480, 390, 560][i], 2)
    boule = boule / np.abs(boule).max() * np.exp(-t / 0.26) * np.minimum(t / 0.004, 1)
    poussee = sinus([39, 34, 44][i] * (1 + 2.8 * np.exp(-t / 0.035))) * np.exp(-t / 0.42) * np.minimum(t / 0.003, 1)
    x = np.tanh(2.2 * onde + 1.6 * dechire + 2.3 * boule + 1.7 * poussee)
    tonnerre = egaliser(vitesse(premier_choc(prise(f"unistorm/Thunder {[1, 4, 2][i]}.wav")), 1.05), duree)
    x += 0.55 * bas(tonnerre, 1800) / np.abs(tonnerre).max() * np.exp(-t / 1.3) * np.minimum(t / 0.08, 1)
    # Terre et pierres qui retombent : de la grêle.
    grele = haut(tranche(h, prise(f"unistorm/Hail {1 + i % 2}.mp3"), 3.2), 350)
    pluie = grele * courbe(3.2, (0, 0), (0.35, 0.9), (1.0, 1), (2.0, 0.35), (3.2, 0))
    poser(x, pluie / np.abs(pluie).max(), 0.28, 0.30)
    return finir(micro(x, 2.4, 2.0, 0.8), -5, 0.00008, 1.2)


def mortier(h, _):
    t = temps(1.8)
    coup = np.tanh(3 * bande(blanc(h, 1.8), 90, 900) * np.exp(-t / 0.05) + 1.6 * sinus(74 * (1 + np.exp(-t / 0.02))) * np.exp(-t / 0.11))
    loin = egaliser(vitesse(premier_choc(prise("unistorm/Thunder 6.wav")), 1.6), 1.8) * np.exp(-t / 0.5)
    return finir(coup + 0.35 * loin, -13, 0.0005, 0.4)


# === Zombies =====================================================================================================

def bete(h, duree, allure, voyelle, tenue=0.8):
    """Cri de corbeau très ralenti : une vraie gorge, raclée, qu'aucun calcul n'imite. `allure` : courbe de lecture."""
    cris = morceaux(prise("oiseaux/crow1.wav"), 0.2) + morceaux(prise("oiseaux/crow2.wav"), 0.2)
    cri = cris[h.integers(len(cris))]
    long = etirer(h, cri, duree * float(np.mean(allure)) * tenue + 0.12, 0.05)
    x = egaliser(vitesse(np.r_[long, np.zeros(n(0.2))], allure), duree)
    f1, f2 = voyelle
    return bande(x, f1 * 0.7, f1 * 1.4) * 1.5 + bande(x, f2 * 0.8, f2 * 1.25) + 0.35 * bas(x, 5200)


def haleine(h, duree, f=1100):
    """Air qui passe dans une gorge pleine : fusée qui brûle, ralentie."""
    x = vitesse(tranche(h, prise("fusee/flareburning.wav"), duree * 0.55), 0.5)
    x = egaliser(x, duree)
    return (bande(x, f * 0.6, f * 1.7) + 0.4 * bande(x, 2400, 4600)) / (np.std(x) + 1e-9) * 0.3


OUVERT, ROND, FERME = (720, 1180), (460, 860), (330, 760)


def finir_voix(h, x, cible, force=1.4, loin=0.2):
    x = x / (np.abs(x).max() + 1e-9)
    # Cordes vocales abîmées : elles claquent une à une, trente fois par seconde, sans régularité.
    d = len(x) / FE
    battement = np.cumsum(29 * (1 + 0.45 * lent(h, d, 5)[:len(x)])) / FE
    x = x * (0.45 + 0.85 * np.maximum(np.cos(2 * np.pi * battement), 0) ** 0.7)
    e = enveloppe(x, 14)
    glaires = mouille(h, len(x) / FE, 0.6)
    x = x + 0.22 * egaliser(glaires, len(x) / FE) * e / (e.max() + 1e-9)
    x = np.tanh(x * force)
    x = x + 0.5 * bande(x, 90, 220)
    return finir(dans_l_espace(bas(x, 6800), plein_air(h, 0.7, 0.16, 0.06), loin), cible, 0.004, 0.12)


def mouille(h, duree, force=1.0):
    """Bulles et claquements : pluie ralentie, passée dans une bouche."""
    x = vitesse(tranche(h, prise("unistorm/Light Rain.wav"), duree * 0.5 + 0.05), 0.42)
    x = bande(egaliser(x, duree), 350, 2400)
    pics = np.maximum(np.abs(x) - 2.2 * np.std(x), 0) * np.sign(x)
    return pics / (np.abs(pics).max() + 1e-9) * force


def rale(h, i):
    duree = [2.6, 1.9, 3.1, 1.7, 2.7, 2.1, 3.3, 2.3][i]
    base = [0.20, 0.26, 0.17, 0.23, 0.19, 0.29, 0.155, 0.215][i]
    allure = base * courbe(duree, (0, 0.8), (duree * 0.35, 1.12), (duree * 0.7, 0.95), (duree, 0.66)) * (1 + 0.05 * lent(h, duree, 7))
    x = bete(h, duree, allure, [ROND, OUVERT, FERME, ROND][i % 4], 0.95)
    env = courbe(duree, (0, 0), (duree * 0.2, 0.7), (duree * 0.45, 1), (duree * 0.75, 0.55), (duree, 0))
    x = x / np.abs(x).max() * env + 0.30 * haleine(h, duree) * courbe(duree, (0, 0.2), (duree * 0.5, 0.35), (duree * 0.85, 1), (duree, 0))
    return finir_voix(h, x, -19, 1.5, 0.26)


def attaque(h, i):
    duree = [0.95, 1.1, 0.85, 1.25, 1.0][i]
    base = [0.40, 0.34, 0.48, 0.30, 0.44][i]
    allure = base * courbe(duree, (0, 0.7), (duree * 0.22, 1.35), (duree * 0.6, 1.15), (duree, 0.6)) * (1 + 0.07 * lent(h, duree, 16))
    x = bete(h, duree, allure, OUVERT, 1.0)
    x = x / np.abs(x).max() * courbe(duree, (0, 0), (0.06, 0.9), (duree * 0.4, 1), (duree * 0.75, 0.6), (duree, 0))
    return finir_voix(h, x + 0.12 * haleine(h, duree, 1700), -14, 2.6, 0.24)


def mort(h, i):
    duree = [1.6, 2.0, 1.4, 1.8, 2.2][i]
    allure = [0.36, 0.28, 0.41, 0.31, 0.25][i] * courbe(duree, (0, 1.4), (duree * 0.25, 1.05), (duree, 0.42))
    x = bete(h, duree, allure, [OUVERT, ROND][i % 2], 1.0)
    x = x / np.abs(x).max() * courbe(duree, (0, 0), (0.03, 1), (duree * 0.4, 0.62), (duree * 0.85, 0.2), (duree, 0))
    x += 0.35 * haleine(h, duree, 800) * courbe(duree, (0, 0), (duree * 0.4, 0.3), (duree * 0.75, 1), (duree, 0))
    total = np.r_[x, np.zeros(n(0.7))]
    pas_ = vitesse(premier_choc(prise("unistorm/Footstep.ogg")), 0.55)  # le corps tombe
    pas_ = pas_ / np.abs(pas_).max() * np.exp(-np.arange(len(pas_)) / (0.11 * FE))
    poser(total, pas_, duree * 0.74, 0.75)
    poser(total, bas(blanc(h, 0.3), 260) * chute(0.3, 0.06, 0.004), duree * 0.74, 2.2)
    return finir_voix(h, total, -16, 1.8, 0.22)


# === Joueur ======================================================================================================

def pas(h, i):
    x = egaliser(vitesse(premier_choc(prise("unistorm/Footstep.ogg")), [0.92, 1.0, 0.84, 1.08, 0.96, 0.88][i]), 0.55)
    x = x / np.abs(x).max() * courbe(0.55, (0, 0), (0.012, 1), (0.07, 0.45), (0.13, 0.75), (0.24, 0.2), (0.55, 0))  # talon, puis pointe
    poser(x, bas(blanc(h, 0.2), 170) * chute(0.2, 0.022, 0.002), 0, 1.1)
    boue = bande(mouille(h, 0.3), 300, 1900) * courbe(0.3, (0, 0), (0.05, 1), (0.3, 0))
    poser(x, boue, 0.05, 0.35)
    poser(x, frottement(h, 0.22, 900, 3800), 0.02, 0.05)  # cuir et toile
    if i % 2:
        poser(x, acier(h, 0.5, 0.5), 0.09, 0.02)  # gamelle, boucle
    return finir(x, -25, 0.001, 0.1)


def impact_chair(h, i):
    x = bas(blanc(h, 0.4), 900) * chute(0.4, 0.018, 0.0004) * 1.6
    claque = egaliser(vitesse(premier_choc(prise("unistorm/Footstep.ogg")), [1.5, 1.3, 1.7, 1.4][i]), 0.4)
    x += claque / np.abs(claque).max() * np.exp(-temps(0.4) / 0.05)
    poser(x, mouille(h, 0.3), 0.012, 0.8)
    return finir(np.tanh(1.6 * x), -15, 0.0002, 0.08)


# === Nappes et musique ===========================================================================================

def en_boucle(x, fondu):
    """Recolle la fin sur le début, sans couture."""
    f = n(fondu)
    montee = np.sin(np.linspace(0, np.pi / 2, f))
    y = x[..., :-f].copy()
    y[..., :f] = y[..., :f] * montee + x[..., -f:] * np.cos(np.linspace(0, np.pi / 2, f))
    return y


def prolonger(h, nom, duree, fondu=3.0):
    """Prise en stéréo, répétée avec des fondus jusqu'à la durée voulue."""
    x = prise(nom, True)
    y = np.zeros((2, n(duree)))
    f = n(fondu)
    debut = 0
    while debut < y.shape[1]:
        m = x.copy()
        rampe = np.sin(np.linspace(0, np.pi / 2, f))
        m[:, :f] *= rampe if debut else 1
        m[:, -f:] *= rampe[::-1]
        fin = min(debut + m.shape[1], y.shape[1])
        y[:, debut:fin] += m[:, :fin - debut]
        debut += m.shape[1] - f
    return y


def pistes(f, x):
    return np.array([f(x[0]), f(x[1])])


def harpe(h, duree, notes, largeur=0.004, source="unistorm/Winter Wind.wav"):
    """Le vent fait chanter des cordes : il passe dans des filtres très étroits, un par note (fréquence, force)."""
    x = prolonger(h, source, duree)
    x = np.array([haut(c, 60) for c in x])
    spectre = np.fft.rfft(x)
    f = np.fft.rfftfreq(x.shape[1], 1 / FE)
    forme = np.zeros((2, len(f)))
    for note, force in notes:
        for k, part in ((1, 1.0), (2, 0.35), (3, 0.16)):
            for c in range(2):
                centre = note * k * (1 + h.normal(0, 0.0018))
                forme[c] += force * part * np.exp(-0.5 * ((f - centre) / (centre * largeur)) ** 2) * np.sqrt(centre)
    y = np.fft.irfft(spectre * forme, x.shape[1])
    return y / (np.abs(y).max() + 1e-9)


def ambiance(h, _):
    duree = 66.0
    vent = pistes(lambda c: bas(c, 3400), prolonger(h, "unistorm/Stormy Wind 1.wav", duree))
    froid = prolonger(h, "unistorm/Winter Wind.wav", duree)
    x = 0.55 * vent / np.std(vent) + 0.42 * froid / np.std(froid)
    # La mer, en contrebas : de la pluie très grave qui enfle et se retire.
    mer = pistes(lambda c: bas(haut(c, 70), 520), prolonger(h, "unistorm/Heavy Rain 3.wav", duree))
    houle = 0.35 + 0.65 * np.maximum(np.sin(2 * np.pi * temps(duree) / 9.6), 0) ** 1.6
    x += 0.55 * mer / np.std(mer) * houle
    for instant, numero, force in [(4, 1, 1.0), (13, 3, 0.7), (21.5, 2, 0.9), (36, 5, 0.8), (38.5, 6, 0.6), (49, 1, 0.9), (57, 4, 0.7)]:
        loin = bas(prise(f"unistorm/Thunder {numero}.wav"), 260, 2)  # canon à l'autre bout de la presqu'île
        cote = h.uniform(0.3, 0.7)
        for c in range(2):
            poser(x[c], loin / np.abs(loin).max(), instant + 0.012 * c, 4.2 * force * (cote if c else 1 - cote))
    espace = plein_air(h, 3.5, 1.1, 0.3)
    for instant, base in [(17, 0.27), (44, 0.23), (30, 0.36)]:  # quelque chose gémit, très loin
        voix = bete(h, 3.0, base * courbe(3.0, (0, 0.8), (1.0, 1.1), (3.0, 0.7)), ROND) * courbe(3.0, (0, 0), (1.0, 1), (3.0, 0))
        voix = bas(convoluer(voix / np.abs(voix).max(), espace), 1100)
        cote = h.uniform(0.2, 0.8)
        for c in range(2):
            poser(x[c], voix / np.abs(voix).max(), instant, 0.75 * (cote if c else 1 - cote))
    x = en_boucle(x, 4.0)
    x *= 10 ** (-27 / 20) / np.sqrt((x ** 2).mean())
    return np.tanh(x * 1.05)


def musique_nappe(h, _):
    """Grave et vide. Ré et mi bémol frottent l'un contre l'autre."""
    duree = 64.0
    x = harpe(h, duree, [(36.7, 1.0), (38.9, 0.55), (73.4, 0.8), (77.8, 0.35), (110.0, 0.35)], 0.010)
    y = harpe(h, duree, [(146.8, 0.5), (155.6, 0.45), (207.6, 0.3)], 0.006, "unistorm/Stormy Wind 1.wav")
    lente = 0.55 + 0.45 * np.sin(2 * np.pi * temps(duree) / 32)
    x = x + 0.35 * y * lente
    x = en_boucle(x, 6.0)
    return x * 10 ** (-24 / 20) / np.sqrt((x ** 2).mean())


def musique_tension(h, _):
    """Archets serrés, dans l'aigu : le vent sur des cordes à un demi-ton d'écart."""
    duree = 64.0
    x = harpe(h, duree, [(587.3, 0.5), (622.3, 0.55), (659.3, 0.4), (932.3, 0.35), (987.8, 0.35), (1318.5, 0.18)], 0.0035, "unistorm/Stormy Wind 2.wav")
    tremble = 1 + 0.35 * np.sin(2 * np.pi * 7.3 * temps(duree) + 3 * lent(h, duree, 0.7))
    x = x * tremble * (0.45 + 0.55 * np.abs(np.sin(np.pi * temps(duree) / 21.3)))
    x = en_boucle(x, 6.0)
    return x * 10 ** (-25 / 20) / np.sqrt((x ** 2).mean())


def musique_traque(h, _):
    """Battement très grave, comme un cœur, et des tôles qui gémissent."""
    pas_ = 1.0
    duree = 48 * pas_ + 4
    x = np.zeros((2, n(duree)))
    tonnerre = vitesse(premier_choc(prise("unistorm/Thunder 5.wav")), 0.8)[:n(1.4)]
    tonnerre = bas(tonnerre / np.abs(tonnerre).max(), 190) * chute(1.4, 0.35, 0.004)[:len(tonnerre)]
    for k in range(48):
        for ecart, force in ((0.0, 1.0), (0.30, 0.55)):
            t = temps(0.9)
            coup = sinus(41 * (1 + 0.9 * np.exp(-t / 0.03))) * np.exp(-t / 0.16) * np.minimum(t / 0.004, 1)
            f = force * (1.0 if k % 4 == 0 else 0.72)
            for c in range(2):
                poser(x[c], coup, k * pas_ + ecart, f)
                poser(x[c], tonnerre, k * pas_ + ecart, 0.35 * f)
    for instant in (6, 15, 22, 31, 41):
        plainte = harpe(h, 5.0, [(h.uniform(180, 330), 1.0), (h.uniform(340, 520), 0.6)], 0.012, "unistorm/Gust 3.wav")
        plainte *= courbe(5.0, (0, 0), (2.2, 1), (5.0, 0))
        for c in range(2):
            poser(x[c], plainte[c], instant, 0.30)
    x = en_boucle(x[:, :n(48 * pas_ + 3)], 3.0)
    return x * 10 ** (-23 / 20) / np.sqrt((x ** 2).mean())


def accent(h, duree, notes, cri, cible):
    """Un tonnerre à l'envers qui monte, un choc très grave, puis des cordes qui frottent."""
    montee = vitesse(premier_choc(prise("unistorm/Thunder 2.wav")), 1.5)[:n(1.5)][::-1]
    x = np.zeros((2, n(duree)))
    t = temps(3.5)
    choc_ = sinus(33 * (1 + 1.6 * np.exp(-t / 0.05))) * np.exp(-t / 0.9) * np.minimum(t / 0.003, 1)
    foudre = bas(vitesse(premier_choc(prise("unistorm/Lightning Strike.wav")), 0.6), 900)
    cordes = harpe(h, duree - 1.4, notes, 0.005, "unistorm/Stormy Wind 1.wav") * courbe(duree - 1.4, (0, 0), (0.25, 1), (duree * 0.4, 0.6), (duree - 1.4, 0))
    espace = plein_air(h, 3.0, 1.0, 0.3)
    for c in range(2):
        poser(x[c], montee / np.abs(montee).max() * np.linspace(0, 1, len(montee)) ** 2.5, 0, 0.55)
        poser(x[c], choc_, 1.45, 1.1)
        poser(x[c], foudre / np.abs(foudre).max(), 1.45, 0.55)
        poser(x[c], cordes[c], 1.4, 0.42)
        if cri:
            voix = bete(h, 2.6, cri * courbe(2.6, (0, 0.8), (0.6, 1.2), (2.6, 0.6)), OUVERT) * courbe(2.6, (0, 0), (0.4, 1), (2.6, 0))
            voix = bas(convoluer(voix / np.abs(voix).max(), espace), 1700)
            poser(x[c], voix / np.abs(voix).max(), 2.3 + 0.02 * c, 0.24)
    return finir(x, cible, 0.01, 1.2)


def boucle(nom, duree, cible, filtre=(60, 12000), vitesse_=1.0):
    def recette(h, _):
        x = prolonger(h, nom, duree + 3)
        x = np.array([bas(haut(vitesse(c, vitesse_), filtre[0]), filtre[1]) for c in x])
        x = en_boucle(x, 2.5)
        x = x * 10 ** (cible / 20) / np.sqrt((x ** 2).mean())
        return np.tanh(x * 1.2) / 1.2 * 0.95
    return recette


def canon(h, i):
    """Départ d'une grosse pièce à des kilomètres : l'air a mangé tout l'aigu, il reste le roulement."""
    x = np.zeros(n(6.5))
    for k in range([1, 2, 1, 3][i]):
        loin = bas(vitesse(premier_choc(prise(f"unistorm/Thunder {[1, 3, 2, 5][i]}.wav")), h.uniform(0.75, 1.0)), 420, 2)[:n(5.5)]
        loin = loin / np.abs(loin).max() * np.exp(-np.arange(len(loin)) / (1.5 * FE)) * np.minimum(np.arange(len(loin)) / (0.05 * FE), 1)
        poser(x, loin, 0.02 + k * h.uniform(0.28, 0.5), h.uniform(0.6, 1.0))
        poser(x, sinus(37 * (1 + 0.5 * np.exp(-temps(1.2) / 0.08))) * np.exp(-temps(1.2) / 0.30) * np.minimum(temps(1.2) / 0.03, 1), 0.02 + k * 0.4, 0.8)
    return finir(x, -17, 0.01, 1.5)


RECETTES = {
    "Armes/BrowningTir": (browning_tir, 1), "Armes/MauserTir": (mauser_tir, 1),
    "Armes/BrowningVide": (a_vide, 1), "Armes/MauserVide": (a_vide, 1),
    "Armes/BrowningEjection": (recette_mecanique(0, 1.15, 0.8, -21, 0.25), 1),
    "Armes/BrowningInsertion": (recette_mecanique(1, 1.05, 0.9, -19), 1),
    "Armes/BrowningOuverture": (recette_mecanique(2, 1.1, 1.0, -19, 0.3), 1),
    "Armes/BrowningFermeture": (recette_mecanique(3, 1.0, 1.0, -17), 1),
    "Armes/MauserOuverture": (recette_mecanique(1, 0.86, 1.3, -18, 0.4), 1),
    "Armes/MauserFermeture": (recette_mecanique(2, 0.82, 1.4, -17, 0.35), 1),
    "Armes/MauserInsertion": (recette_mecanique(0, 0.92, 1.1, -19, 0.35, 0.6), 1),
    "Explosifs/Explosion": (explosion, 3), "Explosifs/Mortier": (mortier, 1),
    "Zombies/Rale": (rale, 8), "Zombies/Attaque": (attaque, 5), "Zombies/Mort": (mort, 5),
    "Joueur/Pas": (pas, 6), "Combat/ImpactChair": (impact_chair, 4),
    "Map/Ambiance": (ambiance, 1),
    "Map/Canon": (canon, 4),
    "Map/Feu": (boucle("unistorm/Fire.mp3", 16, -26, (90, 11000)), 1),
    "Map/Pluie": (boucle("unistorm/Heavy Rain 1.wav", 30, -29, (120, 10000)), 1),
    "Musique/Nappe": (musique_nappe, 1), "Musique/Tension": (musique_tension, 1), "Musique/Traque": (musique_traque, 1),
    "Rounds/DebutRound": (lambda h, _: accent(h, 7.5, [(73.4, 1), (77.8, 0.8), (110, 0.5), (155.6, 0.4)], 0.44, -15), 1),
    "Rounds/FinRound": (lambda h, _: accent(h, 6.5, [(73.4, 0.8), (87.3, 0.6), (110, 0.6)], 0, -20), 1),
    "Rounds/FinPartie": (lambda h, _: accent(h, 10.0, [(65.4, 1), (69.3, 0.8), (98.0, 0.6), (138.6, 0.5)], 0.30, -15), 1),
}


def installer(sons):
    """Remplace les recettes calculées par celles-ci. Sans effet si les enregistrements ne sont pas là."""
    if not os.path.isfile(os.path.join(PRISES, "unistorm", "Lightning Strike.wav")):
        return False
    for nom, (recette, variantes) in RECETTES.items():
        for i in range(variantes):
            sons[f"{nom}{i + 1}" if variantes > 1 else nom] = (recette, i)
    return True
