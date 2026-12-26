using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>Pièce du catalogue où accrocher une arme à acheter.</summary>
    public sealed class SupportArme : MonoBehaviour
    {
        [Tooltip("Milieu de l'arme accrochée : +Z vers la bouche du canon, +Y vers le haut.")]
        [SerializeField] Transform m_Ancre;

        public Transform Ancre => m_Ancre;
    }
}
