using System;
using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>Élément que les maps peuvent poser.</summary>
    [Serializable]
    public sealed class PieceCatalogue
    {
        [Tooltip("Identifiant stable, écrit dans les maps. Ne jamais le changer ni le réutiliser.")]
        public string id;
        public string nom;

        [Tooltip("Origine au centre de la base, collisions simples sur la couche Map.")]
        public GameObject prefab;

        [Tooltip("Les ennemis marchent dessus : sol, rampe. Le reste est un obstacle.")]
        public bool praticable;

        [Tooltip("Compté par le générateur. Une map a un budget de triangles, voir ValidateurMap.")]
        [Min(0)] public int triangles;
    }

    /// <summary>
    /// Tout le décor disponible pour construire une map. Le même catalogue est livré à tous les joueurs :
    /// un fichier de map ne contient que des identifiants et des positions.
    /// </summary>
    [CreateAssetMenu(menuName = "Projet/Catalogue des pièces", fileName = "CataloguePieces")]
    public sealed class CataloguePieces : ScriptableObject
    {
        public PieceCatalogue[] pieces = Array.Empty<PieceCatalogue>();

        [Tooltip("Matériaux dont la texture continue d'une pièce à l'autre, comme la terre : elle suit la position dans la map.")]
        public Material[] continus = Array.Empty<Material>();

        [Tooltip("Ciel des maps. Chaque map en règle une copie selon son ambiance.")]
        public Material ciel;

        [Tooltip("Fil tendu entre les deux bouts d'une tyrolienne.")]
        public Material cable;

        /// <summary>Pièce de cet identifiant, ou null.</summary>
        public PieceCatalogue Trouver(string id)
        {
            foreach (var piece in pieces)
            {
                if (piece.id == id)
                    return piece;
            }
            return null;
        }
    }
}
