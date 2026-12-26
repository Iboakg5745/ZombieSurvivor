using System;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Règle « Quand → Si → Alors » d'une map : quand l'événement arrive, si toutes les conditions sont vraies, alors
    /// les actions se font dans l'ordre. L'hôte seul les exécute. Les quêtes et les secrets d'une map sont faits avec.
    /// </summary>
    [Serializable]
    public sealed class RegleMap
    {
        public string id;
        public EvenementMap quand = new();
        public ConditionMap[] si = Array.Empty<ConditionMap>();
        public ActionMap[] alors = Array.Empty<ActionMap>();

        /// <summary>Faux : elle ne sert qu'une fois par partie.</summary>
        public bool repeter;
    }

    /// <summary>Ce qui déclenche une règle.</summary>
    [Serializable]
    public sealed class EvenementMap
    {
        /// <summary>L'objet « cible » arrive à l'état « nombre ».</summary>
        public const string Objet = "objet";
        public const string Courant = "courant";

        /// <summary>Début du round « nombre », ou de chaque round si c'est zéro.</summary>
        public const string Round = "round";
        public const string FinRound = "finRound";

        /// <summary>L'équipe a tué « nombre » ennemis depuis le début de la partie.</summary>
        public const string Tues = "tues";

        /// <summary>Un joueur entre dans la zone « cible ».</summary>
        public const string Zone = "zone";

        /// <summary>Le compteur « cible » arrive à « nombre ».</summary>
        public const string Compteur = "compteur";

        public static readonly string[] Types = { Objet, Courant, Round, FinRound, Tues, Zone, Compteur };

        public string type;
        public string cible;
        public int nombre;
    }

    /// <summary>Ce qui doit être vrai au moment où une règle se déclenche.</summary>
    [Serializable]
    public sealed class ConditionMap
    {
        /// <summary>L'objet « cible » est dans l'état « nombre ».</summary>
        public const string Objet = "objet";
        public const string Courant = "courant";

        /// <summary>Le round, le nombre de joueurs en jeu ou le compteur « cible » vaut au moins « nombre ».</summary>
        public const string Round = "round";
        public const string Joueurs = "joueurs";
        public const string Compteur = "compteur";
        public const string ZoneOuverte = "zoneOuverte";

        public static readonly string[] Types = { Objet, Courant, Round, Joueurs, Compteur, ZoneOuverte };

        public string type;
        public string cible;
        public int nombre;

        /// <summary>La condition doit au contraire être fausse.</summary>
        public bool inverse;
    }

    /// <summary>Effet d'une règle.</summary>
    [Serializable]
    public sealed class ActionMap
    {
        /// <summary>Ouvre la porte « cible » sans la payer.</summary>
        public const string Ouvrir = "ouvrir";

        /// <summary>Met le levier « cible » dans l'état « nombre ».</summary>
        public const string Etat = "etat";
        public const string Courant = "courant";

        /// <summary>Montre « texte » à tous les joueurs.</summary>
        public const string Message = "message";

        /// <summary>Donne « nombre » points à chaque joueur.</summary>
        public const string Points = "points";

        /// <summary>Donne à l'équipe le bonus « cible ».</summary>
        public const string Bonus = "bonus";

        /// <summary>Ajoute « nombre » au compteur « cible ».</summary>
        public const string Compteur = "compteur";

        /// <summary>Brouillard épais pendant « nombre » secondes.</summary>
        public const string Brouillard = "brouillard";

        /// <summary>« nombre » obus autour des joueurs.</summary>
        public const string Bombardement = "bombardement";

        public static readonly string[] Types =
            { Ouvrir, Etat, Courant, Message, Points, Bonus, Compteur, Brouillard, Bombardement };

        public string type;
        public string cible;
        public int nombre;
        public string texte;
    }
}
