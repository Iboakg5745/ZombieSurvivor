namespace ZombieSurvivor.Coeur
{
    /// <summary>Ce qu'une main tient. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum ObjetTenu : byte
    {
        Rien,
        Arme0,
        Arme1,
        Arme2,
        Couteau,

        /// <summary>Chargeur plein ou lame-chargeur, pendant un rechargement.</summary>
        Munitions,

        /// <summary>Seconde main posée sur l'arme que tient l'autre.</summary>
        AvantMain,

        // Dans le même ordre que les projectiles de la partie.
        Grenade,
        Leurre,
        Mine
    }

    public static class ObjetsTenus
    {
        public static ObjetTenu DeLArme(int emplacement) => (ObjetTenu)((int)ObjetTenu.Arme0 + emplacement);

        /// <summary>Emplacement de l'arme tenue, ou -1 si la main tient autre chose.</summary>
        public static int Emplacement(this ObjetTenu objet) =>
            objet is >= ObjetTenu.Arme0 and <= ObjetTenu.Arme2 ? objet - ObjetTenu.Arme0 : -1;

        public static ObjetTenu DuProjectile(int genre) => (ObjetTenu)((int)ObjetTenu.Grenade + genre);

        /// <summary>Genre de l'explosif tenu : 0 grenade, 1 leurre, 2 mine, ou -1 si la main tient autre chose.</summary>
        public static int Projectile(this ObjetTenu objet) =>
            objet is >= ObjetTenu.Grenade and <= ObjetTenu.Mine ? objet - ObjetTenu.Grenade : -1;
    }
}
