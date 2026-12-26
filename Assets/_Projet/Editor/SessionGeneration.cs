using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Écriture de fichiers par un générateur de Tools/Projet. Un fichier retouché à la main n'est jamais remplacé
    /// sans accord : depuis le menu, la question est posée ; depuis un script, le fichier est gardé.
    /// </summary>
    public sealed class SessionGeneration
    {
        readonly RegistreGeneration m_Registre = new();
        readonly bool m_Ecraser;

        /// <param name="ecraser">Remplace aussi les fichiers modifiés à la main.</param>
        public SessionGeneration(bool ecraser = false) => m_Ecraser = ecraser;

        /// <summary>
        /// Session lancée depuis un menu : si des fichiers ont été retouchés, demande quoi en faire.
        /// Renvoie null si l'utilisateur annule.
        /// </summary>
        /// <param name="chemins">Fichiers que le générateur va écrire.</param>
        public static SessionGeneration DepuisMenu(IEnumerable<string> chemins)
        {
            var registre = new RegistreGeneration();
            var modifies = chemins.Where(registre.ModifieALaMain).ToArray();
            if (modifies.Length == 0)
                return new SessionGeneration();

            return EditorUtility.DisplayDialogComplex("Fichiers modifiés à la main",
                    $"Ces fichiers ont changé depuis leur génération :\n\n- {string.Join("\n- ", modifies.Take(15))}",
                    "Garder mes versions", "Annuler", "Tout remplacer") switch
                {
                    0 => new SessionGeneration(),
                    2 => new SessionGeneration(true),
                    _ => null
                };
        }

        /// <summary>Faux si le fichier a été retouché et doit être gardé.</summary>
        public bool PeutEcrire(string chemin)
        {
            if (m_Ecraser || !m_Registre.ModifieALaMain(chemin))
                return true;
            Debug.Log($"Gardé, car modifié à la main : {chemin}");
            return false;
        }

        /// <summary>Retient l'état actuel du fichier comme étant celui du générateur.</summary>
        public void Noter(string chemin) => m_Registre.Enregistrer(chemin);

        /// <summary>Crée un asset de données ou met à jour celui qui existe, en gardant son identifiant Unity.</summary>
        public T Donnees<T>(string chemin, Action<T> remplir) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            if (asset != null && !PeutEcrire(chemin))
                return asset;

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                PreparerDossier(chemin);
                AssetDatabase.CreateAsset(asset, chemin);
            }
            remplir(asset);
            return Finir(asset, chemin);
        }

        /// <summary>Enregistre un objet de scène temporaire comme prefab, puis le détruit.</summary>
        public GameObject Prefab(GameObject objet, string chemin)
        {
            try
            {
                var existant = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                if (existant != null && !PeutEcrire(chemin))
                    return existant;

                PreparerDossier(chemin);
                var prefab = PrefabUtility.SaveAsPrefabAsset(objet, chemin);
                Noter(chemin);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(objet);
            }
        }

        public Mesh Maillage(Mesh maillage, string chemin)
        {
            var existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant == null)
            {
                PreparerDossier(chemin);
                AssetDatabase.CreateAsset(maillage, chemin);
                return Finir(maillage, chemin);
            }

            if (!PeutEcrire(chemin))
                return existant;
            maillage.name = existant.name;
            EditorUtility.CopySerialized(maillage, existant); // garde l'identifiant : les prefabs restent liés
            Object.DestroyImmediate(maillage);
            return Finir(existant, chemin);
        }

        /// <param name="regler">Réglages en plus de la couleur et du lissage, par exemple une texture.</param>
        public Material Materiau(string chemin, Color couleur, float lissage = 0.15f, Action<Material> regler = null,
            string shader = "Universal Render Pipeline/Lit")
        {
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null && !PeutEcrire(chemin))
                return materiau;

            if (materiau == null)
            {
                materiau = new Material(Shader.Find(shader));
                PreparerDossier(chemin);
                AssetDatabase.CreateAsset(materiau, chemin);
            }
            materiau.shader = Shader.Find(shader);
            materiau.enableInstancing = true;
            if (materiau.HasColor("_BaseColor"))
                materiau.SetColor("_BaseColor", couleur);
            if (materiau.HasFloat("_Smoothness"))
                materiau.SetFloat("_Smoothness", lissage);
            regler?.Invoke(materiau);
            return Finir(materiau, chemin);
        }

        /// <summary>Asset obligatoire : échoue clairement s'il manque.</summary>
        public static T Charger<T>(string chemin) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            return asset != null ? asset : throw new FileNotFoundException($"Asset introuvable : {chemin}");
        }

        T Finir<T>(T asset, string chemin) where T : Object
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Noter(chemin);
            return asset;
        }

        static void PreparerDossier(string chemin) => Directory.CreateDirectory(Path.GetDirectoryName(chemin));
    }
}
