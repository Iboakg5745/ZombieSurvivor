using System;
using System.Collections.Generic;

namespace ZombieSurvivor.Coeur
{
    /// <summary>Arguments de la ligne de commande, sous la forme « -nom valeur » ou « -nom ».</summary>
    public sealed class ArgumentsLancement
    {
        /// <summary>Force un autre identifiant de joueur (plusieurs instances sur le même PC).</summary>
        public const string IdJoueur = "playerId";

        /// <summary>Lance le jeu, vérifie le menu, puis quitte avec un code de sortie.</summary>
        public const string TestDemarrage = "testDemarrage";

        /// <summary>Avec -testDemarrage : essaie aussi de démarrer la VR.</summary>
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
                if (i + 1 < arguments.Count && !EstUnNom(arguments[i + 1]))
                    valeur = arguments[++i];
                m_Valeurs[nom] = valeur;
            }
        }

        public static ArgumentsLancement DuProcessus() => new(Environment.GetCommandLineArgs());

        public bool Contient(string nom) => m_Valeurs.ContainsKey(nom);

        public bool TryValeur(string nom, out string valeur) =>
            m_Valeurs.TryGetValue(nom, out valeur) && !string.IsNullOrWhiteSpace(valeur);

        static bool EstUnNom(string texte) =>
            texte.Length > 1 && texte[0] == '-' && !char.IsDigit(texte[1]);
    }
}
