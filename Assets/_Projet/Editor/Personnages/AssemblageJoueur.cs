using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>Corps, têtes coiffées et prefab du soldat que chaque joueur incarne.</summary>
    public sealed class AssemblageJoueur
    {
        static readonly string[] s_Corps =
        {
            "tunique", "pantalon", "molletieres", "chaussures", "main_gauche", "main_droite", "ceinture", "boucle", "cartouchieres", "bandouliere", "brassard"
        };

        static readonly Dictionary<string, string[]> s_Coiffes = new()
        {
            ["Casque"] = new[] { "coiffe_casque" },
            ["Kepi"] = new[] { "coiffe_kepi", "visiere_kepi" },
            ["Casquette"] = new[] { "coiffe_casquette", "visiere_casquette" },
            ["Bonnet"] = new[] { "coiffe_bonnet" },
            ["Chapeau"] = new[] { "coiffe_chapeau" },
            ["Toile"] = new[] { "coiffe_toile" }
        };

        /// <summary>Huit soldats qui se distinguent par la coiffe, le drap, le brassard et le visage. Aucun insigne.</summary>
        static readonly (string coiffe, Color drap, int accent, int carnation, int visage)[] s_Tenues =
        {
            ("Casque", new Color(0.56f, 0.48f, 0.32f), 0, 0, 0),
            ("Kepi", new Color(0.44f, 0.52f, 0.62f), 2, 2, 1),
            ("Chapeau", new Color(0.48f, 0.48f, 0.34f), 1, 0, 2),
            ("Toile", new Color(0.50f, 0.45f, 0.33f), 3, 4, 1),
            ("Casquette", new Color(0.50f, 0.40f, 0.27f), 4, 6, 0),
            ("Bonnet", new Color(0.42f, 0.45f, 0.38f), 5, 1, 2),
            ("Casque", new Color(0.68f, 0.62f, 0.47f), 6, 3, 1),
            ("Chapeau", new Color(0.33f, 0.36f, 0.44f), 7, 5, 0)
        };

        readonly struct Os
        {
            public readonly string nom;
            public readonly string parent;
            public readonly Vector3 repos;

            public Os(string nom, string parent, Vector3 repos)
            {
                this.nom = nom;
                this.parent = parent;
                this.repos = repos;
            }
        }

        readonly ModelePersonnages m_Modele;
        readonly List<Os> m_Os = new();

        public AssemblageJoueur(ModelePersonnages modele)
        {
            m_Modele = modele;
            foreach (var gauche in new[] { true, false })
            {
                var cote = gauche ? "Gauche" : "Droit";
                var (bras, avantBras, main) = gauche
                    ? (OsHumain.BrasGauche, OsHumain.AvantBrasGauche, OsHumain.MainGauche)
                    : (OsHumain.BrasDroit, OsHumain.AvantBrasDroit, OsHumain.MainDroite);
                m_Os.Add(new Os("HautBras" + cote, bras.ToString(), modele.Repos(bras)));
                m_Os.Add(new Os("MilieuAvantBras" + cote, avantBras.ToString(), Vector3.Lerp(modele.Repos(avantBras), modele.Repos(main), 0.5f)));
                m_Os.Add(new Os("BasAvantBras" + cote, avantBras.ToString(), modele.Repos(main)));
            }
            foreach (var gauche in new[] { true, false })
                foreach (var doigt in ModelePersonnages.NomsDoigts)
                    for (var phalange = 1; phalange <= 3; phalange++)
                    {
                        var nom = NomPack(gauche, doigt, phalange);
                        var parent = phalange == 1 ? (gauche ? OsHumain.MainGauche : OsHumain.MainDroite).ToString() : NomPack(gauche, doigt, phalange - 1);
                        m_Os.Add(new Os(nom, parent, modele.Repos(nom)));
                    }
        }

        static string NomPack(bool gauche, string doigt, int phalange) => $"{(gauche ? "Left" : "Right")}Hand{doigt}{phalange}";

        public Mesh Corps()
        {
            var os = Enum.GetNames(typeof(OsHumain)).Select((nom, i) => (nom, m_Modele.Repos((OsHumain)i))).Concat(m_Os.Select(o => (o.nom, o.repos))).ToArray();
            return new FusionMaillages(m_Modele, os, Repartir).Fusionner("Joueur Corps", s_Corps);
        }

        /// <summary>Une tête par coiffe : à part du corps, car on ne dessine pas la sienne.</summary>
        public Dictionary<string, Mesh> Tetes(Func<Mesh, Mesh> enregistrer)
        {
            var os = s_OsTete.Select(o => (o.ToString(), m_Modele.Repos(o))).ToArray();
            var fusion = new FusionMaillages(m_Modele, os, (_, nom, poids) => new[]
            {
                (nom == "Head" ? nameof(OsHumain.Tete) : nom == "Neck" ? nameof(OsHumain.Cou) : nameof(OsHumain.Poitrine), poids)
            });
            return s_Coiffes.ToDictionary(c => c.Key, c => enregistrer(fusion.Fusionner("Joueur " + c.Key, c.Value.Prepend("tete"))));
        }

        static readonly OsHumain[] s_OsTete = { OsHumain.Poitrine, OsHumain.Cou, OsHumain.Tete };

        /// <summary>
        /// Répartit bras et avant-bras sur les os de torsion : la manche se tord peu à peu, sans s'étrangler au poignet
        /// ni à l'épaule.
        /// </summary>
        IEnumerable<(string, float)> Repartir(Vector3 p, string nom, float poids)
        {
            var i = Array.IndexOf(ModelePersonnages.NomsOs, nom);
            if (i < 0)
            {
                yield return (nom, poids); // phalanges
                yield break;
            }

            var os = (OsHumain)i;
            var gauche = os is OsHumain.BrasGauche or OsHumain.AvantBrasGauche;
            var cote = gauche ? "Gauche" : "Droit";
            if (os is OsHumain.BrasGauche or OsHumain.BrasDroit)
            {
                var part = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.80f, Avancee(p, os)));
                yield return ("HautBras" + cote, poids * (1f - part));
                yield return (os.ToString(), poids * part);
            }
            else if (os is OsHumain.AvantBrasGauche or OsHumain.AvantBrasDroit)
            {
                var part = Mathf.Clamp01(Avancee(p, os)) * 2f;
                yield return (os.ToString(), poids * Mathf.Max(0f, 1f - part));
                yield return ("MilieuAvantBras" + cote, poids * (1f - Mathf.Abs(1f - part)));
                yield return ("BasAvantBras" + cote, poids * Mathf.Max(0f, part - 1f));
            }
            else
                yield return (os.ToString(), poids);
        }

        /// <summary>Place d'un point le long d'un os, de 0 (articulation) à 1 (os suivant).</summary>
        float Avancee(Vector3 p, OsHumain os)
        {
            var debut = m_Modele.Repos(os);
            var axe = m_Modele.Repos(os + 1) - debut;
            return Vector3.Dot(p - debut, axe) / axe.sqrMagnitude;
        }

        public GameObject Prefab(Material materiau, Mesh maillage, IReadOnlyDictionary<string, Mesh> tetes, BanqueAnimations animations)
        {
            var racine = new GameObject("Joueur");
            var corps = new GameObject("Corps").transform;
            corps.SetParent(racine.transform, false);
            var os = AssemblageZombie.CreerOs(m_Modele, corps);
            var tous = os.ToDictionary(t => t.name);
            var repos = Enum.GetNames(typeof(OsHumain)).ToDictionary(nom => nom, nom => m_Modele.Repos(Enum.Parse<OsHumain>(nom)));
            foreach (var o in m_Os)
            {
                var t = new GameObject(o.nom).transform;
                t.SetParent(tous[o.parent], false);
                t.localPosition = o.repos - repos[o.parent];
                tous.Add(o.nom, t);
                repos.Add(o.nom, o.repos);
            }

            var renduCorps = Rendu("Tenue", corps, maillage, materiau, os.Concat(m_Os.Select(o => tous[o.nom])).ToArray(), os[0], 2.6f);
            var renduTete = Rendu("Tete coiffee", corps, tetes["Casque"], materiau, s_OsTete.Select(o => os[(int)o]).ToArray(), os[(int)OsHumain.Tete], 0.9f);

            Transform Repere(string nom)
            {
                var t = new GameObject(nom).transform;
                t.SetParent(racine.transform, false);
                return t;
            }

            var champs = new SerializedObject(racine.AddComponent<CorpsHumain>());
            champs.FindProperty("m_Animations").objectReferenceValue = animations;
            champs.FindProperty("m_Corps").objectReferenceValue = corps;
            champs.FindProperty("m_RenduCorps").objectReferenceValue = renduCorps;
            champs.FindProperty("m_RenduTete").objectReferenceValue = renduTete;
            champs.FindProperty("m_PaumeGauche").objectReferenceValue = Repere("Paume gauche");
            champs.FindProperty("m_PaumeDroite").objectReferenceValue = Repere("Paume droite");
            champs.FindProperty("m_Sommet").objectReferenceValue = Repere("Sommet");
            champs.FindProperty("m_ReposPaumeGauche").boxedValue = ReposPaume(true);
            champs.FindProperty("m_ReposPaumeDroite").boxedValue = ReposPaume(false);
            champs.FindProperty("m_Yeux").vector3Value = new Vector3(0f, 1.7415f, 0.088f);
            AssemblageZombie.Remplir(champs.FindProperty("m_Os"), os, (p, t) => p.objectReferenceValue = t);
            AssemblageZombie.Remplir(champs.FindProperty("m_Torsions"), m_Os.Take(6).Select(o => tous[o.nom]).ToArray(), (p, t) => p.objectReferenceValue = t);
            Doigts(champs.FindProperty("m_DoigtsGauche"), true, tous);
            Doigts(champs.FindProperty("m_DoigtsDroite"), false, tous);
            AssemblageZombie.Remplir(champs.FindProperty("m_Tenues"), s_Tenues, (p, t) => p.boxedValue = new CorpsHumain.Tenue
            {
                tete = tetes[t.coiffe],
                aspect = AspectPersonnage.Composer(t.drap, t.accent, t.carnation, 0f, 0.28f, t.visage)
            });
            champs.ApplyModifiedPropertiesWithoutUndo();
            return racine;
        }

        Pose ReposPaume(bool gauche)
        {
            var paume = m_Modele.Paume(gauche);
            paume.position -= m_Modele.Repos(gauche ? OsHumain.MainGauche : OsHumain.MainDroite);
            return paume;
        }

        void Doigts(SerializedProperty main, bool gauche, IReadOnlyDictionary<string, Transform> os)
        {
            var phalanges = ModelePersonnages.NomsDoigts.SelectMany(d => Enumerable.Range(1, 3).Select(i => (doigt: d, i))).ToArray();
            AssemblageZombie.Remplir(main.FindPropertyRelative("m_Phalanges"), phalanges, (p, f) => p.objectReferenceValue = os[NomPack(gauche, f.doigt, f.i)]);
            AssemblageZombie.Remplir(main.FindPropertyRelative("m_Axes"), phalanges, (p, f) => p.vector3Value = m_Modele.AxeDoigt(gauche, f.doigt, f.i));
        }

        static SkinnedMeshRenderer Rendu(string nom, Transform corps, Mesh maillage, Material materiau, Transform[] os, Transform racine, float cote)
        {
            var rendu = new GameObject(nom).AddComponent<SkinnedMeshRenderer>();
            rendu.transform.SetParent(corps, false);
            rendu.sharedMesh = maillage;
            rendu.sharedMaterial = materiau;
            rendu.bones = os;
            rendu.rootBone = racine;
            rendu.localBounds = new Bounds(Vector3.zero, Vector3.one * cote);
            return rendu;
        }
    }
}
