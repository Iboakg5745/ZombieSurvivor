using UnityEngine.Rendering.Universal;

namespace ZombieSurvivor.Rendu
{
    /// <summary>Les trois qualités d'ombre de contact.</summary>
    static class ReglageOcclusion
    {
        /// <param name="qualite">0 aucune, 1 rapide, 2 fine.</param>
        public static void Regler(this ScreenSpaceAmbientOcclusionVolumeOverride occlusion, int qualite)
        {
            occlusion.intensity = qualite switch { 0 => 0f, 1 => 1.6f, _ => 2.1f };
            occlusion.radius = qualite >= 2 ? 0.55f : 0.4f;
            occlusion.mode = qualite >= 2 ? ScreenSpaceAmbientOcclusionMode.GTAO : ScreenSpaceAmbientOcclusionMode.SSAO;
        }
    }
}
