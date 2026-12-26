using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Couleurs propres à un personnage, rangées dans l'unique valeur que Unity transmet au shader pour chaque rendu.
    /// Tous partagent ainsi le même matériau. À garder en accord avec Personnage.shader.
    /// </summary>
    public static class AspectPersonnage
    {
        /// <param name="tissu">Teinte de l'uniforme.</param>
        /// <param name="accent">Couleur du brassard, de 0 à 7.</param>
        /// <param name="carnation">Teint de la peau, de 0 à 7.</param>
        /// <param name="sang">De 0 à 1.</param>
        /// <param name="salete">De 0 à 1.</param>
        /// <param name="visage">Visage dans l'atlas, de 0 à 2.</param>
        public static uint Composer(Color tissu, int accent, int carnation, float sang, float salete, int visage) =>
            Part(tissu.r, 31) | Part(tissu.g, 31) << 5 | Part(tissu.b, 31) << 10
            | ((uint)accent & 7) << 15 | ((uint)carnation & 7) << 18
            | Part(sang, 7) << 21 | Part(salete, 7) << 24 | ((uint)visage & 3) << 27;

        static uint Part(float x, int maximum) => (uint)Mathf.RoundToInt(Mathf.Clamp01(x) * maximum);
    }
}
