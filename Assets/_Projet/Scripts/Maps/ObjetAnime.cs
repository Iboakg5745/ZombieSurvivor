using System;
using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Machine ou objet utilisable du catalogue : où tendre la main, et ce qui bouge ou s'allume quand il change d'état.
    /// Il ne connaît aucune règle : celui qui affiche la partie lui dit quoi montrer.
    /// </summary>
    public sealed class ObjetAnime : MonoBehaviour
    {
        [Tooltip("Point à viser, et place de ce que l'objet présente : arme de la caisse, équipement de l'établi.")]
        [SerializeField] Transform m_Ancre;

        [Tooltip("Pièce qui bouge : couvercle, levier, tube.")]
        [SerializeField] Transform m_Mobile;
        [SerializeField] Vector3 m_Angles;
        [SerializeField] Vector3 m_Course;
        [SerializeField] float m_Duree = 0.4f;

        [Tooltip("Éléments montrés un par un : planches d'une barricade.")]
        [SerializeField] Transform[] m_Elements = Array.Empty<Transform>();

        [Tooltip("Visible seulement quand l'objet est présent : caisse, marchand, composant.")]
        [SerializeField] GameObject m_Present;

        [Tooltip("Visible seulement quand l'objet est allumé.")]
        [SerializeField] GameObject m_Lueur;
        [ColorUsage(false, true)]
        [SerializeField] Color m_Teinte = Color.white;

        static readonly int k_Couleur = Shader.PropertyToID("_BaseColor");

        Vector3 m_Repos;
        Quaternion m_RotationRepos;
        float m_Part;
        float m_Voulue;

        public Transform Ancre => m_Ancre;

        void Awake()
        {
            enabled = false; // Update ne sert que pendant un mouvement
            if (m_Teinte != Color.white)
                Teinter(m_Teinte);
            if (m_Mobile == null)
                return;
            m_Repos = m_Mobile.localPosition;
            m_RotationRepos = m_Mobile.localRotation;
        }

        /// <summary>Amène la pièce mobile au bout de sa course, ou la ramène au repos.</summary>
        /// <param name="aussitot">Sans mouvement : l'objet était déjà ainsi quand on l'a découvert.</param>
        public void Bouger(bool auBout, bool aussitot = false)
        {
            if (m_Mobile == null)
                return;
            m_Voulue = auBout ? 1f : 0f;
            if (aussitot)
                m_Part = m_Voulue;
            Placer();
            enabled = !Mathf.Approximately(m_Part, m_Voulue);
        }

        public void Montrer(bool present)
        {
            if (m_Present != null && m_Present.activeSelf != present)
                m_Present.SetActive(present);
        }

        public void Allumer(bool allume)
        {
            if (m_Lueur != null && m_Lueur.activeSelf != allume)
                m_Lueur.SetActive(allume);
        }

        /// <summary>Couleur de ce qui brille : un atout par couleur.</summary>
        public void Teinter(Color teinte)
        {
            if (m_Lueur == null || !m_Lueur.TryGetComponent<MeshRenderer>(out var rendu))
                return;
            var valeurs = new MaterialPropertyBlock();
            valeurs.SetColor(k_Couleur, teinte);
            rendu.SetPropertyBlock(valeurs);
        }

        /// <summary>Montre les premiers éléments et cache les autres.</summary>
        public void Montrer(int elements)
        {
            for (var i = 0; i < m_Elements.Length; i++)
                m_Elements[i].gameObject.SetActive(i < elements);
        }

        /// <summary>Place d'un élément dans le monde, pour un effet à cet endroit.</summary>
        public Vector3 Element(int numero) =>
            numero >= 0 && numero < m_Elements.Length ? m_Elements[numero].position : m_Ancre.position;

        void Update()
        {
            m_Part = Mathf.MoveTowards(m_Part, m_Voulue, Time.deltaTime / Mathf.Max(m_Duree, 0.01f));
            Placer();
            enabled = !Mathf.Approximately(m_Part, m_Voulue);
        }

        void Placer()
        {
            var part = Mathf.SmoothStep(0f, 1f, m_Part);
            m_Mobile.localPosition = m_Repos + m_Course * part;
            m_Mobile.localRotation = m_RotationRepos * Quaternion.Euler(m_Angles * part);
        }
    }
}
