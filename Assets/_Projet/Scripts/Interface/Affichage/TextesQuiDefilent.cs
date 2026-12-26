using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Petits textes qui apparaissent, montent et s'effacent : points gagnés, nouvelles des autres joueurs.
    /// Les étiquettes sont créées une fois et réutilisées.
    /// </summary>
    public sealed class TextesQuiDefilent
    {
        /// <summary>Hauteur d'une ligne, en pixels : deux textes arrivés ensemble ne se couvrent pas.</summary>
        const float k_Ligne = 34f;

        readonly Label[] m_Etiquettes;
        readonly float[] m_Restes;
        readonly float m_Duree;
        readonly float m_Montee;
        int m_Suivante;

        /// <param name="montee">Pixels parcourus pendant la durée. Zéro : les textes s'empilent sans bouger.</param>
        public TextesQuiDefilent(VisualElement parent, string classe, int nombre, float duree, float montee)
        {
            m_Duree = duree;
            m_Montee = montee;
            m_Etiquettes = new Label[nombre];
            m_Restes = new float[nombre];
            for (var i = 0; i < nombre; i++)
            {
                m_Etiquettes[i] = new Label { pickingMode = PickingMode.Ignore, enableRichText = false, usageHints = UsageHints.DynamicTransform };
                m_Etiquettes[i].AddToClassList(classe);
                m_Etiquettes[i].AddToClassList("cache");
                parent.Add(m_Etiquettes[i]);
            }
        }

        public Label Ajouter(string texte)
        {
            var etiquette = m_Etiquettes[m_Suivante];
            m_Restes[m_Suivante] = m_Duree;
            m_Suivante = (m_Suivante + 1) % m_Etiquettes.Length;
            etiquette.text = texte;
            etiquette.RemoveFromClassList("cache");
            etiquette.BringToFront(); // le plus récent en dernier
            return etiquette;
        }

        public void Avancer(float dt)
        {
            var plancher = 0f;
            for (var rang = 1; rang <= m_Etiquettes.Length; rang++)
            {
                var i = (m_Suivante - rang + m_Etiquettes.Length) % m_Etiquettes.Length; // du plus récent au plus ancien
                if (m_Restes[i] <= 0f)
                    continue;
                m_Restes[i] -= dt;
                var part = 1f - Mathf.Clamp01(m_Restes[i] / m_Duree);
                m_Etiquettes[i].style.opacity = Mathf.Clamp01((1f - part) * 3f);
                if (m_Montee > 0f)
                {
                    var hauteur = Mathf.Max(plancher, m_Montee * Mathf.Sqrt(part));
                    plancher = hauteur + k_Ligne;
                    m_Etiquettes[i].style.translate = new Translate(0f, -hauteur);
                }
                if (m_Restes[i] <= 0f)
                    m_Etiquettes[i].AddToClassList("cache");
            }
        }

        public void Vider()
        {
            for (var i = 0; i < m_Etiquettes.Length; i++)
            {
                m_Restes[i] = 0f;
                m_Etiquettes[i].AddToClassList("cache");
            }
        }
    }
}
