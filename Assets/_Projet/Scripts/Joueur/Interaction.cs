using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    public enum TypeInteraction
    {
        Aucune,
        Porte,
        ArmeMurale,
        ArmeAuSol,
        Reanimer
    }

    /// <summary>Ce que le joueur peut utiliser ici et maintenant.</summary>
    public struct Interaction
    {
        public TypeInteraction Type;

        /// <summary>Numéro de l'objet dans la map, de l'arme au sol, ou du joueur à réanimer.</summary>
        public int Numero;

        /// <summary>Où il faut tendre la main. Sans objet pour une réanimation : le joueur à terre peut bouger.</summary>
        public Vector3 Position;
        public int Prix;

        /// <summary>Pour une arme, au mur ou au sol : numéro dans le catalogue.</summary>
        public int Arme;

        /// <summary>Le joueur a déjà cette arme : il achète des munitions.</summary>
        public bool Munitions;

        /// <summary>Ramasser cette arme fait poser une de celles du joueur.</summary>
        public bool Echange;

        public bool Existe => Type != TypeInteraction.Aucune;
    }
}
