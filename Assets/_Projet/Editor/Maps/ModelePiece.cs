using System;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>Boîte de collision d'une pièce, dans son repère.</summary>
    readonly struct Boite
    {
        public readonly Vector3 Centre;
        public readonly Vector3 Taille;
        public readonly Vector3 Angles;

        public Boite(float x, float y, float z, float largeur, float hauteur, float profondeur, float rx = 0f, float ry = 0f)
        {
            Centre = new Vector3(x, y, z);
            Taille = new Vector3(largeur, hauteur, profondeur);
            Angles = new Vector3(rx, ry, 0f);
        }

        /// <summary>Boîte posée au sol, centrée sur l'origine.</summary>
        public static Boite AuSol(float largeur, float hauteur, float profondeur) =>
            new(0f, hauteur / 2f, 0f, largeur, hauteur, profondeur);
    }

    /// <summary>Recette d'une pièce du catalogue. L'ordre et les identifiants sont stables : les maps s'en servent.</summary>
    sealed class ModelePiece
    {
        public readonly string Id;
        public readonly string Nom;
        public readonly Action<Sculpteur> Dessin;
        public readonly Boite[] Collisions;

        /// <summary>Les ennemis marchent dessus.</summary>
        public bool Praticable;

        /// <summary>Aucune ombre pour ce qui est plat ou très loin. Des deux côtés pour ce qui n'a qu'une face.</summary>
        /// <summary>Repose sur le sol : son pied reçoit de la boue et de l'ombre.</summary>
        public bool AuSol = true;

        /// <summary>Matière des surfaces continues de cette pièce.</summary>
        public Surface Sol = Surface.TerreSeche;

        public ShadowCastingMode Ombre = ShadowCastingMode.On;

        /// <summary>Éléments d'une porte, dessinés à part car ils s'effacent un par un.</summary>
        public Action<Sculpteur>[] Porte;

        /// <summary>Milieu de l'arme accrochée, pour un support d'arme.</summary>
        public Pose? Arme;

        /// <summary>Endroit où une flamme brûle.</summary>
        public Vector3? Flamme;

        /// <summary>Parties animées d'une machine, ou null.</summary>
        public ModeleMachine Machine;

        public ModelePiece(string id, string nom, Action<Sculpteur> dessin, params Boite[] collisions)
        {
            Id = id;
            Nom = nom;
            Dessin = dessin;
            Collisions = collisions;
        }
    }
}
