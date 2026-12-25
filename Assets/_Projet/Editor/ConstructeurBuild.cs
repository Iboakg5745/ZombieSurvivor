using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvivor.Editeur
{
    /// <summary>Build Windows 64 bits, depuis le menu ou avec -executeMethod.</summary>
    public static class ConstructeurBuild
    {
        public const string CheminExecutable = "Builds/Windows/ZombieSurvivor.exe";
        const string k_Debogage = "Builds/Debogage";

        [MenuItem("Tools/Projet/Construire le build Windows", priority = 40)]
        static void DepuisMenu()
        {
            // Le package Entities pose aussi cette question, mais il ignore la réponse « Annuler ».
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Windows();
        }

        public static void Windows()
        {
            var differences = ConfigurateurProjet.Differences();
            if (differences.Count > 0)
                throw new BuildFailedException(
                    $"Réglages à remettre avec Tools/Projet/Configurer le projet :\n- {string.Join("\n- ", differences)}");

            // Sans scène dans la liste, Unity construirait la scène ouverte dans l'éditeur.
            var scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes);
            if (scenes.FirstOrDefault() != GenerateurMenu.CheminScene)
                throw new BuildFailedException(
                    $"{GenerateurMenu.CheminScene} doit être la première scène du build. Lance Tools/Projet/Générer la scène du menu.");

            var rapport = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = CheminExecutable,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            });
            OublierLEtatDuBuild();

            if (rapport == null || rapport.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Build échoué : {rapport?.summary.totalErrors} erreur(s).");

            RangerLeDebogage();
            var resume = rapport.summary;
            Debug.Log($"Build réussi : {CheminExecutable}, {resume.totalSize / 1048576} Mo, {resume.totalTime.TotalSeconds:F0} s");
        }

        /// <summary>Un build remplit deux fichiers de réglages avec des données temporaires. Sans cela, Git les croit modifiés.</summary>
        static void OublierLEtatDuBuild()
        {
            PlayerSettings.SetPreloadedAssets(PlayerSettings.GetPreloadedAssets().Where(a => a != null).ToArray());
            EditorUtility.SetDirty(GraphicsSettings.GetGraphicsSettings());
            foreach (var chemin in AssetDatabase.FindAssets("t:UniversalRenderPipelineGlobalSettings", new[] { "Assets" })
                         .Select(AssetDatabase.GUIDToAssetPath))
                EditorUtility.SetDirty(AssetDatabase.LoadMainAssetAtPath(chemin));
            AssetDatabase.SaveAssets();
        }

        /// <summary>Unity dépose à côté du jeu des fichiers à garder pour analyser un plantage, mais à ne pas distribuer.</summary>
        static void RangerLeDebogage()
        {
            foreach (var dossier in Directory.GetDirectories(Path.GetDirectoryName(CheminExecutable)))
            {
                if (!dossier.EndsWith("DontShipItWithYourGame") && !dossier.EndsWith("DoNotShip"))
                    continue;
                var destination = Path.Combine(k_Debogage, Path.GetFileName(dossier));
                if (Directory.Exists(destination))
                    Directory.Delete(destination, true);
                Directory.CreateDirectory(k_Debogage);
                Directory.Move(dossier, destination);
            }
        }
    }
}
