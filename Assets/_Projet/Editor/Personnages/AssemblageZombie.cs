using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using Random = System.Random;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>Maillages, variantes, volumes à toucher et prefab du zombie.</summary>
    public sealed class AssemblageZombie
    {
        /// <summary>Os du maillage : ceux de <see cref="OsHumain"/>. Les doigts, figés en griffes, suivent la main.</summary>
        static readonly string[] s_Os = Enum.GetNames(typeof(OsHumain));

        static readonly string[] s_Communs = { "pantalon", "chaussures", "tete_zombie", "main_gauche", "main_droite", "ceinture", "boucle" };
        static readonly string[] s_Entier = { "tunique", "molletieres", "cartouchieres", "bandouliere" };
        static readonly string[] s_Dechire = { "tunique_dechiree", "molletiere_gauche", "jambe_dechiree", "jambe_nue", "bras_nus" };

        static readonly Dictionary<string, string[]> s_Coiffes = new()
        {
            ["Nu"] = Array.Empty<string>(),
            ["Casque"] = new[] { "coiffe_casque" },
            ["Kepi"] = new[] { "coiffe_kepi", "visiere_kepi" },
            ["Casquette"] = new[] { "coiffe_casquette", "visiere_casquette" },
            ["Bonnet"] = new[] { "coiffe_bonnet" },
            ["Chapeau"] = new[] { "coiffe_chapeau" },
            ["Toile"] = new[] { "coiffe_toile" }
        };

        /// <summary>Silhouettes et teintes de drap de quatre armées de 1915, sans aucun insigne.</summary>
        static readonly (string[] silhouettes, Color[] draps)[] s_Armees =
        {
            (new[] { "EntierToile", "DechireBonnet", "DechireToile", "DechireNu" }, new[] { new Color(0.50f, 0.46f, 0.33f), new Color(0.45f, 0.44f, 0.34f) }),
            (new[] { "EntierCasque", "DechireCasquette", "EntierNu" }, new[] { new Color(0.54f, 0.46f, 0.31f), new Color(0.48f, 0.42f, 0.30f) }),
            (new[] { "EntierChapeau", "DechireNu", "DechireCasquette" }, new[] { new Color(0.49f, 0.47f, 0.33f), new Color(0.44f, 0.44f, 0.35f) }),
            (new[] { "EntierKepi", "DechireKepi", "EntierNu" }, new[] { new Color(0.44f, 0.51f, 0.60f), new Color(0.38f, 0.43f, 0.52f) })
        };

        readonly ModelePersonnages m_Modele;
        readonly Dictionary<string, (Matrix4x4 position, Quaternion rotation)> m_Griffes = new();

        public AssemblageZombie(ModelePersonnages modele)
        {
            m_Modele = modele;
            foreach (var gauche in new[] { true, false })
                foreach (var doigt in ModelePersonnages.NomsDoigts)
                    Griffer(gauche, doigt);
        }

        static IEnumerable<string> Silhouettes => s_Armees.SelectMany(a => a.silhouettes).Distinct();

        /// <summary>Un maillage par silhouette : tenue entière ou déchirée, et coiffe.</summary>
        public Dictionary<string, Mesh> Maillages(Func<Mesh, Mesh> enregistrer)
        {
            var os = s_Os.Select((nom, i) => (nom, m_Modele.Repos((OsHumain)i))).ToArray();
            var fusion = new FusionMaillages(m_Modele, os, (_, nom, poids) => new[] { (OsProche(nom), poids) });
            return Silhouettes.ToDictionary(s => s, s =>
            {
                var dechire = s.StartsWith("Dechire");
                var pieces = s_Communs.Concat(dechire ? s_Dechire : s_Entier).Concat(s_Coiffes[s.Replace("Dechire", "").Replace("Entier", "")]);
                return enregistrer(fusion.Fusionner($"Zombie {s}", pieces, Poser));
            });
        }

        /// <summary>Os du jeu qui porte un os du pack : la main pour les doigts.</summary>
        static string OsProche(string nom)
        {
            var i = Array.IndexOf(ModelePersonnages.NomsOs, nom);
            if (i >= 0)
                return s_Os[i];
            return nom.StartsWith("Left") ? nameof(OsHumain.MainGauche)
                : nom.StartsWith("Right") ? nameof(OsHumain.MainDroite)
                : nameof(OsHumain.Bassin);
        }

        /// <summary>Doigts écartés et crochus, un peu différents d'un doigt à l'autre.</summary>
        void Griffer(bool gauche, string doigt)
        {
            var angles = doigt switch
            {
                "Thumb" => new[] { 8f, 22f, 30f },
                "Index" => new[] { 12f, 48f, 34f },
                "Middle" => new[] { 26f, 44f, 38f },
                "Ring" => new[] { 34f, 52f, 34f },
                _ => new[] { 18f, 40f, 30f }
            };
            var parent = Matrix4x4.identity;
            var rotation = Quaternion.identity;
            for (var phalange = 1; phalange <= 3; phalange++)
            {
                var nom = $"{(gauche ? "Left" : "Right")}Hand{doigt}{phalange}";
                var p = m_Modele.Repos(nom);
                var r = Quaternion.AngleAxis(angles[phalange - 1], m_Modele.AxeDoigt(gauche, doigt, phalange));
                parent = parent * Matrix4x4.Translate(p) * Matrix4x4.Rotate(r) * Matrix4x4.Translate(-p);
                rotation *= r;
                m_Griffes[nom] = (parent, rotation);
            }
        }

        Vector3 Poser(Vector3 v, BoneWeight w, string[] os, bool direction)
        {
            Vector3 Part(int i, float poids) =>
                poids <= 0f ? Vector3.zero
                : poids * (!m_Griffes.TryGetValue(os[i], out var g) ? v : direction ? g.rotation * v : g.position.MultiplyPoint3x4(v));
            return Part(w.boneIndex0, w.weight0) + Part(w.boneIndex1, w.weight1) + Part(w.boneIndex2, w.weight2) + Part(w.boneIndex3, w.weight3);
        }

        /// <summary>32 zombies : tailles, teintes, saleté, sang et démarches tirés une fois pour toutes.</summary>
        static VarianteZombie[] Variantes(IReadOnlyDictionary<string, Mesh> maillages)
        {
            var tirage = new Random(1915);
            float Entre(float a, float b) => a + (b - a) * (float)tirage.NextDouble();
            var variantes = new VarianteZombie[32];
            for (var i = 0; i < variantes.Length; i++)
            {
                var (silhouettes, draps) = s_Armees[i % s_Armees.Length];
                var drap = draps[i / s_Armees.Length % draps.Length] * Entre(0.86f, 1.06f);
                var boite = tirage.NextDouble() < 0.55;
                var bras = tirage.NextDouble();
                variantes[i] = new VarianteZombie
                {
                    maillage = maillages[silhouettes[i / s_Armees.Length % silhouettes.Length]],
                    aspect = AspectPersonnage.Composer(drap, 0, new[] { 0, 1, 2, 4, 5 }[tirage.Next(5)], Entre(0.15f, 1f), Entre(0.2f, 1f), tirage.Next(3)),
                    taille = Entre(0.93f, 1.05f),
                    marche = tirage.Next(3) switch { 0 => Mouvement.Marche, 1 => Mouvement.MarcheLourde, _ => Mouvement.MarchePressee },
                    bras = bras < 0.38 ? BrasZombie.Pendants : bras < 0.64 ? BrasZombie.Tendus : bras < 0.80 ? BrasZombie.UnSeulTendu : BrasZombie.Crispes,
                    boiterie = boite ? Entre(0.45f, 1f) : 0f,
                    jambeGaucheFaible = tirage.Next(2) == 0,
                    voute = Entre(9f, 30f),
                    teteInclinee = Entre(-24f, 24f),
                    roulis = Entre(3f, 10f)
                };
            }
            return variantes;
        }

        public GameObject Prefab(Material materiau, IReadOnlyDictionary<string, Mesh> maillages, BanqueAnimations animations, DonneesEnnemi donnees)
        {
            var racine = new GameObject("Zombie");
            var corps = new GameObject("Corps").transform;
            corps.SetParent(racine.transform, false);
            var os = CreerOs(m_Modele, corps);

            var rendu = new GameObject("Rendu").AddComponent<SkinnedMeshRenderer>();
            rendu.transform.SetParent(corps, false);
            rendu.sharedMesh = maillages["EntierNu"];
            rendu.sharedMaterial = materiau;
            rendu.bones = os;
            rendu.rootBone = os[0];
            // Large assez pour les bras tendus, la chute et la sortie de terre : pas de recalcul à chaque image.
            rendu.localBounds = new Bounds(Vector3.zero, new Vector3(2.4f, 2.4f, 2.4f));
            rendu.quality = SkinQuality.Bone2;

            var zombie = racine.AddComponent<CorpsZombie>();
            var champs = new SerializedObject(zombie);
            champs.FindProperty("m_Donnees").objectReferenceValue = donnees;
            champs.FindProperty("m_Animations").objectReferenceValue = animations;
            champs.FindProperty("m_Corps").objectReferenceValue = corps;
            champs.FindProperty("m_Rendu").objectReferenceValue = rendu;
            Remplir(champs.FindProperty("m_Os"), os, (p, t) => p.objectReferenceValue = t);
            Remplir(champs.FindProperty("m_Variantes"), Variantes(maillages), (p, v) => p.boxedValue = v);
            Remplir(champs.FindProperty("m_Volumes"), Volumes(os), (p, v) => p.boxedValue = v);
            champs.ApplyModifiedPropertiesWithoutUndo();
            return racine;
        }

        /// <summary>Os du personnage, en pose de repos, tous sans rotation.</summary>
        public static Transform[] CreerOs(ModelePersonnages modele, Transform racine)
        {
            var os = new Transform[PoseHumaine.NombreOs];
            for (var i = 0; i < os.Length; i++)
            {
                var parent = SqueletteHumain.Parent(i);
                os[i] = new GameObject(s_Os[i]).transform;
                os[i].SetParent(parent < 0 ? racine : os[parent], false);
                os[i].localPosition = modele.Repos((OsHumain)i) - (parent < 0 ? Vector3.zero : modele.Repos((OsHumain)parent));
            }
            return os;
        }

        public static void Remplir<T>(SerializedProperty tableau, IReadOnlyList<T> valeurs, Action<SerializedProperty, T> ecrire)
        {
            tableau.arraySize = valeurs.Count;
            for (var i = 0; i < valeurs.Count; i++)
                ecrire(tableau.GetArrayElementAtIndex(i), valeurs[i]);
        }

        // ----- Volumes à toucher

        /// <summary>Capsules posées sur les os, dont le rayon est mesuré sur le maillage.</summary>
        VolumeTouche[] Volumes(Transform[] os)
        {
            Vector3 P(OsHumain o) => m_Modele.Repos(o);
            var epaule = P(OsHumain.BrasGauche);
            var volumes = new List<VolumeTouche>
            {
                // Le crâne : du menton au sommet, coiffe non comprise.
                Capsule(os, ZoneCorps.Tete, OsHumain.Tete, new Vector3(0f, 1.703f, 0.006f), new Vector3(0f, 1.768f, 0.002f), 0.104f),
                Capsule(os, ZoneCorps.Torse, OsHumain.Poitrine, new Vector3(epaule.x * 0.52f, 1.40f, 0f), new Vector3(-epaule.x * 0.52f, 1.40f, 0f), 0.135f),
                Capsule(os, ZoneCorps.Torse, OsHumain.Colonne, new Vector3(-0.060f, 1.21f, 0f), new Vector3(0.060f, 1.21f, 0f), 0.140f),
                Capsule(os, ZoneCorps.Torse, OsHumain.Bassin, new Vector3(-0.075f, 1.00f, 0f), new Vector3(0.075f, 1.00f, 0f), 0.140f)
            };
            foreach (var gauche in new[] { true, false })
            {
                var bras = gauche ? OsHumain.BrasGauche : OsHumain.BrasDroit;
                var cuisse = gauche ? OsHumain.CuisseGauche : OsHumain.CuisseDroite;
                var zoneBras = gauche ? ZoneCorps.BrasGauche : ZoneCorps.BrasDroit;
                var zoneJambe = gauche ? ZoneCorps.JambeGauche : ZoneCorps.JambeDroite;
                var main = P(bras + 2) + (P(bras + 2) - P(bras + 1)).normalized * 0.10f;
                volumes.Add(Capsule(os, zoneBras, bras, P(bras), P(bras + 1)));
                volumes.Add(Capsule(os, zoneBras, bras + 1, P(bras + 1), main));
                volumes.Add(Capsule(os, zoneJambe, cuisse, P(cuisse) + Vector3.down * 0.06f, P(cuisse + 1)));
                volumes.Add(Capsule(os, zoneJambe, cuisse + 1, P(cuisse + 1), P(cuisse + 2)));
                volumes.Add(Capsule(os, zoneJambe, cuisse + 2, P(cuisse + 2) + new Vector3(0f, -0.075f, -0.02f), P(cuisse + 3) + new Vector3(0f, 0.01f, 0.05f)));
            }
            return volumes.ToArray();
        }

        VolumeTouche Capsule(Transform[] os, ZoneCorps zone, OsHumain porteur, Vector3 debut, Vector3 fin, float rayon = 0f)
        {
            if (rayon <= 0f)
            {
                var ecarts = new List<float>();
                foreach (var piece in s_Communs.Concat(s_Entier).Select(p => m_Modele[p]))
                    for (var i = 0; i < piece.sommets.Length; i++)
                        if (piece.poids[i].weight0 > 0.6f && OsProche(piece.os[piece.poids[i].boneIndex0]) == s_Os[(int)porteur])
                            ecarts.Add(HandleUtility.DistancePointLine(piece.sommets[i], debut, fin));
                ecarts.Sort();
                rayon = ecarts[(int)(ecarts.Count * 0.7f)];
            }
            var origine = m_Modele.Repos(porteur);
            return new VolumeTouche { os = os[(int)porteur], debut = debut - origine, fin = fin - origine, rayon = Mathf.Round(rayon * 1000f) / 1000f, zone = zone };
        }
    }
}
