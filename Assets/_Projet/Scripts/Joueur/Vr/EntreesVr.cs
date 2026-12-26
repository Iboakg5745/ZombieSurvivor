using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Une manette, telle que le casque la donne : position dans le repère de suivi et boutons.</summary>
    public struct EtatManette
    {
        /// <summary>Le casque connaît sa position.</summary>
        public bool Suivie;

        /// <summary>Elle envoie ses boutons. Faux si elle est éteinte, ou si le menu du casque est ouvert.</summary>
        public bool Active;
        public Vector3 Position;
        public Quaternion Rotation;
        public float Poignee;
        public float Gachette;
        public Vector2 Joystick;
        public bool ClicJoystick;

        /// <summary>Bouton du bas : A ou X.</summary>
        public bool Principal;

        /// <summary>Bouton du haut : B ou Y.</summary>
        public bool Secondaire;
    }

    /// <summary>Casque et manettes pour une image. Viennent d'OpenXR, ou d'un test.</summary>
    public struct EntreesVr
    {
        /// <summary>Temps réel depuis l'image précédente, en secondes : il s'écoule aussi pendant une pause.</summary>
        public float Duree;
        public bool TeteSuivie;
        public Vector3 PositionTete;
        public Quaternion RotationTete;
        public EtatManette Gauche;
        public EtatManette Droite;
    }
}
