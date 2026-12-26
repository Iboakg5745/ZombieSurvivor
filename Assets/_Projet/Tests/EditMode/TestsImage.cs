using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Qualité de l'image et mouvements de la caméra-corps.</summary>
    public sealed class TestsImage
    {
        [Test]
        public void ChaqueNiveauDemandePlusQueLePrecedent([Values] bool vr)
        {
            ReglagesGraphiques avant = null;
            for (var niveau = NiveauGraphique.Performance; niveau <= NiveauGraphique.Realiste; niveau++)
            {
                var image = new ReglagesGraphiques();
                image.Choisir(niveau, vr);
                Assert.AreEqual(niveau, image.Niveau);
                if (avant != null)
                {
                    Assert.GreaterOrEqual(image.echelleRendu, avant.echelleRendu);
                    Assert.GreaterOrEqual(image.ombres, avant.ombres);
                    Assert.GreaterOrEqual(image.particules, avant.particules);
                    Assert.GreaterOrEqual(image.cadavres, avant.cadavres);
                }
                avant = image;
            }
        }

        [Test]
        public void EnVrAucunEffetNeGeneLaTete()
        {
            var image = new ReglagesGraphiques();
            image.Choisir(NiveauGraphique.Realiste, true);
            Assert.AreEqual((0f, 0f), (image.brouillard, image.reflets));
        }

        [TestCase(2048, 8, false, false, NiveauGraphique.Performance)]
        [TestCase(8192, 8, true, false, NiveauGraphique.Performance)]
        [TestCase(6144, 8, false, false, NiveauGraphique.Moyen)]
        [TestCase(8192, 8, false, false, NiveauGraphique.Eleve)]
        [TestCase(16384, 12, false, false, NiveauGraphique.Realiste)]
        [TestCase(16384, 4, false, false, NiveauGraphique.Moyen)]
        [TestCase(8192, 8, false, true, NiveauGraphique.Moyen)]
        public void LeNiveauConseilleSuitLeMateriel(int memoire, int coeurs, bool integree, bool vr, NiveauGraphique attendu) =>
            Assert.AreEqual(attendu, ReglagesGraphiques.Conseiller(memoire, coeurs, integree, vr));

        [Test]
        public void ChangerDeNiveauGardeLesGouts()
        {
            var image = new ReglagesGraphiques { sang = 0f, cameraCorps = 0.2f, imagesMaximum = 60f };
            image.Choisir(NiveauGraphique.Performance, false);
            Assert.AreEqual((0f, 0.2f, 60f), (image.sang, image.cameraCorps, image.imagesMaximum));
        }

        [Test]
        public void LaCameraCorpsBougeMaisResteProcheDeLaVisee()
        {
            var camera = new CameraPortee();
            var maximum = 0f;
            for (var i = 0; i < 600; i++)
            {
                camera.Avancer(new Vector2(Mathf.Sin(i * 0.05f) * 6f, 0f), new Vector3(0f, 0f, 5f), i % 200 < 30 ? 0.4f : 0f, true, 0f, 1f, 1f / 60f);
                maximum = Mathf.Max(maximum, Mathf.Abs(camera.Angles.x), Mathf.Abs(camera.Angles.y));
            }
            Assert.That(maximum, Is.InRange(0.3f, 9f));
        }

        [Test]
        public void LaCameraCorpsPeutEtreCoupee()
        {
            var camera = new CameraPortee();
            camera.Frapper(new Vector3(100f, 100f, 100f));
            for (var i = 0; i < 60; i++)
                camera.Avancer(new Vector2(3f, 3f), new Vector3(2f, 0f, 5f), 0f, true, 0f, 0f, 1f / 60f);
            Assert.AreEqual(Vector3.zero, camera.Angles);
            Assert.AreEqual(Vector3.zero, camera.Decalage);
        }
    }
}
