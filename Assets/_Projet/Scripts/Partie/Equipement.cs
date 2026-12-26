using System;
using UnityEngine;

namespace ZombieSurvivor.Partie
{
    /// <summary>
    /// Avantage acheté qui dure jusqu'à la mort. Le nom, le prix et l'effet affiché sont dans <see cref="ReglagesPartie.atouts"/>,
    /// dans le même ordre. L'ordre part sur le réseau : ajouter à la fin.
    /// </summary>
    public enum Atout : byte
    {
        /// <summary>La vie remonte plus tôt et plus vite.</summary>
        TheNoir,

        /// <summary>Plus de vie.</summary>
        Cuirasse,

        /// <summary>Course plus rapide.</summary>
        Semelles,

        /// <summary>Rechargement plus rapide ; en VR, la culasse se referme seule.</summary>
        DoigtsAgiles,

        /// <summary>Un troisième emplacement d'arme.</summary>
        Sacoche,

        /// <summary>Tirs à la tête plus forts.</summary>
        OeilBleu,

        /// <summary>Réanime plus vite, et se relève seul une fois de plus.</summary>
        Fiole,

        /// <summary>Aucune explosion ne blesse ; plus de grenades.</summary>
        Gilet
    }

    /// <summary>Texte et prix d'un atout.</summary>
    [Serializable]
    public sealed class ReglageAtout
    {
        [Tooltip("Identifiant stable, écrit dans les maps.")]
        public string id;
        public string nom;
        public string effet;
        [Min(0)] public int prix = 2000;
        public Color couleur = Color.white;
    }

    /// <summary>Équipement tactique, un seul genre à la fois. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum GenreEquipement : byte
    {
        Aucun,

        /// <summary>Fusil qui tire tout seul grâce à de l'eau qui goutte : il attire les ennemis.</summary>
        Leurre,

        /// <summary>Explose sous le premier ennemi qui approche.</summary>
        Mine
    }

    public static class Equipements
    {
        /// <summary>Équipement qui porte ce nom dans une map, par exemple « leurre ». <see cref="GenreEquipement.Aucun"/> s'il n'existe pas.</summary>
        public static GenreEquipement Lire(string id) => id switch
        {
            "leurre" => GenreEquipement.Leurre,
            "mine" => GenreEquipement.Mine,
            _ => GenreEquipement.Aucun
        };
    }
}
