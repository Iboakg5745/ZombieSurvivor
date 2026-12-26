namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Os animés d'un corps humain, joueur ou zombie, parent toujours avant enfant. Au repos, tous ont les axes du
    /// personnage : +X à droite, +Y en haut, +Z devant. La rotation d'un os est donc son écart à la pose de repos.
    /// </summary>
    public enum OsHumain
    {
        Bassin, Colonne, Poitrine, Cou, Tete,
        EpauleGauche, BrasGauche, AvantBrasGauche, MainGauche,
        EpauleDroite, BrasDroit, AvantBrasDroit, MainDroite,
        CuisseGauche, JambeGauche, PiedGauche, OrteilsGauche,
        CuisseDroite, JambeDroite, PiedDroit, OrteilsDroit
    }
}
