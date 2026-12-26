using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Transforme un rayon en pointeur sur un panneau plat, affiché par un quad de Unity (1 x 1, centré).</summary>
    public sealed class PointeurPanneau
    {
        /// <summary>L'appui commence à 0,6 et finit à 0,4 : une gâchette qui tremble ne clique qu'une fois.</summary>
        const float k_Appui = 0.6f;
        const float k_Relache = 0.4f;

        static readonly Vector2 s_Dehors = new(-1000f, -1000f);

        readonly VisualElement m_Racine;
        readonly Transform m_Quad;
        readonly VisualElement m_Rond = new() { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
        readonly Donnees m_Donnees = new();
        Vector2 m_Position = s_Dehors;
        bool m_Tire;
        bool m_Appuye;

        public PointeurPanneau(VisualElement racine, Transform quad)
        {
            m_Racine = racine;
            m_Quad = quad;
            m_Rond.AddToClassList("pointeur");
            m_Rond.AddToClassList("cache");
            racine.Add(m_Rond);
        }

        /// <summary>Distance du panneau le long du rayon. Faux si le rayon passe à côté ou arrive par derrière.</summary>
        public bool Toucher(Ray rayon, out float distance, out Vector2 place)
        {
            place = default;
            var devant = Vector3.Dot(rayon.direction, m_Quad.forward) > 0f
                         & new Plane(m_Quad.forward, m_Quad.position).Raycast(rayon, out distance);
            if (!devant)
                return false;
            var point = m_Quad.InverseTransformPoint(rayon.GetPoint(distance));
            var taille = m_Racine.panel.visualTree.layout.size;
            place = new Vector2((point.x + 0.5f) * taille.x, (0.5f - point.y) * taille.y);
            return Mathf.Abs(point.x) <= 0.5f && Mathf.Abs(point.y) <= 0.5f;
        }

        /// <summary>Une fois par image, avec la main qui commande.</summary>
        public void Viser(Ray rayon, float gachette)
        {
            var dedans = Toucher(rayon, out _, out var place);
            // Un glissement commencé sur le panneau continue quand la main en sort.
            Deplacer(dedans || m_Appuye ? place : s_Dehors);
            m_Rond.EnableInClassList("cache", !dedans);
            m_Rond.style.translate = new Translate(place.x, place.y);

            var tire = gachette > (m_Tire ? k_Relache : k_Appui);
            if (tire && !m_Tire && dedans)
            {
                m_Appuye = true;
                using var e = PointerDownEvent.GetPooled(m_Donnees.Regler(0, 1, 1));
                Envoyer(e);
            }
            else if (!tire && m_Appuye)
            {
                m_Appuye = false;
                using var e = PointerUpEvent.GetPooled(m_Donnees.Regler(0, 0, 1));
                Envoyer(e);
            }
            m_Tire = tire;
        }

        /// <summary>Annule l'appui et le survol : avant de changer de main ou de cacher le panneau.</summary>
        public void Quitter()
        {
            if (m_Appuye)
            {
                using var e = PointerCancelEvent.GetPooled(m_Donnees.Regler(0, 0, 0));
                Envoyer(e);
            }
            m_Appuye = m_Tire = false;
            Deplacer(s_Dehors);
            m_Rond.AddToClassList("cache");
        }

        void Deplacer(Vector2 position)
        {
            m_Donnees.position = position;
            m_Donnees.deltaPosition = position - m_Position;
            m_Position = position;
            using var e = PointerMoveEvent.GetPooled(m_Donnees.Regler(-1, m_Appuye ? 1 : 0, 0));
            Envoyer(e); // sans cible : le panneau trouve seul l'élément visé
        }

        /// <summary>Le document des menus peut disparaître avant le panneau, quand la scène se ferme.</summary>
        void Envoyer(EventBase e) => m_Racine.panel?.visualTree.SendEvent(e);

        sealed class Donnees : IPointerEvent
        {
            public Donnees Regler(int bouton, int boutons, int clics)
            {
                (button, pressedButtons, clickCount) = (bouton, boutons, clics);
                return this;
            }

            public int pointerId => PointerId.trackedPointerIdBase;
            public string pointerType => UnityEngine.UIElements.PointerType.tracked;
            public bool isPrimary => true; // sinon ni défilement ni évènements de souris
            public int button { get; private set; }
            public int pressedButtons { get; private set; }
            public int clickCount { get; private set; }
            public Vector3 position { get; set; }
            public Vector3 localPosition => position;
            public Vector3 deltaPosition { get; set; }
            public float deltaTime => Time.unscaledDeltaTime;
            public float pressure => pressedButtons;
            public float tangentialPressure => 0f;
            public float altitudeAngle => 0f;
            public float azimuthAngle => 0f;
            public float twist => 0f;
            public Vector2 tilt => default;
            public PenStatus penStatus => default;
            public Vector2 radius => default;
            public Vector2 radiusVariance => default;
            public EventModifiers modifiers => default;
            public bool shiftKey => false;
            public bool ctrlKey => false;
            public bool commandKey => false;
            public bool altKey => false;
            public bool actionKey => false;
        }
    }
}
