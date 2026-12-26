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
        [Tooltip("Pièces qui reculent avec le verrou sans tourner avec son levier : noix, sûreté, extracteur. Facultatif.")]
        public Transform culasseSansRotation;

        [Header("Cartouches visibles, facultatif")]
        [Tooltip("Cartouche tenue par la culasse : elle sort de la chambre avec elle.")]
        public GameObject cartouche;
        [Tooltip("Étui tiré, à la même place. Sert aussi de modèle à la douille éjectée.")]
        public MeshRenderer douille;
        [Tooltip("Cartouches du magasin ou du chargeur en place, visibles culasse ouverte.")]
        public GameObject cartouchesMagasin;

        Vector3 m_CulasseFermee;
        Vector3 m_SansRotationFermee;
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
                if (culasseSansRotation != null)
                    m_SansRotationFermee = culasseSansRotation.localPosition;
                m_Memorise = true;
            }

            Ouverture = Mathf.Clamp01(ouverture);
            var part = relevageLevier == 0f ? 0f : 0.25f;
            var levier = part == 0f ? 0f : Mathf.Clamp01(Ouverture / part);
            var recul = Mathf.Clamp01((Ouverture - part) / (1f - part));
            culasse.SetLocalPositionAndRotation(m_CulasseFermee + courseCulasse * recul,
                m_RotationFermee * Quaternion.Euler(0f, 0f, relevageLevier * levier));
            if (culasseSansRotation != null)
                culasseSansRotation.localPosition = m_SansRotationFermee + courseCulasse * recul;
        }

        public void MontrerChargeur(bool visible)
        {
            if (chargeur != null)
                chargeur.gameObject.SetActive(visible);
        }

        /// <summary>Encombrement de ce qui est visible, dans le repère de l'arme. La poignée n'est jamais au milieu.</summary>
        public Bounds Bornes()
        {
            var bornes = new Bounds();
            var vide = true;
            foreach (var filtre in GetComponentsInChildren<MeshFilter>(true))
            {
                if (!Visible(filtre.transform))
                    continue;
                var maillage = filtre.sharedMesh.bounds;
                for (var coin = 0; coin < 8; coin++)
                {
                    var signe = new Vector3((coin & 1) * 2 - 1, (coin & 2) - 1, (coin >> 2) * 2 - 1);
                    var point = transform.InverseTransformPoint(
                        filtre.transform.TransformPoint(maillage.center + Vector3.Scale(maillage.extents, signe)));
                    if (vide)
                        bornes = new Bounds(point, Vector3.zero);
                    vide = false;
                    bornes.Encapsulate(point);
                }
            }
            return bornes;
        }

        /// <summary>Vrai si rien n'est caché entre cette pièce et la racine. La racine, elle, peut encore être éteinte.</summary>
        bool Visible(Transform piece)
        {
            for (; piece != transform; piece = piece.parent)
            {
                if (!piece.gameObject.activeSelf)
                    return false;
            }
            return true;
        }

        /// <summary>Accorde les cartouches visibles avec les munitions. À appeler après chaque geste.</summary>
        public void MontrerCartouches(in EtatArme etat)
        {
            if (cartouche != null)
                cartouche.SetActive(etat.Chambre == Chambre.Cartouche);
            if (douille != null)
                douille.gameObject.SetActive(etat.Chambre == Chambre.Douille);
            if (cartouchesMagasin != null)
                cartouchesMagasin.SetActive(etat.Magasin > 0);
        }
    }
}
