using UnityEngine;

namespace ZombieSurvivor.Armes
{
    /// <summary>
    /// Repères et pièces mobiles d'un modèle d'arme. Pour changer de modèle, il suffit de replacer ces repères :
    /// aucune règle du jeu ne dépend du dessin de l'arme.
    /// </summary>
    /// <remarks>Racine du prefab : +Z vers la bouche du canon, +Y vers le haut, échelle réelle en mètres.</remarks>
    public sealed class ModeleArme : MonoBehaviour
    {
        [Header("Mains : +Z vers l'avant, +Y vers le haut")]
        [Tooltip("Centre de la paume qui tient la poignée.")]
        public Transform prise;
        [Tooltip("Centre de la paume qui soutient l'avant. Pour un pistolet, contre l'autre main.")]
        public Transform priseAvant;

        [Header("Tir")]
        [Tooltip("Sortie du canon, +Z dans la direction du tir.")]
        public Transform bouche;
        [Tooltip("Place de l'œil pour viser, +Z vers la cible, à travers les organes de visée.")]
        public Transform visee;
        [Tooltip("Sortie des douilles, +X dans la direction d'éjection.")]
        public Transform ejection;
        public Transform detente;

        [Header("Chargeur ou lame-chargeur")]
        [Tooltip("Chargeur en place dans l'arme. Pour un magasin fixe : lame-chargeur posée sur la culasse ouverte, cachée au repos.")]
        public Transform chargeur;
        [Tooltip("Direction de sortie du chargeur, dans le repère de l'arme.")]
        public Vector3 sortieChargeur = Vector3.down;

        [Header("Culasse")]
        [Tooltip("Glissière ou verrou.")]
        public Transform culasse;
        [Tooltip("Déplacement de la culasse grande ouverte, dans le repère de son parent.")]
        public Vector3 courseCulasse = new(0f, 0f, -0.04f);
        [Tooltip("Angle de relevage du levier avant de reculer, en degrés autour de Z. Zéro pour une glissière.")]
        public float relevageLevier;
        [Tooltip("Endroit à saisir en VR pour manœuvrer la culasse.")]
        public Transform priseCulasse;

        Vector3 m_CulasseFermee;
        Quaternion m_RotationFermee;
        bool m_Memorise;

        /// <summary>Position de la culasse : 0 fermée, 1 grande ouverte.</summary>
        public float Ouverture { get; private set; }

        /// <summary>
        /// Place la culasse. Un verrou se relève pendant le premier quart de la course, puis recule.
        /// </summary>
        public void PlacerCulasse(float ouverture)
        {
            if (culasse == null)
                return;
            if (!m_Memorise)
            {
                culasse.GetLocalPositionAndRotation(out m_CulasseFermee, out m_RotationFermee);
                m_Memorise = true;
            }

            Ouverture = Mathf.Clamp01(ouverture);
            var part = relevageLevier == 0f ? 0f : 0.25f;
            var levier = part == 0f ? 0f : Mathf.Clamp01(Ouverture / part);
            var recul = Mathf.Clamp01((Ouverture - part) / (1f - part));
            culasse.SetLocalPositionAndRotation(m_CulasseFermee + courseCulasse * recul,
                m_RotationFermee * Quaternion.Euler(0f, 0f, relevageLevier * levier));
        }

        public void MontrerChargeur(bool visible)
        {
            if (chargeur != null)
                chargeur.gameObject.SetActive(visible);
        }
    }
}
