using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Editeur;

namespace ZombieSurvivor.Tests.EditMode.Armes
{
    /// <summary>Les fichiers livrés : données, prefabs et sons.</summary>
    public sealed class TestsContenuArmes
    {
        static readonly string[] k_Armes = { "BrowningM1903", "MauserM1903" };

        static CatalogueArmes Catalogue => AssetDatabase.LoadAssetAtPath<CatalogueArmes>(GenerateurArmes.CheminCatalogue);
        static ModeleArme Prefab(string nom) => AssetDatabase.LoadAssetAtPath<ModeleArme>($"{GenerateurArmes.DossierPrefabs}/{nom}.prefab");

        [Test]
        public void LeProjetNAAucunProbleme() => CollectionAssert.IsEmpty(ValidateurArmes.Verifier());

        [Test]
        public void LOrdreDuCatalogueEstCeluiDuReseau()
        {
            Assert.AreEqual(0, Catalogue.Numero("browning-m1903"));
            Assert.AreEqual(1, Catalogue.Numero("mauser-m1903"));
            Assert.AreSame(Catalogue[0], Catalogue.armeDepart);
            Assert.IsNull(Catalogue[2]);
            Assert.IsNull(Catalogue[-1]);
        }

        [Test]
        public void LEquilibreDeDepartEstRespecte()
        {
            const float vieRound1 = 100f, parRound = 75f;
            var pistolet = Catalogue[0];
            var fusil = Catalogue[1];
            Assert.GreaterOrEqual(pistolet.DegatsSur(ZoneCorps.Tete, 10f), vieRound1);
            Assert.Less(pistolet.DegatsSur(ZoneCorps.Torse, 10f), vieRound1);
            Assert.GreaterOrEqual(fusil.DegatsSur(ZoneCorps.Torse, 40f), vieRound1 + 2 * parRound, "une balle au torse jusqu'au round 3");
            Assert.That(fusil.penetration, Is.InRange(2, 3));
            Assert.Less(fusil.cadence, pistolet.cadence);
            Assert.Less(fusil.DegatsSur(ZoneCorps.Torse, 150f), fusil.DegatsSur(ZoneCorps.Torse, 10f));
        }

        [Test]
        public void LeValidateurSignaleLesOublis()
        {
            var catalogue = ScriptableObject.CreateInstance<CatalogueArmes>();
            var a = ScriptableObject.CreateInstance<DonneesArme>();
            var b = ScriptableObject.CreateInstance<DonneesArme>();
            var sons = ScriptableObject.CreateInstance<CatalogueSons>();
            try
            {
                a.name = "A";
                b.name = "B";
                a.id = b.id = "Même nom";
                b.famille = FamilleArme.Fusil;
                b.reserveDepart = b.reserveMaximale + 1;
                b.porteeEfficace = b.portee + 1f;
                catalogue.armes = new[] { a, b, null };
                catalogue.armeDepart = b;
                var problemes = new List<string>();
                ValidateurArmes.Verifier(catalogue, problemes);
                ValidateurArmes.Verifier(sons, problemes);
                foreach (var attendu in new[]
                         {
                             "en double", "invalide", "Arme 2 absente", "pistolet", "modèle absent", "son de tir absent",
                             "réserve de départ", "portée efficace", "zombieRales", "ambiance"
                         })
                    Assert.IsTrue(problemes.Any(p => p.Contains(attendu)), $"rien sur « {attendu} » dans :\n{string.Join("\n", problemes)}");
            }
            finally
            {
                foreach (var objet in new Object[] { catalogue, a, b, sons })
                    Object.DestroyImmediate(objet);
            }
        }

        [TestCaseSource(nameof(k_Armes))]
        public void LaCulasseReculePuisRevient(string nom)
        {
            var modele = Object.Instantiate(Prefab(nom));
            try
            {
                var fermee = modele.culasse.localPosition;
                var rotation = modele.culasse.localRotation;
                modele.PlacerCulasse(1f);
                Assert.Less((modele.culasse.localPosition - fermee - modele.courseCulasse).magnitude, 1e-5f);
                Assert.AreEqual(Mathf.Abs(modele.relevageLevier), Quaternion.Angle(rotation, modele.culasse.localRotation), 0.1f);
                modele.PlacerCulasse(0f);
                Assert.Less((modele.culasse.localPosition - fermee).magnitude, 1e-6f);
                Assert.Less(Quaternion.Angle(rotation, modele.culasse.localRotation), 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(modele.gameObject);
            }
        }

        [TestCaseSource(nameof(k_Armes))]
        public void LesCartouchesSuiventLesMunitions(string nom)
        {
            var modele = Object.Instantiate(Prefab(nom));
            try
            {
                modele.MontrerCartouches(new EtatArme { Chambre = Chambre.Cartouche, Magasin = 2 });
                Assert.IsTrue(modele.cartouche.activeSelf && !modele.douille.gameObject.activeSelf && modele.cartouchesMagasin.activeSelf);
                modele.MontrerCartouches(new EtatArme { Chambre = Chambre.Douille });
                Assert.IsTrue(!modele.cartouche.activeSelf && modele.douille.gameObject.activeSelf && !modele.cartouchesMagasin.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(modele.gameObject);
            }
        }

        [TestCase("BrowningM1903", 0.195f, 0.22f)] // 205 mm en vrai
        [TestCase("MauserM1903", 1.15f, 1.32f)] // 1,24 m en vrai
        public void LesModelesSontALEchelleEtLegers(string nom, float minimum, float maximum)
        {
            var modele = Object.Instantiate(Prefab(nom));
            try
            {
                var niveaux = modele.GetComponentInChildren<LODGroup>().GetLODs();
                Assert.GreaterOrEqual(niveaux.Length, 2);
                var limites = niveaux[0].renderers[0].bounds;
                foreach (var rendu in niveaux[0].renderers)
                    limites.Encapsulate(rendu.bounds);
                Assert.That(limites.size.z, Is.InRange(minimum, maximum));
                Assert.Less(Triangles(niveaux[1]), Triangles(niveaux[0]) / 2);
            }
            finally
            {
                Object.DestroyImmediate(modele.gameObject);
            }
        }

        [Test]
        public void LeCouteauALaPointeDevant()
        {
            var couteau = AssetDatabase.LoadAssetAtPath<ModeleCouteau>($"{GenerateurArmes.DossierPrefabs}/Couteau.prefab");
            Assert.IsNotNull(couteau.prise);
            Assert.Greater(couteau.pointe.position.z, couteau.baseLame.position.z);
            Assert.Greater(couteau.baseLame.position.z, couteau.prise.position.z);
            Assert.That(couteau.Longueur, Is.InRange(0.1f, 0.35f));
        }

        [Test]
        public void LesSonsOntLeBonNombreDeVoies()
        {
            var sons = AssetDatabase.LoadAssetAtPath<CatalogueSons>(GenerateurSons.CheminCatalogue);
            foreach (var son in new[] { sons.survol, sons.clic, sons.achat, sons.refus, sons.debutRound, sons.finRound, sons.finPartie, sons.ambiance })
                Assert.AreEqual(2, son.channels, son.name);
            foreach (var son in sons.zombieRales.Concat(sons.zombieAttaques).Concat(sons.zombieMorts).Concat(sons.pas).Concat(sons.blessures)
                         .Concat(sons.couteauVide).Concat(sons.couteauTouche).Concat(sons.impactsDecor).Concat(sons.impactsChair).Append(sons.porte))
                Assert.AreEqual(1, son.channels, son.name);
            Assert.Greater(sons.zombieRales.Length, 4);
        }

        static int Triangles(LOD niveau) => niveau.renderers.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));
    }
}
