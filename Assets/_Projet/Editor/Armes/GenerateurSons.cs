using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Réglages d'import des sons et catalogue des sons du jeu. Les fichiers viennent de Outils/Sons/fabriquer.py.
    /// Leurs niveaux sont déjà accordés entre eux.
    /// </summary>
    public static class GenerateurSons
    {
        public const string Dossier = "Assets/_Projet/Sons";
        public const string CheminCatalogue = "Assets/_Projet/Donnees/CatalogueSons.asset";

        internal static void Generer(SessionGeneration session)
        {
            foreach (var chemin in Fichiers())
                ReglagesImport.Son(session, chemin);

            session.Donnees<CatalogueSons>(CheminCatalogue, c =>
            {
                c.zombieRales = Variantes("Zombies/Rale");
                c.zombieAttaques = Variantes("Zombies/Attaque");
                c.zombieMorts = Variantes("Zombies/Mort");

                c.pas = Variantes("Joueur/Pas");
                c.blessures = Variantes("Joueur/Blessure");
                c.aTerre = Son("Joueur/ATerre");
                c.releve = Son("Joueur/Releve");

                c.couteauVide = Variantes("Combat/CouteauVide");
                c.couteauTouche = Variantes("Combat/CouteauTouche");
                c.impactsDecor = Variantes("Combat/ImpactDecor");
                c.impactsChair = Variantes("Combat/ImpactChair");

                c.survol = Son("Interface/Survol");
                c.clic = Son("Interface/Clic");
                c.achat = Son("Interface/Achat");
                c.refus = Son("Interface/Refus");

                c.debutRound = Son("Rounds/DebutRound");
                c.finRound = Son("Rounds/FinRound");
                c.finPartie = Son("Rounds/FinPartie");

                c.explosions = Variantes("Explosifs/Explosion");
                c.rebonds = Variantes("Explosifs/Rebond");
                c.obusChute = Son("Explosifs/ObusChute");
                c.mortier = Son("Explosifs/Mortier");

                c.levier = Son("Machines/Levier");
                c.caisseOuverture = Son("Machines/CaisseOuverture");
                c.caisseTirage = Son("Machines/CaisseTirage");
                c.caisseArme = Son("Machines/CaisseArme");
                c.caisseDepart = Son("Machines/CaisseDepart");
                c.pieges = Variantes("Machines/Piege");
                c.planches = Variantes("Machines/Planche");
                c.planchesArrachees = Variantes("Machines/PlancheArrachee");
                c.ramasser = Son("Machines/Ramasser");
                c.fabriquer = Son("Machines/Fabriquer");
                c.courant = Son("Machines/Courant");
                c.forge = Son("Machines/Forge");
                c.cable = Son("Machines/Cable");

                c.atout = Son("Equipe/Atout");
                c.bonus = Son("Equipe/Bonus");
                c.defiReussi = Son("Equipe/DefiReussi");
                c.defiManque = Son("Equipe/DefiManque");
                c.marchand = Son("Equipe/Marchand");
                c.repere = Son("Equipe/Repere");
                c.brume = Son("Equipe/Brume");
                c.alerte = Son("Equipe/Alerte");

                c.porte = Son("Map/Porte");
                c.ambiance = Son("Map/Ambiance");
                c.feu = Son("Map/Feu");
                c.pluie = Son("Map/Pluie");
                c.canons = Variantes("Map/Canon");
                c.musiqueNappe = Son("Musique/Nappe");
                c.musiqueTension = Son("Musique/Tension");
                c.musiqueTraque = Son("Musique/Traque");
            });
        }

        internal static IEnumerable<string> Fichiers() => Directory.Exists(Dossier)
            ? Directory.GetFiles(Dossier, "*.wav", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/'))
                .OrderBy(f => f, System.StringComparer.Ordinal)
            : Enumerable.Empty<string>();

        internal static AudioClip Son(string nom) => SessionGeneration.Charger<AudioClip>($"{Dossier}/{nom}.wav");

        /// <summary>Rale1, Rale2… jusqu'au premier numéro absent. La première variante est obligatoire.</summary>
        static AudioClip[] Variantes(string nom)
        {
            var sons = new List<AudioClip> { Son(nom + "1") };
            while (AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dossier}/{nom}{sons.Count + 1}.wav") is { } suivant)
                sons.Add(suivant);
            return sons.ToArray();
        }
    }
}
