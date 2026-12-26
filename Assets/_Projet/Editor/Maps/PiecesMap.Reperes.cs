using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvivor.Editeur.Maps
{
    // Signes d'une seule couleur vive, hors du catalogue des maps. Origine à la pointe.
    static partial class PiecesMap
    {
        /// <param name="Traverse">Visible à travers les murs.</param>
        public static (ModelePiece Modele, Color Couleur, bool Traverse)[] Reperes() => new[]
        {
            (Signe("repere-lieu", "Repère de lieu", Fleche), new Color(0.35f, 0.9f, 1.7f), true),
            (Signe("repere-danger", "Repère de danger", Exclamation), new Color(1.9f, 0.4f, 0.2f), true),
            (Signe("repere-objet", "Repère d'objet", Losange), new Color(1.6f, 1.25f, 0.35f), true),
            (Signe("cible-obus", "Impact d'un obus", Cible), new Color(1.8f, 0.3f, 0.12f, 0.85f), false)
        };

        static ModelePiece Signe(string id, string nom, System.Action<Sculpteur> dessin) => new(id, nom, dessin) { Ombre = ShadowCastingMode.Off };

        static void Fleche(Sculpteur s) => s.Tour(new[]
        {
            new Vector2(0.001f, 0f), new Vector2(0.3f, 0.42f), new Vector2(0.11f, 0.42f), new Vector2(0.11f, 0.95f), new Vector2(0.001f, 0.95f)
        }, 4, _ => Atlas.Metal, false);

        static void Exclamation(Sculpteur s)
        {
            Globe(s, new Vector3(0f, 0.1f, 0f), 0.1f, Atlas.Metal);
            s.Tour(new[]
            {
                new Vector2(0.001f, 0.28f), new Vector2(0.06f, 0.28f), new Vector2(0.14f, 0.95f), new Vector2(0.001f, 1f)
            }, 8, _ => Atlas.Metal, false);
        }

        static void Losange(Sculpteur s) => s.Tour(new[]
        {
            new Vector2(0.001f, 0f), new Vector2(0.3f, 0.42f), new Vector2(0.001f, 0.84f)
        }, 4, _ => Atlas.Metal, false);

        /// <summary>Cercle de 1 m de rayon à plat, avec quatre traits vers le centre.</summary>
        static void Cible(Sculpteur s)
        {
            Anneau(s, 0f, 1f, 0.94f, 1f, 48);
            Anneau(s, 0f, 1f, 0.05f, 0.09f, 12);
            for (var i = 0; i < 4; i++)
                Anneau(s, i / 4f - 0.004f, i / 4f + 0.004f, 0.55f, 0.94f, 1);
        }

        static void Anneau(Sculpteur s, float debut, float fin, float dedans, float dehors, int cotes) => s.Surface(cotes, 1, (u, v) =>
        {
            var angle = Mathf.LerpUnclamped(debut, fin, u) * 2f * Mathf.PI;
            var rayon = Mathf.LerpUnclamped(dedans, dehors, v);
            return new Vector3(Mathf.Cos(angle) * rayon, 0f, Mathf.Sin(angle) * rayon);
        }, (u, v) => new Vector2(u, v), -1);
    }
}
