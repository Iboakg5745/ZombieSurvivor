using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Identifiant stable de cette installation. Il servira à retrouver un joueur qui se reconnecte.
    /// </summary>
    public sealed class IdentiteJoueur
    {
        public const string NomFichier = "identite.json";

        [Serializable]
        sealed class Donnees
        {
            public int version = 1;
            public string id;
        }

        public Guid Id { get; }

        /// <summary>Vrai si l'identifiant vient de la ligne de commande (il n'est jamais enregistré).</summary>
        public bool EstForce { get; }

        IdentiteJoueur(Guid id, bool estForce)
        {
            Id = id;
            EstForce = estForce;
        }

        public static IdentiteJoueur Charger(string dossier, ArgumentsLancement arguments)
        {
            if (arguments.TryValeur(ArgumentsLancement.IdJoueur, out var force))
                return new IdentiteJoueur(DepuisTexte(force), true);

            var chemin = Path.Combine(dossier, NomFichier);
            if (File.Exists(chemin))
            {
                if (TryLire(chemin, out var existant))
                    return new IdentiteJoueur(existant, false);

                // On garde le fichier illisible à côté au lieu de le perdre.
                File.Copy(chemin, chemin + ".illisible", true);
                Debug.LogWarning($"Identité illisible, une nouvelle est créée. Ancien fichier : {chemin}.illisible");
            }

            var nouveau = Guid.NewGuid();
            Directory.CreateDirectory(dossier);
            File.WriteAllText(chemin, JsonUtility.ToJson(new Donnees { id = nouveau.ToString() }, true));
            return new IdentiteJoueur(nouveau, false);
        }

        /// <summary>Accepte un GUID, ou un texte simple (« joueur2 ») qui donne toujours le même GUID.</summary>
        public static Guid DepuisTexte(string texte)
        {
            texte = texte.Trim();
            if (Guid.TryParse(texte, out var id) && id != Guid.Empty)
                return id;

            using var md5 = MD5.Create();
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(texte)));
        }

        static bool TryLire(string chemin, out Guid id)
        {
            id = Guid.Empty;
            try
            {
                var donnees = JsonUtility.FromJson<Donnees>(File.ReadAllText(chemin));
                return donnees != null && Guid.TryParse(donnees.id, out id) && id != Guid.Empty;
            }
            catch (ArgumentException)
            {
                return false; // JSON invalide
            }
        }
    }
}
