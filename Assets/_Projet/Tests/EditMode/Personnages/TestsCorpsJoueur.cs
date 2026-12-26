using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Joueur;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Corps du joueur : tête et mains exactes, articulations humaines, rien d'absurde ni d'alloué.</summary>
    public sealed class TestsCorpsJoueur
    {
        const string k_Prefab = "Assets/_Projet/Prefabs/Personnages/Joueur.prefab";
        const float k_Image = 1f / 72f;

        CorpsHumain m_Corps;
        Transform[] m_Os;
        System.Random m_Hasard;
        int m_Tordus;

        [SetUp]
        public void Creer()
        {
            m_Corps = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Prefab)).GetComponent<CorpsHumain>();
            m_Corps.Preparer(false, 0);
            m_Os = System.Array.ConvertAll(System.Enum.GetNames(typeof(OsHumain)), nom => Chercher(m_Corps.transform, nom));
            m_Hasard = new System.Random(1915);
            m_Tordus = 0;
        }

        [TearDown]
        public void Detruire() => Object.DestroyImmediate(m_Corps.gameObject);

        static Transform Chercher(Transform t, string nom)
        {
            if (t.name == nom)
                return t;
            foreach (Transform enfant in t)
                if (Chercher(enfant, nom) is { } trouve)
                    return trouve;
            return null;
        }

        Transform Os(OsHumain os) => m_Os[(int)os];

        float Entre(float a, float b) => Mathf.Lerp(a, b, (float)m_Hasard.NextDouble());

        static PoseJoueur Debout(float yeux = 1.65f) => new()
        {
            Tete = new Vector3(0f, yeux, 0f),
            RotationTete = Quaternion.identity,
            MainGauche = new Vector3(-0.28f, yeux * 0.55f, 0.1f),
            RotationGauche = Quaternion.Euler(50f, 0f, 0f),
            MainDroite = new Vector3(0.28f, yeux * 0.55f, 0.1f),
            RotationDroite = Quaternion.Euler(50f, 0f, 0f),
            RotationArme = Quaternion.identity
        };

        /// <summary>Pose qu'un vrai joueur peut prendre : tête penchée ou baissée, mains devant lui à portée de bras.</summary>
        PoseJoueur Plausible()
        {
            var yeux = Entre(1.0f, 1.75f);
            var pose = Debout(yeux);
            pose.Pieds = new Vector3(Entre(-50f, 50f), Entre(-2f, 5f), Entre(-50f, 50f));
            pose.Lacet = Entre(0f, 360f);
            var corps = Quaternion.Euler(0f, pose.Lacet, 0f);
            pose.RotationTete = corps * Quaternion.Euler(Entre(-35f, 45f), Entre(-45f, 45f), Entre(-12f, 12f));
            pose.Tete = corps * new Vector3(Entre(-0.08f, 0.08f), yeux, Entre(-0.03f, 0.10f));
            for (var i = 0; i < 2; i++)
            {
                var cote = i == 0 ? -1f : 1f;
                var vers = Quaternion.Euler(Entre(-45f, 55f), cote * Entre(-22f, 45f), 0f);
                var epaule = pose.Tete + corps * new Vector3(cote * 0.17f, -0.24f, -0.08f);
                var main = epaule + corps * vers * Vector3.forward * Entre(0.30f, 0.50f);
                var rotation = corps * vers * Quaternion.Euler(Entre(-25f, 25f), cote * Entre(-30f, 5f), cote * Entre(-25f, 60f));
                if (i == 0)
                    (pose.MainGauche, pose.RotationGauche) = (main, rotation);
                else
                    (pose.MainDroite, pose.RotationDroite) = (main, rotation);
            }
            return pose;
        }

        void Tenir(in PoseJoueur pose, bool aTerre = false, int images = 40)
        {
            for (var i = 0; i < images; i++)
                m_Corps.Appliquer(pose, aTerre, k_Image);
        }

        [Test]
        public void MainsEtTeteExactes()
        {
            const int poses = 400;
            var manquees = 0;
            for (var i = 0; i < poses; i++)
            {
                var pose = Plausible();
                Tenir(pose);
                VerifierTete(pose);
                for (var j = 0; j < 2; j++)
                {
                    var cible = pose.Pieds + (j == 0 ? pose.MainGauche : pose.MainDroite);
                    if (Vector3.Distance(m_Corps.Paume(j == 0).position, cible) > 0.01f)
                        manquees++;
                    VerifierBras(j == 0, i);
                }
            }
            // Quelques tirages au hasard mettent la main un peu hors de portée : le bras se tend alors.
            Assert.LessOrEqual(manquees, poses * 2 / 50, "mains à plus d'un centimètre de leur cible");
            Assert.LessOrEqual(m_Tordus, poses * 2 / 20, "avant-bras tordus au-delà de l'amplitude humaine");
        }

        void VerifierTete(in PoseJoueur pose)
        {
            var tete = Os(OsHumain.Tete);
            Assert.Less(Quaternion.Angle(tete.rotation, pose.RotationTete), 0.2f, "rotation de la tête");
            var yeux = tete.position + tete.rotation * YeuxDepuisTete();
            Assert.Less(Vector3.Distance(yeux, pose.Yeux), 0.005f, "place de la tête");
        }

        /// <summary>Écart entre l'articulation du crâne et les yeux, lu sur une pose droite.</summary>
        Vector3 YeuxDepuisTete()
        {
            var champs = new SerializedObject(m_Corps);
            var repos = Vector3.zero;
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(k_Prefab).transform;
            for (var t = Chercher(modele, nameof(OsHumain.Tete)); t.name != "Corps"; t = t.parent)
                repos += t.localPosition;
            return (champs.FindProperty("m_Yeux").vector3Value - repos) * Os(OsHumain.Bassin).parent.localScale.x;
        }

        void VerifierBras(bool gauche, int essai)
        {
            var bras = Os(gauche ? OsHumain.BrasGauche : OsHumain.BrasDroit).position;
            var coude = Os(gauche ? OsHumain.AvantBrasGauche : OsHumain.AvantBrasDroit).position;
            var main = Os(gauche ? OsHumain.MainGauche : OsHumain.MainDroite).position;
            Assert.Greater(Vector3.Angle(bras - coude, main - coude), 20f, $"coude trop plié, pose {essai}");
            var poignet = m_Corps.Poignet(gauche);
            Assert.That(poignet.x, Is.InRange(-64.1f, 72.1f), $"flexion du poignet, pose {essai}");
            Assert.That(poignet.y, Is.InRange(-36.1f, 24.1f), $"écart du poignet, pose {essai}");
            // L'épaule aide un peu l'avant-bras à tourner la main ; au-delà, la manche s'étranglerait.
            Assert.That(poignet.z, Is.InRange(-150f, 150f), $"torsion de l'avant-bras, pose {essai}");
            if (Mathf.Abs(poignet.z) > 100f)
                m_Tordus++;
        }

        [Test]
        public void BrasTenduAuDelaDeSaPortee()
        {
            var pose = Debout();
            pose.MainDroite = new Vector3(0.3f, 1.4f, 3f);
            Tenir(pose);
            var epaule = Os(OsHumain.BrasDroit).position;
            var coude = Os(OsHumain.AvantBrasDroit).position;
            var main = Os(OsHumain.MainDroite).position;
            Assert.Greater(Vector3.Angle(epaule - coude, main - coude), 165f, "bras presque droit");
            Assert.Greater(Vector3.Dot((main - epaule).normalized, Vector3.forward), 0.9f, "vers la cible");
        }

        [Test]
        public void ToujoursValideAvecDesCiblesAbsurdes()
        {
            var valeurs = new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e20f, -1e20f, 0f, 40f, -40f };
            float Absurde() => m_Hasard.Next(3) == 0 ? valeurs[m_Hasard.Next(valeurs.Length)] : Entre(-3f, 3f);
            Vector3 Vecteur() => new(Absurde(), Absurde(), Absurde());
            Quaternion Rotation() => new(Absurde(), Absurde(), Absurde(), Absurde());
            for (var i = 0; i < 500; i++)
            {
                var pose = new PoseJoueur
                {
                    Pieds = Vecteur(), Lacet = Absurde(), Tete = Vecteur(), RotationTete = Rotation(),
                    MainGauche = Vecteur(), RotationGauche = Rotation(), MainDroite = Vecteur(), RotationDroite = Rotation(),
                    DoigtsGauche = new Vector2(Absurde(), Absurde()), DoigtsDroite = new Vector2(Absurde(), Absurde()),
                    Posture = (Posture)m_Hasard.Next(64), TenuDroite = (ObjetTenu)m_Hasard.Next(4)
                };
                m_Corps.Appliquer(pose, m_Hasard.Next(4) == 0, m_Hasard.Next(5) == 0 ? Absurde() : k_Image);
                foreach (var t in m_Corps.GetComponentsInChildren<Transform>())
                    Assert.IsTrue(Fini(t.position.sqrMagnitude) && Fini(t.rotation.x + t.rotation.y + t.rotation.z + t.rotation.w), $"{t.name}, essai {i}");
            }
            // Après n'importe quoi, une pose normale redevient aussitôt normale.
            Tenir(Debout());
            VerifierTete(Debout());
        }

        static bool Fini(float x) => !float.IsNaN(x) && !float.IsInfinity(x);

        [TestCase(1.5f, 0f), TestCase(1.5f, 90f), TestCase(1.5f, -90f), TestCase(1.5f, 180f), TestCase(3.4f, 0f), TestCase(3.4f, 45f),
         TestCase(3.4f, 90f), TestCase(3.4f, -90f), TestCase(3.4f, 180f), TestCase(5.4f, 0f)]
        public void PiedsPosesSansPatiner(float vitesse, float direction)
        {
            var pose = Debout();
            var avance = Quaternion.Euler(0f, direction, 0f) * Vector3.forward * (vitesse * k_Image);
            var pieds = new[] { Os(OsHumain.PiedGauche), Os(OsHumain.PiedDroit) };
            var avant = new Vector3[2];
            var immobiles = new int[2];
            const int debut = 72, fin = 288;
            for (var i = 0; i < fin; i++)
            {
                pose.Pieds += avance;
                m_Corps.Appliquer(pose, false, k_Image);
                for (var j = 0; j < 2; j++)
                {
                    var p = pieds[j].position;
                    var ecart = new Vector2(p.x - avant[j].x, p.z - avant[j].z).magnitude / k_Image;
                    avant[j] = p;
                    if (i < debut || ecart > vitesse * 0.3f)
                        continue;
                    immobiles[j]++;
                    Assert.Less(p.y, 0.34f, "un pied immobile est posé, pas en l'air");
                }
            }
            // Un pied qui patine ne serait jamais immobile. En courant, il ne porte qu'un court instant.
            var minimum = vitesse < 2f ? 0.30f : 0.08f;
            Assert.Greater(immobiles[0] / (float)(fin - debut), minimum, "pied gauche");
            Assert.Greater(immobiles[1] / (float)(fin - debut), minimum, "pied droit");
        }

        [Test]
        public void ImmobileLesPiedsRestentEnPlace()
        {
            var pose = Debout();
            Tenir(pose);
            var gauche = Os(OsHumain.PiedGauche).position;
            pose.Tete += new Vector3(0.05f, -0.02f, 0.04f);
            pose.RotationTete = Quaternion.Euler(10f, 30f, 0f);
            Tenir(pose);
            Assert.Less(Vector3.Distance(gauche, Os(OsHumain.PiedGauche).position), 0.03f);
        }

        [Test]
        public void ATerreLesAutresLeVoientAuSol()
        {
            var pose = Debout();
            Tenir(pose, true, 80);
            Assert.Less(Os(OsHumain.Tete).position.y, 0.95f, "tête descendue");
            Assert.Less(Os(OsHumain.Bassin).position.y, 0.30f, "assis au sol");
            Assert.Less(m_Corps.Paume(false).position.y, 0.75f, "mains descendues avec le corps");

            m_Corps.Preparer(true, 0);
            Tenir(pose, true, 80);
            Assert.Less(Vector3.Distance(m_Corps.Paume(false).position, pose.Pieds + pose.MainDroite), 0.01f, "pour soi, les mains restent les vraies");
            VerifierTete(pose);
        }

        [Test]
        public void SaTeteGardeSonOmbreSansGenerLaVue()
        {
            m_Corps.Preparer(true, 3);
            var tete = System.Array.Find(m_Corps.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Tete coiffee");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly, tete.shadowCastingMode);
            m_Corps.Preparer(false, 3);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, tete.shadowCastingMode);
        }

        [Test]
        public void HuitTenuesDifferentes()
        {
            Assert.AreEqual(8, m_Corps.NombreTenues);
            var tenues = new SerializedObject(m_Corps).FindProperty("m_Tenues");
            var vues = new System.Collections.Generic.HashSet<uint>();
            for (var i = 0; i < tenues.arraySize; i++)
            {
                Assert.NotNull(tenues.GetArrayElementAtIndex(i).FindPropertyRelative("tete").objectReferenceValue);
                Assert.IsTrue(vues.Add(tenues.GetArrayElementAtIndex(i).FindPropertyRelative("aspect").uintValue));
            }
            Assert.DoesNotThrow(() => m_Corps.Preparer(false, -5));
        }

        [Test]
        public void AppliquerNAlloueRien()
        {
            var pose = Plausible();
            Tenir(pose, false, 3);
            pose.DoigtsDroite = Vector2.one;
            Assert.That(() =>
            {
                for (var i = 0; i < 30; i++)
                {
                    pose.Pieds.z += 0.03f;
                    m_Corps.Appliquer(pose, i > 20, k_Image);
                }
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
