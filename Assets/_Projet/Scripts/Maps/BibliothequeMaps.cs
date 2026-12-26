using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Maps disponibles sur ce PC : celles du jeu, puis celles que le joueur a ajoutées. Un fichier peut venir
    /// d'un inconnu : il est lu avec prudence ici, puis contrôlé par <see cref="ValidateurMap"/>.
    /// </summary>
    public static class BibliothequeMaps
    {
        public const string MapParDefaut = "camp-de-la-plage";

        /// <summary>Petite map complète, qui sert aux essais.</summary>
        public const string MapDeTest = "camp-de-la-plage";
        public const string Extension = ".json";
        public const int OctetsMaximum = 4 * 1024 * 1024;
        public const int LongueurId = 64;

        /// <summary>Une map a 4 niveaux d'objets et de listes. Des milliers feraient planter la lecture du JSON.</summary>
        const int k_ProfondeurMaximum = 16;

        static readonly Regex k_Id = new("^[a-z0-9]+(-[a-z0-9]+)*\\z", RegexOptions.CultureInvariant);

        /// <summary>Nombre écrit avec trop de décimales par Unity. Les guillemets avant lui écartent le contenu des textes.</summary>
        static readonly Regex k_Decimales = new(@"(?<=[^\\]"": )-?\d+\.\d{6,}(?=,?\n)", RegexOptions.CultureInvariant);

        /// <summary>Maps livrées avec le jeu.</summary>
        public static string DossierDuJeu => Path.Combine(Application.streamingAssetsPath, "Maps");

        /// <summary>Maps ajoutées par le joueur.</summary>
        public static string DossierDuJoueur => Path.Combine(Application.persistentDataPath, "Maps");

        /// <summary>Minuscules sans accent, chiffres et tirets : l'identifiant sert aussi de nom de fichier.</summary>
        public static bool IdValide(string id) => id is { Length: > 0 and <= LongueurId } && k_Id.IsMatch(id);

        /// <exception cref="InvalidDataException">Fichier absent, abîmé ou trop récent. Le message est pour le joueur.</exception>
        public static FichierMap Lire(string chemin)
        {
            var nom = Path.GetFileName(chemin);
            var texte = LireTexte(chemin, nom);
            if (ProfondeurExcessive(texte))
                throw new InvalidDataException($"« {nom} » est illisible : son contenu n'est pas celui d'une map.");

            MapDefinition definition;
            try
            {
                definition = JsonUtility.FromJson<MapDefinition>(texte);
            }
            catch (ArgumentException erreur)
            {
                throw new InvalidDataException($"« {nom} » est illisible : le fichier est abîmé ou incomplet.", erreur);
            }

            if (definition == null || string.IsNullOrEmpty(definition.id))
                throw new InvalidDataException($"« {nom} » est illisible : son contenu n'est pas celui d'une map.");
            if (definition.format > MapDefinition.FormatActuel)
                throw new InvalidDataException($"« {nom} » demande une version plus récente du jeu.");
            if (definition.format < 1)
                throw new InvalidDataException($"« {nom} » a un format inconnu ({definition.format}).");
            if (!IdValide(definition.id))
                throw new InvalidDataException($"« {nom} » a un identifiant de map incorrect.");
            if (nom != definition.id + Extension)
                throw new InvalidDataException($"« {nom} » doit s'appeler « {definition.id}{Extension} », comme la map qu'il contient.");
            return new FichierMap(definition, Empreinte(texte), chemin);
        }

        /// <summary>Cherche une map par son identifiant. Renvoie null si ce PC ne l'a pas.</summary>
        /// <param name="dossiers">Vide : ceux du jeu et du joueur, dans cet ordre.</param>
        /// <exception cref="InvalidDataException">La map est là, mais son fichier est abîmé.</exception>
        public static FichierMap Trouver(string id, params string[] dossiers)
        {
            // L'identifiant peut venir du réseau : sans ce contrôle, « ../../x » sortirait du dossier.
            if (!IdValide(id))
                return null;
            foreach (var dossier in OuParDefaut(dossiers))
            {
                var chemin = Path.Combine(dossier, id + Extension);
                if (File.Exists(chemin))
                    return Lire(chemin);
            }
            return null;
        }

        /// <summary>Toutes les maps lisibles, celles du jeu en premier.</summary>
        /// <param name="erreurs">Reçoit une phrase pour chaque fichier mis de côté.</param>
        /// <param name="dossiers">Vide : ceux du jeu et du joueur, dans cet ordre.</param>
        public static List<FichierMap> Lister(List<string> erreurs = null, params string[] dossiers)
        {
            var maps = new List<FichierMap>();
            foreach (var dossier in OuParDefaut(dossiers))
            {
                foreach (var chemin in Fichiers(dossier, erreurs))
                {
                    try
                    {
                        var map = Lire(chemin);
                        if (maps.Exists(m => m.Definition.id == map.Definition.id))
                            erreurs?.Add($"« {map.Definition.nom} » est ignorée : une autre map a déjà l'identifiant « {map.Definition.id} ».");
                        else
                            maps.Add(map);
                    }
                    catch (InvalidDataException erreur)
                    {
                        erreurs?.Add(erreur.Message);
                    }
                }
            }
            return maps;
        }

        /// <summary>Texte d'un fichier de map, lisible et stable : la même map donne toujours le même texte.</summary>
        public static string EnJson(MapDefinition map) =>
            k_Decimales.Replace(JsonUtility.ToJson(map, true) + "\n", nombre =>
                float.Parse(nombre.Value, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));

        /// <summary>Empreinte d'un fichier de map. Git et les éditeurs changent les fins de ligne : elles ne comptent pas.</summary>
        public static string Empreinte(string texte)
        {
            texte = texte.Replace("\r\n", "\n").Replace('\r', '\n');
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(texte))).Replace("-", "");
        }

        static string LireTexte(string chemin, string nom)
        {
            try
            {
                var fichier = new FileInfo(chemin);
                if (!fichier.Exists)
                    throw new InvalidDataException($"« {nom} » est introuvable.");
                if (fichier.Length > OctetsMaximum)
                    throw new InvalidDataException($"« {nom} » est trop gros : {fichier.Length / 1048576} Mo, pour {OctetsMaximum / 1048576} au plus.");
                return File.ReadAllText(chemin);
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                throw new InvalidDataException($"« {nom} » ne peut pas être lu : {erreur.Message}", erreur);
            }
        }

        static bool ProfondeurExcessive(string json)
        {
            var profondeur = 0;
            var dansUnTexte = false;
            for (var i = 0; i < json.Length; i++)
            {
                switch (json[i])
                {
                    case '\\' when dansUnTexte:
                        i++; // le caractère suivant est protégé, même un guillemet
                        break;
                    case '"':
                        dansUnTexte = !dansUnTexte;
                        break;
                    case '{' or '[' when !dansUnTexte:
                        if (++profondeur > k_ProfondeurMaximum)
                            return true;
                        break;
                    case '}' or ']' when !dansUnTexte:
                        profondeur--;
                        break;
                }
            }
            return false;
        }

        static string[] OuParDefaut(string[] dossiers) =>
            dossiers.Length > 0 ? dossiers : new[] { DossierDuJeu, DossierDuJoueur };

        static string[] Fichiers(string dossier, List<string> erreurs)
        {
            try
            {
                if (!Directory.Exists(dossier))
                    return Array.Empty<string>();
                var chemins = Directory.GetFiles(dossier, "*" + Extension);
                Array.Sort(chemins, StringComparer.Ordinal);
                return chemins;
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                erreurs?.Add($"Le dossier « {dossier} » ne peut pas être lu : {erreur.Message}");
                return Array.Empty<string>();
            }
        }
    }
}
