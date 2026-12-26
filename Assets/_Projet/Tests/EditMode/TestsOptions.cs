using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsOptions
    {
        string m_Dossier;
        IdentiteJoueur m_Identite;

        [SetUp]
        public void Preparer()
        {
            m_Dossier = Path.Combine(Application.temporaryCachePath, "TestsOptions-" + Guid.NewGuid());
            m_Identite = IdentiteJoueur.Charger(m_Dossier, new ArgumentsLancement(Array.Empty<string>()));
        }

        [TearDown]
        public void Nettoyer()
        {
            if (Directory.Exists(m_Dossier))
                Directory.Delete(m_Dossier, true);
        }

        [Test]
        public void LesChoixSontRetrouvesAuLancementSuivant()
        {
            var options = OptionsJeu.Charger(m_Dossier, m_Identite);
            options.pseudo = "Zoé";
            options.gaucher = true;
            options.volume = 0.25f;
            options.Enregistrer();

            var relues = OptionsJeu.Charger(m_Dossier, m_Identite);
            Assert.AreEqual("Zoé", relues.pseudo);
            Assert.IsTrue(relues.gaucher);
            Assert.AreEqual(0.25f, relues.volume);
        }

        [Test]
        public void UnFichierChangeALaMainResteJouable()
        {
            Ecrire("{\"volume\":40,\"champVision\":0,\"vitesseRotation\":-5,\"port\":900000,\"pseudo\":null,\"adresses\":[\"\",\"10.0.0.2\"]}");
            var options = OptionsJeu.Charger(m_Dossier, m_Identite);
            Assert.AreEqual(1f, options.volume);
            Assert.AreEqual(50f, options.champVision);
            Assert.AreEqual(30f, options.vitesseRotation);
            Assert.AreEqual(ushort.MaxValue, options.port);
            Assert.AreEqual(string.Empty, options.pseudo);
            CollectionAssert.AreEqual(new[] { "10.0.0.2" }, options.adresses);
        }

        [Test]
        public void UnFichierIllisibleRedonneLesValeursDOrigine()
        {
            Ecrire("pas du json");
            LogAssert.Expect(LogType.Warning, new Regex("Options illisibles"));
            Assert.AreEqual(7777, OptionsJeu.Charger(m_Dossier, m_Identite).port);
        }

        [Test]
        public void LesDernieresAdressesSontSansDoublonEtLimitees()
        {
            var options = OptionsJeu.Charger(m_Dossier, m_Identite);
            foreach (var adresse in new[] { "a", "b", "c", "d", "e", "f", "B" })
                options.RetenirAdresse(adresse);
            CollectionAssert.AreEqual(new[] { "B", "f", "e", "d", "c" }, options.adresses);
        }

        void Ecrire(string json)
        {
            Directory.CreateDirectory(m_Dossier);
            File.WriteAllText(Path.Combine(m_Dossier, "options.json"), json);
        }
    }
}
