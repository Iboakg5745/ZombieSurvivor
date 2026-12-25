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

            var lignes = File.ReadAllLines(chemin).Where(ligne => !ligne.StartsWith(k_Cle)).ToArray();
            File.WriteAllLines(chemin, lignes);

            // Une mise à jour du package peut renommer cette ligne : mieux vaut un build refusé que Link ouvert chez tout le monde.
            var suspecte = lignes.FirstOrDefault(ligne => ligne.StartsWith("xrsdk") || ligne.Contains("pre-init"));
            if (suspecte != null)
                throw new BuildFailedException($"boot.config démarre encore la VR au lancement : {suspecte}");
        }
    }
}
