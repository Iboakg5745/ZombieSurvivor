using UnityEngine;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Place de chaque matière dans la texture MapDecor, peinte par Outils/textures_maps.py. L'atlas couvre 4 x 4 m.
    /// Les bandes se répètent dans la longueur ; les vignettes, non.
    /// </summary>
    static class Atlas
    {
        public const int Planches = 6;
        public const int Rondins = 2;
        public const int Sacs = 16;
        public const int Coupes = 4;

        const float k_Pixels = 2048f;
        const float k_Metres = 4f;

        /// <summary>Marge en pixels : au loin, la texture réduite mélange les bords des matières voisines.</summary>
        const float k_Marge = 1.5f;

        public static Rect Planche(int i) => Bande(128 * (i % Planches), 128);
        public static Rect Rondin(int i) => Bande(768 + 256 * (i % Rondins), 256);
        public static Rect Toile => Bande(1280, 256);
        public static Rect Sac(int i) => Vignette(i % 8 * 256, 1536 + i / 8 % 2 * 128, 256, 128);
        public static Rect Metal => Bande(1792, 128);
        public static Rect Coupe(int i) => Vignette(i % Coupes * 128, 1920, 128, 128);
        public static Rect Osier => Vignette(512, 1920, 256, 128);
        public static Rect Corde => Vignette(768, 1920, 256, 128);
        public static Rect Peinture => Vignette(1024, 1920, 1024, 128);

        // Les deux moitiés d'une autre texture, MapLueur.
        public static Rect Verre => Rect.MinMaxRect(0f, 0.52f, 1f, 0.98f);
        public static Rect Braises => Rect.MinMaxRect(0f, 0.02f, 1f, 0.48f);

        /// <summary>Longueur en mètres vers position dans une bande.</summary>
        public static float Long(float metres) => metres / k_Metres;

        static Rect Bande(float haut, float hauteur) =>
            Rect.MinMaxRect(0f, 1f - (haut + hauteur - k_Marge) / k_Pixels, 1f, 1f - (haut + k_Marge) / k_Pixels);

        static Rect Vignette(float gauche, float haut, float largeur, float hauteur) => Rect.MinMaxRect(
            (gauche + k_Marge) / k_Pixels, 1f - (haut + hauteur - k_Marge) / k_Pixels,
            (gauche + largeur - k_Marge) / k_Pixels, 1f - (haut + k_Marge) / k_Pixels);
    }
}
