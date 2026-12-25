using System;
using System.IO;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace ZombieSurvivor.Editeur
{
    /// <summary>Applique les réglages du projet. Peut être relancé sans créer de doublon.</summary>
    public static class ConfigurateurProjet
    {
        const string k_CheminXr = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        const string k_ChargeurOpenXr = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const BuildTargetGroup k_Cible = BuildTargetGroup.Standalone;

        [MenuItem("Tools/Projet/Configurer le projet", priority = 0)]
        public static void Configurer()
        {
            ConfigurerJeu();
            ConfigurerXr();
            AssetDatabase.SaveAssets();
            Debug.Log("Projet configuré.");
        }

        static void ConfigurerJeu()
        {
            PlayerSettings.companyName = "Akrealities";
            PlayerSettings.productName = "ZombieSurvivor";
            // Indispensable en réseau : une fenêtre sans le focus doit continuer à tourner.
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.forceSingleInstance = false;
        }

        static void ConfigurerXr()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget parCible)
                || parCible == null)
            {
                parCible = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(k_CheminXr);
                if (parCible == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(k_CheminXr));
                    parCible = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(parCible, k_CheminXr);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, parCible, true);
            }

            if (!parCible.HasManagerSettingsForBuildTarget(k_Cible))
                parCible.CreateDefaultManagerSettingsForBuildTarget(k_Cible);

            var reglages = parCible.SettingsForBuildTarget(k_Cible);
            // OpenXR ne démarre que si le joueur choisit la VR dans le menu.
            reglages.InitManagerOnStart = false;
            EditorUtility.SetDirty(reglages);

            if (!XRPackageMetadataStore.IsLoaderAssigned(k_ChargeurOpenXr, k_Cible)
                && !XRPackageMetadataStore.AssignLoader(reglages.Manager, k_ChargeurOpenXr, k_Cible))
                throw new InvalidOperationException("Impossible d'activer OpenXR pour Windows.");
            EditorUtility.SetDirty(reglages.Manager);

            FeatureHelpers.RefreshFeatures(k_Cible);
            var openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(k_Cible);
            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(openXr);

            // Quest 3 et 3S : Touch Plus. Le profil Oculus Touch sert de repli aux runtimes plus anciens.
            Activer(MetaQuestTouchPlusControllerProfile.featureId);
            Activer(OculusTouchControllerProfile.featureId);
        }

        static void Activer(string idFonction)
        {
            var fonction = FeatureHelpers.GetFeatureWithIdForBuildTarget(k_Cible, idFonction);
            if (fonction == null)
                throw new InvalidOperationException($"Fonction OpenXR introuvable : {idFonction}");
            fonction.enabled = true;
            EditorUtility.SetDirty(fonction);
        }
    }
}
