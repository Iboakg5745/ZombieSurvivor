using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static ZombieSurvivor.Editeur.Maps.Sculpteur;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Dessin de toutes les pièces de décor, en mètres. Origine au centre de la base ; un mur est centré sur une ligne
    /// de la grille, le long de X, et sa face principale regarde vers +Z.
    /// </summary>
    static partial class PiecesMap
    {
        /// <summary>Hauteur des murs. Un joueur saute d'un mètre, et rien de plus haut que 1,1 m ne permet de monter.</summary>
        const float k_Mur = 3f;

        const float k_Rang = 0.185f;

        public static ModelePiece[] Toutes() => Decor().Concat(Machines()).ToArray();

        static ModelePiece[] Decor() => new ModelePiece[]
        {
            new("sol-terre", "Sol de terre", SolTerre, new Boite(0f, -0.25f, 0f, 4f, 0.5f, 4f)) { Praticable = true, Ombre = ShadowCastingMode.Off },
            new("sol-planches", "Plancher", SolPlanches, new Boite(0f, -0.1f, 0f, 2f, 0.3f, 2f)) { Praticable = true, Ombre = ShadowCastingMode.Off },
            new("caillebotis", "Caillebotis", Caillebotis) { Ombre = ShadowCastingMode.Off },
            new("rampe", "Rampe", Rampe, new Boite(0f, 0.5f - 0.1789f, 0.0894f, 2f, 0.4f, 2.236f, -26.565f)) { Praticable = true },

            new("mur-rondins", "Palissade", MurRondins, Boite.AuSol(2f, k_Mur, 0.4f)),
            new("mur-rondins-b", "Palissade, variante", MurRondins, Boite.AuSol(2f, k_Mur, 0.4f)),
            new("mur-planches", "Mur de planches", MurPlanches, Boite.AuSol(2f, k_Mur, 0.4f)),
            new("mur-planches-b", "Mur de planches, variante", MurPlanches, Boite.AuSol(2f, k_Mur, 0.4f)),
            new("mur-sacs", "Mur de sacs et de tôle", MurSacs, Boite.AuSol(2f, k_Mur, 0.5f)),
            new("mur-meurtriere", "Mur à meurtrière", MurMeurtriere,
                new Boite(0f, 0.56f, 0f, 2f, 1.12f, 0.5f), new Boite(0f, 2.45f, 0f, 2f, 1.1f, 0.4f),
                new Boite(-0.87f, 1.5f, 0f, 0.26f, 0.8f, 0.4f), new Boite(0.87f, 1.5f, 0f, 0.26f, 0.8f, 0.4f)),
            // Une seule face : l'autre est dans la terre.
            new("talus", "Talus de tranchée", Talus, Boite.AuSol(2f, k_Mur, 0.8f)) { Ombre = ShadowCastingMode.TwoSided },
            new("clayonnage", "Clayonnage de soutènement", Clayonnage, Boite.AuSol(2f, 1f, 0.4f)) { Ombre = ShadowCastingMode.Off },
            new("remblai", "Remblai", Remblai, Boite.AuSol(2f, 2.6f, 2f)),
            new("poteau-angle", "Poteau d'angle", PoteauAngle, Boite.AuSol(0.5f, k_Mur, 0.5f)),
            new("talus-angle", "Angle de talus", TalusAngle, Boite.AuSol(0.9f, k_Mur, 0.9f)),

            new("parapet-sacs", "Parapet de sacs", ParapetSacs, Boite.AuSol(2f, 1.08f, 0.5f)),
            new("barbeles", "Barbelés", Barbeles, Boite.AuSol(2f, 1.05f, 0.5f)),
            new("gabion", "Gabion", Gabion, Boite.AuSol(0.72f, 1.05f, 0.72f)),

            new("tente", "Tente", Tente, Boite.AuSol(3.5f, 2.7f, 5f)),
            new("tente-conique", "Tente conique", TenteConique, Octogone(1.95f, 2.9f)),
            new("abri", "Abri", Abri,
                new Boite(-1.8f, 1.25f, 0f, 0.4f, 2.5f, 4f), new Boite(1.8f, 1.25f, 0f, 0.4f, 2.5f, 4f),
                new Boite(0f, 1.25f, -1.8f, 3.2f, 2.5f, 0.4f), new Boite(0f, 2.75f, 0f, 4f, 0.6f, 4f),
                new Boite(-1.25f, 1.25f, 1.8f, 0.7f, 2.5f, 0.4f), new Boite(1.25f, 1.25f, 1.8f, 0.7f, 2.5f, 0.4f),
                new Boite(0f, 2.32f, 1.8f, 1.8f, 0.36f, 0.4f)),

            new("caisses", "Caisses empilées", Caisses,
                new Boite(0f, 0.25f, 0f, 1.3f, 0.5f, 0.8f), new Boite(0.05f, 0.71f, 0f, 0.8f, 0.42f, 0.62f)),
            new("caisse-munitions", "Caisse de munitions", CaisseMunitions, Boite.AuSol(0.62f, 0.3f, 0.36f)),
            new("tonneaux", "Tonneaux", Tonneaux, Boite.AuSol(1.3f, 0.9f, 0.66f)),
            new("charrette", "Charrette", Charrette, Boite.AuSol(1.5f, 1.05f, 2.2f)),
            new("barque", "Barque retournée", Barque, new Boite(0f, 0.42f, 0f, 1.5f, 0.84f, 4.6f)),

            new("poteau-lanterne", "Poteau à lanterne", PoteauLanterne, new Boite(0f, 1.35f, 0f, 0.2f, 2.7f, 0.2f)),
            // Sans ombre : son feu éclaire depuis l'intérieur du panier.
            new("brasero", "Brasero", Brasero, Boite.AuSol(0.6f, 0.85f, 0.6f)) { Flamme = new Vector3(0f, 0.8f, 0f), Ombre = ShadowCastingMode.Off },
            new("panneau-arme", "Panneau d'arme murale", PanneauArme)
                { Arme = new Pose(new Vector3(0f, 1.42f, 0.36f), Quaternion.LookRotation(Vector3.right)) },
            new("porte-debris", "Débris", null, Boite.AuSol(3f, 2.6f, 0.9f)) { Porte = DebrisPorte() },

            new("arbre-mort", "Arbre mort", ArbreMort, Boite.AuSol(0.5f, 3f, 0.5f)),
            new("colline", "Colline au loin", Colline) { Ombre = ShadowCastingMode.Off }
        };

        static Boite[] Octogone(float apotheme, float hauteur)
        {
            var boites = new Boite[4];
            var cote = 2f * apotheme * Mathf.Tan(22.5f * Mathf.Deg2Rad);
            for (var i = 0; i < 4; i++)
                boites[i] = new Boite(0f, hauteur / 2f, 0f, 2f * apotheme, hauteur, cote, 0f, i * 45f);
            return boites;
        }

        // ---------------------------------------------------------------- Sols

        static void SolTerre(Sculpteur s) => s.Surface(8, 8, (u, v) =>
        {
            // Relief nul au bord : les dalles se raccordent, quelle que soit leur rotation.
            var bord = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 5f);
            return new Vector3((u - 0.5f) * 4f, (Bruit(u * 5f, 3f, v * 5f) - 0.55f) * 0.07f * bord, (v - 0.5f) * 4f);
        }, (u, v) => new Vector2(u, v), 1, Matiere.Terre);

        static void SolPlanches(Sculpteur s)
        {
            for (var i = 0; i < 8; i++)
                s.Planche(Pose(-0.875f + i * 0.25f, 0.03f + s.Entre(-0.004f, 0.004f), 0f, 0f, 90f, s.Entre(-0.4f, 0.4f)),
                    1.99f, 0.243f, 0.04f);
        }

        static void Caillebotis(Sculpteur s)
        {
            foreach (var z in new[] { -0.3f, 0.3f })
                s.Planche(Pose(0f, 0.01f, z), 2f, 0.08f, 0.05f, 1);
            for (var i = 0; i < 13; i++)
                s.Planche(Pose(-0.92f + i * 0.153f, 0.045f, s.Entre(-0.015f, 0.015f), 0f, 90f + s.Entre(-2.5f, 2.5f), 0f),
                    0.84f, 0.105f, 0.022f, s.Tirer(3) == 0 ? 4 : 1, 0f);
        }

        static void Rampe(Sculpteur s)
        {
            float Haut(float v) => v + (Bruit(v * 6f, 1f, 7f) - 0.5f) * 0.03f * Mathf.Sin(v * Mathf.PI);
            s.Surface(4, 8, (u, v) => new Vector3((u - 0.5f) * 2f, Haut(v), (v - 0.5f) * 2f), (u, v) => new Vector2(u, v), 1, Matiere.Terre);
            foreach (var cote in new[] { -1f, 1f })
                s.Surface(1, 8, (u, v) => new Vector3(cote, Mathf.Lerp(-0.05f, Haut(v), u), (v - 0.5f) * 2f),
                    (u, v) => new Vector2(u, v), cote > 0f ? -1 : 1, Matiere.Terre);
            // Un rondin en travers à chaque pas retient la terre.
            for (var i = 0; i < 4; i++)
            {
                var v = 0.14f + i * 0.24f;
                s.Rondin(new Vector3(-0.98f, Haut(v) - 0.025f, (v - 0.5f) * 2f), new Vector3(0.98f, Haut(v) - 0.025f, (v - 0.5f) * 2f),
                    0.055f, 0.05f, 6, 2);
            }
        }

        // ---------------------------------------------------------------- Murs

        /// <summary>Un rang de sacs sur 2 m. Un rang sur deux est décalé d'un demi-sac, sans dépasser de la pièce.</summary>
        static void Rang(Sculpteur s, float y, bool decale, float z, float profondeur, bool simple = true, float longueur = 2f)
        {
            var sacs = Mathf.RoundToInt(longueur * 2f) + (decale ? 1 : 0);
            for (var i = 0; i < sacs; i++)
            {
                var bout = decale && (i == 0 || i == sacs - 1);
                var x = decale ? (i == 0 ? 0.125f : i == sacs - 1 ? longueur - 0.125f : i * 0.5f) : 0.25f + i * 0.5f;
                s.Sac(Pose(x - longueur / 2f, y + s.Entre(-0.008f, 0.004f), z + s.Entre(-0.02f, 0.02f), 0f, s.Entre(-3.5f, 3.5f), s.Entre(-1.5f, 1.5f)),
                    bout ? 0.27f : 0.525f, k_Rang + 0.03f, profondeur, simple);
            }
        }

        /// <summary>Terre tassée au pied d'un mur de 2 m, qui cache la jonction avec le sol.</summary>
        /// <param name="demiLargeur">Distance entre l'axe du mur et sa face.</param>
        /// <param name="cote">1 : devant, vers +Z. -1 : derrière.</param>
        static void Pied(Sculpteur s, float demiLargeur, float cote) =>
            s.Surface(6, 2, (u, v) => PointPied(u, v, demiLargeur, cote), (u, v) => new Vector2(u, v), cote > 0f ? 1 : -1, Matiere.Terre);

        static Vector3 PointPied(float u, float v, float demiLargeur, float cote)
        {
            // Le relief se répète tous les 2 m : les murs voisins se raccordent.
            var angle = u * 2f * Mathf.PI;
            var bosse = 0.5f + 0.5f * Mathf.Sin(angle + cote * 3.7f) * Mathf.Cos(2f * angle + cote * 7.4f);
            return new Vector3((u - 0.5f) * 2f, Mathf.Lerp(0.07f + 0.09f * bosse, -0.03f, v * v * (3f - 2f * v)),
                cote * (demiLargeur - 0.06f + v * (0.20f + 0.14f * bosse)));
        }

        static void Pieds(Sculpteur s, float demiLargeur)
        {
            Pied(s, demiLargeur, 1f);
            Pied(s, demiLargeur, -1f);
        }

        static void MurRondins(Sculpteur s)
        {
            for (var i = 0; i < 9; i++)
            {
                var x = -0.889f + i * 0.2222f;
                var rayon = s.Entre(0.108f, 0.126f);
                s.Rondin(new Vector3(x, -0.1f, s.Entre(-0.02f, 0.02f)), new Vector3(x + s.Entre(-0.02f, 0.02f), k_Mur + s.Entre(-0.05f, 0.25f), s.Entre(-0.02f, 0.02f)),
                    rayon, rayon * 0.9f, 7, 2, s.Entre(0.18f, 0.28f), 0.012f, null, false);
            }
            foreach (var y in new[] { 0.75f, 2.25f })
            {
                s.Rondin(new Vector3(-1f, y, 0.15f), new Vector3(1f, y + s.Entre(-0.02f, 0.02f), 0.15f), 0.06f, 0.055f, 6, 1, 0f, 0.01f, null, false);
                s.Rondin(new Vector3(-1f, y - 0.12f, -0.15f), new Vector3(1f, y - 0.12f, -0.15f), 0.055f, 0.06f, 6, 1, 0f, 0.01f, null, false);
            }
            Pieds(s, 0.13f);
        }

        static void MurPlanches(Sculpteur s)
        {
            foreach (var cote in new[] { 1f, -1f })
            {
                for (var y = 0.10f; y < 2.8f; y += 0.245f)
                    s.Planche(Pose(0f, y, cote * (0.10f + s.Entre(0f, 0.012f)), 90f, 0f, s.Entre(-0.35f, 0.35f)), 2f, 0.235f, 0.03f);
                foreach (var x in new[] { -0.5f, 0.5f })
                    s.Rondin(new Vector3(x + s.Entre(-0.04f, 0.04f), -0.1f, cote * 0.17f), new Vector3(x, k_Mur - 0.02f + s.Entre(0f, 0.1f), cote * 0.16f),
                        0.062f, 0.055f, 6, 2);
            }
            Rang(s, 2.80f, true, 0f, 0.40f, false);
            Pieds(s, 0.12f);
        }

        static void MurSacs(Sculpteur s)
        {
            for (var i = 0; i < 8; i++)
                Rang(s, i * k_Rang - 0.02f, i % 2 == 1, 0f, 0.50f - i * 0.006f);

            // Tôle ondulée au-dessus, tenue par deux poteaux et une planche.
            const int ondes = 15;
            foreach (var cote in new[] { 1, -1 })
                s.Surface(ondes * 4, 1, (u, v) => new Vector3((u - 0.5f) * 2f, Mathf.Lerp(1.38f, 2.94f, v), Mathf.Sin(u * ondes * 2f * Mathf.PI) * 0.019f),
                    (u, v) => Dans(Atlas.Metal, Atlas.Long(v * 1.55f) + 0.1f, u), -cote);
            foreach (var cote in new[] { 1f, -1f })
            {
                s.Planche(Pose(0f, 2.72f, cote * 0.045f, 90f, 0f, 0.6f), 2f, 0.12f, 0.035f, 1);
                foreach (var x in new[] { -0.72f, 0.72f })
                    s.Rondin(new Vector3(x, 1.2f, cote * 0.10f), new Vector3(x + 0.02f, k_Mur + s.Entre(0f, 0.12f), cote * 0.09f), 0.055f, 0.05f, 6, 1);
            }
            Pieds(s, 0.24f);
        }

        static void MurMeurtriere(Sculpteur s)
        {
            for (var i = 0; i < 6; i++)
                Rang(s, i * k_Rang - 0.02f, i % 2 == 1, 0f, 0.50f, i < 5);
            foreach (var x in new[] { -0.87f, 0.87f })
            {
                foreach (var z in new[] { -0.1f, 0.1f })
                    s.Rondin(new Vector3(x, 0.9f, z), new Vector3(x, 3.02f, z), 0.115f, 0.105f, 7, 1);
            }
            foreach (var cote in new[] { 1f, -1f })
            {
                s.Planche(Pose(0f, 1.97f, cote * 0.16f, 90f, 0f, 0f), 2f, 0.17f, 0.06f, 0);
                for (var i = 0; i < 4; i++)
                    s.Planche(Pose(0f, 2.18f + i * 0.245f, cote * (0.13f + s.Entre(0f, 0.012f)), 90f, 0f, s.Entre(-0.4f, 0.4f)), 2f, 0.235f, 0.03f);
            }
            // Dessous du linteau : c'est ce qu'on voit en regardant par l'ouverture.
            s.Planche(Pose(0f, 1.90f, 0f), 1.6f, 0.30f, 0.03f, 1);
            Pieds(s, 0.24f);
        }

        /// <summary>Bosses d'un talus. Elles se répètent tous les 2 m : les pièces voisines se raccordent.</summary>
        static float Bosses(float x, float y, float graine) =>
            Bruit(Mathf.Cos(x * Mathf.PI) * 1.1f + graine, y * 1.9f, Mathf.Sin(x * Mathf.PI) * 1.1f + graine) - 0.5f;

        /// <summary>Bas de la terre visible : en dessous, le clayonnage la cache.</summary>
        const float k_BasTalus = 0.85f;
        const float k_HautTalus = 2.66f;

        /// <summary>Distance entre l'axe d'un talus et sa surface. Retenue en bas, la terre fait des bosses au-dessus.</summary>
        static float FaceTalus(float x, float y)
        {
            var haut = y / k_HautTalus;
            var libre = Mathf.SmoothStep(0f, 1f, (y - 1.05f) / 0.4f) * Mathf.Clamp01((1f - haut) * 6f + 0.3f);
            return Mathf.Lerp(0.40f, 0.27f, haut) + (0.06f + Bosses(x, y, 5f) * 0.26f) * libre;
        }

        static void Talus(Sculpteur s)
        {
            s.Surface(8, 6, (u, v) =>
            {
                var x = (u - 0.5f) * 2f;
                var y = Mathf.Lerp(k_BasTalus, k_HautTalus, v);
                return new Vector3(x, y, FaceTalus(x, y));
            }, (u, v) => new Vector2(u, v), -1, Matiere.Terre);
            Tressage(s, 5, k_FaceTresse, k_ReculTresse, 1.32f);
            Pied(s, 0.44f, 1f);
            Rang(s, 2.60f, false, 0.13f, 0.34f);
            Rang(s, 2.60f + k_Rang, true, 0.02f, 0.40f);
        }

        const float k_FaceTresse = 0.475f;
        const float k_ReculTresse = 0.055f;

        /// <summary>Bois tressé entre des piquets, face à +Z : il retient la terre.</summary>
        static void Tressage(Sculpteur s, int rangs, float z, float recul, float piquets)
        {
            for (var i = 0; i < 4; i++)
            {
                var x0 = -1f + i * 0.5f;
                for (var j = 0; j < rangs; j++)
                {
                    var y0 = -0.02f + j * 0.25f;
                    s.Surface(2, 1, (u, v) => new Vector3(x0 + u * 0.5f, y0 + v * 0.25f,
                        z - recul * (y0 + v * 0.25f) / 1.25f - 0.03f * Mathf.Sin(u * Mathf.PI)), (u, v) => Dans(Atlas.Osier, u, v), -1);
                }
                s.Rondin(new Vector3(x0, -0.1f, z + 0.015f), new Vector3(x0 + s.Entre(-0.03f, 0.03f), piquets + s.Entre(0f, 0.18f), z - 0.035f),
                    0.036f, 0.030f, 5, 1, 0f, 0.01f);
            }
        }

        static void Clayonnage(Sculpteur s)
        {
            Tressage(s, 4, 0.21f, 0f, 1f);
            Pied(s, 0.19f, 1f);
        }

        static void Remblai(Sculpteur s) => s.Surface(6, 6, (u, v) =>
        {
            // Le bord reste plat, pour se raccorder aux remblais voisins.
            var bord = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 4f);
            return new Vector3((u - 0.5f) * 2f, 2.62f + 0.30f * bord * Bruit(u * 3f, 6f, v * 3f), (v - 0.5f) * 2f);
        }, (u, v) => new Vector2(u, v), 1, Matiere.Terre);

        static void PoteauAngle(Sculpteur s)
        {
            foreach (var (x, z) in new[] { (-0.1f, -0.1f), (0.12f, -0.09f), (-0.09f, 0.12f), (0.11f, 0.11f) })
                s.Rondin(new Vector3(x, -0.1f, z), new Vector3(x + s.Entre(-0.02f, 0.02f), k_Mur + s.Entre(0.05f, 0.35f), z + s.Entre(-0.02f, 0.02f)),
                    0.135f, 0.12f, 7, 2, 0.24f, 0.01f, null, false);
            Cercler(s, 0.9f, 0.27f);
            Cercler(s, 2.35f, 0.27f);
        }

        /// <summary>Corde enroulée trois fois autour d'un faisceau de poteaux.</summary>
        static void Cercler(Sculpteur s, float y, float rayon)
        {
            var points = new List<Vector3>();
            for (var i = 0; i <= 30; i++)
            {
                var angle = i * 2f * Mathf.PI / 10f;
                var carre = 1f + 0.10f * Mathf.Pow(Mathf.Sin(2f * angle), 2f);
                points.Add(new Vector3(Mathf.Cos(angle) * rayon * carre, y + i * 0.0035f, Mathf.Sin(angle) * rayon * carre));
            }
            s.Tube(points, 0.016f, 4, Atlas.Corde);
        }

        /// <summary>
        /// Le bout d'un talus, tourné autour d'un axe : il se raccorde sans jour à un talus dans toutes les directions,
        /// et termine en arrondi un talus qui s'arrête.
        /// </summary>
        static void TalusAngle(Sculpteur s)
        {
            const int cotes = 12;
            Vector3 Autour(float u, float rayon, float y) =>
                new(Mathf.Cos(u * 2f * Mathf.PI) * rayon, y, Mathf.Sin(u * 2f * Mathf.PI) * rayon);

            s.Surface(cotes, 6, (u, v) =>
            {
                var y = Mathf.Lerp(k_BasTalus, k_HautTalus, v);
                return Autour(u, FaceTalus(1f, y), y);
            }, (u, v) => new Vector2(u, v), 1, Matiere.Terre);
            for (var j = 0; j < 5; j++)
            {
                var y0 = -0.02f + j * 0.25f;
                for (var i = 0; i < cotes / 2; i++)
                    s.Surface(2, 1, (u, v) => Autour((i + u) * 2f / cotes, k_FaceTresse - k_ReculTresse * (y0 + v * 0.25f) / 1.25f, y0 + v * 0.25f),
                        (u, v) => Dans(Atlas.Osier, u, v), 1);
            }
            s.Surface(cotes, 2, (u, v) =>
            {
                var pied = PointPied(0f, v, 0.44f, 1f);
                return Autour(u, pied.z, pied.y);
            }, (u, v) => new Vector2(u, v), -1, Matiere.Terre);
            for (var i = 0; i < 4; i++)
                s.Rondin(Autour((i + 0.5f) / 4f, 0.49f, -0.1f), Autour((i + 0.5f) / 4f, 0.44f, s.Entre(1.34f, 1.52f)), 0.036f, 0.030f, 5, 1, 0f, 0.01f);
            for (var rang = 0; rang < 2; rang++)
            {
                for (var i = 0; i < 2; i++)
                    s.Sac(Pose(rang == 0 ? 0f : (i - 0.5f) * 0.36f, 2.60f + rang * k_Rang, rang == 0 ? (i - 0.5f) * 0.36f : 0f, 0f, rang * 90f + s.Entre(-5f, 5f), 0f),
                        0.76f, k_Rang + 0.03f, 0.40f, false);
            }
        }

        // ---------------------------------------------------------------- Obstacles bas

        static void ParapetSacs(Sculpteur s)
        {
            for (var i = 0; i < 6; i++)
                Rang(s, i * k_Rang - 0.03f, i % 2 == 1, 0f, 0.52f - i * 0.012f, i < 5);
            Pieds(s, 0.24f);
        }

        static void Barbeles(Sculpteur s)
        {
            foreach (var x in new[] { -0.78f, 0.74f })
            {
                s.Rondin(new Vector3(x, -0.02f, -0.36f), new Vector3(x + 0.03f, 1.12f, 0.30f), 0.036f, 0.030f, 6, 1);
                s.Rondin(new Vector3(x + 0.07f, -0.02f, 0.36f), new Vector3(x + 0.05f, 1.08f, -0.30f), 0.034f, 0.030f, 6, 1);
            }
            s.Rondin(new Vector3(-0.98f, 0.55f, 0f), new Vector3(0.98f, 0.57f, 0.01f), 0.040f, 0.034f, 6, 2);

            // Des spires de fil passent d'un croisillon à l'autre.
            for (var brin = 0; brin < 3; brin++)
            {
                var points = new List<Vector3>();
                var phase = brin * 2.1f;
                for (var i = 0; i <= 26; i++)
                {
                    var t = i / 26f;
                    var angle = phase + t * (8f + brin * 1.5f);
                    var rayon = 0.34f + 0.10f * Mathf.Sin(t * 9f + brin);
                    points.Add(new Vector3(-1f + 2f * t, 0.57f + Mathf.Sin(angle) * rayon * 1.15f, Mathf.Cos(angle) * rayon * 0.72f));
                }
                s.Tube(points, 0.0045f, 3, Atlas.Metal);
                for (var i = 1; i < points.Count; i++)
                    Picots(s, points[i], points[i] - points[i - 1]);
            }
        }

        static void Picots(Sculpteur s, Vector3 point, Vector3 direction)
        {
            var cote = Vector3.Cross(direction, new Vector3(s.Entre(-1f, 1f), s.Entre(-1f, 1f), s.Entre(-1f, 1f))).normalized * 0.026f;
            s.Tube(new[] { point - cote, point + cote }, 0.0035f, 3, Atlas.Metal);
        }

        static void Gabion(Sculpteur s)
        {
            s.Tour(new[] { new Vector2(0.34f, -0.02f), new Vector2(0.36f, 0.25f), new Vector2(0.37f, 0.52f), new Vector2(0.36f, 0.78f), new Vector2(0.35f, 1.02f) },
                12, _ => Atlas.Osier);
            for (var i = 0; i < 6; i++)
            {
                var angle = i * Mathf.PI / 3f + 0.2f;
                s.Rondin(new Vector3(Mathf.Cos(angle) * 0.365f, 0f, Mathf.Sin(angle) * 0.365f),
                    new Vector3(Mathf.Cos(angle) * 0.36f, s.Entre(1.08f, 1.18f), Mathf.Sin(angle) * 0.36f), 0.018f, 0.015f, 5, 1);
            }
            s.Surface(10, 3, (u, v) =>
            {
                var angle = u * 2f * Mathf.PI;
                return new Vector3(Mathf.Cos(angle) * v * 0.35f, 1.14f - 0.15f * v * v + (Bruit(Mathf.Cos(angle) * v * 3f, 2f, Mathf.Sin(angle) * v * 3f) - 0.5f) * 0.05f,
                    Mathf.Sin(angle) * v * 0.35f);
            }, (u, v) => new Vector2(u, v), -1, Matiere.Terre);
        }

        // ---------------------------------------------------------------- Tentes et abri

        static void Tente(Sculpteur s)
        {
            const int laizes = 6;
            const float longueur = 5f, demi = 1.72f, faite = 2.45f, egout = 0.80f;

            Vector2 Profil(float v)
            {
                // Du faîte au bord du toit, puis la petite paroi verticale jusqu'au sol.
                if (v < 0.72f)
                {
                    var t = v / 0.72f;
                    return new Vector2(demi * t, Mathf.Lerp(faite, egout, t) - 0.10f * Mathf.Sin(t * Mathf.PI));
                }
                var p = (v - 0.72f) / 0.28f;
                return new Vector2(demi + 0.05f * p, Mathf.Lerp(egout, -0.02f, p));
            }

            for (var i = 0; i < laizes; i++)
            {
                var z0 = -longueur / 2f + i * longueur / laizes;
                foreach (var cote in new[] { 1f, -1f })
                {
                    var pli = s.Entre(0f, 60f);
                    s.Surface(3, 7, (u, v) =>
                    {
                        var p = Profil(v);
                        var z = z0 + u * longueur / laizes;
                        var creux = 0.045f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(Mathf.Clamp01(v / 0.72f) * Mathf.PI)
                                    + 0.05f * Mathf.Sin((z / longueur + 0.5f) * Mathf.PI) * (1f - v)
                                    + 0.03f * (Bruit(z * 2.2f + pli, v * 4f, pli) - 0.5f) * Mathf.Sin(u * Mathf.PI);
                        return new Vector3(cote * (p.x - creux * 0.4f), p.y - creux, z);
                    }, (u, v) => Dans(Atlas.Toile, i * 0.17f + (cote > 0f ? 0f : 0.45f) + Atlas.Long(v * 3.1f), u), cote > 0f ? -1 : 1);
                }
            }

            // Pignons : deux pans qui se croisent au milieu, avec une ouverture lacée.
            foreach (var bout in new[] { 1f, -1f })
            {
                foreach (var cote in new[] { 1f, -1f })
                {
                    for (var i = 0; i < 2; i++)
                    {
                        float a = i / 2f, b = (i + 1) / 2f;
                        s.Surface(2, 4, (u, v) =>
                        {
                            var x = Mathf.Lerp(a, b, u) * (demi + 0.03f);
                            var haut = x < demi ? Mathf.Lerp(faite, egout, x / demi) - 0.10f * Mathf.Sin(x / demi * Mathf.PI) : egout;
                            var z = longueur / 2f + (cote > 0f ? 0.012f : 0f) + 0.10f * Mathf.Sin(v * Mathf.PI) * (0.35f + 0.65f * (1f - x / demi)) * 0.5f;
                            return new Vector3(cote * x, Mathf.Lerp(haut, -0.02f, v), bout * z);
                        }, (u, v) => Dans(Atlas.Toile, 0.31f * i + 0.2f * cote + Atlas.Long(v * 2.4f), u), (int)(cote * bout));
                    }
                }
                s.Rondin(new Vector3(0.03f, 2.35f, bout * 2.47f), new Vector3(0.03f, 2.68f, bout * 2.47f), 0.028f, 0.024f, 6, 1);
            }

            for (var i = 0; i <= 4; i++)
            {
                foreach (var cote in new[] { 1f, -1f })
                    Hauban(s, new Vector3(cote * demi, egout + 0.02f, -2.4f + i * 1.2f), new Vector3(cote * 2.12f, 0.03f, -2.4f + i * 1.2f + s.Entre(-0.08f, 0.08f)));
            }
        }

        static void TenteConique(Sculpteur s)
        {
            const int pans = 12;
            for (var i = 0; i < pans; i++)
            {
                var pli = s.Entre(0f, 60f);
                s.Surface(2, 6, (u, v) =>
                {
                    var angle = (i + u) * 2f * Mathf.PI / pans;
                    float rayon, y;
                    if (v < 0.8f)
                    {
                        var t = v / 0.8f;
                        rayon = Mathf.Lerp(0.07f, 1.92f, t) - 0.10f * Mathf.Sin(t * Mathf.PI);
                        y = Mathf.Lerp(3.05f, 0.62f, t);
                    }
                    else
                    {
                        var t = (v - 0.8f) / 0.2f;
                        rayon = 1.92f + 0.07f * t;
                        y = Mathf.Lerp(0.62f, -0.02f, t);
                    }
                    // La toile est tendue sur les coutures et creusée entre elles.
                    rayon *= 1f - 0.035f * Mathf.Sin(u * Mathf.PI) - 0.02f * (Bruit(u * 2f + pli, v * 5f, pli) - 0.5f) * Mathf.Sin(u * Mathf.PI);
                    return new Vector3(Mathf.Cos(angle) * rayon, y, Mathf.Sin(angle) * rayon);
                }, (u, v) => Dans(Atlas.Toile, i * 0.29f + Atlas.Long(v * 3.6f), u), -1);

                var a = (i + 0.02f) * 2f * Mathf.PI / pans;
                Hauban(s, new Vector3(Mathf.Cos(a) * 1.90f, 0.64f, Mathf.Sin(a) * 1.90f), new Vector3(Mathf.Cos(a) * 2.32f, 0.03f, Mathf.Sin(a) * 2.32f));
            }
            s.Tour(new[] { new Vector2(0.12f, 2.86f), new Vector2(0.09f, 3.06f), new Vector2(0.03f, 3.12f) }, 8, _ => Atlas.Metal);
            s.Rondin(new Vector3(0f, 3.0f, 0f), new Vector3(0f, 3.28f, 0f), 0.03f, 0.024f, 6, 1);

            // Entrée fermée : un rabat plus sombre, lacé.
            s.Surface(2, 4, (u, v) => new Vector3((u - 0.5f) * Mathf.Lerp(0.34f, 0.82f, v), Mathf.Lerp(1.85f, 0.02f, v),
                    Mathf.Lerp(1.13f, 2.06f, Mathf.Pow(v, 0.9f)) + 0.03f * Mathf.Sin(u * Mathf.PI)),
                (u, v) => Dans(Atlas.Toile, 0.62f + Atlas.Long(v * 2f), 0.12f + 0.76f * u));
        }

        static void Hauban(Sculpteur s, Vector3 attache, Vector3 piquet)
        {
            s.Tube(new[] { attache, piquet + new Vector3(0f, 0.10f, 0f) }, 0.007f, 3, Atlas.Corde);
            var penche = new Vector3(piquet.x - attache.x, 0f, piquet.z - attache.z).normalized * 0.05f;
            s.Rondin(piquet - new Vector3(0f, 0.05f, 0f), piquet + penche + new Vector3(0f, 0.13f, 0f), 0.017f, 0.015f, 5, 1);
        }

        static void Abri(Sculpteur s)
        {
            for (var i = 0; i < 10; i++)
            {
                var y = 0.10f + i * 0.245f;
                foreach (var cote in new[] { -1f, 1f })
                    s.Rondin(new Vector3(cote * 1.8f, y, -2f), new Vector3(cote * 1.8f, y + s.Entre(-0.01f, 0.01f), 2f), 0.13f, 0.125f, 7, 2, 0f, 0.015f);
                s.Rondin(new Vector3(-1.75f, y + 0.02f, -1.82f), new Vector3(1.75f, y + 0.02f, -1.82f), 0.13f, 0.125f, 7, 2, 0f, 0.015f);
            }
            foreach (var cote in new[] { -1f, 1f })
            {
                for (var i = 0; i < 3; i++)
                    s.Rondin(new Vector3(cote * (1.02f + i * 0.245f), -0.1f, 1.8f), new Vector3(cote * (1.02f + i * 0.245f), 2.46f, 1.8f), 0.125f, 0.12f, 7, 1);
            }
            foreach (var z in new[] { 1.72f, 1.93f })
                s.Rondin(new Vector3(-1.5f, 2.27f, z), new Vector3(1.5f, 2.28f, z), 0.13f, 0.12f, 7, 2);

            for (var i = 0; i < 15; i++)
                s.Rondin(new Vector3(-2.08f + s.Entre(-0.05f, 0.05f), 2.56f, -1.93f + i * 0.276f), new Vector3(2.08f + s.Entre(-0.05f, 0.05f), 2.56f, -1.93f + i * 0.276f),
                    0.14f, 0.135f, 7, 1, 0f, 0.01f);
            for (var rang = 0; rang < 2; rang++)
            {
                var retrait = rang * 0.10f;
                for (var i = 0; i < 2; i++)
                {
                    foreach (var cote in new[] { -1f, 1f })
                    {
                        s.Repere = Pose(-1f + i * 2f, 0f, 0f);
                        Rang(s, 2.68f + rang * k_Rang, rang == 1, cote * (1.84f - retrait), 0.36f);
                        s.Repere = Pose(0f, 0f, -1f + i * 2f, 0f, 90f);
                        Rang(s, 2.68f + rang * k_Rang, rang == 0, cote * (1.84f - retrait), 0.36f);
                    }
                }
            }
            s.Repere = Matrix4x4.identity;
            s.Surface(8, 8, (u, v) => new Vector3((u - 0.5f) * 3.5f, 2.80f + 0.42f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI)
                    + (Bruit(u * 5f, 8f, v * 5f) - 0.5f) * 0.12f, (v - 0.5f) * 3.5f), (u, v) => new Vector2(u, v), 1, Matiere.Terre);
        }

        // ---------------------------------------------------------------- Objets

        /// <summary>Caisse de planches : chaque face en montre deux ou trois, des tasseaux renforcent les coins.</summary>
        static void Caisse(Sculpteur s, Matrix4x4 pose, float largeur, float hauteur, float profondeur, int bois)
        {
            var avant = s.Repere;
            s.Repere *= pose;
            float x = largeur / 2f, y = hauteur, z = profondeur / 2f;
            void Face(Vector3 coin, Vector3 long_, Vector3 court, Vector3 normale)
            {
                var planches = Mathf.Max(1, Mathf.RoundToInt(court.magnitude / 0.2f));
                for (var i = 0; i < planches; i++)
                {
                    var bande = Atlas.Planche(bois + (s.Tirer(4) == 0 ? 3 : 0));
                    float u0 = s.Entre(0f, 1f), u1 = u0 + Atlas.Long(long_.magnitude);
                    var a = coin + court * (i / (float)planches);
                    var b = coin + court * ((i + 1f) / planches);
                    s.Carre(s.Sommet(a, normale, new Vector2(u0, bande.yMin)), s.Sommet(b, normale, new Vector2(u0, bande.yMax)),
                        s.Sommet(b + long_, normale, new Vector2(u1, bande.yMax)), s.Sommet(a + long_, normale, new Vector2(u1, bande.yMin)));
                }
            }
            var dx = Vector3.right * largeur;
            var dy = Vector3.up * hauteur;
            var dz = Vector3.forward * profondeur;
            Face(new Vector3(-x, 0f, z), dx, dy, Vector3.forward);
            Face(new Vector3(-x, 0f, -z), dx, dy, Vector3.back);
            Face(new Vector3(x, 0f, -z), dz, dy, Vector3.right);
            Face(new Vector3(-x, 0f, -z), dz, dy, Vector3.left);
            Face(new Vector3(-x, y, -z), dx, dz, Vector3.up);
            foreach (var cx in new[] { -1f, 1f })
            {
                foreach (var cz in new[] { -1f, 1f })
                    s.Planche(Pose(cx * (x - 0.045f), y / 2f, cz * (z + 0.008f), 0f, 90f, 90f), y - 0.01f, 0.075f, 0.02f, bois, 0.003f);
                s.Planche(Pose(cx * (x - 0.10f), y + 0.008f, 0f, 0f, 90f, 0f), profondeur, 0.08f, 0.02f, bois, 0.003f);
            }
            s.Repere = avant;
        }

        static void Caisses(Sculpteur s)
        {
            Caisse(s, Pose(-0.33f, 0f, 0.01f, 0f, 2f, 0f), 0.62f, 0.48f, 0.78f, 0);
            Caisse(s, Pose(0.33f, 0f, -0.01f, 0f, -3f, 0f), 0.61f, 0.47f, 0.76f, 1);
            Caisse(s, Pose(0.05f, 0.50f, 0f, 0f, 9f, 0f), 0.76f, 0.40f, 0.56f, 2);
        }

        static void CaisseMunitions(Sculpteur s)
        {
            void Panneau(Vector3 centre, Vector3 droite, Vector3 haut)
            {
                var n = Vector3.Cross(haut, droite).normalized;
                if (Vector3.Dot(n, centre - new Vector3(0f, 0.14f, 0f)) < 0f)
                    n = -n;
                float a = s.Entre(0f, 0.4f), b = a + droite.magnitude * 1.0f;
                s.Carre(s.Sommet(centre - droite - haut, n, Dans(Atlas.Peinture, a, 0f)), s.Sommet(centre - droite + haut, n, Dans(Atlas.Peinture, a, 1f)),
                    s.Sommet(centre + droite + haut, n, Dans(Atlas.Peinture, b, 1f)), s.Sommet(centre + droite - haut, n, Dans(Atlas.Peinture, b, 0f)));
            }
            var x = new Vector3(0.29f, 0f, 0f);
            var y = new Vector3(0f, 0.115f, 0f);
            var z = new Vector3(0f, 0f, 0.16f);
            var milieu = new Vector3(0f, 0.115f, 0f);
            Panneau(milieu + z, x, y);
            Panneau(milieu - z, x, y);
            Panneau(milieu + x, z, y);
            Panneau(milieu - x, z, y);
            s.Planche(Pose(0f, 0.255f, 0f), 0.62f, 0.36f, 0.045f, -1, 0.006f, Atlas.Peinture);
            foreach (var cote in new[] { -1f, 1f })
            {
                s.Planche(Pose(cote * 0.18f, 0.12f, 0.17f, 0f, 90f, 90f), 0.20f, 0.05f, 0.02f, 5, 0.003f);
                s.Tube(new[] { new Vector3(cote * 0.29f, 0.17f, -0.08f), new Vector3(cote * 0.335f, 0.12f, -0.05f), new Vector3(cote * 0.335f, 0.12f, 0.05f), new Vector3(cote * 0.29f, 0.17f, 0.08f) },
                    0.011f, 4, Atlas.Corde);
            }
        }

        static void Tonneau(Sculpteur s, Matrix4x4 pose)
        {
            var avant = s.Repere;
            s.Repere *= pose;
            const float h = 0.86f;
            var decalage = s.Tirer(6);
            float Rayon(float t) => 0.25f + 0.055f * Mathf.Sin(t * Mathf.PI);
            var profil = new Vector2[5];
            for (var i = 0; i < profil.Length; i++)
                profil[i] = new Vector2(Rayon(i / 4f), h * i / 4f);
            s.Tour(profil, 12, i => Atlas.Planche((i * 5 + decalage) % 3));
            foreach (var bout in new[] { 0f, 1f })
            {
                var r = Rayon(bout) - 0.018f;
                var y = bout > 0f ? h - 0.03f : 0.03f;
                s.Tour(bout > 0f
                        ? new[] { new Vector2(r + 0.018f, h), new Vector2(r, h), new Vector2(r, y), new Vector2(0.001f, y) }
                        : new[] { new Vector2(0.001f, y), new Vector2(r, y), new Vector2(r, 0f), new Vector2(r + 0.018f, 0f) },
                    12, i => Atlas.Planche(i / 3 + decalage), false);
            }
            foreach (var t in new[] { 0.05f, 0.27f, 0.73f, 0.95f })
            {
                var r = Rayon(t) + 0.005f;
                s.Tour(new[] { new Vector2(r - 0.01f, h * t - 0.022f), new Vector2(r, h * t - 0.021f), new Vector2(r, h * t + 0.021f), new Vector2(r - 0.01f, h * t + 0.022f) },
                    12, _ => Atlas.Metal);
            }
            s.Repere = avant;
        }

        static void Tonneaux(Sculpteur s)
        {
            Tonneau(s, Pose(-0.33f, 0f, 0f, 0f, 20f, 0f));
            Tonneau(s, Pose(0.32f, 0f, -0.02f, 0f, 75f, 0f));
        }

        static void Roue(Sculpteur s, Matrix4x4 pose, float rayon)
        {
            var avant = s.Repere;
            s.Repere *= pose * Pose(0f, 0f, 0f, 0f, 0f, 90f); // la roue tourne autour de X
            s.Tour(new[] { new Vector2(rayon - 0.07f, -0.03f), new Vector2(rayon, -0.03f), new Vector2(rayon, 0.03f), new Vector2(rayon - 0.07f, 0.03f), new Vector2(rayon - 0.07f, -0.03f) },
                16, i => Atlas.Planche(i / 2 % 2 * 3));
            s.Tour(new[] { new Vector2(0.001f, -0.11f), new Vector2(0.07f, -0.10f), new Vector2(0.085f, 0f), new Vector2(0.07f, 0.10f), new Vector2(0.001f, 0.11f) },
                8, _ => Atlas.Planche(1));
            for (var i = 0; i < 10; i++)
            {
                var angle = i * Mathf.PI / 5f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                s.Rondin(direction * 0.06f, direction * (rayon - 0.05f), 0.024f, 0.019f, 5, 1, 0f, 0f, Atlas.Planche(3), false);
            }
            s.Repere = avant;
        }

        static void Charrette(Sculpteur s)
        {
            Roue(s, Pose(-0.72f, 0.58f, 0.1f), 0.58f);
            Roue(s, Pose(0.72f, 0.58f, 0.1f, 25f), 0.58f);
            s.Repere = Pose(0f, 0f, 0f);
            s.Rondin(new Vector3(-0.8f, 0.58f, 0.1f), new Vector3(0.8f, 0.58f, 0.1f), 0.045f, 0.045f, 6, 1);
            for (var i = 0; i < 5; i++)
                s.Planche(Pose(-0.44f + i * 0.22f, 0.72f, 0f, 0f, 90f, 0f), 2.1f, 0.21f, 0.035f);
            foreach (var cote in new[] { -1f, 1f })
            {
                s.Planche(Pose(cote * 0.50f, 0.64f, 0f, 90f, 90f, 0f), 2.1f, 0.10f, 0.07f, 0);
                for (var i = 0; i < 2; i++)
                    s.Planche(Pose(cote * 0.57f, 0.85f + i * 0.17f, 0f, 90f, 90f, 0f), 2.1f, 0.13f, 0.025f);
                foreach (var z in new[] { -0.9f, 0f, 0.9f })
                    s.Planche(Pose(cote * 0.60f, 0.88f, z, 0f, 0f, 90f), 0.42f, 0.06f, 0.035f, 1);
                // Béquille : la charrette tient droite sans cheval.
                s.Rondin(new Vector3(cote * 0.42f, 0.66f, -0.95f), new Vector3(cote * 0.45f, 0f, -1.02f), 0.03f, 0.028f, 5, 1);
            }
            s.Sac(Pose(-0.18f, 0.74f, -0.55f, 0f, 80f, 0f), 0.6f, 0.24f, 0.42f, false);
            s.Sac(Pose(0.24f, 0.74f, -0.45f, 0f, 96f, 0f), 0.6f, 0.23f, 0.40f, false);
            Caisse(s, Pose(0f, 0.74f, 0.45f, 0f, 94f, 0f), 0.60f, 0.30f, 0.72f, 0);
        }

        static void Barque(Sculpteur s)
        {
            const float demiLongueur = 2.5f;
            const int bordages = 5;
            // Coque retournée : v va de la quille, en haut, au plat-bord posé sur le sable.
            Vector3 Coque(float u, float v, float cote)
            {
                var z = (u * 2f - 1f) * demiLongueur;
                var avant = Mathf.Abs(u * 2f - 1f);
                var largeur = 0.84f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(avant, 2.4f)));
                var profondeur = 0.86f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(avant, 5f)), 0.6f);
                var angle = v * Mathf.PI / 2f;
                return new Vector3(cote * largeur * Mathf.Pow(Mathf.Sin(angle), 0.95f), profondeur * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle)), 0.85f), z);
            }
            foreach (var cote in new[] { 1f, -1f })
            {
                for (var i = 0; i < bordages; i++)
                {
                    float v0 = i / (float)bordages, v1 = (i + 1f) / bordages;
                    var bande = Atlas.Planche(new[] { 1, 3, 4, 0, 1 }[i]);
                    var debut = s.Entre(0f, 1f);
                    s.Surface(14, 1, (u, v) =>
                    {
                        // Chaque bordage recouvre un peu le suivant.
                        var p = Coque(u, Mathf.Lerp(v0, v1, v), cote);
                        return p + new Vector3(cote * 0.018f * v, 0.012f * v, 0f);
                    }, (u, v) => Dans(bande, debut + u * 1.3f, v), cote > 0f ? -1 : 1);
                }
            }
            var quille = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
                quille.Add(Coque(Mathf.Lerp(0.05f, 0.95f, i / 12f), 0f, 1f) + Vector3.up * 0.015f);
            s.Tube(quille, 0.06f, 4, Atlas.Planche(3));
        }

        static void PoteauLanterne(Sculpteur s)
        {
            s.Rondin(new Vector3(0f, -0.1f, 0f), new Vector3(0.02f, 2.62f, 0.01f), 0.075f, 0.062f, 8, 3);
            s.Rondin(new Vector3(-0.12f, 2.42f, 0f), new Vector3(0.52f, 2.46f, 0f), 0.034f, 0.028f, 6, 1);
            s.Rondin(new Vector3(0.03f, 2.08f, 0f), new Vector3(0.32f, 2.42f, 0f), 0.026f, 0.024f, 6, 1);
            s.Tube(new[] { new Vector3(0.44f, 2.43f, 0f), new Vector3(0.44f, 2.31f, 0f) }, 0.005f, 3, Atlas.Metal);
            Lanterne(s, Pose(0.44f, 2.01f, 0f));
            Cale(s);
        }

        static void Cale(Sculpteur s)
        {
            for (var i = 0; i < 5; i++)
            {
                var angle = i * 2f * Mathf.PI / 5f + 0.3f;
                s.Sac(Pose(Mathf.Cos(angle) * 0.24f, -0.03f, Mathf.Sin(angle) * 0.24f, 0f, -angle * Mathf.Rad2Deg + 90f, 0f), 0.34f, 0.15f, 0.24f);
            }
        }

        /// <summary>Lanterne tempête, posée sur sa base : 30 cm de haut, flamme à 13 cm.</summary>
        static void Lanterne(Sculpteur s, Matrix4x4 pose)
        {
            var avant = s.Repere;
            s.Repere *= pose;
            s.Tour(new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.078f, 0.045f), new Vector2(0.045f, 0.062f) }, 10, _ => Atlas.Metal);
            s.Surface(10, 3, (u, v) =>
            {
                var angle = u * 2f * Mathf.PI;
                var r = 0.036f + 0.021f * Mathf.Sin(Mathf.Pow(v, 0.8f) * Mathf.PI);
                return new Vector3(Mathf.Cos(angle) * r, Mathf.Lerp(0.06f, 0.20f, v), Mathf.Sin(angle) * r);
            }, (u, v) => Dans(Atlas.Verre, u, v), 1, Matiere.Lueur);
            s.Tour(new[] { new Vector2(0.052f, 0.195f), new Vector2(0.060f, 0.205f), new Vector2(0.034f, 0.245f), new Vector2(0.030f, 0.27f), new Vector2(0.001f, 0.275f) }, 10, _ => Atlas.Metal);
            for (var i = 0; i < 2; i++)
            {
                var x = i == 0 ? -0.078f : 0.078f;
                s.Tube(new[] { new Vector3(x, 0.03f, 0f), new Vector3(x * 1.05f, 0.13f, 0f), new Vector3(x * 0.75f, 0.225f, 0f) }, 0.006f, 4, Atlas.Metal);
            }
            s.Tube(new[] { new Vector3(-0.06f, 0.22f, 0f), new Vector3(-0.05f, 0.28f, 0f), new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.28f, 0f), new Vector3(0.06f, 0.22f, 0f) },
                0.004f, 3, Atlas.Metal);
            s.Repere = avant;
        }

        static void Brasero(Sculpteur s)
        {
            // Panier de fer : anneaux et barreaux, les braises se voient à travers.
            foreach (var (y, r) in new[] { (0.28f, 0.20f), (0.46f, 0.25f), (0.68f, 0.29f) })
                s.Tour(new[] { new Vector2(r - 0.008f, y - 0.018f), new Vector2(r + 0.006f, y - 0.018f), new Vector2(r + 0.006f, y + 0.018f), new Vector2(r - 0.008f, y + 0.018f), new Vector2(r - 0.008f, y - 0.018f) },
                    12, _ => Atlas.Metal);
            for (var i = 0; i < 12; i++)
            {
                var angle = i * Mathf.PI / 6f;
                Vector3 P(float r, float y) => new(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                s.Tube(new[] { P(0.05f, 0.26f), P(0.20f, 0.28f), P(0.25f, 0.46f), P(0.295f, 0.72f) }, 0.009f, 4, Atlas.Metal);
            }
            for (var i = 0; i < 3; i++)
            {
                var angle = i * 2f * Mathf.PI / 3f + 0.4f;
                s.Tube(new[] { new Vector3(Mathf.Cos(angle) * 0.20f, 0.46f, Mathf.Sin(angle) * 0.20f), new Vector3(Mathf.Cos(angle) * 0.32f, -0.02f, Mathf.Sin(angle) * 0.32f) },
                    0.016f, 5, Atlas.Metal);
            }
            s.Surface(10, 4, (u, v) =>
            {
                var angle = u * 2f * Mathf.PI;
                var r = Mathf.Lerp(0.04f, 0.245f, v);
                var bosse = Bruit(Mathf.Cos(angle) * r * 14f, 3f, Mathf.Sin(angle) * r * 14f);
                return new Vector3(Mathf.Cos(angle) * r, Mathf.Lerp(0.66f, 0.44f, v * v) + 0.07f * bosse, Mathf.Sin(angle) * r);
            }, (u, v) => Dans(Atlas.Braises, u * 2f, v), -1, Matiere.Lueur);
            s.Surface(10, 2, (u, v) =>
            {
                var angle = u * 2f * Mathf.PI;
                var r = Mathf.Lerp(0.235f, 0.17f, v);
                return new Vector3(Mathf.Cos(angle) * r, Mathf.Lerp(0.46f, 0.30f, v), Mathf.Sin(angle) * r);
            }, (u, v) => Dans(Atlas.Braises, u * 2f, v), -1, Matiere.Lueur);
            s.Rondin(new Vector3(-0.22f, 0.62f, 0.05f), new Vector3(0.20f, 0.86f, -0.06f), 0.034f, 0.030f, 6, 1);
            s.Rondin(new Vector3(0.18f, 0.60f, 0.12f), new Vector3(-0.10f, 0.90f, -0.10f), 0.030f, 0.026f, 6, 1);
            s.Rondin(new Vector3(0.02f, 0.60f, -0.21f), new Vector3(0.04f, 0.84f, 0.17f), 0.032f, 0.026f, 6, 1);
        }

        static void PanneauArme(Sculpteur s)
        {
            // Posé sur la ligne du mur : les planches sont juste devant lui.
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, 1.19f + i * 0.235f, 0.275f, 90f, 0f, s.Entre(-0.3f, 0.3f)), 1.72f, 0.228f, 0.03f, new[] { 0, 3, 0 }[i]);
            foreach (var x in new[] { -0.72f, 0.72f })
                s.Planche(Pose(x, 1.425f, 0.300f, 0f, 90f, 90f), 0.76f, 0.09f, 0.03f, 1);
            // Trait de craie : le contour se voit de loin, même sans arme accrochée.
            foreach (var y in new[] { 1.125f, 1.725f })
                s.Planche(Pose(0f, y, 0.300f, 90f, 0f, 0f), 1.40f, 0.05f, 0.022f, 1);
            foreach (var x in new[] { -0.30f, 0.30f })
            {
                s.Tube(new[] { new Vector3(x, 1.38f, 0.28f), new Vector3(x, 1.36f, 0.36f), new Vector3(x, 1.365f, 0.40f), new Vector3(x, 1.41f, 0.41f) },
                    0.008f, 5, Atlas.Metal);
            }
        }

        // ---------------------------------------------------------------- Porte

        /// <summary>Barrage de fortune sur 3 m : une poutre, des planches, des caisses, des barbelés et des sacs.</summary>
        static Action<Sculpteur>[] DebrisPorte() => new Action<Sculpteur>[]
        {
            s =>
            {
                s.Rondin(new Vector3(-1.62f, 0.25f, 0.28f), new Vector3(1.60f, 2.35f, 0.18f), 0.11f, 0.095f, 8, 3);
                s.Rondin(new Vector3(1.60f, 0.35f, 0.16f), new Vector3(-1.58f, 2.05f, 0.32f), 0.10f, 0.09f, 8, 3);
            },
            s =>
            {
                for (var i = 0; i < 6; i++)
                    s.Planche(Pose(-1.25f + i * 0.5f, 1.25f + s.Entre(-0.1f, 0.15f), s.Entre(-0.03f, 0.05f), s.Entre(-3f, 3f), 0f, s.Entre(-9f, 9f))
                        * Pose(0f, 0f, 0f, 0f, 90f, 90f), 2.45f, 0.24f, 0.035f);
            },
            s =>
            {
                Caisse(s, Pose(-0.95f, 0f, -0.05f, 0f, 14f, 0f), 0.75f, 0.55f, 0.62f, 0);
                Caisse(s, Pose(-0.82f, 0.56f, -0.04f, 0f, -8f, 4f), 0.62f, 0.44f, 0.52f, 1);
                Tonneau(s, Pose(-0.05f, 0f, -0.12f, 0f, 30f, 0f));
            },
            s =>
            {
                for (var rang = 0; rang < 5; rang++)
                {
                    for (var i = 0; i < 2; i++)
                        s.Sac(Pose(0.62f + i * 0.5f + (rang % 2) * 0.2f, rang * k_Rang - 0.02f, 0.02f + s.Entre(-0.03f, 0.03f), 0f, s.Entre(-7f, 7f), 0f), 0.53f, 0.215f, 0.46f);
                }
            },
            s =>
            {
                s.Repere = Pose(0f, 1.55f, 0.05f, 0f, 0f, 6f) * Matrix4x4.Scale(new Vector3(1.45f, 1f, 1f)) * Pose(0f, -0.55f, 0f);
                Barbeles(s);
                s.Repere = Matrix4x4.identity;
            }
        };

        // ---------------------------------------------------------------- Lointains

        static void ArbreMort(Sculpteur s)
        {
            var a = new Vector3(0f, -0.2f, 0f);
            var b = new Vector3(0.22f, 2.3f, -0.10f);
            var c = new Vector3(0.05f, 4.4f, 0.16f);
            s.Rondin(a, b, 0.24f, 0.17f, 9, 4, 0f, 0.05f, null, false);
            s.Rondin(b - (b - a).normalized * 0.06f, c, 0.17f, 0.10f, 8, 4, 0f, 0.08f, null, false);
            Branche(s, c - (c - b).normalized * 0.05f, new Vector3(-0.35f, 1f, 0.2f), 1.5f, 0.09f, 2);
            Branche(s, Vector3.Lerp(b, c, 0.62f), new Vector3(1f, 0.75f, 0.25f), 1.6f, 0.085f, 2);
            Branche(s, Vector3.Lerp(b, c, 0.30f), new Vector3(-0.9f, 0.6f, -0.5f), 1.7f, 0.09f, 2);
            Branche(s, Vector3.Lerp(a, b, 0.86f), new Vector3(0.3f, 0.55f, 1f), 1.1f, 0.07f, 1);
        }

        static void Branche(Sculpteur s, Vector3 depart, Vector3 direction, float longueur, float rayon, int niveaux)
        {
            var milieu = depart + direction.normalized * longueur * 0.55f;
            var bout = milieu + (direction.normalized + new Vector3(s.Entre(-0.35f, 0.35f), s.Entre(0f, 0.5f), s.Entre(-0.35f, 0.35f))).normalized * longueur * 0.45f;
            s.Rondin(depart, milieu, rayon, rayon * 0.72f, 6, 2, 0f, 0.05f, null, false);
            s.Rondin(milieu, bout, rayon * 0.72f, rayon * 0.28f, 5, 2, 0f, 0.04f, null, false);
            if (niveaux == 0)
                return;
            for (var i = 0; i < 2; i++)
                Branche(s, Vector3.Lerp(milieu, bout, i * 0.45f), direction.normalized + new Vector3(s.Entre(-0.9f, 0.9f), s.Entre(-0.1f, 0.7f), s.Entre(-0.9f, 0.9f)),
                    longueur * 0.55f, rayon * 0.45f, niveaux - 1);
        }

        /// <summary>Crête longue de 40 m, à poser loin derrière les murs : une silhouette dans la brume.</summary>
        static void Colline(Sculpteur s) => s.Surface(28, 5, (u, v) =>
        {
            var x = (u - 0.5f) * 40f;
            var bord = Mathf.Sin(u * Mathf.PI);
            var crete = (4.5f + 5f * Bruit(u * 4.3f, 2f, 5f) + 1.6f * Bruit(u * 15f, 4f, 1f)) * Mathf.Sqrt(Mathf.Max(0f, bord));
            return new Vector3(x, crete * Mathf.Sin(v * Mathf.PI / 2f) + 0.7f * (Bruit(x * 0.5f, v * 6f, 3f) - 0.5f) * v, (1f - v) * 9f);
        }, (u, v) => new Vector2(u, v), -1, Matiere.Terre);
    }
}
