using UnityEngine;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>Morceau d'une matière : laquelle, où la lire, et de quelle teinte.</summary>
    readonly struct Zone
    {
        public static readonly Color Neutre = new(0.5f, 0.5f, 0.5f);

        public readonly Surface Surface;
        public readonly Color Teinte;
        readonly Rect m_Place;

        public Zone(Surface surface, float gauche = 0f, float bas = 0f, float largeur = 1f, float hauteur = 1f, Color? teinte = null)
        {
            Surface = surface;
            m_Place = new Rect(gauche, bas, largeur, hauteur);
            Teinte = teinte ?? Neutre;
        }

        public Zone Teinter(float r, float v, float b) => new(Surface, m_Place.x, m_Place.y, m_Place.width, m_Place.height, new Color(r, v, b));

        public float xMin => m_Place.xMin;
        public float xMax => m_Place.xMax;
        public float yMin => m_Place.yMin;
        public float yMax => m_Place.yMax;
        public float width => m_Place.width;
        public float height => m_Place.height;

        /// <summary>Se répète dans sa longueur.</summary>
        public bool Repete => m_Place.width >= 1f;

        /// <summary>Longueur en mètres vers longueur de texture.</summary>
        public float Long(float metres) => metres / Surfaces.Metres(Surface);

        /// <summary>Position dans la texture, avec le numéro de la matière.</summary>
        public Vector3 Point(float u, float v) => new(u, v, (int)Surface);

        /// <summary>Position donnée entre 0 et 1 dans le morceau.</summary>
        public Vector3 Dans(float u, float v) =>
            Point(Mathf.LerpUnclamped(xMin, xMax, u), Mathf.LerpUnclamped(yMin, yMax, v));
    }

    /// <summary>Morceaux de matière utilisés par les pièces.</summary>
    static class Atlas
    {
        public const int Planches = 8;
        public const int Coupes = 4;
        public const int Sacs = 16;

        /// <summary>Une planche parmi les huit de la texture, sans son joint.</summary>
        public static Zone Planche(int i) => new(Surface.Planches, 0f, (i % Planches + 0.05f) / Planches, 1f, 0.9f / Planches);

        /// <summary>Un tronc : la texture entière fait le tour des gros, une moitié suffit aux perches.</summary>
        public static Zone Rondin(float rayon, int i) => rayon > 0.085f ? new(Surface.Rondin) : new(Surface.Rondin, 0f, i % 4 * 0.25f, 1f, 0.42f);

        public static Zone Toile => new(Surface.Toile);
        public static Zone Sac(int i) => new(Surface.Jute, i * 0.13f, i * 0.29f, 1f, 0.7f);
        public static Zone Metal => new(Surface.MetalPeint, 0f, 0.1f, 1f, 0.12f, new Color(0.40f, 0.40f, 0.42f));
        public static Zone Acier => new(Surface.Acier, 0f, 0f, 1f, 0.2f);
        public static Zone Fer => new(Surface.Rouille, 0f, 0.3f, 1f, 0.1f);
        public static Zone Coupe(int i) => new(Surface.BoisDeBout, i % 2 * 0.5f, i / 2 % 2 * 0.5f, 0.5f, 0.5f);
        public static Zone Osier => new(Surface.CordeOsier, 0f, 0.01f, 1f, 0.48f);
        public static Zone Corde => new(Surface.CordeOsier, 0f, 0.51f, 1f, 0.48f);
        public static Zone Peinture => new(Surface.Peinture, 0f, 0.05f, 1f, 0.2f, new Color(0.13f, 0.17f, 0.14f));

        // Les deux moitiés d'une autre texture, MapLueur.
        public static Zone Verre => new(0, 0f, 0.52f, 1f, 0.46f);
        public static Zone Braises => new(0, 0f, 0.02f, 1f, 0.46f);
    }
}
