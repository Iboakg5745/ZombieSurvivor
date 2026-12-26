using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>La partie en cours, vue par le joueur de ce PC. Remplacée en entier à chaque nouvelle partie.</summary>
    public sealed class MondePartie
    {
        public ContenuJeu Contenu;
        public ClientPartie Client;
        public IMap Map;

        /// <summary>Ce que chaque objet de la map propose, avec les mêmes règles que le serveur.</summary>
        public Offres Offres;
        public VueEnnemis Ennemis;
        public EffetsCombat Effets;
        public EffetsTir Tirs;
        public LecteurSons Sons;
        public OptionsJeu Options;
        public Commandes Commandes;
    }
}
