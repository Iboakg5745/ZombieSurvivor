using System;
using UnityEngine;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Parties d'une machine dessinées à part, parce qu'elles bougent, s'allument ou disparaissent pendant la partie.
    /// Voir ObjetAnime.
    /// </summary>
    sealed class ModeleMachine
    {
        /// <summary>Point à viser pour s'en servir, et place de ce que la machine présente.</summary>
        public Vector3 Ancre;

        /// <summary>Pièce mobile, dessinée autour de son pivot.</summary>
        public Action<Sculpteur> Mobile;
        public Vector3 Pivot;
        public Vector3 Angles;
        public Vector3 Course;
        public float Duree = 0.4f;

        /// <summary>Montrés un par un, chacun dessiné autour de sa place.</summary>
        public (Vector3 Place, Action<Sculpteur> Dessin)[] Elements = Array.Empty<(Vector3, Action<Sculpteur>)>();

        /// <summary>Visible seulement quand l'objet est là. La pièce mobile et ces collisions disparaissent avec.</summary>
        public Action<Sculpteur> Present;
        public Boite[] CollisionsPresent = Array.Empty<Boite>();

        /// <summary>Visible seulement quand la machine est allumée.</summary>
        public Action<Sculpteur> Lueur;
        public Color Teinte = Color.white;

        /// <summary>Endroit où une flamme brûle quand la machine est allumée.</summary>
        public Vector3? Flamme;

        /// <summary>Volumes qui arrêtent seulement les joueurs.</summary>
        public Boite[] Barrieres = Array.Empty<Boite>();
    }
}
