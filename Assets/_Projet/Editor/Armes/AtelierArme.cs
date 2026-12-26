using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Remonte un modèle fabriqué par Outils/Armes : les maillages viennent du FBX, leurs places et les repères
    /// du fichier JSON voisin.
    /// </summary>
    sealed class AtelierArme
    {
        [Serializable]
        sealed class Repere
        {
            public string nom;
            public Vector3 position;
            public Vector3 angles;
        }

        [Serializable]
        sealed class Plan
        {
            public Repere[] pieces;
            public Repere[] reperes;
        }

        readonly string m_Fichier;
        readonly Dictionary<string, Mesh> m_Maillages;
        readonly Dictionary<string, Repere> m_Pieces;
        readonly Dictionary<string, Repere> m_Reperes;
        readonly List<Renderer> m_Proches = new();

        public Transform Racine { get; private set; }

        public AtelierArme(string modele)
        {
            m_Fichier = $"{GenerateurArmes.DossierModeles}/{modele}";
            m_Maillages = AssetDatabase.LoadAllAssetsAtPath($"{m_Fichier}.fbx").OfType<Mesh>().ToDictionary(m => m.name);
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText($"{m_Fichier}.json"));
            m_Pieces = plan.pieces.ToDictionary(p => p.nom);
            m_Reperes = plan.reperes.ToDictionary(r => r.nom);
        }

        public Transform Commencer(string nom) => Racine = new GameObject(nom).transform;

        public Mesh Maillage(string nom) => m_Maillages.TryGetValue(nom, out var maillage)
            ? maillage
            : throw new KeyNotFoundException($"{m_Fichier}.fbx ne contient pas « {nom} ».");

        /// <summary>Position d'un repère. Sert aussi pour une direction ou une course.</summary>
        public Vector3 Point(string nom) => Trouver(nom).position;

        /// <summary>Pièce du modèle, à sa place dans l'arme.</summary>
        public Transform Piece(string nom, Material materiau, Transform parent = null, bool ombre = true)
        {
            var objet = Afficher(nom, Maillage(nom), materiau, parent != null ? parent : Racine, ombre);
            objet.position = m_Pieces[nom].position;
            return objet;
        }

        /// <summary>Maillage venu d'un autre modèle, posé sur un repère de celui-ci.</summary>
        public Transform Ajouter(string nom, Mesh maillage, Material materiau, Transform parent, string repere)
        {
            var objet = Afficher(nom, maillage, materiau, parent, false);
            Poser(objet, Trouver(repere));
            return objet;
        }

        public Transform Reperer(string nomObjet, string repere, Transform parent = null)
        {
            var objet = new GameObject(nomObjet).transform;
            objet.SetParent(parent != null ? parent : Racine, false);
            Poser(objet, Trouver(repere));
            return objet;
        }

        /// <summary>De près, toutes les pièces ; de loin, un seul maillage allégé ; plus loin encore, rien.</summary>
        /// <param name="hauteurProche">Part de la hauteur de l'écran sous laquelle le modèle allégé suffit.</param>
        public void Niveaux(Material materiau, float hauteurProche, float hauteurMinimale)
        {
            var proches = m_Proches.ToArray();
            var lointain = Piece("Lointain", materiau).GetComponent<Renderer>();
            var groupe = Racine.gameObject.AddComponent<LODGroup>();
            groupe.SetLODs(new[] { new LOD(hauteurProche, proches), new LOD(hauteurMinimale, new[] { lointain }) });
            groupe.RecalculateBounds();
        }

        Transform Afficher(string nom, Mesh maillage, Material materiau, Transform parent, bool ombre)
        {
            var objet = new GameObject(nom);
            objet.transform.SetParent(parent, false);
            objet.AddComponent<MeshFilter>().sharedMesh = maillage;
            var rendu = objet.AddComponent<MeshRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.shadowCastingMode = ombre ? ShadowCastingMode.On : ShadowCastingMode.Off;
            m_Proches.Add(rendu);
            return objet.transform;
        }

        static void Poser(Transform objet, Repere repere) =>
            objet.SetPositionAndRotation(repere.position, Quaternion.Euler(repere.angles));

        Repere Trouver(string nom) => m_Reperes.TryGetValue(nom, out var repere)
            ? repere
            : throw new KeyNotFoundException($"{m_Fichier}.json ne contient pas le repère « {nom} ».");
    }
}
