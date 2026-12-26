using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Tout le contenu du jeu, réuni en un seul endroit : règles, catalogues et prefabs communs.</summary>
    [CreateAssetMenu(menuName = "Projet/Contenu du jeu", fileName = "ContenuJeu")]
    public sealed class ContenuJeu : ScriptableObject
    {
        public ReglagesPartie reglages;
        public ReglagesJoueur joueur;
        public CatalogueArmes armes;
        public CatalogueEnnemis ennemis;
        public CataloguePieces pieces;
        public CatalogueSons sons;

        [Header("Prefabs")]
        public CorpsJoueur corps;
        public JoueurLocal joueurVr;
        public ModeleCouteau couteau;
        public EffetsCombat effets;

        [Tooltip("Dans l'ordre de GenreProjectile.")]
        public GameObject[] projectiles = Array.Empty<GameObject>();

        [Tooltip("Dans l'ordre de GenreBonus.")]
        public GameObject[] bonus = Array.Empty<GameObject>();

        [Tooltip("Représente un atout à vendre, à sa couleur.")]
        public ObjetAnime flacon;

        [Tooltip("Cercle au sol qui annonce un obus. Rayon de 1 m.")]
        public GameObject cibleObus;

        [Tooltip("Dans l'ordre de GenreMarque.")]
        public GameObject[] marques = Array.Empty<GameObject>();

        /// <summary>Noms que les maps peuvent citer.</summary>
        public NomsConnus NomsConnus() => new()
        {
            Arme = id => armes.Numero(id) >= 0,
            Atout = id => reglages.NumeroAtout(id) >= 0,
            Equipement = id => Equipements.Lire(id) != GenreEquipement.Aucun,
            Bonus = id => Bonus.Lire(id, out _)
        };
    }
}
