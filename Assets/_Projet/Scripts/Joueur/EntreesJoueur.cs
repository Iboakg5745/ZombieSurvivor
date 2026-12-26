using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Ce que veut faire un joueur sur écran plat, pour une image. Vient du clavier, de la souris ou de la manette,
    /// ou d'un robot pendant les essais automatiques.
    /// </summary>
    public struct EntreesJoueur
    {
        /// <summary>X vers la droite, Y vers l'avant. Longueur 1 au maximum.</summary>
        public Vector2 Deplacement;

        /// <summary>Rotation demandée pour cette image, en degrés : X vers la droite, Y vers le haut.</summary>
        public Vector2 Regard;
        public bool Sauter;
        public bool Courir;
        public bool Accroupi;
        public bool Viser;

        /// <summary>Détente enfoncée, et vrai seulement à l'image où elle l'est.</summary>
        public bool Tirer;
        public bool DebutTir;
        public bool Recharger;
        public bool Couteau;

        /// <summary>Jeter l'arme en main, pour un ami ou pour en prendre une autre.</summary>
        public bool Jeter;

        public bool Grenade;
        public bool Equipement;

        /// <summary>Montrer aux autres ce que l'on vise.</summary>
        public bool Marquer;

        /// <summary>Allumer ou éteindre la lampe de poitrine.</summary>
        public bool Lampe;

        /// <summary>Touche « utiliser » maintenue, et vrai seulement à l'image où elle est enfoncée.</summary>
        public bool Utiliser;
        public bool DebutUtiliser;

        /// <summary>Emplacement d'arme demandé, ou -1.</summary>
        public int Arme;

        /// <summary>Arme suivante (1) ou précédente (-1), sinon 0.</summary>
        public int ChangerArme;

        public static EntreesJoueur Aucune => new() { Arme = -1 };
    }
}
