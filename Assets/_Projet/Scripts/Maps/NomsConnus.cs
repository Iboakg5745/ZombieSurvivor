using System;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Noms qu'une map peut citer et que seules les règles du jeu connaissent. Un contrôle absent n'est pas fait.
    /// </summary>
    public sealed class NomsConnus
    {
        public Func<string, bool> Arme;
        public Func<string, bool> Atout;
        public Func<string, bool> Equipement;
        public Func<string, bool> Bonus;
    }
}
