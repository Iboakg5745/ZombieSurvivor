using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Map chargée, vue par les règles du jeu. L'interface permet de tester les règles sans décor ni NavMesh.
    /// </summary>
    public interface IMap
    {
        MapDefinition Definition { get; }

        /// <summary>Empreinte du fichier : deux joueurs avec la même empreinte ont exactement la même map.</summary>
        string Empreinte { get; }

        /// <summary>Point à viser ou à toucher pour utiliser un objet de <see cref="MapDefinition.objets"/>.</summary>
        Vector3 PositionObjet(int objet);

        /// <summary>
        /// Repère où montrer ce que l'objet présente. Pour une arme murale : +Z vers la bouche du canon, +Y vers le haut,
        /// contre le mur. Null pour une porte.
        /// </summary>
        Transform AncreObjet(int objet);

        /// <summary>Ouvre une porte : décor, collisions et passage des zombies. Sans effet si elle l'est déjà.</summary>
        void Ouvrir(int objet);

        /// <summary>Numéro de la zone qui contient ce point, ou -1.</summary>
        int ZoneA(Vector3 point);

        /// <summary>Vrai si rien dans le décor ne se trouve entre ces deux points.</summary>
        bool LigneDeVue(Vector3 de, Vector3 vers);

        /// <summary>Premier point du décor touché en allant tout droit d'un point à un autre.</summary>
        bool Obstacle(Vector3 de, Vector3 vers, out Vector3 point, out Vector3 normale);

        /// <summary>Point praticable le plus proche. Serveur seulement.</summary>
        bool AuSol(Vector3 point, float distance, out Vector3 sol);

        /// <summary>Longueur du trajet à pied, ou faux s'il n'y a pas de passage. Serveur seulement.</summary>
        bool Trajet(Vector3 de, Vector3 vers, out float longueur);

        /// <summary>Crée un marcheur à garder et à réutiliser. Serveur seulement.</summary>
        IMarcheur CreerMarcheur(float rayon, float hauteur);
    }

    /// <summary>Un corps qui marche sur la map en évitant le décor et les autres. Serveur seulement.</summary>
    public interface IMarcheur
    {
        Vector3 Position { get; }
        Vector3 Vitesse { get; }

        /// <summary>Vrai si la destination est inaccessible à pied : le marcheur va au plus près.</summary>
        bool CheminCoupe { get; }

        /// <summary>Met le marcheur sur la map, à un point donné par <see cref="IMap.AuSol"/>.</summary>
        bool Placer(Vector3 position);

        /// <summary>Change de destination. Le calcul du chemin peut prendre quelques images.</summary>
        void Aller(Vector3 destination, float vitesse);

        void Arreter();

        /// <summary>Retire le marcheur de la map jusqu'au prochain <see cref="Placer"/>.</summary>
        void Retirer();
    }
}
