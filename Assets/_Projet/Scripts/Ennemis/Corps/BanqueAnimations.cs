using System;
using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Animations humaines cuites par le générateur, lues directement. Une pose est disponible aussitôt demandée,
    /// sans attendre la passe d'animation de Unity : les volumes à toucher et l'IK peuvent s'appuyer dessus.
    /// </summary>
    /// <remarks>
    /// Les cycles de marche et de course commencent tous au même moment du pas, pied gauche au plus haut : ils se
    /// mélangent sans se contrarier. Leur avancée est retirée, et sa vitesse notée.
    /// </remarks>
    public sealed class BanqueAnimations : ScriptableObject
    {
        /// <summary>Valeurs par image : quatre par os, trois pour le bassin, deux pour l'appui des pieds.</summary>
        public const int ValeursParImage = PoseHumaine.NombreOs * 4 + 5;

        /// <summary>Pas de quantification du bassin, en mètres.</summary>
        public const float PasBassin = 0.0001f;

        [Serializable]
        public sealed class Clip
        {
            public string nom;
            public bool boucle;
            [Tooltip("En secondes.")] public float duree;
            [Tooltip("Vitesse au sol, à droite puis devant, en m/s à la taille du modèle.")] public Vector2 vitesse;
            public int images;
            [HideInInspector] public short[] valeurs;

            [NonSerialized] internal Quaternion[] rotations;
            [NonSerialized] internal Vector3[] bassins;
            [NonSerialized] internal Vector2[] appuis;
        }

        [SerializeField] Clip[] m_Clips = Array.Empty<Clip>();

        public Clip this[Mouvement mouvement] => m_Clips[(int)mouvement];

        public int Nombre => m_Clips.Length;

        public void Definir(Clip[] clips)
        {
            m_Clips = clips;
            Decompresser();
        }

        void OnEnable() => Decompresser();

        void Decompresser()
        {
            const float k = 1f / short.MaxValue;
            foreach (var clip in m_Clips)
            {
                var os = PoseHumaine.NombreOs;
                clip.rotations = new Quaternion[clip.images * os];
                clip.bassins = new Vector3[clip.images];
                clip.appuis = new Vector2[clip.images];
                for (var i = 0; i < clip.images; i++)
                {
                    var v = clip.valeurs.AsSpan(i * ValeursParImage, ValeursParImage);
                    for (var j = 0; j < os; j++)
                        clip.rotations[i * os + j] = new Quaternion(v[j * 4] * k, v[j * 4 + 1] * k, v[j * 4 + 2] * k, v[j * 4 + 3] * k);
                    var b = os * 4;
                    clip.bassins[i] = new Vector3(v[b], v[b + 1], v[b + 2]) * PasBassin;
                    clip.appuis[i] = new Vector2(v[b + 3] * k, v[b + 4] * k);
                }
            }
        }

        /// <summary>Remplace la pose par celle du mouvement.</summary>
        /// <param name="part">Avancée dans l'animation, de 0 à 1. Les cycles se répètent, les autres s'arrêtent au bout.</param>
        public void Lire(Mouvement mouvement, float part, PoseHumaine pose)
        {
            pose.Vider();
            Ajouter(mouvement, part, 1f, pose);
            pose.Normaliser();
        }

        /// <summary>Ajoute le mouvement à un mélange commencé par <see cref="PoseHumaine.Vider"/>.</summary>
        public void Ajouter(Mouvement mouvement, float part, float poids, PoseHumaine pose)
        {
            var clip = m_Clips[(int)mouvement];
            Images(clip, part, out var a, out var b, out var f);
            var pa = poids * (1f - f);
            var pb = poids * f;
            var os = PoseHumaine.NombreOs;
            for (var i = 0; i < os; i++)
            {
                pose.Ajouter(i, clip.rotations[a * os + i], pa);
                pose.Ajouter(i, clip.rotations[b * os + i], pb);
            }
            pose.AjouterBassin(clip.bassins[a], pa);
            pose.AjouterBassin(clip.bassins[b], pb);
        }

        /// <summary>Part du poids portée par chaque pied, gauche puis droit : 1 quand il est posé et ne doit pas glisser.</summary>
        public Vector2 Appuis(Mouvement mouvement, float part)
        {
            var clip = m_Clips[(int)mouvement];
            Images(clip, part, out var a, out var b, out var f);
            return Vector2.LerpUnclamped(clip.appuis[a], clip.appuis[b], f);
        }

        static void Images(Clip clip, float part, out int a, out int b, out float f)
        {
            if (!(part > -1e6f && part < 1e6f))
                part = 0f; // NaN ou infini venu d'une cible absurde
            float x;
            if (clip.boucle)
            {
                x = (part - Mathf.Floor(part)) * clip.images;
                a = Mathf.Min((int)x, clip.images - 1);
                b = a + 1 == clip.images ? 0 : a + 1;
            }
            else
            {
                x = Mathf.Clamp01(part) * (clip.images - 1);
                a = Mathf.Min((int)x, clip.images - 1);
                b = Mathf.Min(a + 1, clip.images - 1);
            }
            f = x - a;
        }
    }
}
