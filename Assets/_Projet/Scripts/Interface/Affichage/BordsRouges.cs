using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Bords de l'écran qui rougissent quand la vie baisse. Dessiné une fois : seule l'opacité change ensuite.</summary>
    public sealed class BordsRouges : VisualElement
    {
        const int k_Cotes = 48;
        const int k_Anneaux = 6;
        const float k_Opacite = 0.62f;
        static readonly Color s_Rouge = new(0.5f, 0.02f, 0.01f);

        float m_Force = -1f;

        public BordsRouges()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("plein");
            generateVisualContent += Dessiner;
        }

        /// <param name="force">De 0, invisible, à 1.</param>
        public void Regler(float force)
        {
            if (Mathf.Abs(force - m_Force) < 0.005f)
                return;
            m_Force = force;
            style.opacity = force;
        }

        void Dessiner(MeshGenerationContext contexte)
        {
            var zone = contentRect;
            const int parCote = k_Anneaux + 1;
            var maillage = contexte.Allocate(k_Cotes * parCote, k_Cotes * k_Anneaux * 6);
            for (var i = 0; i < k_Cotes; i++)
            {
                var angle = i * Mathf.PI * 2f / k_Cotes;
                var sens = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // Du bord de l'écran vers une ellipse transparente. L'opacité tombe vite : le centre reste net.
                var bord = sens / Mathf.Max(Mathf.Abs(sens.x), Mathf.Abs(sens.y));
                for (var anneau = 0; anneau <= k_Anneaux; anneau++)
                {
                    var part = anneau / (float)k_Anneaux;
                    var couleur = s_Rouge;
                    couleur.a = k_Opacite * (1f - part) * (1f - part);
                    Point(maillage, zone, Vector2.Lerp(bord, sens * 0.7f, part), couleur);
                }
            }
            for (var i = 0; i < k_Cotes; i++)
            {
                for (var anneau = 0; anneau < k_Anneaux; anneau++)
                {
                    var a = (ushort)(i * parCote + anneau);
                    var b = (ushort)((i + 1) % k_Cotes * parCote + anneau);
                    maillage.SetNextIndex(a);
                    maillage.SetNextIndex(b);
                    maillage.SetNextIndex((ushort)(a + 1));
                    maillage.SetNextIndex((ushort)(a + 1));
                    maillage.SetNextIndex(b);
                    maillage.SetNextIndex((ushort)(b + 1));
                }
            }
        }

        static void Point(MeshWriteData maillage, Rect zone, Vector2 place, Color couleur) => maillage.SetNextVertex(new Vertex
        {
            position = new Vector3(zone.center.x + place.x * zone.width * 0.5f, zone.center.y + place.y * zone.height * 0.5f, Vertex.nearZ),
            tint = couleur
        });
    }
}
