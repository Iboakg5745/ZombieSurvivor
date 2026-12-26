using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>
    /// Grand terrain plat sans décor : deux zones séparées par une porte, une arme murale. Un rideau en z = 5
    /// coupe la vue sans arrêter les pas : les ennemis apparaissent derrière, puis le traversent.
    /// Permet de tester les règles sans NavMesh ni modèles.
    /// </summary>
    sealed class MapFactice : IMap
    {
        public const int Porte = 0;
        public const int ArmeAuMur = 1;

        public readonly List<MarcheurFactice> Marcheurs = new();
        public readonly HashSet<int> Ouverts = new();

        public bool Rideau = true;
        public bool SansPassage;

        public MapDefinition Definition { get; } = new()
        {
            id = "factice",
            nom = "Terrain factice",
            version = 3,
            zones = new[]
            {
                new ZoneMap { id = "depart", ouverte = true },
                new ZoneMap { id = "fond" }
            },
            departs = new[] { Point(0, 0), Point(2, 0), Point(4, 0), Point(6, 0) },
            apparitions = new[] { Point(0, 40, "depart"), Point(8, 40, "depart"), Point(60, 40, "fond") },
            objets = new[]
            {
                new ObjetMap { id = "porte", type = ObjetMap.Porte, prix = 750, ouvre = new[] { "fond" } },
                new ObjetMap { id = "mur", type = ObjetMap.ArmeMurale, arme = "fusil" }
            }
        };

        public string Empreinte => "0123";

        static PointMap Point(float x, float z, string zone = null) => new() { x = x, z = z, zone = zone };

        /// <summary>Tous à portée de quelqu'un qui se tient près du centre.</summary>
        public Vector3 PositionObjet(int objet) => new(0f, 1.2f, Mathf.Min(objet, 2));

        public Transform AncreObjet(int objet) => null;

        public void Ouvrir(int objet) => Ouverts.Add(objet);

        /// <summary>Zone d'un point. Sans réglage : toujours la première.</summary>
        public Func<Vector3, int> Zones;

        public int ZoneA(Vector3 point) => Zones?.Invoke(point) ?? 0;

        public bool LigneDeVue(Vector3 de, Vector3 vers) => !Rideau || de.z < 5f == vers.z < 5f;

        /// <summary>Seulement le sol, à la hauteur zéro.</summary>
        public bool Obstacle(Vector3 de, Vector3 vers, out Vector3 point, out Vector3 normale)
        {
            normale = Vector3.up;
            point = Vector3.Lerp(de, vers, Mathf.InverseLerp(de.y, vers.y, 0f));
            return de.y > 0f && vers.y <= 0f;
        }

        public bool AuSol(Vector3 point, float distance, out Vector3 sol)
        {
            sol = new Vector3(point.x, 0f, point.z);
            return true;
        }

        public bool Trajet(Vector3 de, Vector3 vers, out float longueur)
        {
            longueur = Vector3.Distance(de, vers);
            return !SansPassage;
        }

        public IMarcheur CreerMarcheur(float rayon, float hauteur)
        {
            var marcheur = new MarcheurFactice();
            Marcheurs.Add(marcheur);
            return marcheur;
        }
    }

    /// <summary>Marche tout droit. Le test le fait avancer avec <see cref="Avancer"/>.</summary>
    sealed class MarcheurFactice : IMarcheur
    {
        Vector3 m_Destination;
        float m_Vitesse;

        public bool Actif { get; private set; }

        /// <summary>Vrai : reste sur place, comme coincé dans le décor.</summary>
        public bool Coince;
        public Vector3 Position { get; private set; }
        public Vector3 Vitesse => m_Vitesse > 0f ? (m_Destination - Position).normalized * m_Vitesse : Vector3.zero;
        public bool CheminCoupe => false;

        public bool Placer(Vector3 position)
        {
            Position = m_Destination = position;
            m_Vitesse = 0f;
            Actif = true;
            return true;
        }

        public void Aller(Vector3 destination, float vitesse)
        {
            m_Destination = destination;
            m_Vitesse = vitesse;
        }

        public void Arreter() => m_Vitesse = 0f;

        public void Retirer() => Actif = false;

        public void Avancer(float dt)
        {
            if (Actif && !Coince)
                Position = Vector3.MoveTowards(Position, m_Destination, m_Vitesse * dt);
        }
    }
}
