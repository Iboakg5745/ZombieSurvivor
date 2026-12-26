using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Repère au dos du poignet, où l'interface affiche une montre : +Z sort du bras, +Y vers le haut du texte.</summary>
    public sealed class PoignetVr
    {
        /// <summary>Depuis la paume : au-dessus du dos de la main, à peine en arrière : plus loin, la manche cacherait la montre.</summary>
        static readonly Vector3 k_Place = new(0.066f, 0.005f, -0.018f);

        public Transform Repere { get; private set; }

        public void Creer(Transform racine)
        {
            Repere = new GameObject("Poignet").transform;
            Repere.SetParent(racine, false);
        }

        public void Placer(MainVr main, in Pose paume)
        {
            var place = k_Place;
            place.x *= main.Cote; // le dos de la main gauche regarde à gauche
            // Comme une vraie montre : on la lit le bras devant soi, paume vers le sol, le petit doigt vers l'avant.
            Repere.SetPositionAndRotation(paume.position + paume.rotation * place,
                paume.rotation * Quaternion.LookRotation(Vector3.right * main.Cote, Vector3.down));
        }
    }
}
