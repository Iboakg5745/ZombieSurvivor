using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsIdentite
    {
        static readonly ArgumentsLancement k_SansArgument = new(Array.Empty<string>());
        string m_Dossier;

        [SetUp]
        public void Preparer() => m_Dossier = Path.Combine(Application.temporaryCachePath, "TestsIdentite-" + Guid.NewGuid());

        [TearDown]
        public void Nettoyer()
        {
            if (Directory.Exists(m_Dossier))
                Directory.Delete(m_Dossier, true);
        }

        [Test]
        public void ResteLaMemeEntreDeuxLancements()
        {
            var premiere = IdentiteJoueur.Charger(m_Dossier, k_SansArgument);
            var seconde = IdentiteJoueur.Charger(m_Dossier, k_SansArgument);

            Assert.AreNotEqual(Guid.Empty, premiere.Id);
            Assert.AreEqual(premiere.Id, seconde.Id);
        }

        [Test]
        public void ArgumentForceSansModifierLIdentiteEnregistree()
        {
            var normale = IdentiteJoueur.Charger(m_Dossier, k_SansArgument);
            var arguments = new ArgumentsLancement(new[] { "-playerId", "joueur2" });
            var forcee = IdentiteJoueur.Charger(m_Dossier, arguments);

            Assert.IsTrue(forcee.EstForce);
            Assert.AreNotEqual(normale.Id, forcee.Id);
            Assert.AreEqual(forcee.Id, IdentiteJoueur.Charger(m_Dossier, arguments).Id);
            Assert.AreEqual(normale.Id, IdentiteJoueur.Charger(m_Dossier, k_SansArgument).Id);
        }

        [TestCase("pas du json")]
        [TestCase("{\"version\":1,\"id\":\"incorrect\"}")]
        [TestCase("")]
        public void FichierIllisibleEstRemplaceEtConserve(string contenu)
        {
            Directory.CreateDirectory(m_Dossier);
            var chemin = Path.Combine(m_Dossier, IdentiteJoueur.NomFichier);
            File.WriteAllText(chemin, contenu);
            LogAssert.Expect(LogType.Warning, new Regex("Identité illisible"));

            var identite = IdentiteJoueur.Charger(m_Dossier, k_SansArgument);

            Assert.AreNotEqual(Guid.Empty, identite.Id);
            Assert.AreEqual(contenu, File.ReadAllText(chemin + ".illisible"));
            Assert.AreEqual(identite.Id, IdentiteJoueur.Charger(m_Dossier, k_SansArgument).Id);
        }
    }
}
