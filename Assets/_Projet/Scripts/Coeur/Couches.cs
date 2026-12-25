namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Couches Unity du projet, écrites dans les réglages par Tools/Projet/Configurer le projet.
    /// Les zombies n'ont pas de collision Unity : les tirs les touchent par calcul (voir VolumeTouche).
    /// </summary>
    public static class Couches
    {
        /// <summary>Sol, murs, portes fermées : arrête les joueurs, les balles et la vue.</summary>
        public const int Map = 6;

        /// <summary>Corps du joueur local. Ignoré par ses propres tirs.</summary>
        public const int Joueur = 7;

        public const int MasqueMap = 1 << Map;

        public static readonly (int Numero, string Nom)[] Toutes = { (Map, "Map"), (Joueur, "Joueur") };
    }
}
