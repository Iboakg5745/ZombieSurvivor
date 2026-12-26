using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Lecture des fichiers de map, y compris abîmés ou malveillants.</summary>
    public sealed class TestsBibliothequeMaps
    {
        string m_Dossier;

        [SetUp]
        public void Preparer() =>
            m_Dossier = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath, $"maps-{Guid.NewGuid():N}")).FullName;

        [TearDown]
        public void Nettoyer() => Directory.Delete(m_Dossier, true);

        string Ecrire(string nom, string contenu)
        {
            var chemin = Path.Combine(m_Dossier, nom);
            File.WriteAllText(chemin, contenu);
            return chemin;
        }

        static string Json(string id) => BibliothequeMaps.EnJson(new MapDefinition { id = id, nom = "Essai" });

        static void RefuseAvec(string chemin, string extrait) =>
            StringAssert.Contains(extrait, Assert.Throws<InvalidDataException>(() => BibliothequeMaps.Lire(chemin)).Message);

        [Test]
        public void AllerRetourSansPerte()
        {
            var map = new MapDefinition
            {
                id = "essai",
                nom = "L'été « à l'abri »",
                description = "Ligne 1\nLigne 2 : 0.123456789,",
                pieces = new[] { new PieceMap { piece = "mur", x = 0.1f, y = -2f, z = 1f / 3f, rotation = 22.5f } },
                objets = new[] { new ObjetMap { id = "p", type = ObjetMap.Porte, piece = "porte", prix = 750, ouvre = new[] { "b" } } }
            };
            var texte = BibliothequeMaps.EnJson(map);
            var lue = BibliothequeMaps.Lire(Ecrire("essai.json", texte)).Definition;

            Assert.AreEqual(texte, BibliothequeMaps.EnJson(lue));
            Assert.AreEqual(map.nom, lue.nom);
            Assert.AreEqual(map.description, lue.description);
            Assert.AreEqual(map.pieces[0].x, lue.pieces[0].x);
            Assert.AreEqual(map.pieces[0].z, lue.pieces[0].z);
            StringAssert.Contains("\"x\": 0.1,", texte, "Les nombres doivent rester lisibles.");
        }

        [Test]
        public void EmpreinteStable()
        {
            var texte = Json("essai");
            var empreinte = BibliothequeMaps.Lire(Ecrire("essai.json", texte)).Empreinte;

            Assert.AreEqual(64, empreinte.Length);
            var windows = Path.Combine(m_Dossier, "essai.json");
            File.WriteAllText(windows, texte.Replace("\n", "\r\n"), new UTF8Encoding(true));
            Assert.AreEqual(empreinte, BibliothequeMaps.Lire(windows).Empreinte, "Les fins de ligne ne comptent pas.");
            Assert.AreNotEqual(empreinte, BibliothequeMaps.Lire(Ecrire("essai.json", texte.Replace("Essai", "Essaj"))).Empreinte);
        }

        [Test]
        public void ListeSansPlanterSurUnFichierAbime()
        {
            Ecrire("bonne.json", Json("bonne"));
            Ecrire("coupee.json", Json("coupee")[..40]);
            Ecrire("vide.json", "");
            Ecrire("liste.json", "[1, 2]");
            Ecrire("autre-nom.json", Json("bonne"));
            Ecrire("lisez-moi.txt", "rien");

            var erreurs = new List<string>();
            var maps = BibliothequeMaps.Lister(erreurs, m_Dossier, Path.Combine(m_Dossier, "absent"));

            Assert.AreEqual(1, maps.Count);
            Assert.AreEqual("bonne", maps[0].Definition.id);
            Assert.AreEqual(4, erreurs.Count, string.Join("\n", erreurs));
            Assert.IsTrue(erreurs.TrueForAll(e => e.Contains(".json")));
        }

        [Test]
        public void GardeLaPremiereMapQuandLIdentifiantEstPris()
        {
            var second = Directory.CreateDirectory(Path.Combine(m_Dossier, "second")).FullName;
            Ecrire("double.json", Json("double"));
            File.WriteAllText(Path.Combine(second, "double.json"), Json("double"));

            var erreurs = new List<string>();
            var maps = BibliothequeMaps.Lister(erreurs, m_Dossier, second);

            Assert.AreEqual(1, maps.Count);
            Assert.AreEqual(Path.Combine(m_Dossier, "double.json"), maps[0].Chemin);
            Assert.AreEqual(1, erreurs.Count);
        }

        [Test]
        public void ExpliqueLesRefus()
        {
            RefuseAvec(Path.Combine(m_Dossier, "absente.json"), "introuvable");
            RefuseAvec(Ecrire("neuve.json", Json("neuve").Replace("\"format\": 1", "\"format\": 99")), "plus récente");
            RefuseAvec(Ecrire("profonde.json", new string('[', 100000)), "n'est pas celui d'une map");
            RefuseAvec(Ecrire("grosse.json", new string(' ', BibliothequeMaps.OctetsMaximum + 1)), "trop gros");
            RefuseAvec(Ecrire("Accent.json", Json("Été")), "identifiant");
        }

        [Test]
        public void NeSortPasDuDossier()
        {
            var sous = Directory.CreateDirectory(Path.Combine(m_Dossier, "sous")).FullName;
            Ecrire("secret.json", Json("secret"));

            Assert.IsNull(BibliothequeMaps.Trouver("../secret", sous));
            Assert.IsNull(BibliothequeMaps.Trouver(null, sous));
            Assert.IsNull(BibliothequeMaps.Trouver("absente", sous));
            Assert.IsNotNull(BibliothequeMaps.Trouver("secret", sous, m_Dossier));
        }

        [TestCase("camp-de-la-plage", true)]
        [TestCase("a1", true)]
        [TestCase("", false)]
        [TestCase("-a", false)]
        [TestCase("a--b", false)]
        [TestCase("a\n", false)]
        [TestCase("a/b", false)]
        [TestCase("A", false)]
        [TestCase("été", false)]
        public void ReconnaitUnIdentifiant(string id, bool valide) => Assert.AreEqual(valide, BibliothequeMaps.IdValide(id));
    }
}
