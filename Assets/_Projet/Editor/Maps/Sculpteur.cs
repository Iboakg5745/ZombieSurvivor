using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Maps;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ZombieSurvivor.Editeur.Maps
{
    enum Matiere
    {
        /// <summary>Bois, toile, sacs et métal : une position dans l'atlas.</summary>
        Decor,

        /// <summary>Terre : la texture continue d'une pièce à l'autre.</summary>
        Terre,

        /// <summary>Verre de lanterne et braises, qui éclairent.</summary>
        Lueur
    }

    /// <summary>
    /// Dessine un maillage à partir de formes simples, irrégulières mais toujours identiques pour une même graine.
    /// Les triangles se tournent seuls du côté de leurs normales.
    /// </summary>
    sealed class Sculpteur
    {
        sealed class Morceau
        {
            public readonly List<Vector3> Positions = new();
            public readonly List<Vector3> Normales = new();
            public readonly List<Vector4> Textures = new();
            public readonly List<Vector4> Aretes = new();
            public readonly List<Color> Couleurs = new();
            public readonly List<int> Triangles = new();
        }

        readonly Dictionary<Matiere, Morceau> m_Morceaux = new();
        readonly Random m_Hasard;
        Morceau m_Morceau;

        /// <summary>Loin de toute arête : la surface ne s'use pas.</summary>
        static readonly Vector4 k_SansArete = new(0f, 0f, 99f, 99f);

        /// <summary>Place du prochain sommet sur sa face, puis demi-tailles de cette face, en mètres.</summary>
        Vector4 m_Arete = k_SansArete;

        /// <summary>Teinte des prochains sommets. 0,5 : la matière telle quelle.</summary>
        public Color Teinte = Zone.Neutre;

        /// <summary>Matière des surfaces continues d'une pièce à l'autre.</summary>
        public Surface Sol = Surface.TerreSeche;

        /// <summary>Repère des prochaines formes.</summary>
        public Matrix4x4 Repere = Matrix4x4.identity;

        public Sculpteur(int graine)
        {
            m_Hasard = new Random(graine);
            foreach (Matiere matiere in Enum.GetValues(typeof(Matiere)))
                m_Morceaux[matiere] = new Morceau();
            m_Morceau = m_Morceaux[Matiere.Decor];
        }

        int Sommets => m_Morceau.Positions.Count;

        /// <summary>Matière des prochaines formes, sauf les surfaces, qui choisissent la leur.</summary>
        public void Peindre(Matiere matiere) => m_Morceau = m_Morceaux[matiere];

        public float Entre(float minimum, float maximum) => minimum + (float)m_Hasard.NextDouble() * (maximum - minimum);

        public int Tirer(int nombre) => m_Hasard.Next(nombre);

        public static Matrix4x4 Pose(float x, float y, float z, float rx = 0f, float ry = 0f, float rz = 0f) =>
            Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

        /// <summary>Repère au départ de a, dont l'axe X va vers b.</summary>
        static Matrix4x4 LeLong(Vector3 a, Vector3 b)
        {
            var x = (b - a).normalized;
            var z = Vector3.Cross(x, Mathf.Abs(x.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            return Matrix4x4.TRS(a, Quaternion.LookRotation(z, Vector3.Cross(z, x)), Vector3.one);
        }

        public int Sommet(Vector3 position, Vector3 normale, Vector3 texture)
        {
            m_Morceau.Positions.Add(Repere.MultiplyPoint3x4(position));
            m_Morceau.Normales.Add(Repere.MultiplyVector(normale).normalized);
            m_Morceau.Textures.Add(texture);
            m_Morceau.Aretes.Add(m_Arete);
            m_Morceau.Couleurs.Add(Teinte);
            return Sommets - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            var positions = m_Morceau.Positions;
            var normales = m_Morceau.Normales;
            var face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (face.sqrMagnitude < 1e-12f)
                return;
            var endroit = Vector3.Dot(face, normales[a] + normales[b] + normales[c]) >= 0f;
            m_Morceau.Triangles.Add(a);
            m_Morceau.Triangles.Add(endroit ? b : c);
            m_Morceau.Triangles.Add(endroit ? c : b);
        }

        public void Carre(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>
        /// Surface courbe : positions données pour (u, v) entre 0 et 1, normales déduites de la courbure.
        /// </summary>
        /// <param name="sens">Côté visible : 1 si, vu de ce côté, v est à gauche de u ; -1 sinon.</param>
        public void Nappe(int nu, int nv, Func<float, float, Vector3> forme, Func<float, float, Vector3> texture,
            int sens = 1, Matiere matiere = Matiere.Decor)
        {
            if (matiere == Matiere.Terre)
                texture = (_, _) => new Vector3(0f, 0f, (int)Sol);
            var avant = m_Morceau;
            m_Morceau = m_Morceaux[matiere];
            var debut = Sommets;
            for (var j = 0; j <= nv; j++)
            {
                for (var i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    Sommet(forme(u, v), Normale(forme, u, v) * sens, texture(u, v));
                }
            }
            for (var j = 0; j < nv; j++)
            {
                for (var i = 0; i < nu; i++)
                {
                    var a = debut + j * (nu + 1) + i;
                    Carre(a, a + nu + 1, a + nu + 2, a + 1);
                }
            }
            m_Morceau = avant;
        }

        static Vector3 Normale(Func<float, float, Vector3> forme, float u, float v)
        {
            const float e = 0.002f;
            // Au centre d'un disque ou au bout d'une pointe, la surface n'a pas de normale : on prend celle d'à côté.
            u = Mathf.Clamp(u, e, 1f - e);
            v = Mathf.Clamp(v, 0.02f, 0.98f);
            // Divisé par e : Unity prend un vecteur trop court pour un vecteur nul.
            return Vector3.Cross((forme(u, v + e) - forme(u, v - e)) / e, (forme(u + e, v) - forme(u - e, v)) / e).normalized;
        }

        /// <summary>
        /// Planche couchée le long de X, large selon Z. Ses arêtes longues sont chanfreinées, ce qui accroche la lumière ;
        /// sans chanfrein, elle demande moitié moins de triangles.
        /// </summary>
        public void Planche(Matrix4x4 pose, float longueur, float largeur, float epaisseur, int texture = -1,
            float chanfrein = 0.006f, Zone? matiere = null)
        {
            var avant = Repere;
            Repere *= pose;
            var bande = matiere ?? Atlas.Planche(texture < 0 ? Tirer(Atlas.Planches) : texture);
            var avantTeinte = Teinter(bande);
            var u0 = bande.Repete ? Entre(0f, 1f) : bande.xMin;
            var u1 = bande.Repete ? u0 + bande.Long(longueur) : bande.xMax;
            float x = longueur / 2f, y = epaisseur / 2f, z = largeur / 2f, c = Mathf.Min(chanfrein, y * 0.8f);

            // Le tour, à partir du dessus. La texture se replie sur les chants : leurs bords restent sombres.
            var chant = Mathf.Min(0.4f, epaisseur / Mathf.Max(largeur, 0.01f));
            var tour = new (float Y, float Z, Vector3 Normale, float V)[]
            {
                (y, -z + c, Vector3.up, 0f), (y, z - c, Vector3.up, 1f),
                (y - c, z, Vector3.forward, 0.98f), (-y + c, z, Vector3.forward, 1f - chant),
                (-y, z - c, Vector3.down, 1f - chant), (-y, -z + c, Vector3.down, chant),
                (-y + c, -z, Vector3.back, chant), (y - c, -z, Vector3.back, 0.02f)
            };
            var debut = Sommets;
            foreach (var t in tour)
            {
                var v = Mathf.Lerp(bande.yMin, bande.yMax, t.V);
                var plat = Mathf.Abs(t.Normale.y) > 0.5f;
                for (var cote = -1; cote <= 1; cote += 2)
                {
                    m_Arete = new Vector4(cote * x, plat ? t.Z : t.Y, x, plat ? z : y);
                    Sommet(new Vector3(cote * x, t.Y, t.Z), t.Normale, bande.Point(cote < 0 ? u0 : u1, v));
                }
            }
            for (var i = 0; i < 8; i += c > 0f ? 1 : 2)
            {
                var j = (i + 1) % 8;
                Carre(debut + i * 2, debut + j * 2, debut + j * 2 + 1, debut + i * 2 + 1);
            }

            // Le bois montre son fil en bout ; les autres matières continuent.
            var bois = bande.Surface is Surface.Planches or Surface.Plancher or Surface.Rondin;
            var bout = bois ? Atlas.Coupe(Tirer(Atlas.Coupes)) : bande;
            foreach (var cote in new[] { -1f, 1f })
            {
                var premier = Sommets;
                foreach (var t in tour)
                {
                    m_Arete = new Vector4(t.Z, t.Y, z, y);
                    Sommet(new Vector3(cote * x, t.Y, t.Z), Vector3.right * cote, bois
                        ? bout.Dans(0.5f + t.Z * 0.35f / Mathf.Max(z, y), 0.5f + t.Y * 0.35f / Mathf.Max(z, y))
                        : bout.Point(u0 + bande.Long(t.Z), bande.yMin + bande.Long(t.Y + y)));
                }
                for (var i = 1; i < 7; i++)
                    Triangle(premier, premier + i, premier + i + 1);
            }
            m_Arete = k_SansArete;
            Teinte = avantTeinte;
            Repere = avant;
        }

        /// <summary>Tronc de a vers b, un peu tordu et bosselé.</summary>
        /// <param name="pointe">Longueur de la pointe taillée au bout b, ou 0 pour un bout scié.</param>
        public void Rondin(Vector3 a, Vector3 b, float rayonA, float rayonB, int cotes = 8, int troncons = 2,
            float pointe = 0f, float torsion = 0.02f, Zone? matiere = null, bool bouts = true)
        {
            var avant = Repere;
            Repere *= LeLong(a, b);
            var longueur = Vector3.Distance(a, b);
            var fut = longueur - pointe;
            var bande = matiere ?? Atlas.Rondin(rayonA, Tirer(4));
            var avantTeinte = Teinter(bande);
            float u0 = Entre(0f, 1f), phase = Entre(0f, 50f);
            var courbeY = Entre(-torsion, torsion);
            var courbeZ = Entre(-torsion, torsion);

            Vector3 Point(float t, int i)
            {
                var angle = i % cotes * 2f * Mathf.PI / cotes;
                var bosse = 1f + 0.16f * (Bruit(t * 2.3f + phase, Mathf.Cos(angle) * 0.9f, Mathf.Sin(angle) * 0.9f + phase) - 0.5f);
                var rayon = Mathf.Lerp(rayonA, rayonB, t) * bosse;
                var arc = Mathf.Sin(t * Mathf.PI);
                return new Vector3(t * fut, courbeY * arc + Mathf.Sin(angle) * rayon, courbeZ * arc + Mathf.Cos(angle) * rayon);
            }

            var debut = Sommets;
            for (var j = 0; j <= troncons; j++)
            {
                var t = j / (float)troncons;
                for (var i = 0; i <= cotes; i++)
                {
                    var angle = i * 2f * Mathf.PI / cotes;
                    // La bande fait le tour du tronc. Elle est périodique : le raccord tombe entre 0 et 1.
                    var v = Mathf.Lerp(bande.yMin, bande.yMax, i / (float)cotes);
                    Sommet(Point(t, i), new Vector3(0f, Mathf.Sin(angle), Mathf.Cos(angle)), bande.Point(u0 + bande.Long(t * fut), v));
                }
            }
            for (var j = 0; j < troncons; j++)
            {
                for (var i = 0; i < cotes; i++)
                {
                    var p = debut + j * (cotes + 1) + i;
                    Carre(p, p + cotes + 1, p + cotes + 2, p + 1);
                }
            }

            if (pointe > 0f)
            {
                var bois = Atlas.Planche(5);
                var sommet = new Vector3(longueur, Entre(-0.3f, 0.3f) * rayonB, Entre(-0.3f, 0.3f) * rayonB);
                for (var i = 0; i < cotes; i++)
                {
                    var angle = (i + 0.5f) * 2f * Mathf.PI / cotes;
                    var normale = new Vector3(rayonB / pointe, Mathf.Sin(angle), Mathf.Cos(angle)).normalized;
                    var v = Mathf.Lerp(bois.yMin, bois.yMax, 0.2f + 0.5f * i / cotes);
                    var p = Sommet(Point(1f, i), normale, bois.Point(u0, v));
                    var q = Sommet(Point(1f, i + 1), normale, bois.Point(u0, v + bois.height * 0.12f));
                    Triangle(p, q, Sommet(sommet, normale, bois.Point(u0 + bois.Long(pointe), v)));
                }
            }
            if (bouts)
            {
                Disque(Point, 0f, Vector3.left, cotes);
                if (pointe <= 0f)
                    Disque(Point, 1f, Vector3.right, cotes);
            }
            Teinte = avantTeinte;
            Repere = avant;
        }

        void Disque(Func<float, int, Vector3> point, float t, Vector3 normale, int cotes)
        {
            var bout = Atlas.Coupe(Tirer(Atlas.Coupes));
            var premier = Sommets;
            for (var i = 0; i < cotes; i++)
            {
                var angle = i * 2f * Mathf.PI / cotes;
                Sommet(point(t, i), normale, bout.Dans(0.5f + Mathf.Cos(angle) * 0.47f, 0.5f + Mathf.Sin(angle) * 0.47f));
            }
            for (var i = 1; i < cotes - 1; i++)
                Triangle(premier, premier + i, premier + i + 1);
        }

        /// <summary>Sac de sable couché le long de X, posé sur y = 0 et tassé par ceux du dessus.</summary>
        /// <param name="simple">Moitié moins de triangles, pour les sacs serrés dans un mur.</param>
        public void Sac(Matrix4x4 pose, float longueur, float hauteur, float profondeur, bool simple = true)
        {
            var avant = Repere;
            Repere *= pose;
            var vignette = Atlas.Sac(Tirer(Atlas.Sacs));
            var retourne = Tirer(2) == 0;
            var phase = Entre(0f, 100f);
            var ventre = Entre(0.93f, 1.05f);

            Vector3 Point(float s, float angle)
            {
                // Rempli au milieu, pincé aux deux bouts ; dessous et dessus aplatis.
                var bout = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(s), 5f)));
                var section = Mathf.Lerp(0.52f, 1f, bout) * ventre;
                float c = Mathf.Cos(angle), n = Mathf.Sin(angle);
                var y = -Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.62f) * hauteur * 0.5f * Mathf.Lerp(0.72f, 1f, bout);
                var z = Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), 0.75f) * profondeur * 0.5f * section;
                var bosse = (Bruit(s * 1.7f + phase, y * 9f, z * 5f + phase) - 0.5f) * 0.05f;
                return new Vector3(s * longueur * 0.5f, hauteur * 0.5f + y * (1f + bosse), z * (1f + 2f * bosse));
            }

            var cotes = simple ? 6 : 8;
            var coupes = simple ? new[] { -1f, -0.75f, 0.75f, 1f } : new[] { -1f, -0.8f, 0f, 0.8f, 1f };
            var debut = Sommets;
            foreach (var s in coupes)
            {
                for (var i = 0; i <= cotes; i++)
                {
                    var angle = i * 2f * Mathf.PI / cotes;
                    const float e = 0.02f;
                    var tour = Point(s, angle + e) - Point(s, angle - e);
                    var axe = Point(Mathf.Min(1f, s + e), angle) - Point(Mathf.Max(-1f, s - e), angle);
                    var u = retourne ? 0.5f - s * 0.5f : 0.5f + s * 0.5f;
                    // Du dessous vers le dessus par l'avant, puis retour par l'arrière.
                    var v = i <= cotes / 2 ? i / (cotes * 0.5f) : 2f - i / (cotes * 0.5f);
                    Sommet(Point(s, angle), Vector3.Cross(axe, tour), vignette.Dans(u, v));
                }
            }
            for (var j = 0; j < coupes.Length - 1; j++)
            {
                for (var i = 0; i < cotes; i++)
                {
                    var p = debut + j * (cotes + 1) + i;
                    Carre(p, p + cotes + 1, p + cotes + 2, p + 1);
                }
            }
            foreach (var s in new[] { -1f, 1f })
            {
                var premier = Sommets;
                for (var i = 0; i < cotes; i++)
                {
                    var p = Point(s, i * 2f * Mathf.PI / cotes);
                    Sommet(p, Vector3.right * s, vignette.Dans(0.06f + 0.10f * p.z / profondeur, 0.5f + 0.4f * (p.y / hauteur - 0.5f)));
                }
                for (var i = 1; i < cotes - 1; i++)
                    Triangle(premier, premier + i, premier + i + 1);
            }
            Repere = avant;
        }

        /// <summary>Fil, corde ou barre : un tube fin qui suit des points.</summary>
        public void Tube(IReadOnlyList<Vector3> points, float rayon, int cotes, Zone matiere)
        {
            var debut = Sommets;
            var avantTeinte = Teinter(matiere);
            var longueur = 0f;
            var haut = Vector3.up;
            for (var i = 0; i < points.Count; i++)
            {
                var direction = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                if (Mathf.Abs(Vector3.Dot(direction, haut)) > 0.95f)
                    haut = Vector3.right;
                var cote = Vector3.Cross(direction, haut).normalized;
                haut = Vector3.Cross(cote, direction).normalized;
                if (i > 0)
                    longueur += Vector3.Distance(points[i - 1], points[i]);
                var u = matiere.Repete ? matiere.Long(longueur) : Mathf.Lerp(matiere.xMin, matiere.xMax, Mathf.PingPong(longueur * 2f, 1f));
                for (var j = 0; j <= cotes; j++)
                {
                    var angle = j * 2f * Mathf.PI / cotes;
                    var normale = Mathf.Cos(angle) * cote + Mathf.Sin(angle) * haut;
                    Sommet(points[i] + normale * rayon, normale, matiere.Point(u, Mathf.Lerp(matiere.yMin, matiere.yMax, j / (float)cotes)));
                }
            }
            for (var i = 0; i < points.Count - 1; i++)
            {
                for (var j = 0; j < cotes; j++)
                {
                    var p = debut + i * (cotes + 1) + j;
                    Carre(p, p + cotes + 1, p + cotes + 2, p + 1);
                }
            }
            Teinte = avantTeinte;
        }

        /// <summary>
        /// Objet rond autour de Y, selon un profil (rayon, hauteur) de bas en haut. Chaque côté reçoit toute la vignette,
        /// ou une douelle si la matière est une planche.
        /// </summary>
        public void Tour(Vector2[] profil, int cotes, Func<int, Zone> matiere, bool lisse = true)
        {
            var hauteur = 0f;
            var large = 0f;
            foreach (var point in profil)
                large = Mathf.Max(large, point.x);
            var tours = Mathf.Max(1, Mathf.RoundToInt(matiere(0).Long(2f * Mathf.PI * large)));
            for (var j = 0; j < profil.Length - 1; j++)
            {
                var pente = profil[j + 1] - profil[j];
                var suivante = hauteur + pente.magnitude;
                for (var i = 0; i < cotes; i++)
                {
                    var bande = matiere(i);
                    var avantTeinte = Teinter(bande);
                    float a = i * 2f * Mathf.PI / cotes, b = (i + 1) * 2f * Mathf.PI / cotes, m = (a + b) / 2f;
                    // Une planche fait une douelle ; les autres matières s'enroulent sans couture.
                    Vector3 Coin(float cote, float h) => bande.Surface == Surface.Planches
                        ? bande.Point(i * 0.37f + bande.Long(h), Mathf.Lerp(bande.yMin, bande.yMax, cote))
                        : bande.Repete
                            ? bande.Point((i + cote) / cotes * tours, bande.yMin + bande.Long(h))
                            : bande.Dans(cote, h > hauteur ? 1f : 0f);
                    Vector3 Normale(float angle)
                    {
                        var x = lisse ? angle : m;
                        return new Vector3(Mathf.Cos(x) * pente.y, -pente.x, Mathf.Sin(x) * pente.y);
                    }
                    Vector3 Place(float angle, Vector2 p) => new(Mathf.Cos(angle) * p.x, p.y, Mathf.Sin(angle) * p.x);
                    Carre(Sommet(Place(a, profil[j]), Normale(a), Coin(0f, hauteur)),
                        Sommet(Place(a, profil[j + 1]), Normale(a), Coin(0f, suivante)),
                        Sommet(Place(b, profil[j + 1]), Normale(b), Coin(1f, suivante)),
                        Sommet(Place(b, profil[j]), Normale(b), Coin(1f, hauteur)));
                    Teinte = avantTeinte;
                }
                hauteur = suivante;
            }
        }

        /// <summary>Prend la teinte d'une matière et rend la précédente.</summary>
        Color Teinter(Zone zone)
        {
            var avant = Teinte;
            if (zone.Teinte != Zone.Neutre)
                Teinte = zone.Teinte;
            return avant;
        }

        public static Vector3 Dans(Zone zone, float u, float v) => zone.Dans(u, v);

        /// <summary>Bruit doux entre 0 et 1, le même sur toutes les machines.</summary>
        public static float Bruit(float x, float y, float z)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            var bas = Mathf.Lerp(Mathf.Lerp(Hacher(ix, iy, iz), Hacher(ix + 1, iy, iz), fx),
                Mathf.Lerp(Hacher(ix, iy + 1, iz), Hacher(ix + 1, iy + 1, iz), fx), fy);
            var haut = Mathf.Lerp(Mathf.Lerp(Hacher(ix, iy, iz + 1), Hacher(ix + 1, iy, iz + 1), fx),
                Mathf.Lerp(Hacher(ix, iy + 1, iz + 1), Hacher(ix + 1, iy + 1, iz + 1), fx), fy);
            return Mathf.Lerp(bas, haut, fz);
        }

        static float Hacher(int x, int y, int z)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Un sous-maillage par matière présente.</summary>
        /// <param name="pose">Posée au sol : son pied est sali par la terre et assombri par le sol.</param>
        public Mesh Terminer(string nom, bool pose, out List<Matiere> matieres)
        {
            matieres = new List<Matiere>();
            var morceaux = new List<CombineInstance>();
            foreach (var (matiere, morceau) in m_Morceaux)
            {
                if (morceau.Triangles.Count == 0)
                    continue;
                var partie = new Mesh();
                partie.SetVertices(morceau.Positions);
                partie.SetNormals(morceau.Normales);
                for (var i = 0; pose && i < morceau.Textures.Count; i++)
                {
                    var texture = morceau.Textures[i];
                    texture.w = Mathf.Clamp01(1f - morceau.Positions[i].y / 0.7f);
                    morceau.Textures[i] = texture;
                }
                partie.SetUVs(0, morceau.Textures);
                partie.SetUVs(1, morceau.Aretes);
                partie.SetColors(morceau.Couleurs);
                partie.SetTriangles(morceau.Triangles, 0);
                // Comme la fusion du décor le refera dans une map : la pièce seule montre déjà le bon aspect.
                if (matiere == Matiere.Terre)
                    TextureContinue.Placer(partie);
                else
                    partie.RecalculateTangents();
                matieres.Add(matiere);
                morceaux.Add(new CombineInstance { mesh = partie });
            }

            var maillage = new Mesh { name = nom };
            maillage.CombineMeshes(morceaux.ToArray(), false, false);
            foreach (var morceau in morceaux)
                Object.DestroyImmediate(morceau.mesh);
            OmbrePropre.Peindre(maillage, pose);
            return maillage;
        }
    }
}
