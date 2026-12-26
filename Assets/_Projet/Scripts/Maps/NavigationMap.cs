using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Surface où marchent les ennemis, construite pendant le chargement à partir des collisions du décor.
    /// Rien n'est praticable, sauf les pièces marquées comme telles dans le catalogue.
    /// </summary>
    sealed class NavigationMap
    {
        const int k_Praticable = 0;
        const int k_Interdit = 1;
        const float k_Voxel = 0.1f;
        const int k_Tuile = 64;

        /// <summary>Points de passage lus au plus pour un trajet : largement assez pour une map de 256 m.</summary>
        const int k_Coins = 512;

        /// <summary>Un joueur en l'air ou sur une caisse est ramené au sol le plus proche.</summary>
        const float k_AuPlusPres = 2.5f;

        /// <summary>
        /// Polygones explorés par image, partagés par tous les ennemis. Avec les 100 d'origine, 64 ennemis
        /// attendraient leur chemin une demi-seconde.
        /// </summary>
        const int k_CheminsParImage = 500;

        readonly NavMeshQueryFilter m_Filtre = new() { agentTypeID = 0, areaMask = 1 << k_Praticable };
        readonly NavMeshPath m_Chemin = new();
        readonly Vector3[] m_Points = new Vector3[k_Coins];
        readonly int m_AnciensChemins = NavMesh.pathfindingIterationsPerFrame;
        readonly NavMeshData m_Donnees = new(0);
        NavMeshDataInstance m_Instance;
        AsyncOperation m_Construction;

        /// <param name="sols">Pièces où l'on marche.</param>
        public IEnumerator Construire(Transform decor, List<GameObject> sols)
        {
            var marques = new List<NavMeshBuildMarkup>(sols.Count);
            foreach (var sol in sols)
                marques.Add(new NavMeshBuildMarkup { root = sol.transform, overrideArea = true, area = k_Praticable });

            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(decor, Couches.MasqueMap, NavMeshCollectGeometry.PhysicsColliders, k_Interdit, marques, sources);

            var limites = new Bounds();
            foreach (var collision in decor.GetComponentsInChildren<Collider>())
            {
                if (limites.size == Vector3.zero)
                    limites = collision.bounds;
                else
                    limites.Encapsulate(collision.bounds);
            }
            limites.Expand(1f);

            var reglages = NavMesh.GetSettingsByID(0);
            reglages.overrideVoxelSize = true;
            reglages.voxelSize = k_Voxel;
            reglages.overrideTileSize = true;
            reglages.tileSize = k_Tuile;
            reglages.buildHeightMesh = true; // sinon, les pieds flottent de 5 cm, et de 20 cm sur les rampes
            // Un cœur sur deux : l'image continue de s'afficher dans le casque pendant le calcul.
            reglages.maxJobWorkers = (uint)Mathf.Max(1, SystemInfo.processorCount / 2);

            m_Construction = NavMeshBuilder.UpdateNavMeshDataAsync(m_Donnees, reglages, sources, limites);
            while (!m_Construction.isDone)
                yield return null;
            m_Instance = NavMesh.AddNavMeshData(m_Donnees);
            NavMesh.pathfindingIterationsPerFrame = k_CheminsParImage;

            // Les portes fermées ne coupent la surface qu'à l'image suivante.
            yield return null;
            yield return null;
        }

        public void Liberer()
        {
            if (m_Construction is { isDone: false })
                NavMeshBuilder.Cancel(m_Donnees);
            if (m_Instance.valid)
                m_Instance.Remove();
            Object.Destroy(m_Donnees);
            NavMesh.pathfindingIterationsPerFrame = m_AnciensChemins;
        }

        public bool AuSol(Vector3 point, float distance, out Vector3 sol)
        {
            var trouve = NavMesh.SamplePosition(point, out var touche, distance, m_Filtre);
            sol = touche.position;
            return trouve;
        }

        public bool Trajet(Vector3 de, Vector3 vers, out float longueur)
        {
            longueur = 0f;
            if (!AuSol(de, k_AuPlusPres, out var debut) || !AuSol(vers, k_AuPlusPres, out var fin)
                || !NavMesh.CalculatePath(debut, fin, m_Filtre, m_Chemin) || m_Chemin.status != NavMeshPathStatus.PathComplete)
                return false;

            var nombre = m_Chemin.GetCornersNonAlloc(m_Points);
            for (var i = 1; i < nombre; i++)
                longueur += Vector3.Distance(m_Points[i - 1], m_Points[i]);
            return true;
        }
    }
}
