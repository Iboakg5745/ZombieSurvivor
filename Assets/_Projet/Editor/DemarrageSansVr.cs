using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// XR Management demande au moteur de contacter le runtime VR dès le lancement du jeu, même si
    /// InitManagerOnStart est désactivé. Cela pourrait ouvrir SteamVR ou Link chez un joueur sur
    /// écran plat. On retire donc cette ligne de boot.config : OpenXR démarre seulement depuis le menu.
    /// </summary>
    sealed class DemarrageSansVr : IPostprocessBuildWithReport
    {
        const string k_Cle = "xrsdk-pre-init-library";

        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport rapport)
        {
            if (rapport.summary.platform != BuildTarget.StandaloneWindows64)
                return;

            var chemin = Path.Combine(Path.ChangeExtension(rapport.summary.outputPath, null) + "_Data", "boot.config");
            if (!File.Exists(chemin))
                throw new BuildFailedException($"boot.config introuvable : {chemin}");

            var lignes = File.ReadAllLines(chemin);
            File.WriteAllLines(chemin, lignes.Where(ligne => !ligne.StartsWith(k_Cle)));
        }
    }
}
