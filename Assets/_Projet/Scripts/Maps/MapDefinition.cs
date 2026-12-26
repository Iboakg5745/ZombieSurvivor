using System;
using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Une map entière, lue depuis un fichier JSON. C'est le format du futur éditeur : rien n'est fait à la main
    /// dans une scène Unity. Les positions sont en cases, voir <see cref="Case"/>.
    /// </summary>
    /// <remarks>
    /// Un champ ajouté doit avoir une valeur par défaut qui laisse les anciennes maps inchangées.
    /// Un changement incompatible augmente <see cref="FormatActuel"/>.
    /// </remarks>
    [Serializable]
    public sealed class MapDefinition
    {
        public const int FormatActuel = 1;

        /// <summary>Côté d'une case de la grille, en mètres.</summary>
        public const float Case = 0.5f;

        public int format = FormatActuel;

        /// <summary>Identifiant stable, aussi le nom du fichier sans extension.</summary>
        public string id;
        public string nom;
        public string description;

        /// <summary>Augmente à chaque version publiée de la map.</summary>
        public int version = 1;

        public AmbianceMap ambiance = new();
        public ZoneMap[] zones = Array.Empty<ZoneMap>();
        public PieceMap[] pieces = Array.Empty<PieceMap>();
        public PointMap[] departs = Array.Empty<PointMap>();
        public PointMap[] apparitions = Array.Empty<PointMap>();
        public ObjetMap[] objets = Array.Empty<ObjetMap>();
        public LumiereMap[] lumieres = Array.Empty<LumiereMap>();
        public RegleMap[] regles = Array.Empty<RegleMap>();

        public static Vector3 Monde(float x, float y, float z) => new(x * Case, y * Case, z * Case);
    }

    /// <summary>Lumière générale et brouillard. Couleurs en « #RRVVBB ».</summary>
    [Serializable]
    public sealed class AmbianceMap
    {
        public string ciel = "#090D11";
        public string ambiante = "#1A212B";
        public string brouillard = "#090D11";
        public float densiteBrouillard = 0.03f;
        public string astre = "#8CADD9";
        public float intensiteAstre = 0.5f;

        /// <summary>Hauteur et direction de la lune, en degrés.</summary>
        public float hauteurAstre = 40f;
        public float directionAstre = -30f;

        /// <summary>Part du ciel cachée par les nuages, de 0 à 1.</summary>
        public float nuages = 0.55f;

        /// <summary>Sols et murs exposés au ciel : 0, secs ; 1, trempés.</summary>
        public float humidite;
    }

    /// <summary>Partie de la map. Les zombies n'apparaissent que dans les zones ouvertes.</summary>
    [Serializable]
    public sealed class ZoneMap
    {
        public string id;
        public string nom;

        /// <summary>Accessible dès le début, sans ouvrir de porte.</summary>
        public bool ouverte;

        /// <summary>Volumes qui forment la zone, en cases.</summary>
        public BoiteMap[] boites = Array.Empty<BoiteMap>();
    }

    [Serializable]
    public sealed class BoiteMap
    {
        public float x, y, z;
        public float largeur, hauteur, profondeur;

        /// <summary>Le coin (x, y, z) est le plus petit.</summary>
        public Bounds Monde()
        {
            var taille = MapDefinition.Monde(largeur, hauteur, profondeur);
            return new Bounds(MapDefinition.Monde(x, y, z) + taille * 0.5f, taille);
        }
    }

    /// <summary>Élément du décor pris dans le catalogue des pièces.</summary>
    [Serializable]
    public sealed class PieceMap
    {
        /// <summary>Identifiant stable dans le catalogue.</summary>
        public string piece;
        public float x, y, z;

        /// <summary>Rotation autour de la verticale, en degrés.</summary>
        public float rotation;
    }

    /// <summary>Départ d'un joueur ou apparition d'un ennemi, posé sur le sol.</summary>
    [Serializable]
    public sealed class PointMap
    {
        public float x, y, z;
        public float rotation;

        /// <summary>Zone du point. Obligatoire pour une apparition d'ennemi.</summary>
        public string zone;

        public Vector3 Monde => MapDefinition.Monde(x, y, z);
    }

    /// <summary>Objet utilisable par les joueurs. Son numéro dans la liste l'identifie sur le réseau.</summary>
    [Serializable]
    public sealed class ObjetMap
    {
        /// <summary>Porte ou débris payant.</summary>
        public const string Porte = "porte";

        /// <summary>Arme et munitions à acheter au mur.</summary>
        public const string ArmeMurale = "armeMurale";

        /// <summary>Rétablit le courant dans toute la map.</summary>
        public const string Interrupteur = "interrupteur";

        /// <summary>Sans effet par lui-même : il sert aux règles de la map.</summary>
        public const string Levier = "levier";

        /// <summary>Emplacement possible de la caisse surprise. Une seule caisse passe de l'un à l'autre.</summary>
        public const string Caisse = "caisse";

        /// <summary>Vend un atout.</summary>
        public const string Atout = "atout";

        /// <summary>Améliore l'arme en main.</summary>
        public const string Forge = "forge";

        /// <summary>Barbelés électrifiés : tuent les ennemis de leur volume.</summary>
        public const string Piege = "piege";

        /// <summary>Planches que les ennemis arrachent pour passer. Leur côté est derrière l'objet, vers -Z.</summary>
        public const string Barricade = "barricade";

        /// <summary>Fabrique un équipement avec les composants trouvés par l'équipe.</summary>
        public const string Etabli = "etabli";
        public const string Composant = "composant";

        /// <summary>Remplit la musette de grenades.</summary>
        public const string Grenades = "grenades";

        /// <summary>Tire des obus sur le plus gros groupe d'ennemis.</summary>
        public const string Mortier = "mortier";

        /// <summary>Emmène un joueur jusqu'à son arrivée, le long d'un câble.</summary>
        public const string Tyrolienne = "tyrolienne";

        /// <summary>Étal où un marchand s'arrête parfois entre deux rounds.</summary>
        public const string Marchand = "marchand";

        public static readonly string[] Types =
        {
            Porte, ArmeMurale, Interrupteur, Levier, Caisse, Atout, Forge, Piege, Barricade, Etabli, Composant, Grenades,
            Mortier, Tyrolienne, Marchand
        };

        public string id;
        public string type;

        /// <summary>Pièce du catalogue qui le représente.</summary>
        public string piece;
        public float x, y, z;
        public float rotation;

        /// <summary>Prix en points. Zéro : le prix normal, celui de l'arme ou des règles.</summary>
        public int prix;

        /// <summary>Ne marche qu'une fois le courant rétabli.</summary>
        public bool courant;

        /// <summary>Pour une arme murale : identifiant de l'arme.</summary>
        public string arme;

        /// <summary>Pour une porte : zones rendues accessibles.</summary>
        public string[] ouvre = Array.Empty<string>();

        /// <summary>Pour une porte : seule une règle peut l'ouvrir.</summary>
        public bool verrouillee;

        /// <summary>Pour un vendeur d'atout : identifiant de l'atout.</summary>
        public string atout;

        /// <summary>Pour un composant : son nom, montré aux joueurs.</summary>
        public string nom;

        /// <summary>Pour un établi : équipement ou arme fabriqué, et identifiants des composants qu'il faut.</summary>
        public string fabrique;
        public string[] composants = Array.Empty<string>();

        /// <summary>Pour un piège : volume où il agit, en cases.</summary>
        public BoiteMap volume = new();

        /// <summary>Pour une tyrolienne : où elle dépose le joueur.</summary>
        public PointMap arrivee = new();
    }

    [Serializable]
    public sealed class LumiereMap
    {
        public float x, y, z;
        public string couleur = "#FF8C40";
        public float intensite = 6f;
        public float portee = 9f;

        /// <summary>Flamme : l'intensité varie doucement.</summary>
        public bool vacille;

        /// <summary>Coûteux : à réserver à quelques lumières.</summary>
        public bool ombres;

        /// <summary>Éteinte tant que le courant n'est pas rétabli.</summary>
        public bool courant;
    }
}
