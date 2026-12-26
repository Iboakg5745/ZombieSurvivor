using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Map construite pendant l'exécution à partir de son fichier : décor, collisions, lumières et, sur le serveur,
    /// surface où marchent les ennemis. Détruire l'objet libère tout et remet l'ambiance d'avant : chaque partie
    /// recharge sa map et repart de zéro.
    /// </summary>
    /// <remarks>Les coordonnées de la map sont celles du monde : l'objet reste à l'origine.</remarks>
    public sealed class MapChargee : MonoBehaviour, IMap
    {
        /// <summary>Part de l'intensité d'une flamme qui varie.</summary>
        const float k_Vacillement = 0.35f;

        /// <summary>Mât posé par la map derrière l'arrivée d'une tyrolienne.</summary>
        const string k_MatArrivee = "tyrolienne-arrivee";
        const float k_RetraitMat = 0.9f;
        const int k_PointsCable = 12;

        FichierMap m_Fichier;
        CataloguePieces m_Catalogue;
        bool m_Serveur;
        Bounds[][] m_Zones;
        PorteMap[] m_Portes;
        Transform[] m_Ancres;
        Light[] m_Flammes = Array.Empty<Light>();
        NomsConnus m_Noms;
        Light[] m_Electriques = Array.Empty<Light>();
        float[] m_Intensites;
        Transform m_Marcheurs;
        FusionDecor m_Fusion;
        NavigationMap m_Navigation;
        AmbianceAppliquee m_Ambiance;
        EclairageIndirect m_Indirect;
        int m_NombreMarcheurs;

        public MapDefinition Definition => m_Fichier.Definition;
        public string Empreinte => m_Fichier.Empreinte;

        /// <summary>Vrai une fois le chargement terminé : les autres méthodes peuvent alors servir.</summary>
        public bool Prete { get; private set; }

        /// <summary>Avancement du chargement, de 0 à 1.</summary>
        public float Progression { get; private set; }

        /// <summary>Raison d'un chargement impossible, à montrer au joueur. Null si tout va bien.</summary>
        public string Erreur { get; private set; }

        /// <summary>Change à chaque porte ouverte : les ennemis cherchent alors un meilleur chemin.</summary>
        internal int Passages { get; private set; }

        /// <summary>Crée une map vide. Il faut ensuite lancer <see cref="Charger"/>.</summary>
        /// <param name="serveur">Construit aussi la surface où marchent les ennemis.</param>
        /// <param name="noms">Noms que la map peut citer. Null : ils ne sont pas contrôlés.</param>
        public static MapChargee Creer(FichierMap fichier, CataloguePieces catalogue, Transform parent, bool serveur, NomsConnus noms = null)
        {
            var objet = new GameObject($"Map {fichier.Definition.id}");
            objet.transform.SetParent(parent, false);
            objet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var map = objet.AddComponent<MapChargee>();
            map.m_Fichier = fichier;
            map.m_Catalogue = catalogue;
            map.m_Serveur = serveur;
            map.m_Noms = noms;
            return map;
        }

        /// <summary>
        /// Construit la map sur plusieurs images, à lancer une fois avec StartCoroutine. En cas de problème,
        /// s'arrête et remplit <see cref="Erreur"/> au lieu de lever une exception.
        /// </summary>
        public IEnumerator Charger()
        {
            var etapes = Etapes();
            while (this != null) // la partie peut être quittée pendant le chargement
            {
                try
                {
                    if (!etapes.MoveNext())
                        yield break;
                }
                catch (Exception erreur)
                {
                    Debug.LogException(erreur, this);
                    Erreur = $"La map « {Definition.nom} » n'a pas pu être construite.";
                    yield break;
                }
                yield return etapes.Current;
            }
        }

        IEnumerator Etapes()
        {
            // Une map détruite juste avant ne rend son ambiance et sa mémoire qu'à la fin de l'image.
            yield return null;

            var problemes = ValidateurMap.Valider(Definition, m_Catalogue, m_Noms);
            if (problemes.Count > 0)
            {
                Erreur = $"La map « {Definition.nom} » ne peut pas être chargée. {problemes[0]}";
                yield break;
            }

            var budget = new BudgetImage();
            var decor = Racine("Décor");
            var sols = new List<GameObject>();
            m_Fusion = new FusionDecor();
            for (var i = 0; i < Definition.pieces.Length; i++)
            {
                var piece = Definition.pieces[i];
                var modele = m_Catalogue.Trouver(piece.piece);
                var objet = Poser(modele, piece.x, piece.y, piece.z, piece.rotation, decor);
                m_Fusion.Prendre(objet);
                if (modele.praticable)
                    sols.Add(objet);
                if (!budget.Epuise)
                    continue;
                Progression = 0.5f * i / Definition.pieces.Length;
                yield return null;
                budget.Reprendre();
            }

            var fusion = m_Fusion.Construire(decor, m_Catalogue.continus, budget, part => Progression = 0.5f + 0.2f * part);
            while (fusion.MoveNext())
                yield return fusion.Current;

            // Avant les portes : fermées, elles garderaient dans le noir ce qu'on découvre en les ouvrant.
            Physics.SyncTransforms();
            m_Zones = Array.ConvertAll(Definition.zones, zone => Array.ConvertAll(zone.boites, boite => boite.Monde()));
            m_Indirect = new EclairageIndirect();
            var indirect = CalculerIndirect();
            while (indirect.MoveNext())
                yield return indirect.Current;

            PoserLesObjets();
            PoserLesLumieres();
            m_Ambiance = new AmbianceAppliquee(Definition.ambiance, m_Catalogue.ciel, transform);

            if (m_Serveur)
            {
                m_Marcheurs = Racine("Marcheurs");
                m_Navigation = new NavigationMap();
                var navigation = m_Navigation.Construire(decor, sols);
                while (navigation.MoveNext())
                    yield return navigation.Current;
            }

            Physics.SyncTransforms();
            Progression = 1f;
            Prete = true;
        }

        IEnumerator CalculerIndirect()
        {
            var limites = m_Zones[0][0];
            foreach (var zone in m_Zones)
                foreach (var boite in zone)
                    limites.Encapsulate(boite);
            // Un peu sous le sol, et assez haut pour les toits.
            limites.min -= Vector3.up;
            limites.max += Vector3.up * 3f;

            var lampes = new List<EclairageIndirect.Lampe>();
            foreach (var definition in Definition.lumieres)
                lampes.Add(new EclairageIndirect.Lampe(MapDefinition.Monde(definition.x, definition.y, definition.z),
                    AmbianceAppliquee.Couleur(definition.couleur), definition.intensite, definition.portee, definition.courant));
            var ambiance = Definition.ambiance;
            var versAstre = Quaternion.Euler(ambiance.hauteurAstre, ambiance.directionAstre, 0f) * Vector3.back;
            return m_Indirect.Calculer(limites, lampes, versAstre, AmbianceAppliquee.Couleur(ambiance.astre) * ambiance.intensiteAstre,
                part => Progression = 0.7f + 0.15f * part);
        }

        void PoserLesObjets()
        {
            var racine = Racine("Objets");
            var objets = Definition.objets;
            m_Portes = new PorteMap[objets.Length];
            m_Ancres = new Transform[objets.Length];
            for (var i = 0; i < objets.Length; i++)
            {
                var objet = objets[i];
                var pose = Poser(m_Catalogue.Trouver(objet.piece), objet.x, objet.y, objet.z, objet.rotation, racine);
                if (objet.type == ObjetMap.Porte)
                {
                    m_Portes[i] = pose.GetComponent<PorteMap>();
                    if (m_Serveur)
                        m_Portes[i].BloquerLesEnnemis();
                }
                else
                {
                    m_Ancres[i] = objet.type == ObjetMap.ArmeMurale
                        ? pose.GetComponent<SupportArme>().Ancre
                        : pose.GetComponent<ObjetAnime>().Ancre;
                    if (m_Serveur)
                        Contourner(pose);
                    if (objet.type == ObjetMap.Tyrolienne)
                        TendreLeCable(pose.transform.position, objet.arrivee.Monde, racine);
                }
            }
        }

        void TendreLeCable(Vector3 depart, Vector3 arrivee, Transform racine)
        {
            var sens = Vector3.ProjectOnPlane(arrivee - depart, Vector3.up).normalized;
            var pied = arrivee + sens * k_RetraitMat;
            if (m_Catalogue.Trouver(k_MatArrivee) is { } modele)
            {
                var mat = Instantiate(modele.prefab, pied, Quaternion.LookRotation(sens == Vector3.zero ? Vector3.back : -sens), racine);
                if (m_Serveur)
                    Contourner(mat);
            }

            var cable = new GameObject("Câble").AddComponent<LineRenderer>();
            cable.transform.SetParent(racine, false);
            cable.sharedMaterial = m_Catalogue.cable;
            cable.widthMultiplier = 0.028f;
            cable.shadowCastingMode = ShadowCastingMode.Off;
            cable.receiveShadows = false;
            cable.positionCount = k_PointsCable;
            for (var i = 0; i < k_PointsCable; i++)
                cable.SetPosition(i, Cable.Fil(depart, pied, i / (k_PointsCable - 1f)));
        }

        /// <summary>Les machines ne font pas partie du décor où marchent les ennemis : il faut les y découper.</summary>
        static void Contourner(GameObject machine)
        {
            foreach (var volume in machine.GetComponentsInChildren<BoxCollider>())
            {
                if (volume.gameObject.layer != Couches.Map)
                    continue;
                // Un objet n'accepte qu'un obstacle, et une machine peut avoir plusieurs volumes.
                var contour = new GameObject("Contour");
                contour.transform.SetParent(volume.transform, false);
                var obstacle = contour.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = volume.center;
                obstacle.size = volume.size;
                obstacle.carving = true;
            }
        }

        void PoserLesLumieres()
        {
            var racine = Racine("Lumières");
            var flammes = new List<Light>();
            var electriques = new List<Light>();
            foreach (var definition in Definition.lumieres)
            {
                var lumiere = new GameObject("Lumière").AddComponent<Light>();
                lumiere.transform.SetParent(racine, false);
                lumiere.transform.position = MapDefinition.Monde(definition.x, definition.y, definition.z);
                lumiere.type = LightType.Point;
                lumiere.color = AmbianceAppliquee.Couleur(definition.couleur);
                lumiere.intensity = definition.intensite;
                lumiere.range = definition.portee;
                lumiere.shadows = definition.ombres ? LightShadows.Soft : LightShadows.None;
                if (definition.vacille)
                    flammes.Add(lumiere);
                if (definition.courant)
                    electriques.Add(lumiere);
            }
            m_Electriques = electriques.ToArray();
            Alimenter(false);
            m_Flammes = flammes.ToArray();
            m_Intensites = Array.ConvertAll(m_Flammes, flamme => flamme.intensity);
        }

        static GameObject Poser(PieceCatalogue modele, float x, float y, float z, float rotation, Transform parent) =>
            Instantiate(modele.prefab, MapDefinition.Monde(x, y, z), Quaternion.Euler(0f, rotation, 0f), parent);

        Transform Racine(string nom)
        {
            var racine = new GameObject(nom).transform;
            racine.SetParent(transform, false);
            return racine;
        }

        void Update()
        {
            for (var i = 0; i < m_Flammes.Length; i++)
            {
                // Deux bruits mêlés : une respiration lente et des sautes rapides, différentes pour chaque flamme.
                var bruit = 0.6f * Mathf.PerlinNoise(Time.time * 1.3f, i * 7.3f) + 0.4f * Mathf.PerlinNoise(Time.time * 7f, i * 3.1f + 50f);
                m_Flammes[i].intensity = m_Intensites[i] * (1f - k_Vacillement * 0.5f + k_Vacillement * (bruit - 0.5f) * 2f);
            }
        }

        void OnDestroy()
        {
            m_Navigation?.Liberer();
            m_Fusion?.Liberer();
            m_Ambiance?.Retirer();
            m_Indirect?.Liberer();
        }

        public Vector3 PositionObjet(int objet) =>
            m_Portes[objet] != null ? m_Portes[objet].Centre : m_Ancres[objet].position;

        /// <summary>Allume ou éteint les lumières électriques.</summary>
        public void Alimenter(bool courant)
        {
            foreach (var lumiere in m_Electriques)
                lumiere.enabled = courant;
            m_Indirect.Alimenter(courant);
        }

        /// <summary>Fait monter ou retomber une nappe de brouillard.</summary>
        /// <param name="part">De 0, le temps normal de la map, à 1.</param>
        /// <param name="epaisseur">Fois le brouillard de la map.</param>
        public void Embrumer(float part, float epaisseur) => m_Ambiance.Embrumer(part, epaisseur);

        public Transform AncreObjet(int objet) => m_Ancres[objet];

        public void Ouvrir(int objet)
        {
            var porte = m_Portes[objet];
            if (porte == null || porte.Ouverte)
                return;
            porte.Ouvrir();
            Passages++;
        }

        public int ZoneA(Vector3 point)
        {
            for (var zone = 0; zone < m_Zones.Length; zone++)
            {
                foreach (var volume in m_Zones[zone])
                {
                    if (volume.Contains(point))
                        return zone;
                }
            }
            return -1;
        }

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
            sol = default;
            return m_Navigation != null && m_Navigation.AuSol(point, distance, out sol);
        }

        public bool Trajet(Vector3 de, Vector3 vers, out float longueur)
        {
            longueur = 0f;
            return m_Navigation != null && m_Navigation.Trajet(de, vers, out longueur);
        }

        public IMarcheur CreerMarcheur(float rayon, float hauteur) => m_Navigation != null
            ? MarcheurNavMesh.Creer(this, m_Marcheurs, m_NombreMarcheurs++, rayon, hauteur)
            : throw new InvalidOperationException("Seul le serveur fait marcher les ennemis.");
    }
}
