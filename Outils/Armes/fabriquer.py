"""Fabrique les modèles et textures des armes.

    blender --background --factory-startup --python Outils/Armes/fabriquer.py -- <modèle|tout> [--apercu dossier] [--forme]

--forme : seulement les formes, avec un rendu d'aperçu, sans cuisson ni export.
Les fichiers vont dans Assets/_Projet/Modeles/Armes ; Unity les assemble avec Tools/Projet/Générer les armes.
"""
import importlib
import os
import sys
import time

import bpy

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)

import cuisson  # noqa: E402
import forge  # noqa: E402
import matieres  # noqa: E402

SORTIE = os.path.join(os.path.dirname(os.path.dirname(ICI)), "Assets", "_Projet", "Modeles", "Armes")
MODELES = ("munitions", "browning", "mauser", "couteau")


def fabriquer(nom, options):
    print(f"== {nom}")
    debut = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    module = importlib.import_module(nom)
    modele = module.construire()
    print(f"  total : {sum(forge.triangles(o) for o in modele.pieces.values())} triangles")

    if options["forme"]:
        montrer(nom, module, modele, options["apercu"])
        print(f"  {time.time() - debut:.0f} s")
        return

    os.makedirs(SORTIE, exist_ok=True)
    tout = cuisson.assembler(modele)
    couleur, masque, normale, _ = cuisson.cuire(tout, modele.taille, modele.arrondi, modele.occlusion)
    base = os.path.join(SORTIE, modele.nom)
    cuisson.enregistrer(couleur, f"{base}_Couleur.jpg", qualite=94)
    masque = cuisson.reduire(masque, 2)
    cuisson.enregistrer(masque * [1, 1, 0], f"{base}_Masque.png", alpha=masque[..., 2])
    cuisson.enregistrer(normale, f"{base}_Normale.png")

    pieces = cuisson.separer(modele, tout)
    if hasattr(module, "completer"):
        module.completer(modele, pieces)
    if getattr(module, "TRIANGLES_LOINTAIN", 0):
        pieces["Lointain"] = cuisson.alleger(modele, pieces, module.TRIANGLES_LOINTAIN)
    cuisson.exporter(modele, pieces, f"{base}.fbx")
    cuisson.ecrire_reperes(modele, list(pieces), f"{base}.json")
    print(f"  {time.time() - debut:.0f} s")


def montrer(nom, module, modele, dossier):
    """Rendu des formes avec leurs matières, arme fermée puis ouverte."""
    ajouts = module.garnir_apercu() if hasattr(module, "garnir_apercu") else {}
    for o in list(modele.pieces.values()) + [o for lot in ajouts.values() for o in lot]:
        cuisson.noter_origine(o)
    for i, o in enumerate(modele.pieces.values()):
        forge.deplacer(o, *(c * i for c in getattr(module, "ETALAGE", (0, 0, 0))))
    for m in bpy.data.materials:
        matieres.apercu(m)
    cuisson.photographier(os.path.join(dossier, nom), module.VUES)
    if hasattr(module, "OUVERT"):
        for piece, ouvrir in module.OUVERT.items():
            for o in [modele.pieces[piece]] + ajouts.get(piece, []):
                ouvrir(o)
        cuisson.photographier(os.path.join(dossier, nom + "_ouvert"), module.VUES_OUVERT)


def lancer(arguments):
    options = {"forme": "--forme" in arguments}
    if "--apercu" in arguments:
        options["apercu"] = arguments[arguments.index("--apercu") + 1]
    demandes = [a for a in arguments if a in MODELES] or MODELES
    for nom in demandes:
        fabriquer(nom, options)


if __name__ == "__main__":
    lancer(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
