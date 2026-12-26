namespace ZombieSurvivor.Maps
{
    /// <summary>Matières du décor, dans l'ordre des cases de Outils/Matieres/surfaces.py.</summary>
    public enum Surface
    {
        Boue, TerreSeche, Sable, HerbeMorte, Gravier, Beton, Roche, RocheLisse,
        Brique, Enduit, PierreTaillee, ToleOndulee, Planches, Carrelage, Plancher, MetalPeint,
        Rondin, BoisDeBout, Jute, Toile, Acier, CordeOsier, Tuiles, Paves,
        Rouille, Coque, BoisBrule, Galets, BoueDetrempee, Peinture, Dalles, Linge
    }

    public static class Surfaces
    {
        public const int Nombre = 32;

        /// <summary>Largeur, en mètres, couverte par une case de texture.</summary>
        static readonly float[] k_Metres =
        {
            2.5f, 2.6f, 2.4f, 2f, 1.4f, 3f, 3.2f, 3f,
            2.1f, 3f, 2.8f, 2f, 2f, 1.2f, 1.6f, 2f,
            2f, 0.5f, 0.5f, 1.6f, 1.2f, 0.5f, 2f, 1.6f,
            1.5f, 3f, 1.5f, 1.5f, 2.6f, 1.6f, 1.8f, 1.6f
        };

        public static float Metres(Surface surface) => k_Metres[(int)surface];

        public static float Metres(float couche) => k_Metres[(int)(couche + 0.5f) & 31];
    }
}
