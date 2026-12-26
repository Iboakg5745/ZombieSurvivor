using UnityEngine;
using UnityEngine.AI;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Marcheur porté par un <see cref="NavMeshAgent"/>, qui suit le chemin et évite les autres. L'orientation
    /// appartient aux règles du jeu : l'agent ne s'occupe que de la position.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class MarcheurNavMesh : MonoBehaviour, IMarcheur
    {
        /// <summary>En deçà, la destination n'a pas vraiment changé : le chemin en cours reste bon.</summary>
        const float k_EcartDestination = 0.2f;

        const float k_AuPlusPres = 2.5f;

        /// <summary>Un ennemi arrêté pour frapper n'est pas poussé par ceux qui arrivent : ils le contournent.</summary>
        const int k_PrioriteArret = 10;

        MapChargee m_Map;
        NavMeshAgent m_Agent;
        Vector3 m_Destination;
        int m_Passages;
        int m_Priorite;
        bool m_Coupe;

        bool Present => m_Agent.isActiveAndEnabled && m_Agent.isOnNavMesh;

        public Vector3 Position => transform.position;
        public Vector3 Vitesse => m_Agent.velocity;
        public bool CheminCoupe
        {
            get
            {
                Observer();
                return m_Coupe;
            }
        }

        internal static MarcheurNavMesh Creer(MapChargee map, Transform parent, int numero, float rayon, float hauteur)
        {
            var objet = new GameObject($"Marcheur {numero}");
            objet.SetActive(false); // un agent actif avant d'être posé sur la map provoque une erreur
            objet.transform.SetParent(parent, false);

            var marcheur = objet.AddComponent<MarcheurNavMesh>();
            marcheur.m_Map = map;
            // Des priorités différentes : deux ennemis face à face dans un passage ne s'attendent pas l'un l'autre.
            marcheur.m_Priorite = 30 + numero * 7 % 60;

            var agent = marcheur.m_Agent = objet.GetComponent<NavMeshAgent>();
            agent.agentTypeID = 0;
            agent.radius = rayon;
            agent.height = hauteur;
            agent.updateRotation = false;
            agent.acceleration = 14f;
            agent.autoBraking = false;
            agent.stoppingDistance = rayon;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false;
            return marcheur;
        }

        public bool Placer(Vector3 position)
        {
            if (!m_Map.AuSol(position, 1f, out var sol))
                return false;

            m_Agent.enabled = false;
            transform.position = sol; // avant d'activer l'agent, qui s'attache au sol sous lui
            gameObject.SetActive(true);
            m_Agent.enabled = true;
            m_Coupe = false;
            if (m_Agent.isOnNavMesh)
                return true;
            Retirer();
            return false;
        }

        public void Aller(Vector3 destination, float vitesse)
        {
            if (!Present)
                return;
            m_Agent.speed = vitesse;
            m_Agent.avoidancePriority = m_Priorite;

            // Un nouveau chemin demandé avant la fin du calcul annulerait l'ancien, et l'ennemi n'en aurait jamais.
            if (m_Agent.pathPending || !m_Map.AuSol(destination, k_AuPlusPres, out var sol))
                return;

            Observer();
            if (m_Agent.hasPath && !m_Agent.isPathStale && !m_Coupe && m_Passages == m_Map.Passages
                && (sol - m_Destination).sqrMagnitude < k_EcartDestination * k_EcartDestination)
                return;
            if (!m_Agent.SetDestination(sol))
                return;
            m_Destination = sol;
            m_Passages = m_Map.Passages;
        }

        public void Arreter()
        {
            if (!Present)
                return;
            m_Agent.ResetPath();
            m_Agent.velocity = Vector3.zero;
            m_Agent.avoidancePriority = k_PrioriteArret;
        }

        public void Retirer()
        {
            m_Agent.enabled = false;
            gameObject.SetActive(false);
        }

        /// <summary>Retient l'état du dernier chemin calculé : l'agent l'oublie une fois arrivé au bout.</summary>
        void Observer()
        {
            if (Present && m_Agent.hasPath && !m_Agent.pathPending)
                m_Coupe = m_Agent.pathStatus != NavMeshPathStatus.PathComplete;
        }
    }
}
