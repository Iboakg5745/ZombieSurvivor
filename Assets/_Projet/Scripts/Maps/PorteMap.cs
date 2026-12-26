using UnityEngine;
using UnityEngine.AI;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Passage fermé jusqu'à son achat. Le volume qui bloque les joueurs, les balles et les ennemis disparaît
    /// tout de suite ; le décor s'enfonce ensuite dans le sol, élément par élément.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PorteMap : MonoBehaviour
    {
        const float k_Decalage = 0.07f;
        const float k_Chute = 0.75f;
        const float k_Bascule = 14f;

        [Tooltip("Éléments du décor, dans l'ordre où ils s'effacent.")]
        [SerializeField] Transform[] m_Elements;

        BoxCollider m_Volume;
        NavMeshObstacle m_Obstacle;
        float m_Temps;

        public bool Ouverte { get; private set; }

        /// <summary>Milieu du passage : point à viser pour l'acheter.</summary>
        public Vector3 Centre => transform.TransformPoint(m_Volume.center);

        void Awake()
        {
            m_Volume = GetComponent<BoxCollider>();
            enabled = false; // Update ne sert que pendant l'ouverture
        }

        /// <summary>Coupe le chemin des ennemis. Serveur seulement : les autres n'ont pas de NavMesh.</summary>
        public void BloquerLesEnnemis()
        {
            m_Obstacle = gameObject.AddComponent<NavMeshObstacle>();
            m_Obstacle.shape = NavMeshObstacleShape.Box;
            m_Obstacle.center = m_Volume.center;
            m_Obstacle.size = m_Volume.size;
            m_Obstacle.carveOnlyStationary = false; // sinon, le passage reste libre pendant une demi-seconde
            m_Obstacle.carving = true;
        }

        public void Ouvrir()
        {
            Ouverte = true;
            m_Volume.enabled = false;
            if (m_Obstacle != null)
                m_Obstacle.enabled = false;
            enabled = true;
        }

        void Update()
        {
            m_Temps += Time.deltaTime;
            var hauteur = m_Volume.size.y + 0.5f;
            for (var i = 0; i < m_Elements.Length; i++)
            {
                var avant = Avancement(m_Temps - Time.deltaTime, i);
                var part = Avancement(m_Temps, i) - avant;
                if (part <= 0f)
                    continue;
                m_Elements[i].position += Vector3.down * (hauteur * part);
                m_Elements[i].Rotate(k_Bascule * part * (i % 2 == 0 ? 1f : -1f), 0f, 0f, Space.Self);
            }

            if (m_Temps >= k_Chute + k_Decalage * m_Elements.Length)
                gameObject.SetActive(false);
        }

        /// <summary>De 0 à 1, en accélérant comme une chute.</summary>
        static float Avancement(float temps, int element)
        {
            var part = Mathf.Clamp01((temps - element * k_Decalage) / k_Chute);
            return part * part;
        }
    }
}
