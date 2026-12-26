using System;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Editeur.Maps;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Crée les règles de partie et l'asset qui réunit tout le contenu du jeu. À lancer après les générateurs
    /// d'armes, de personnages et de maps.
    /// </summary>
    public static class GenerateurContenu
    {
        public const string Chemin = "Assets/_Projet/Donnees/ContenuJeu.asset";
        const string k_Reglages = "Assets/_Projet/Donnees/Partie/ReglagesPartie.asset";
        const string k_Joueur = "Assets/_Projet/Donnees/Partie/ReglagesJoueur.asset";

        [MenuItem("Tools/Projet/Générer le contenu du jeu", priority = 15)]
        static void GenererDepuisMenu()
        {
            var session = SessionGeneration.DepuisMenu(new[] { Chemin, k_Reglages, k_Joueur });
            if (session != null)
                Generer(session);
        }

        public static void Generer(SessionGeneration session)
        {
            // Les valeurs d'origine sont dans les classes. Un réglage changé dans l'inspecteur est gardé.
            var reglages = session.Donnees<ReglagesPartie>(k_Reglages, _ => { });
            var joueur = session.Donnees<ReglagesJoueur>(k_Joueur, _ => { });
            session.Donnees<ContenuJeu>(Chemin, contenu =>
            {
                contenu.reglages = reglages;
                contenu.joueur = joueur;
                contenu.armes = SessionGeneration.Charger<CatalogueArmes>("Assets/_Projet/Donnees/Armes/CatalogueArmes.asset");
                contenu.ennemis = SessionGeneration.Charger<CatalogueEnnemis>("Assets/_Projet/Donnees/Ennemis/CatalogueEnnemis.asset");
                contenu.pieces = SessionGeneration.Charger<CataloguePieces>("Assets/_Projet/Donnees/Maps/CataloguePieces.asset");
                contenu.sons = SessionGeneration.Charger<CatalogueSons>("Assets/_Projet/Donnees/CatalogueSons.asset");
                contenu.corps = Prefab<CorpsJoueur>("Personnages/Joueur");
                contenu.joueurVr = Prefab<JoueurLocal>("Joueur/JoueurVr");
                contenu.couteau = Prefab<ModeleCouteau>("Armes/Couteau");
                contenu.effets = Prefab<EffetsCombat>("Effets/EffetsCombat");
                contenu.projectiles = Array.ConvertAll(new[] { "grenade", "leurre", "mine", "obus", "obus" }, Objet);
                contenu.bonus = Array.ConvertAll(new[]
                {
                    "bonus-ravitaillement", "bonus-colere", "bonus-double-solde", "bonus-salve", "bonus-planches", "bonus-trousse"
                }, Objet);
                contenu.flacon = Objet("flacon").GetComponent<ObjetAnime>();
                contenu.cibleObus = Objet("cible-obus");
                contenu.marques = Array.ConvertAll(new[] { "repere-lieu", "repere-danger", "repere-objet" }, Objet);
            });
        }

        static GameObject Objet(string nom) => SessionGeneration.Charger<GameObject>($"{GenerateurPieces.Objets}{nom}.prefab");

        static T Prefab<T>(string nom) where T : UnityEngine.Component =>
            SessionGeneration.Charger<T>($"Assets/_Projet/Prefabs/{nom}.prefab");
    }
}
