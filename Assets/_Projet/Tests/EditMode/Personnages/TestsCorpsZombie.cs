using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Corps du zombie : volumes à toucher accordés au dessin, vie dans le pool, aucune allocation.</summary>
    public sealed class TestsCorpsZombie
    {
        const float k_Image = 0.06f; // hors champ dans l'éditeur, la pose est refaite vingt fois par seconde

        CorpsZombie m_Zombie;

        [SetUp]
        public void Creer()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<CatalogueEnnemis>("Assets/_Projet/Donnees/Ennemis/CatalogueEnnemis.asset");
            Assert.AreEqual("zombie", catalogue.ennemis[0].id);
            m_Zombie = (CorpsZombie)Object.Instantiate(catalogue.ennemis[0].prefab);
        }

        [TearDown]
        public void Detruire() => Object.DestroyImmediate(m_Zombie.gameObject);

        void Vivre(AllureEnnemi allure, float vitesse, float duree)
        {
            for (var t = 0f; t < duree; t += k_Image)
                m_Zombie.Animer(allure, t, vitesse, 5f, k_Image);
        }

        bool Tirer(Vector3 origine, Vector3 cible, out ZoneCorps zone)
        {
            zone = default;
            var direction = (cible - origine).normalized;
            var proche = float.PositiveInfinity;
            foreach (var volume in m_Zombie.Volumes)
                if (volume.Toucher(origine, direction, 50f, 0f, out var distance) && distance < proche)
                {
                    proche = distance;
                    zone = volume.zone;
                }
            return proche < float.PositiveInfinity;
        }

        /// <summary>Sommets réellement dessinés, groupés par l'os qui les porte le plus.</summary>
        Dictionary<string, List<Vector3>> Dessin()
        {
            var rendu = m_Zombie.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var cuit = new Mesh();
            rendu.BakeMesh(cuit, true);
            var sommets = cuit.vertices;
            var poids = rendu.sharedMesh.boneWeights;
            var resultat = new Dictionary<string, List<Vector3>>();
            for (var i = 0; i < sommets.Length; i++)
            {
                if (poids[i].weight0 < 0.7f)
                    continue;
                var os = rendu.bones[poids[i].boneIndex0].name;
                if (!resultat.TryGetValue(os, out var liste))
                    resultat.Add(os, liste = new List<Vector3>());
                liste.Add(rendu.transform.TransformPoint(sommets[i]));
            }
            Object.DestroyImmediate(cuit);
            return resultat;
        }

        static readonly AllureEnnemi[] s_Allures = { AllureEnnemi.Immobile, AllureEnnemi.Marche, AllureEnnemi.Course, AllureEnnemi.Attaque };

        [Test]
        public void TirerSurLaTeteDessineeToucheLaTete([ValueSource(nameof(s_Allures))] AllureEnnemi allure)
        {
            for (var variante = 0; variante < m_Zombie.NombreVariantes; variante += 3)
            {
                m_Zombie.transform.SetPositionAndRotation(new Vector3(variante, 0.5f, -3f), Quaternion.Euler(0f, variante * 40f, 0f));
                m_Zombie.Preparer((byte)variante);
                Vivre(allure, allure == AllureEnnemi.Course ? 4f : allure == AllureEnnemi.Marche ? 1.2f : 0f, 0.3f + variante * 0.02f);
                var tete = Dessin()[nameof(OsHumain.Tete)];
                var centre = Vector3.zero;
                foreach (var p in tete)
                    centre += p / tete.Count;
                for (var angle = -150; angle <= 180; angle += 30)
                {
                    var origine = centre + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.3f, 6f);
                    // Un bras levé peut protéger la tête, mais le tir ne la traverse jamais sans rien toucher.
                    Assert.IsTrue(Tirer(origine, centre, out var zone), $"variante {variante}, angle {angle}");
                    if (allure != AllureEnnemi.Attaque && Mathf.Abs(angle) > 60)
                        Assert.AreEqual(ZoneCorps.Tete, zone, $"variante {variante}, angle {angle}");
                }
            }
        }

        [Test]
        public void VolumesAccordesAuDessin([ValueSource(nameof(s_Allures))] AllureEnnemi allure)
        {
            m_Zombie.Preparer(5);
            Vivre(allure, 1.5f, 0.5f);
            foreach (var (os, sommets) in Dessin())
            {
                if (os.StartsWith("Main") || os.StartsWith("Orteils"))
                    continue; // doigts et bouts de pieds : trop fins pour compter
                var dehors = 0;
                foreach (var p in sommets)
                {
                    var couvert = false;
                    foreach (var volume in m_Zombie.Volumes)
                    {
                        var a = volume.os.TransformPoint(volume.debut);
                        var ab = volume.os.TransformPoint(volume.fin) - a;
                        var part = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                        couvert |= (p - a - ab * part).magnitude < volume.rayon + 0.07f;
                    }
                    if (!couvert)
                        dehors++;
                }
                Assert.LessOrEqual(dehors, sommets.Count / 10, $"{os} dépasse des volumes");
            }
        }

        [Test]
        public void RedevientLibreApresLaMort([Values(1f, -1f)] float sens)
        {
            Assert.IsTrue(m_Zombie.Libre);
            m_Zombie.Preparer(2);
            Assert.IsFalse(m_Zombie.Libre);
            Vivre(AllureEnnemi.Marche, 1.2f, 0.5f);
            m_Zombie.Tressaillir(ZoneCorps.BrasGauche, Vector3.back);
            m_Zombie.Mourir(ZoneCorps.Tete, Vector3.forward * sens);
            var debut = m_Zombie.Volumes[0].os.position.y;
            Vivre(AllureEnnemi.Immobile, 0f, 2.5f);
            Assert.IsFalse(m_Zombie.Libre, "le corps reste visible un moment");
            var rendu = m_Zombie.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(rendu.enabled);
            Assert.Less(m_Zombie.Volumes[0].os.position.y, debut, "tombé");
            Vivre(AllureEnnemi.Immobile, 0f, 6f);
            Assert.IsTrue(m_Zombie.Libre);
            Assert.IsFalse(rendu.enabled);

            m_Zombie.Preparer(9);
            Vivre(AllureEnnemi.Marche, 1.2f, 0.5f);
            Assert.IsTrue(rendu.enabled, "resservi");
            Assert.Greater(rendu.bones[(int)OsHumain.Tete].position.y, 1f, "debout");
        }

        [Test]
        public void AttaqueToucheAuBonMoment()
        {
            var donnees = AssetDatabase.LoadAssetAtPath<DonneesEnnemi>("Assets/_Projet/Donnees/Ennemis/Zombie.asset");
            for (var variante = 0; variante < 6; variante++)
            {
                m_Zombie.Preparer((byte)variante);
                Vivre(AllureEnnemi.Immobile, 0f, 0.5f);
                var os = m_Zombie.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
                float Avancee()
                {
                    var z = float.NegativeInfinity;
                    foreach (var main in new[] { OsHumain.MainGauche, OsHumain.MainDroite })
                        z = Mathf.Max(z, os[(int)main].position.z);
                    return z;
                }
                var plusLoin = float.NegativeInfinity;
                var moment = 0f;
                for (var t = 0f; t < donnees.dureeAttaque; t += 0.02f)
                {
                    m_Zombie.Animer(AllureEnnemi.Attaque, t, 0f, 5f, k_Image);
                    if (Avancee() > plusLoin)
                        (plusLoin, moment) = (Avancee(), t);
                }
                Assert.AreEqual(donnees.momentImpact, moment, 0.09f, $"variante {variante}");
            }
        }

        [Test]
        public void AnimerNAlloueRien()
        {
            void UneVie()
            {
                m_Zombie.Preparer(4);
                foreach (var allure in s_Allures)
                    for (var i = 0; i < 20; i++)
                        m_Zombie.Animer(allure, i * k_Image, 2f, 5f, k_Image);
                m_Zombie.Tressaillir(ZoneCorps.Tete, Vector3.back);
                m_Zombie.Mourir(ZoneCorps.Torse, Vector3.back);
                for (var i = 0; i < 20; i++)
                    m_Zombie.Animer(AllureEnnemi.Immobile, 0f, 0f, 5f, k_Image);
            }
            UneVie(); // la première fois, Unity prépare ses propres objets
            Assert.That(UneVie, Is.Not.AllocatingGCMemory());
        }
    }
}
