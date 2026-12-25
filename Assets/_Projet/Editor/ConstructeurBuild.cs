using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZombieSurvivor.Editeur
{
    /// <summary>Build Windows 64 bits, depuis le menu ou avec -executeMethod.</summary>
    public static class ConstructeurBuild
    {
        public const string CheminExecutable = "Builds/Windows/ZombieSurvivor.exe";

        [MenuItem("Tools/Projet/Construire le build Windows", priority = 40)]
        public static void Windows()
        {
            var rapport = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = CheminExecutable,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            });

            var resume = rapport.summary;
            if (resume.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Build échoué : {resume.totalErrors} erreur(s).");
            Debug.Log($"Build réussi : {CheminExecutable}, {resume.totalSize / 1048576} Mo, {resume.totalTime.TotalSeconds:F0} s");
        }
    }
}
