using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    public enum OrigineIdentite
    {
        /// <summary>Lue dans le fichier de cette installation, ou créée au premier lancement.</summary>
        Enregistree,

        /// <summary>Donnée par -playerId. Jamais enregistrée.</summary>
        Forcee,

        /// <summary>Le fichier est inaccessible : cette identité est perdue à la fermeture du jeu.</summary>
        Temporaire
    }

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
        public OrigineIdentite Origine { get; }

        IdentiteJoueur(Guid id, OrigineIdentite origine)
        {
            Id = id;
            Origine = origine;
        }

        public static IdentiteJoueur Charger(string dossier, ArgumentsLancement arguments)
        {
            if (arguments.TryValeur(ArgumentsLancement.IdJoueur, out var force))
                return new IdentiteJoueur(DepuisTexte(force), OrigineIdentite.Forcee);
            if (arguments.Contient(ArgumentsLancement.IdJoueur))
                Debug.LogWarning($"-{ArgumentsLancement.IdJoueur} sans valeur : argument ignoré.");

            try
            {
                return new IdentiteJoueur(LireOuCreer(Path.Combine(dossier, NomFichier)), OrigineIdentite.Enregistree);
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                // Fichier verrouillé ou protégé, disque plein : on joue quand même, sans toucher à la vraie identité.
                Debug.LogWarning($"Identité inaccessible, une identité temporaire la remplace : {erreur.Message}");
                return new IdentiteJoueur(Guid.NewGuid(), OrigineIdentite.Temporaire);
            }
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

        static Guid LireOuCreer(string chemin)
        {
            if (File.Exists(chemin))
            {
                if (TryLire(chemin, out var existant))
                    return existant;

                // On garde le fichier illisible à côté au lieu de le perdre.
                File.Copy(chemin, chemin + ".illisible", true);
                File.Delete(chemin);
                Debug.LogWarning($"Identité illisible, une nouvelle est créée. Ancien fichier : {chemin}.illisible");
            }

            var nouveau = Guid.NewGuid();
            Directory.CreateDirectory(Path.GetDirectoryName(chemin));
            // CreateNew échoue si une autre instance vient de créer le fichier, au lieu d'écraser son identité.
            using var fichier = new StreamWriter(new FileStream(chemin, FileMode.CreateNew, FileAccess.Write));
            fichier.Write(JsonUtility.ToJson(new Donnees { id = nouveau.ToString() }, true));
            return nouveau;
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
