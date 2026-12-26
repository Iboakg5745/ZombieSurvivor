using System;
using System.Collections.Generic;
using System.Globalization;

namespace ZombieSurvivor.Coeur
{
    /// <summary>Arguments de la ligne de commande : « -nom valeur », « -nom=valeur » ou « -nom ».</summary>
    public sealed class ArgumentsLancement
    {
        /// <summary>Force un autre identifiant de joueur (plusieurs instances sur le même PC).</summary>
        public const string IdJoueur = "playerId";

        /// <summary>Pseudo de ce lancement, à la place de celui des options.</summary>
        public const string Pseudo = "pseudo";

        /// <summary>Chez l'hôte : points de chacun au départ, 20 000 sans valeur. Pour essayer les achats.</summary>
        public const string Points = "points";

        /// <summary>Chez l'hôte : défi, marchand, brouillard ou bombardement à chaque round, et beaucoup de bonus.</summary>
        public const string Evenements = "evenements";

        /// <summary>
        /// Essai automatique d'une partie : un robot joue à la place du joueur, puis le jeu quitte.
        /// Valeur « passif » : il ne se bat pas.
        /// </summary>
        public const string Robot = "robot";

        /// <summary>Avec -robot : ouvre une partie sur ce port. Sans valeur : partie en solo.</summary>
        public const string Heberger = "heberger";

        /// <summary>Avec -robot : rejoint cette adresse, par exemple « 127.0.0.1:7777 ».</summary>
        public const string Rejoindre = "rejoindre";

        /// <summary>Avec -robot et -heberger : nombre de joueurs à attendre avant le premier round.</summary>
        public const string Joueurs = "joueurs";

        /// <summary>Avec -robot : durée de l'essai en secondes, 60 sinon.</summary>
        public const string Duree = "duree";

        /// <summary>Avec -robot : fichier JSON où écrire les mesures.</summary>
        public const string Rapport = "rapport";

        /// <summary>Avec -robot chez l'hôte : garde ce nombre d'ennemis en vie, avec des joueurs increvables.</summary>
        public const string Charge = "charge";

        /// <summary>Avec -robot : n'attend plus l'écran entre deux images, pour mesurer ce que le PC sait vraiment faire.</summary>
        public const string ImagesLibres = "imagesLibres";

        /// <summary>Avec -robot : relance une partie neuve après ce nombre de secondes.</summary>
        public const string Relance = "relance";

        /// <summary>Avec -robot : retard ajouté à chaque envoi, en millisecondes, et messages perdus, en pour cent.</summary>
        public const string Latence = "latence";
        public const string Perte = "perte";

        /// <summary>Lance le jeu, vérifie le menu, puis quitte avec le code 0 (correct) ou 1.</summary>
        public const string TestDemarrage = "testDemarrage";

        /// <summary>
        /// Avec -testDemarrage : essaie aussi de démarrer la VR. Une valeur (« Active » ou « Echec »)
        /// indique le résultat attendu.
        /// </summary>
        public const string TestVr = "testVr";

        /// <summary>Avec -testDemarrage : enregistre une capture d'écran à ce chemin.</summary>
        public const string Capture = "capture";

        readonly Dictionary<string, string> m_Valeurs = new(StringComparer.OrdinalIgnoreCase);

        public ArgumentsLancement(IReadOnlyList<string> arguments)
        {
            for (var i = 0; i < arguments.Count; i++)
            {
                if (!EstUnNom(arguments[i]))
                    continue;

                var nom = arguments[i].TrimStart('-');
                var valeur = string.Empty;
                var egal = nom.IndexOf('=');
                if (egal > 0)
                {
                    valeur = nom[(egal + 1)..];
                    nom = nom[..egal];
                }
                else if (i + 1 < arguments.Count && !EstUnNom(arguments[i + 1]))
                {
                    valeur = arguments[++i];
                }
                m_Valeurs[nom] = valeur;
            }
        }

        public static ArgumentsLancement DuProcessus() => new(Environment.GetCommandLineArgs());

        public bool Contient(string nom) => m_Valeurs.ContainsKey(nom);

        public bool TryValeur(string nom, out string valeur) =>
            m_Valeurs.TryGetValue(nom, out valeur) && !string.IsNullOrWhiteSpace(valeur);

        /// <summary>Valeur numérique d'un argument, ou <paramref name="sinon"/> si elle manque ou est illisible.</summary>
        public float Nombre(string nom, float sinon) =>
            TryValeur(nom, out var texte) && float.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var valeur)
                ? valeur
                : sinon;

        static bool EstUnNom(string texte) =>
            texte.Length > 1 && texte[0] == '-' && !char.IsDigit(texte[1]);
    }
}
