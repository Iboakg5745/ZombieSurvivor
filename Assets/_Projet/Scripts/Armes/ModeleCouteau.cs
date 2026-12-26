using UnityEngine;

namespace ZombieSurvivor.Armes
{
    /// <summary>Repères d'un modèle de couteau. Racine du prefab : +Z vers la pointe, tranchant vers le bas.</summary>
    public sealed class ModeleCouteau : MonoBehaviour
    {
        [Tooltip("Centre de la paume qui tient le manche : +Z vers l'avant et +Y vers le haut de la main.")]
        public Transform prise;

        [Tooltip("Bout de la lame, +Z dans son prolongement.")]
        public Transform pointe;

        [Tooltip("Début de la lame, contre la garde. Avec la pointe, donne le segment qui touche.")]
        public Transform baseLame;

        /// <summary>Longueur de la lame, en mètres.</summary>
        public float Longueur => Vector3.Distance(baseLame.position, pointe.position);
    }
}
