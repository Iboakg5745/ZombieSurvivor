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
    }
}
