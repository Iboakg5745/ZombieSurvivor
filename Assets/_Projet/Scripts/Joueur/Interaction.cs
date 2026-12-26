using UnityEngine;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    public enum TypeInteraction
    {
        Aucune,

        /// <summary>Objet de la map : porte, arme murale, machine. L'<see cref="Interaction.Offre"/> dit ce qu'il propose.</summary>
        Objet,
        ArmeAuSol,
        Reanimer,

        /// <summary>Donner des points à un joueur debout.</summary>
        Donner
    }

    /// <summary>Ce que le joueur peut utiliser ici et maintenant.</summary>
    public struct Interaction
    {
        public TypeInteraction Type;

        /// <summary>Numéro de l'objet dans la map, de l'arme au sol, ou du joueur à aider.</summary>
        public int Numero;

        /// <summary>Où il faut tendre la main. Sans objet pour une réanimation : le joueur à terre peut bouger.</summary>
        public Vector3 Position;
        public Offre Offre;

        /// <summary>Pour une arme au sol : numéro dans le catalogue.</summary>
        public int Arme;

        /// <summary>Ramasser cette arme fait poser une de celles du joueur.</summary>
        public bool Echange;

        public bool Existe => Type != TypeInteraction.Aucune;

        public bool Est(ActionObjet action) => Type == TypeInteraction.Objet && Offre.Action == action;

        public bool MemeChose(in Interaction autre) => Type == autre.Type && Numero == autre.Numero;
    }
}
