using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Bords de l'écran qui rougissent quand la vie baisse. Dessiné une fois : seule l'opacité change ensuite.</summary>
    public sealed class BordsRouges : VisualElement
    {
        const int k_Cotes = 48;
        static readonly Color s_Bord = new(0.55f, 0.02f, 0.01f, 0.85f);
        static readonly Color s_Centre = new(0.55f, 0.02f, 0.01f, 0f);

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
            var maillage = contexte.Allocate(k_Cotes * 2, k_Cotes * 6);
            for (var i = 0; i < k_Cotes; i++)
            {
                var angle = i * Mathf.PI * 2f / k_Cotes;
                var sens = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // Du bord de l'écran vers une ellipse transparente.
                var bord = sens / Mathf.Max(Mathf.Abs(sens.x), Mathf.Abs(sens.y));
                Point(maillage, zone, bord, s_Bord);
                Point(maillage, zone, sens * 0.72f, s_Centre);
            }
            for (var i = 0; i < k_Cotes; i++)
            {
                var a = (ushort)(i * 2);
                var b = (ushort)((i + 1) % k_Cotes * 2);
                maillage.SetNextIndex(a);
                maillage.SetNextIndex(b);
                maillage.SetNextIndex((ushort)(a + 1));
                maillage.SetNextIndex((ushort)(a + 1));
                maillage.SetNextIndex(b);
                maillage.SetNextIndex((ushort)(b + 1));
            }
        }

        static void Point(MeshWriteData maillage, Rect zone, Vector2 place, Color couleur) => maillage.SetNextVertex(new Vertex
        {
            position = new Vector3(zone.center.x + place.x * zone.width * 0.5f, zone.center.y + place.y * zone.height * 0.5f, Vertex.nearZ),
            tint = couleur
        });
    }
}
