using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Dessine la map de test « Le camp de la plage » et l'écrit au même format que le futur éditeur de maps.
    /// Un camp, zone de départ, une tranchée un mètre plus bas derrière une porte à 750 points, et un dépôt qui s'ouvre
    /// avec un treuil. Chaque machine du jeu s'y trouve au moins une fois.
    /// </summary>
    public static partial class GenerateurCampDeLaPlage
    {
        public const string Chemin = "Assets/StreamingAssets/Maps/" + BibliothequeMaps.MapDeTest + BibliothequeMaps.Extension;

        // Directions vers lesquelles une pièce est tournée. X va vers l'est, Z vers le nord.
        const float k_Nord = 0f;
        const float k_Est = 90f;
        const float k_Sud = 180f;
        const float k_Ouest = 270f;

        /// <summary>Niveau du fond de la tranchée.</summary>
        const float k_Fond = -1f;

        const string k_Camp = "camp";
        const string k_Tranchee = "tranchee";

        [MenuItem("Tools/Projet/Générer la map de test", priority = 25)]
        static void GenererDepuisMenu()
        {
            var session = SessionGeneration.DepuisMenu(new[] { Chemin });
            if (session != null)
                Generer(session);
        }

        /// <summary>Pour la ligne de commande : un fichier retouché à la main est gardé.</summary>
        public static void Generer() => Generer(new SessionGeneration());

        static void Generer(SessionGeneration session)
        {
            var map = Dessiner();
            var catalogue = SessionGeneration.Charger<CataloguePieces>(GenerateurPieces.Catalogue);
            var problemes = ValidateurMap.Valider(map, catalogue, SessionGeneration.Charger<ContenuJeu>(GenerateurContenu.Chemin).NomsConnus());
            if (problemes.Count > 0)
                throw new InvalidOperationException($"La map de test est incorrecte.\n{string.Join("\n", problemes)}");
            if (!session.PeutEcrire(Chemin))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(Chemin));
            File.WriteAllText(Chemin, BibliothequeMaps.EnJson(map));
            session.Noter(Chemin);
            AssetDatabase.ImportAsset(Chemin);
            Debug.Log($"{map.nom} : {map.pieces.Length} pièces, {map.apparitions.Length} apparitions, {map.lumieres.Length} lumières.");
        }

        /// <summary>Feuille de dessin, en mètres. Le fichier compte en cases d'un demi-mètre.</summary>
        sealed class Plan
        {
            public readonly List<PieceMap> Pieces = new();
            public readonly List<PointMap> Departs = new();
            public readonly List<PointMap> Apparitions = new();
            public readonly List<ObjetMap> Objets = new();
            public readonly List<LumiereMap> Lumieres = new();

            public static float Cases(float metres) => metres / MapDefinition.Case;

            public void Poser(string piece, float x, float z, float rotation = 0f, float y = 0f) => Pieces.Add(new PieceMap
                { piece = piece, x = Cases(x), y = Cases(y), z = Cases(z), rotation = rotation });

            /// <summary>Suite de modules de 2 m, de (x0, z0) à (x1, z1), le long de X ou de Z.</summary>
            /// <param name="variante">Remplace un module sur deux, pour que la répétition se voie moins.</param>
            public void Mur(string piece, float x0, float z0, float x1, float z1, float face, float y = 0f, string variante = null)
            {
                var longueur = Mathf.Abs(x1 - x0) + Mathf.Abs(z1 - z0);
                var nombre = Mathf.RoundToInt(longueur / 2f);
                for (var i = 0; i < nombre; i++)
                {
                    var part = (i + 0.5f) / nombre;
                    Poser(variante != null && i % 2 == 1 ? variante : piece, Mathf.Lerp(x0, x1, part), Mathf.Lerp(z0, z1, part), face, y);
                }
            }

            public void Planches(float x0, float z0, float x1, float z1, float face, float y = 0f) =>
                Mur("mur-planches", x0, z0, x1, z1, face, y, "mur-planches-b");

            public void Rondins(float x0, float z0, float x1, float z1, float face, float y = 0f) =>
                Mur("mur-rondins", x0, z0, x1, z1, face, y, "mur-rondins-b");

            /// <summary>Surface couverte de carreaux, du coin (x0, z0) au coin (x1, z1).</summary>
            public void Sol(string piece, float cote, float x0, float z0, float x1, float z1, float y, Func<float, float, bool> garder = null)
            {
                for (var x = x0 + cote / 2f; x < x1; x += cote)
                {
                    for (var z = z0 + cote / 2f; z < z1; z += cote)
                    {
                        if (garder == null || garder(x, z))
                            Poser(piece, x, z, 0f, y);
                    }
                }
            }

            public void Apparition(string zone, float x, float z, float rotation, float y = 0f) => Apparitions.Add(new PointMap
                { x = Cases(x), y = Cases(y), z = Cases(z), rotation = rotation, zone = zone });

            /// <summary>Lanterne au bout d'un bras de 44 cm.</summary>
            public void Lanterne(float x, float z, float bras, float y = 0f, bool ombres = false)
            {
                // Le bras du poteau est le long de +X.
                Poser("poteau-lanterne", x, z, bras - 90f, y);
                var vers = Quaternion.Euler(0f, bras, 0f) * Vector3.forward * 0.44f;
                Lumieres.Add(new LumiereMap
                {
                    x = Cases(x + vers.x), y = Cases(y + 2.14f), z = Cases(z + vers.z),
                    couleur = "#FFB673", intensite = 7f, portee = 10f, vacille = true, ombres = ombres
                });
            }

            /// <summary>Lampe au bout d'un bras de 50 cm, allumée avec le courant.</summary>
            public void Lampe(float x, float z, float bras, float y = 0f)
            {
                Poser("lampe-electrique", x, z, bras - 90f, y);
                var vers = Quaternion.Euler(0f, bras, 0f) * Vector3.forward * 0.5f;
                Lumieres.Add(new LumiereMap
                {
                    x = Cases(x + vers.x), y = Cases(y + 2.55f), z = Cases(z + vers.z),
                    couleur = "#D5E4FF", intensite = 10f, portee = 12f, courant = true
                });
            }

            public ObjetMap Objet(string type, string piece, string id, float x, float z, float rotation, float y = 0f)
            {
                var objet = new ObjetMap { id = id, type = type, piece = piece, x = Cases(x), y = Cases(y), z = Cases(z), rotation = rotation };
                Objets.Add(objet);
                return objet;
            }

            public void Brasero(float x, float z, float y = 0f, bool ombres = false)
            {
                Poser("brasero", x, z, 0f, y);
                Lumieres.Add(new LumiereMap
                {
                    x = Cases(x), y = Cases(y + 1.15f), z = Cases(z),
                    couleur = "#FF9850", intensite = 14f, portee = 14f, vacille = true, ombres = ombres
                });
            }
        }

        /// <summary>La map, avant contrôle et écriture.</summary>
        public static MapDefinition Dessiner()
        {
            var plan = new Plan();
            Camp(plan);
            Tranchee(plan);
            Machines(plan);
            Lointains(plan);
            return new MapDefinition
            {
                id = BibliothequeMaps.MapDeTest,
                nom = "Le camp de la plage",
                description = "Un camp débarqué trop près des tranchées. Les tentes sont vides depuis trois nuits.",
                version = 2,
                ambiance = new AmbianceMap
                {
                    ciel = "#0A111C",
                    ambiante = "#4E5C72",
                    brouillard = "#121A24",
                    densiteBrouillard = 0.02f,
                    astre = "#B5CBE8",
                    intensiteAstre = 1.25f,
                    humidite = 0.4f,
                    hauteurAstre = 38f,
                    directionAstre = -140f
                },
                zones = new[]
                {
                    new ZoneMap { id = k_Camp, nom = "Le camp", ouverte = true, boites = new[] { Volume(-21f, -1f, -21f, 4f, 6f, 21f) } },
                    new ZoneMap { id = k_Tranchee, nom = "La tranchée", boites = new[] { Volume(4f, -2f, -21f, 20f, 6f, 21f) } },
                    new ZoneMap { id = k_Depot, nom = "Le dépôt", boites = new[] { Volume(20f, -2f, 3f, 25f, 6f, 13f) } }
                },
                pieces = plan.Pieces.ToArray(),
                departs = plan.Departs.ToArray(),
                apparitions = plan.Apparitions.ToArray(),
                objets = plan.Objets.ToArray(),
                lumieres = plan.Lumieres.ToArray(),
                regles = Histoire()
            };
        }

        static BoiteMap Volume(float x0, float y0, float z0, float x1, float y1, float z1) => new()
        {
            x = Plan.Cases(x0), y = Plan.Cases(y0), z = Plan.Cases(z0),
            largeur = Plan.Cases(x1 - x0), hauteur = Plan.Cases(y1 - y0), profondeur = Plan.Cases(z1 - z0)
        };

        static void Camp(Plan p)
        {
            p.Sol("sol-terre", 4f, -20f, -20f, 4f, 20f, 0f);

            // L'enceinte.
            p.Rondins(-20f, -20f, -20f, 20f, k_Est);
            p.Mur("mur-sacs", -20f, 20f, 4f, 20f, k_Sud);
            p.Rondins(-20f, -20f, 4f, -20f, k_Nord);
            foreach (var (x, z) in new[] { (-20f, -20f), (-20f, 20f), (4f, 20f), (4f, -20f) })
                p.Poser("poteau-angle", x, z);

            // La limite avec la tranchée : la porte, puis deux meurtrières qui laissent voir l'abri d'en face.
            p.Planches(4f, -20f, 4f, -10f, k_Ouest);
            p.Poser("poteau-angle", 4f, -9.75f);
            p.Poser("poteau-angle", 4f, -6.25f);
            p.Planches(4f, -6f, 4f, 6f, k_Ouest);
            p.Mur("mur-meurtriere", 4f, 6f, 4f, 10f, k_Ouest);
            p.Planches(4f, 10f, 4f, 20f, k_Ouest);
            p.Objets.Add(new ObjetMap
            {
                id = "porte-tranchee", type = ObjetMap.Porte, piece = "porte-debris",
                x = Plan.Cases(4f), z = Plan.Cases(-8f), rotation = k_Est, prix = 750, ouvre = new[] { k_Tranchee }
            });

            // Les boyaux où les morts arrivent, cachés derrière des cloisons.
            p.Planches(-20f, 17f, -14f, 17f, k_Sud);
            p.Poser("poteau-angle", -14f, 17f);
            p.Planches(-11.5f, 16f, -11.5f, 20f, k_Est);
            p.Poser("poteau-angle", -11.5f, 16f);
            p.Apparition(k_Camp, -18.6f, 18.5f, k_Est);

            p.Rondins(-17.5f, -5f, -17.5f, 3f, k_Est);
            p.Rondins(-21.5f, 3f, -17.5f, 3f, k_Nord);
            p.Poser("poteau-angle", -17.5f, 3f);
            p.Poser("poteau-angle", -17.5f, -5f);
            p.Apparition(k_Camp, -18.75f, 1.6f, k_Sud);

            p.Rondins(-20f, -17.5f, -14f, -17.5f, k_Nord);
            p.Poser("poteau-angle", -14f, -17.5f);
            p.Apparition(k_Camp, -18.6f, -18.75f, k_Est);
            p.Planches(-8.5f, -17.5f, 1.5f, -17.5f, k_Nord);
            p.Poser("poteau-angle", -8.5f, -17.5f);
            p.Apparition(k_Camp, 0.2f, -18.75f, k_Ouest);

            p.Planches(1.5f, -20f, 1.5f, -14f, k_Ouest);
            p.Poser("poteau-angle", 1.5f, -14f);
            p.Apparition(k_Camp, 2.75f, -18.5f, k_Nord);

            p.Planches(1.5f, 12f, 1.5f, 20f, k_Ouest);
            p.Poser("poteau-angle", 1.5f, 12f);
            p.Apparition(k_Camp, 2.75f, 18.5f, k_Sud);
            p.Poser("abri", -0.7f, 18f, k_Sud);
            p.Apparition(k_Camp, -0.7f, 18.6f, k_Sud);

            // Le feu, au centre de la zone de départ. Chacun voit les autres à sa lumière.
            const float feuX = -7f, feuZ = -7f;
            p.Brasero(feuX, feuZ, 0f, true);
            for (var i = 0; i < ValidateurMap.Places; i++)
            {
                // Le premier regarde vers les tentes. Les suivants se répartissent en face puis entre les autres.
                var angle = 215f + new[] { 0f, 180f, 90f, 270f, 45f, 225f, 135f, 315f }[i];
                var vers = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 3f;
                p.Departs.Add(new PointMap
                {
                    x = Plan.Cases(feuX + vers.x), z = Plan.Cases(feuZ + vers.z), rotation = Mathf.Repeat(angle + 180f, 360f), zone = k_Camp
                });
            }

            // Les tentes : on tourne autour de chacune.
            p.Poser("tente", -12.5f, 7f);
            p.Poser("tente", -7f, 7f);
            p.Poser("tente-conique", -1f, 8f, 200f);

            // Une ligne de défense entre les tentes et le feu, avec trois passages.
            p.Mur("barbeles", -13.5f, 1.5f, -9.5f, 1.5f, k_Nord);
            p.Mur("parapet-sacs", -5f, 1.5f, 1f, 1.5f, k_Nord);
            p.Poser("caisses", -4.2f, 0.75f, 4f);
            p.Poser("caisse-munitions", -2.9f, 0.95f, 12f);

            // La plage, au sud.
            p.Poser("barque", -14.2f, -11.6f, 35f);
            p.Poser("tonneaux", -17.4f, -16.8f, 6f);
            p.Poser("charrette", -2.4f, -12.6f, 72f);
            p.Poser("caisses", -5.2f, -16.7f, -8f);
            p.Poser("gabion", 3.3f, -11f);
            p.Poser("gabion", 3.32f, -11.8f, 40f);

            // Autour des tentes, au nord.
            p.Poser("tonneaux", -9.75f, 19f, 92f);
            p.Poser("caisses", -5f, 19f, 183f);
            p.Poser("caisse-munitions", -19.2f, 11.2f, 78f);
            p.Poser("tonneaux", -19.35f, 13.4f, 90f);

            // Les armes à acheter, chacune près d'une lanterne.
            p.Objets.Add(new ObjetMap
            {
                id = "mur-browning", type = ObjetMap.ArmeMurale, piece = "panneau-arme",
                x = Plan.Cases(4f), z = Plan.Cases(-1f), rotation = k_Ouest, arme = "browning-m1903"
            });
            p.Objets.Add(new ObjetMap
            {
                id = "mur-mauser", type = ObjetMap.ArmeMurale, piece = "panneau-arme",
                x = Plan.Cases(-20f), z = Plan.Cases(9f), rotation = k_Est, arme = "mauser-m1903"
            });
            p.Poser("sol-planches", -18.75f, 9f);
            p.Lanterne(3.5f, -3.2f, k_Ouest);
            p.Lanterne(-19.5f, 7f, k_Est);
            p.Lanterne(-4.2f, 11.4f, k_Nord);
            p.Lanterne(-13.4f, -16.9f, k_Nord);

            // Des caillebotis relient le feu à la porte et aux tentes.
            p.Mur("caillebotis", -4f, -8f, 4f, -8f, k_Nord);
            p.Mur("caillebotis", -7.3f, -4f, -7.3f, 4f, k_Est);
            p.Mur("caillebotis", -9.75f, 3f, -9.75f, 11f, k_Est);
        }

        static void Tranchee(Plan p)
        {
            // Sous les massifs, le sol ne se verrait pas, sauf dans les abris.
            p.Sol("sol-terre", 4f, 4f, -20f, 20f, 20f, k_Fond,
                (x, z) => x switch { 10f => z is not (-10f or -6f or -2f), 14f => z is not (-2f or 6f or 10f), _ => true });
            p.Sol("sol-terre", 4f, 20f, 4f, 24f, 12f, k_Fond);

            // Le palier derrière la porte, et une rampe de chaque côté.
            p.Poser("sol-terre", 6f, -8f);
            foreach (var x in new[] { 5f, 7f })
            {
                p.Poser("rampe", x, -5f, k_Sud, k_Fond);
                p.Poser("rampe", x, -11f, k_Nord, k_Fond);
            }

            // Le tour. Côté camp, un clayonnage retient la terre sous le mur de planches.
            p.Mur("clayonnage", 4f, -20f, 4f, -10f, k_Est, k_Fond);
            p.Mur("clayonnage", 4f, -6f, 4f, 20f, k_Est, k_Fond);
            p.Mur("talus", 4f, 20f, 20f, 20f, k_Sud, k_Fond);
            p.Mur("talus", 4f, -20f, 20f, -20f, k_Nord, k_Fond);
            p.Mur("talus", 20f, -20f, 20f, 4f, k_Ouest, k_Fond);
            p.Mur("talus", 20f, 8f, 20f, 20f, k_Ouest, k_Fond);
            p.Poser("talus-angle", 20f, 20f, 0f, k_Fond);
            p.Poser("talus-angle", 20f, -20f, 0f, k_Fond);

            // Le dépôt, à l'est, fermé par un retour.
            p.Mur("talus", 20f, 4f, 24f, 4f, k_Nord, k_Fond);
            p.Mur("talus", 24f, 4f, 24f, 12f, k_Ouest, k_Fond);
            p.Mur("talus", 20f, 12f, 24f, 12f, k_Sud, k_Fond);
            p.Mur("talus", 20f, 8f, 20f, 12f, k_Est, k_Fond);
            foreach (var (x, z) in new[] { (20f, 4f), (20f, 8f), (24f, 4f), (24f, 12f) })
                p.Poser("talus-angle", x, z, 0f, k_Fond);
            p.Apparition(k_Depot, 22f, 10.6f, k_Sud, k_Fond);

            // Les boyaux du nord et du sud.
            p.Rondins(4f, 17f, 6f, 17f, k_Sud, k_Fond);
            p.Rondins(10f, 17f, 20f, 17f, k_Sud, k_Fond);
            p.Rondins(4f, -17f, 14f, -17f, k_Nord, k_Fond);
            p.Rondins(18f, -17f, 20f, -17f, k_Nord, k_Fond);
            foreach (var (x, z) in new[] { (6f, 17f), (10f, 17f), (14f, -17f), (18f, -17f) })
                p.Poser("poteau-angle", x, z, 0f, k_Fond);
            p.Apparition(k_Tranchee, 5f, 18.5f, k_Est, k_Fond);
            p.Apparition(k_Tranchee, 18.6f, 18.5f, k_Ouest, k_Fond);
            p.Apparition(k_Tranchee, 5.4f, -18.5f, k_Est, k_Fond);
            p.Apparition(k_Tranchee, 18.9f, -18.5f, k_Ouest, k_Fond);

            // Deux massifs de terre séparés par un passage : on tourne autour de chacun. Un abri s'ouvre dans chacun.
            Massif(p, 8f, -14f, 16f, 0f, (x, z) => x > 12f && z is > -10f and < -6f);
            p.Mur("talus", 8f, -14f, 8f, 0f, k_Ouest, k_Fond);
            p.Mur("talus", 16f, -14f, 16f, -10f, k_Est, k_Fond);
            p.Mur("talus", 16f, -6f, 16f, 0f, k_Est, k_Fond);
            p.Poser("abri", 14f, -8f, k_Est, k_Fond);
            p.Poser("talus-angle", 16f, -10f, 0f, k_Fond);
            p.Poser("talus-angle", 16f, -6f, 0f, k_Fond);
            p.Apparition(k_Tranchee, 13.4f, -8f, k_Est, k_Fond);

            Massif(p, 8f, 4f, 16f, 14f, (x, z) => x < 12f && z is > 6f and < 10f);
            p.Mur("talus", 16f, 4f, 16f, 14f, k_Est, k_Fond);
            p.Mur("talus", 8f, 4f, 8f, 6f, k_Ouest, k_Fond);
            p.Mur("talus", 8f, 10f, 8f, 14f, k_Ouest, k_Fond);
            p.Poser("abri", 10f, 8f, k_Ouest, k_Fond);
            p.Poser("talus-angle", 8f, 6f, 0f, k_Fond);
            p.Poser("talus-angle", 8f, 10f, 0f, k_Fond);
            p.Apparition(k_Tranchee, 10.6f, 8f, k_Ouest, k_Fond);

            foreach (var (x, z, rotation) in new[] { (10.5f, -11.5f, 70f), (10.2f, -4f, 15f), (13.4f, 11.6f, -20f), (14f, 6f, 50f) })
                p.Poser("barbeles", x, z, rotation, k_Fond + 2.66f);

            // Caillebotis dans les couloirs.
            p.Mur("caillebotis", 5.9f, -4f, 5.9f, 14f, k_Est, k_Fond);
            p.Mur("caillebotis", 8f, 2f, 16f, 2f, k_Nord, k_Fond);
            p.Mur("caillebotis", 18f, -16f, 18f, 16f, k_Est, k_Fond);
            p.Mur("caillebotis", 8f, 15.6f, 16f, 15.6f, k_Nord, k_Fond);
            p.Mur("caillebotis", 6f, -15.4f, 16f, -15.4f, k_Nord, k_Fond);

            p.Poser("gabion", 7.15f, -1.2f, 10f, k_Fond);
            p.Poser("gabion", 7.1f, -2f, 50f, k_Fond);
            p.Poser("tonneaux", 19.1f, -4.5f, 88f, k_Fond);
            p.Poser("caisses", 16.95f, 12.4f, 94f, k_Fond);
            p.Poser("caisse-munitions", 16.85f, 10.9f, 80f, k_Fond);
            p.Poser("caisses", 4.75f, -14.6f, 88f, k_Fond);

            p.Brasero(19.05f, 2f, k_Fond);
            p.Lanterne(7.3f, -6.5f, k_Ouest);
            p.Lanterne(7.2f, 4.6f, k_Ouest, k_Fond);
            p.Lanterne(16.7f, 15.2f, k_Est, k_Fond);
            p.Lanterne(16.7f, -13.4f, k_Est, k_Fond);
        }

        /// <summary>Terre entre quatre murs, avec les faces nord et sud. Les deux autres dépendent des abris.</summary>
        static void Massif(Plan p, float x0, float z0, float x1, float z1, Func<float, float, bool> abri)
        {
            p.Sol("remblai", 2f, x0, z0, x1, z1, k_Fond, (x, z) => !abri(x, z));
            p.Mur("talus", x0, z0, x1, z0, k_Sud, k_Fond);
            p.Mur("talus", x0, z1, x1, z1, k_Nord, k_Fond);
            foreach (var x in new[] { x0, x1 })
            {
                p.Poser("talus-angle", x, z0, 0f, k_Fond);
                p.Poser("talus-angle", x, z1, 0f, k_Fond);
            }
        }

        /// <summary>Hors d'atteinte : des silhouettes au-dessus des murs.</summary>
        static void Lointains(Plan p)
        {
            foreach (var (x, z, rotation) in new[]
                     {
                         (-24.5f, 12f, 20f), (-25f, -9f, 130f), (-10f, -25f, 250f), (9f, -25.5f, 75f), (26f, -9f, 190f), (28f, 15f, 310f), (-5f, 25.5f, 40f)
                     })
                p.Poser("arbre-mort", x, z, rotation);

            // Les hauteurs au nord et à l'est ; la mer est au sud.
            p.Poser("colline", -16f, 43f, 172f, -2f);
            p.Poser("colline", 15f, 47f, 190f, -1f);
            p.Poser("colline", 48f, 24f, 240f, -2f);
            p.Poser("colline", 53f, -12f, 275f, -1f);
        }
    }
}
