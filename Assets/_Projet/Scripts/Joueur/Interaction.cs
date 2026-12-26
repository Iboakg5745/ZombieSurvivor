namespace ZombieSurvivor.Joueur
{
    public enum TypeInteraction
    {
        Aucune,
        Porte,
        ArmeMurale,
        Reanimer
    }

    /// <summary>Ce que le joueur peut utiliser ici et maintenant.</summary>
    public struct Interaction
    {
        public TypeInteraction Type;

        /// <summary>Numéro de l'objet dans la map, ou du joueur à réanimer.</summary>
        public int Numero;
        public int Prix;

        /// <summary>Pour une arme murale : numéro dans le catalogue.</summary>
        public int Arme;

        /// <summary>Le joueur a déjà cette arme : il achète des munitions.</summary>
        public bool Munitions;

        public bool Existe => Type != TypeInteraction.Aucune;
    }
}
