using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Armes
{
    public enum CategorieArme
    {
        Classique,
        Fantaisiste,
        Futuriste,
        Speciale
    }

    public enum FamilleArme
    {
        /// <summary>La seule famille utilisable à terre.</summary>
        Pistolet,
        Fusil
    }

    /// <summary>Façon de recharger et de manœuvrer l'arme. Voir <see cref="Mecanique"/>.</summary>
    public enum Mecanisme
    {
        ChargeurAmovible,

        /// <summary>Verrou manœuvré à chaque tir, magasin fixe garni par lame-chargeur.</summary>
        VerrouLameChargeur
    }

    /// <summary>
    /// Tout ce qui définit une arme à feu. Les champs sont publics : ce sont des données, réglées dans l'inspecteur
    /// et lues par le serveur comme par les joueurs.
    /// </summary>
    [CreateAssetMenu(menuName = "Projet/Arme à feu", fileName = "Arme")]
    public sealed class DonneesArme : ScriptableObject
    {
        [Header("Identité")]
        [Tooltip("Identifiant stable, utilisé par les maps. Ne jamais le changer ni le réutiliser.")]
        public string id;
        public string nom;
        [TextArea] public string description;
        public CategorieArme categorie;
        public FamilleArme famille;
        public Mecanisme mecanisme;

        [Header("Dégâts")]
        [Min(0f)] public float degats = 30f;
        [Min(1f)] public float multiplicateurTete = 3f;
        [Range(0f, 1f)] public float multiplicateurMembres = 0.7f;
        [Tooltip("Zombies traversés par une même balle, le premier compris.")]
        [Min(1)] public int penetration = 1;
        [Tooltip("Distance maximale d'un tir, en mètres.")]
        [Min(1f)] public float portee = 60f;
        [Tooltip("Distance à partir de laquelle les dégâts baissent.")]
        [Min(0f)] public float porteeEfficace = 25f;
        [Tooltip("Part des dégâts qui reste à la portée maximale.")]
        [Range(0f, 1f)] public float degatsAuLoin = 0.5f;

        [Header("Tir")]
        [Tooltip("Coups par minute au maximum.")]
        [Min(1f)] public float cadence = 300f;
        [Tooltip("Dispersion en degrés, en visant sur écran plat.")]
        [Min(0f)] public float dispersionVisee = 0.15f;
        [Tooltip("Dispersion en degrés, sans viser sur écran plat. En VR, seule la main décide.")]
        [Min(0f)] public float dispersionHanche = 2f;
        [Tooltip("Recul en degrés : vertical, horizontal.")]
        public Vector2 recul = new(2f, 0.5f);

        [Header("Munitions")]
        [Tooltip("Cartouches du chargeur ou du magasin.")]
        [Min(1)] public int capacite = 7;
        [Tooltip("Cartouches poussées par une lame-chargeur.")]
        [Min(1)] public int cartouchesParLame = 5;
        [Min(0)] public int reserveDepart = 42;
        [Min(0)] public int reserveMaximale = 84;

        [Header("Durées sur écran plat, en secondes")]
        [Tooltip("Un geste de l'animation de rechargement : sortir le chargeur, en remettre un, manœuvrer la culasse…")]
        [Min(0.05f)] public float dureeGeste = 0.55f;
        [Tooltip("Ouvrir puis fermer le verrou après un tir.")]
        [Min(0.05f)] public float dureeVerrou = 0.75f;
        [Min(0f)] public float dureeSortie = 0.35f;
        [Tooltip("Champ de vision en visant, par rapport à la normale.")]
        [Range(0.2f, 1f)] public float zoomVisee = 0.8f;

        [Header("Prix")]
        [Min(0)] public int prix = 500;
        [Min(0)] public int prixMunitions = 250;
        [Tooltip("Chance de sortir de la caisse surprise, par rapport aux autres armes. Zéro : jamais.")]
        [Min(0f)] public float chanceCaisse = 1f;

        [Header("Améliorations, à la forge")]
        [Tooltip("Dégâts multipliés à chaque niveau, du premier au dernier.")]
        public float[] degatsParNiveau = { 2f, 3.5f, 6f };
        [Tooltip("Réserve ajoutée à chaque niveau, par rapport à la réserve maximale.")]
        [Min(0f)] public float reserveParNiveau = 0.25f;

        [Header("Présentation")]
        [Tooltip("Même modèle en main sur écran plat, en VR et chez les autres joueurs.")]
        public ModeleArme prefab;
        public AudioClip sonTir;
        public AudioClip sonVide;
        public AudioClip sonEjection;
        public AudioClip sonInsertion;
        public AudioClip sonOuverture;
        public AudioClip sonFermeture;

        /// <summary>Secondes entre deux tirs.</summary>
        public float IntervalleTir => 60f / cadence;

        /// <summary>Zombies traversés : chaque niveau en ajoute un.</summary>
        public int PenetrationAuNiveau(int niveau) => penetration + niveau;

        public int ReserveAuNiveau(int niveau) => Mathf.RoundToInt(reserveMaximale * (1f + reserveParNiveau * niveau));

        public float FacteurAuNiveau(int niveau) =>
            niveau <= 0 || degatsParNiveau.Length == 0 ? 1f : degatsParNiveau[Mathf.Min(niveau, degatsParNiveau.Length) - 1];

        /// <summary>Dégâts d'une balle, selon la zone touchée et la distance.</summary>
        public float DegatsSur(ZoneCorps zone, float distance)
        {
            var perte = Mathf.InverseLerp(porteeEfficace, Mathf.Max(portee, porteeEfficace + 0.01f), distance);
            var multiplicateur = zone switch
            {
                ZoneCorps.Tete => multiplicateurTete,
                ZoneCorps.Torse => 1f,
                _ => multiplicateurMembres
            };
            return degats * multiplicateur * Mathf.Lerp(1f, degatsAuLoin, perte);
        }
    }
}
