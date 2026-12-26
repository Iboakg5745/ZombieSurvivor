using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Une cour plate avec de vraies collisions : un mur en travers, à 3 m devant le départ, une porte à droite et une
    /// arme murale à gauche. Les ennemis restent où le test les met.
    /// </summary>
    sealed class MapDeTest : IMap
    {
        public const int Porte = 0;
        public const int ArmeAuMur = 1;
        public static readonly Vector3 PlaceArme = new(-2f, 1.3f, 0f);
        public static readonly Vector3 PlacePorte = new(3f, 1.2f, 0f);

        /// <summary>Face du mur du fond, côté joueur.</summary>
        public const float Mur = 3f;

        public readonly List<MarcheurDeTest> Marcheurs = new();
        public readonly List<int> Ouvertes = new();

        public MapDefinition Definition { get; } = new()
        {
            id = "banc",
            nom = "Banc d'essai",
            version = 1,
            zones = new[] { new ZoneMap { id = "cour", ouverte = true }, new ZoneMap { id = "fond" } },
            departs = new[] { new PointMap(), new PointMap { x = 1f } },
            apparitions = new[] { new PointMap { z = 40f, zone = "cour" } },
            objets = new[]
            {
                new ObjetMap { id = "porte", type = ObjetMap.Porte, prix = 750, ouvre = new[] { "fond" } },
                new ObjetMap { id = "mur", type = ObjetMap.ArmeMurale, arme = "fusil" }
            }
        };

        public string Empreinte => "0123";

        public MapDeTest(Transform racine)
        {
            Boite(racine, new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            Boite(racine, new Vector3(0f, 2f, Mur + 0.1f), new Vector3(12f, 4f, 0.2f));
        }

        public static BoxCollider Boite(Transform racine, Vector3 centre, Vector3 taille)
        {
            var objet = new GameObject("Décor") { layer = Couches.Map };
            objet.transform.SetParent(racine, false);
            objet.transform.position = centre;
            var boite = objet.AddComponent<BoxCollider>();
            boite.size = taille;
            return boite;
        }

        /// <summary>Où tendre la main, pour les objets ajoutés par un test.</summary>
        public readonly Dictionary<int, Vector3> Places = new() { [Porte] = PlacePorte, [ArmeAuMur] = PlaceArme };

        public Vector3 PositionObjet(int objet) => Places[objet];
        public Transform AncreObjet(int objet) => null;
        public void Ouvrir(int objet) => Ouvertes.Add(objet);
        public int ZoneA(Vector3 point) => 0;

        public bool LigneDeVue(Vector3 de, Vector3 vers) =>
            !Physics.Linecast(de, vers, Couches.MasqueMap, QueryTriggerInteraction.Ignore);

        public bool Obstacle(Vector3 de, Vector3 vers, out Vector3 point, out Vector3 normale)
        {
            var touche = Physics.Linecast(de, vers, out var decor, Couches.MasqueMap, QueryTriggerInteraction.Ignore);
            (point, normale) = (decor.point, decor.normal);
            return touche;
        }

        public bool AuSol(Vector3 point, float distance, out Vector3 sol)
        {
            sol = new Vector3(point.x, 0f, point.z);
            return true;
        }

        public bool Trajet(Vector3 de, Vector3 vers, out float longueur)
        {
            longueur = Vector3.Distance(de, vers);
            return true;
        }

        public IMarcheur CreerMarcheur(float rayon, float hauteur)
        {
            var marcheur = new MarcheurDeTest();
            Marcheurs.Add(marcheur);
            return marcheur;
        }
    }

    /// <summary>Ennemi immobile, déplacé seulement par le test.</summary>
    sealed class MarcheurDeTest : IMarcheur
    {
        public Vector3 Position { get; set; }
        public Vector3 Vitesse => Vector3.zero;
        public bool CheminCoupe => false;

        public bool Placer(Vector3 position)
        {
            Position = position;
            return true;
        }

        public void Aller(Vector3 destination, float vitesse) { }
        public void Arreter() { }
        public void Retirer() { }
    }
}
