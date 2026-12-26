using System;
using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Doigts d'une main : quinze phalanges, qui se ferment autour d'un axe mesuré sur le modèle. L'index bouge à part,
    /// et la prise s'arrête autour de la poignée quand la main tient quelque chose.
    /// </summary>
    [Serializable]
    sealed class MainJoueur
    {
        [Tooltip("Pouce, index, majeur, annulaire, auriculaire : trois phalanges chacun, de la main vers le bout.")]
        [SerializeField] Transform[] m_Phalanges = Array.Empty<Transform>();
        [SerializeField] Vector3[] m_Axes = Array.Empty<Vector3>();

        // Angles par phalange, en degrés : main ouverte détendue, poing serré, prise autour d'une poignée.
        static readonly float[] s_Ouverts = { 2f, 4f, 4f, 4f, 8f, 6f, 6f, 11f, 8f, 8f, 13f, 9f, 9f, 13f, 9f };
        static readonly float[] s_Poing = { 20f, 34f, 48f, 66f, 92f, 52f, 72f, 96f, 56f, 74f, 98f, 56f, 74f, 96f, 54f };
        static readonly float[] s_Prise = { 14f, 24f, 30f, 38f, 52f, 26f, 50f, 72f, 42f, 54f, 76f, 44f, 56f, 78f, 44f };

        /// <summary>Index tendu le long de l'arme, hors du pontet.</summary>
        static readonly float[] s_IndexLeve = { 4f, 6f, 4f };

        float m_Index = -1f;
        float m_Autres = -1f;
        bool m_Tient;

        public MainJoueur()
        {
        }

        public MainJoueur(Transform[] phalanges, Vector3[] axes)
        {
            m_Phalanges = phalanges;
            m_Axes = axes;
        }

        public void Oublier() => m_Index = m_Autres = -1f;

        /// <param name="doigts">Fermeture de l'index, puis des autres doigts, de 0 à 1.</param>
        public void Fermer(Vector2 doigts, bool tient, float dt)
        {
            var index = doigts.x >= 0f ? Mathf.Min(doigts.x, 1f) : 0f;
            var autres = doigts.y >= 0f ? Mathf.Min(doigts.y, 1f) : 0f;
            if (m_Index >= 0f)
            {
                var suite = MembreHumain.Suivre(28f, dt);
                index = Rejoindre(m_Index, index, suite);
                autres = Rejoindre(m_Autres, autres, suite);
            }
            // Trente os à écrire : on ne le fait que si quelque chose a bougé.
            if (index == m_Index && autres == m_Autres && tient == m_Tient)
                return;
            m_Index = index;
            m_Autres = autres;
            m_Tient = tient;

            var ferme = tient ? s_Prise : s_Poing;
            for (var i = 0; i < m_Phalanges.Length; i++)
            {
                var estIndex = i is >= 3 and < 6;
                var repos = estIndex && tient ? s_IndexLeve[i - 3] : s_Ouverts[i];
                var angle = Mathf.Lerp(repos, ferme[i], estIndex ? index : autres);
                m_Phalanges[i].localRotation = Quaternion.AngleAxis(angle, m_Axes[i]);
            }
        }

        static float Rejoindre(float x, float but, float part)
        {
            x = Mathf.Lerp(x, but, part);
            return Mathf.Abs(x - but) < 0.003f ? but : x;
        }
    }
}
