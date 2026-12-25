using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Retient l'empreinte de chaque fichier généré. Si le fichier a changé depuis,
    /// c'est qu'il a été modifié à la main : le générateur doit prévenir avant d'écraser.
    /// </summary>
    public sealed class RegistreGeneration
    {
        public const string CheminParDefaut = "ProjectSettings/GenerationProjet.json";

        [Serializable]
        sealed class Entree
        {
            public string chemin;
            public string empreinte;
        }

        [Serializable]
        sealed class Donnees
        {
            public List<Entree> fichiers = new();
        }

        readonly string m_CheminRegistre;
        readonly Donnees m_Donnees;

        public RegistreGeneration(string cheminRegistre = CheminParDefaut)
        {
            m_CheminRegistre = cheminRegistre;
            m_Donnees = Lire(cheminRegistre);
        }

        static Donnees Lire(string chemin)
        {
            if (!File.Exists(chemin))
                return new Donnees();
            try
            {
                return JsonUtility.FromJson<Donnees>(File.ReadAllText(chemin)) ?? new Donnees();
            }
            catch (ArgumentException)
            {
                // Sans registre, tout fichier passe pour modifié à la main : rien n'est écrasé sans accord.
                Debug.LogWarning($"Registre de génération illisible : {chemin}");
                return new Donnees();
            }
        }

        /// <summary>Vrai si le fichier existe et ne correspond pas à la dernière génération connue.</summary>
        public bool ModifieALaMain(string chemin)
        {
            if (!File.Exists(chemin))
                return false;
            var entree = m_Donnees.fichiers.Find(e => e.chemin == chemin);
            return entree == null || entree.empreinte != Empreinte(chemin);
        }

        public void Enregistrer(string chemin)
        {
            var entree = m_Donnees.fichiers.Find(e => e.chemin == chemin);
            if (entree == null)
            {
                entree = new Entree { chemin = chemin };
                m_Donnees.fichiers.Add(entree);
            }
            entree.empreinte = Empreinte(chemin);
            File.WriteAllText(m_CheminRegistre, JsonUtility.ToJson(m_Donnees, true) + "\n");
        }

        static string Empreinte(string chemin)
        {
            // Git peut changer les fins de ligne : elles ne comptent pas comme une modification.
            var texte = File.ReadAllText(chemin).Replace("\r\n", "\n");
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(texte))).Replace("-", "");
        }
    }
}
