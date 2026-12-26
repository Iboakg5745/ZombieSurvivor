using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.Mock;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Applique les réglages du projet. Relançable : seuls les réglages différents sont touchés,
    /// et le menu les montre avant de remplacer une valeur choisie à la main.
    /// </summary>
    public static class ConfigurateurProjet
    {
        sealed class Reglage
        {
            public readonly string Nom;
            public readonly Func<bool> EstCorrect;
            public readonly Action Appliquer;

            public Reglage(string nom, Func<bool> estCorrect, Action appliquer)
            {
                Nom = nom;
                EstCorrect = estCorrect;
                Appliquer = appliquer;
            }
        }

        const string k_CheminXr = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        const string k_ChargeurOpenXr = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const string k_Societe = "Akrealities";
        const string k_Jeu = "ZombieSurvivor";
        const string k_QualitePc = "PC";
        const BuildTargetGroup k_Cible = BuildTargetGroup.Standalone;

        static readonly Reglage[] k_Reglages =
        {
            new($"Société : {k_Societe}",
                () => PlayerSettings.companyName == k_Societe, () => PlayerSettings.companyName = k_Societe),
            new($"Nom du jeu : {k_Jeu}",
                () => PlayerSettings.productName == k_Jeu, () => PlayerSettings.productName = k_Jeu),
            // Indispensable en réseau : une fenêtre sans le focus doit continuer à tourner.
            new("Le jeu continue quand sa fenêtre n'a pas le focus",
                () => PlayerSettings.runInBackground, () => PlayerSettings.runInBackground = true),
            new("Fenêtre redimensionnable",
                () => PlayerSettings.resizableWindow, () => PlayerSettings.resizableWindow = true),
            new("Plusieurs instances possibles sur le même PC",
                () => !PlayerSettings.forceSingleInstance, () => PlayerSettings.forceSingleInstance = false),
            // Sans elle, un simple menu occupe toute la carte graphique. La VR l'ignore : le casque impose son rythme.
            new("Synchronisation verticale sur PC",
                () => VSyncPc() == 1, () => VSyncPc(1)),
            new("Couches Map et Joueur", () => Couches.Toutes.All(c => LayerMask.LayerToName(c.Numero) == c.Nom), NommerLesCouches),
            new("Gabarit des zombies pour la navigation", () => Gabarit(false), () => Gabarit(true)),
            new("Brume volumétrique compilée", () => GenerateurRendu.BrumeCompilee, GenerateurRendu.CompilerBrume),
            new("Fonctions du rendu et étalonnage", GenerateurRendu.EstPret, GenerateurRendu.Preparer),
            // L'ordre compte : les réglages suivants modifient ce que celui-ci crée.
            new("OpenXR installé pour Windows, démarré seulement depuis le menu du jeu", OpenXrEstInstalle, InstallerOpenXr),
            new("Rendu VR en Single Pass Instanced",
                () => ReglagesOpenXr != null && ReglagesOpenXr.renderMode == OpenXRSettings.RenderMode.SinglePassInstanced,
                () =>
                {
                    ReglagesOpenXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                    EditorUtility.SetDirty(ReglagesOpenXr);
                }),
            new("Manettes Touch Plus (Quest 3 et 3S)",
                () => EstActive(MetaQuestTouchPlusControllerProfile.featureId),
                () => Activer(MetaQuestTouchPlusControllerProfile.featureId)),
            new("Manettes Oculus Touch (logiciels VR plus anciens)",
                () => EstActive(OculusTouchControllerProfile.featureId),
                () => Activer(OculusTouchControllerProfile.featureId)),
            // Laissé actif par un test, il remplacerait le vrai casque, y compris dans le build.
            new("Casque simulé désactivé",
                () => !EstActive(MockRuntime.featureId), () => Activer(MockRuntime.featureId, false))
        };

        static OpenXRSettings ReglagesOpenXr => OpenXRSettings.GetSettingsForBuildTargetGroup(k_Cible);

        /// <summary>Les réglages qui ne correspondent pas à ceux du projet.</summary>
        public static IReadOnlyList<string> Differences() =>
            k_Reglages.Where(r => !r.EstCorrect()).Select(r => r.Nom).ToArray();

        [MenuItem("Tools/Projet/Configurer le projet", priority = 0)]
        static void ConfigurerDepuisMenu()
        {
            var differences = Differences();
            if (differences.Count > 0 && !EditorUtility.DisplayDialog("Configurer le projet",
                    $"Ces réglages vont être remplacés :\n\n- {string.Join("\n- ", differences)}", "Remplacer", "Annuler"))
                return;

            Configurer();
        }

        public static void Configurer()
        {
            var nombre = 0;
            foreach (var reglage in k_Reglages)
            {
                if (reglage.EstCorrect())
                    continue;
                reglage.Appliquer();
                nombre++;
                Debug.Log($"Réglage appliqué. {reglage.Nom}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Projet configuré, {nombre} réglage(s) modifié(s).");
        }

        static int VSyncPc(int? valeur = null)
        {
            var actuel = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, k_QualitePc), false);
            if (valeur.HasValue)
                QualitySettings.vSyncCount = valeur.Value;
            var resultat = QualitySettings.vSyncCount;
            QualitySettings.SetQualityLevel(actuel, false);
            return resultat;
        }

        static void NommerLesCouches()
        {
            var reglages = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var couches = reglages.FindProperty("layers");
            foreach (var (numero, nom) in Couches.Toutes)
                couches.GetArrayElementAtIndex(numero).stringValue = nom;
            reglages.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Taille du seul type de marcheur. Avec la marche d'origine, 0,75 m, les zombies monteraient sur les caisses.
        /// </summary>
        static bool Gabarit(bool appliquer)
        {
            var reglages = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var type = reglages.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            var correct = true;
            foreach (var (nom, valeur) in new[] { ("agentRadius", 0.35f), ("agentHeight", 1.8f), ("agentClimb", 0.35f), ("agentSlope", 45f) })
            {
                var champ = type.FindPropertyRelative(nom);
                correct &= Mathf.Approximately(champ.floatValue, valeur);
                if (appliquer)
                    champ.floatValue = valeur;
            }
            reglages.ApplyModifiedPropertiesWithoutUndo();
            return correct;
        }

        static bool OpenXrEstInstalle()
        {
            var reglages = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(k_Cible);
            return reglages != null && reglages.Manager != null && !reglages.InitManagerOnStart
                && XRPackageMetadataStore.IsLoaderAssigned(k_ChargeurOpenXr, k_Cible);
        }

        static void InstallerOpenXr()
        {
            // Le fichier du projet d'abord : le réglage actif peut désigner un fichier de test disparu.
            var parCible = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(k_CheminXr);
            if (parCible == null && !EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out parCible))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(k_CheminXr));
                parCible = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(parCible, k_CheminXr);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, parCible, true);

            if (!parCible.HasManagerSettingsForBuildTarget(k_Cible))
                parCible.CreateDefaultManagerSettingsForBuildTarget(k_Cible);

            var reglages = parCible.SettingsForBuildTarget(k_Cible);
            reglages.InitManagerOnStart = false;
            EditorUtility.SetDirty(reglages);

            if (!XRPackageMetadataStore.IsLoaderAssigned(k_ChargeurOpenXr, k_Cible)
                && !XRPackageMetadataStore.AssignLoader(reglages.Manager, k_ChargeurOpenXr, k_Cible))
                throw new InvalidOperationException("Impossible d'activer OpenXR pour Windows.");
            EditorUtility.SetDirty(reglages.Manager);
            FeatureHelpers.RefreshFeatures(k_Cible);
        }

        static bool EstActive(string idFonction)
        {
            var fonction = FeatureHelpers.GetFeatureWithIdForBuildTarget(k_Cible, idFonction);
            return fonction != null && fonction.enabled;
        }

        static void Activer(string idFonction, bool active = true)
        {
            var fonction = FeatureHelpers.GetFeatureWithIdForBuildTarget(k_Cible, idFonction);
            if (fonction == null)
                throw new InvalidOperationException($"Fonction OpenXR introuvable : {idFonction}");
            fonction.enabled = active;
            EditorUtility.SetDirty(fonction);
        }
    }
}
