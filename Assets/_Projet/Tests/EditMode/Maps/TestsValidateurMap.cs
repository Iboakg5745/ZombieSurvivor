using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Editeur;
using ZombieSurvivor.Editeur.Maps;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>La map de test est correcte, et chaque erreur importante est trouvée quand on l'abîme.</summary>
    public sealed class TestsValidateurMap
    {
        static readonly string[] k_Armes = { "browning-m1903", "mauser-m1903" };

        CataloguePieces m_Catalogue;
        MapDefinition m_Map;

        [SetUp]
        public void Preparer()
        {
            m_Catalogue = AssetDatabase.LoadAssetAtPath<CataloguePieces>(GenerateurPieces.Catalogue);
            m_Map = GenerateurCampDeLaPlage.Dessiner();
        }

        List<string> Valider() => ValidateurMap.Valider(m_Map, m_Catalogue, Contenu.NomsConnus());

        static ContenuJeu Contenu => AssetDatabase.LoadAssetAtPath<ContenuJeu>(GenerateurContenu.Chemin);

        void Signale(string extrait)
        {
            var messages = Valider();
            Assert.IsTrue(messages.Any(m => m.Contains(extrait)), $"« {extrait} » absent de :\n{string.Join("\n", messages)}");
        }

        ObjetMap Objet(string type) => m_Map.objets.First(o => o.type == type);

        [Test]
        public void MapLivreeCorrecte()
        {
            Assert.IsEmpty(ValidateurMap.Valider(BibliothequeMaps.Trouver(BibliothequeMaps.MapParDefaut).Definition, m_Catalogue, Contenu.NomsConnus()));
            Assert.IsEmpty(Valider());
        }

        [Test]
        public void GenerateurToujoursIdentique() =>
            Assert.AreEqual(BibliothequeMaps.EnJson(m_Map), BibliothequeMaps.EnJson(GenerateurCampDeLaPlage.Dessiner()));

        [Test]
        public void MapDeTestConformeALaMission()
        {
            Assert.GreaterOrEqual(m_Map.apparitions.Length, 12);
            Assert.AreEqual(ValidateurMap.Places, m_Map.departs.Length);
            Assert.AreEqual(750, Objet(ObjetMap.Porte).prix);
            CollectionAssert.AreEquivalent(k_Armes, m_Map.objets.Where(o => o.type == ObjetMap.ArmeMurale).Select(o => o.arme));
        }

        [Test]
        public void CatalogueComplet()
        {
            var ids = new HashSet<string>();
            foreach (var piece in m_Catalogue.pieces)
            {
                Assert.IsTrue(BibliothequeMaps.IdValide(piece.id) && ids.Add(piece.id), piece.id);
                Assert.IsNotNull(piece.prefab, piece.id);
                Assert.AreSame(piece, m_Catalogue.Trouver(piece.id));
            }
            Assert.GreaterOrEqual(ids.Count, 20);
            Assert.IsNull(m_Catalogue.Trouver("absente"));
            Assert.IsNull(m_Catalogue.Trouver(null));
        }

        [Test]
        public void DepartsManquantsOuMalPlaces()
        {
            m_Map.departs = m_Map.departs.Take(5).ToArray();
            m_Map.departs[0].x = MapEnCases(10f);
            m_Map.departs[2].x = m_Map.departs[1].x;
            m_Map.departs[2].z = m_Map.departs[1].z;
            Signale("Il faut 8 départs");
            Signale("Départ n° 1 : il n'est pas dans une zone ouverte");
            Signale("Départs n° 2 et 3");
        }

        [Test]
        public void ZonesEnDoubleOuInaccessibles()
        {
            Objet(ObjetMap.Porte).ouvre = new[] { "camp" };
            Signale("« tranchee » inaccessible");
            m_Map.zones[1].id = "camp";
            Signale("« camp » en double");
        }

        [Test]
        public void AucuneZoneOuverte()
        {
            m_Map.zones[0].ouverte = false;
            Signale("Aucune zone n'est ouverte");
        }

        [Test]
        public void ZoneSansApparition()
        {
            m_Map.apparitions = m_Map.apparitions.Where(a => a.zone == "camp").ToArray();
            Signale("« tranchee » : il faut au moins une apparition");
            m_Map.apparitions[0].zone = "nulle-part";
            Signale("la zone « nulle-part » n'existe pas");
        }

        [Test]
        public void PiecesObjetsEtArmesInconnus()
        {
            m_Map.pieces[3].piece = "piscine";
            Objet(ObjetMap.ArmeMurale).arme = "laser";
            Objet(ObjetMap.Porte).ouvre = new[] { "tranchee", "cave" };
            Signale("« piscine »");
            Signale("arme « laser » inconnue");
            Signale("la zone « cave » n'existe pas");
            m_Map.objets[1].id = m_Map.objets[0].id;
            Signale("en double");
            m_Map.objets[1].type = "coffre";
            Signale("type « coffre » inconnu");
        }

        [Test]
        public void ObjetSurLaMauvaisePiece()
        {
            Objet(ObjetMap.Porte).piece = "mur-planches";
            Objet(ObjetMap.ArmeMurale).piece = "mur-planches";
            Signale("n'est pas une porte");
            Signale("ne peut pas porter une arme");
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(1e30f)]
        [TestCase(-600f)]
        public void PositionsImpossibles(float x)
        {
            m_Map.pieces[0].x = x;
            Signale("hors de la map");
        }

        [Test]
        public void RotationImpossible()
        {
            m_Map.departs[0].rotation = float.NaN;
            Signale("rotation incorrecte");
        }

        [Test]
        public void QuantitesDemesurees()
        {
            m_Map.lumieres = Enumerable.Repeat(new LumiereMap(), 100000).ToArray();
            m_Map.zones[0].boites = Enumerable.Repeat(new BoiteMap(), 100000).ToArray();
            Signale("Trop de lumières");
            m_Map.lumieres = Array.Empty<LumiereMap>();
            Signale("Trop de volumes");
        }

        [Test]
        public void MachinesMalReglees()
        {
            Objet(ObjetMap.Atout).atout = "invisible";
            Objet(ObjetMap.Etabli).fabrique = "canon";
            Objet(ObjetMap.Etabli).composants = new[] { "boulon" };
            Objet(ObjetMap.Composant).nom = "";
            Objet(ObjetMap.Piege).volume.largeur = 100f;
            Objet(ObjetMap.Caisse).piece = "mur-planches";
            Signale("atout « invisible » inconnu");
            Signale("« canon » n'est ni un équipement ni une arme");
            Signale("le composant « boulon » n'existe pas");
            Signale("Nom du composant");
            Signale("le volume du piège");
            Signale("n'est pas une machine");
        }

        [Test]
        public void TyrolienneQuiContourneUnePorte()
        {
            Objet(ObjetMap.Tyrolienne).arrivee = m_Map.apparitions.First(a => a.zone == "tranchee");
            Signale("son arrivée doit être dans une zone ouverte dès le début");
        }

        [Test]
        public void PorteQueRienNOuvre()
        {
            m_Map.regles = m_Map.regles.Where(r => r.alors.All(a => a.type != ActionMap.Ouvrir)).ToArray();
            Signale("« depot » inaccessible");
        }

        [Test]
        public void TropDeBarricades()
        {
            m_Map.objets = m_Map.objets.Concat(Enumerable.Range(0, 40).Select(i => new ObjetMap
                { id = "planches-" + i, type = ObjetMap.Barricade, piece = Objet(ObjetMap.Barricade).piece, x = i })).ToArray();
            Signale("Trop de barricades");
        }

        [Test]
        public void ReglesImpossibles()
        {
            var levier = Objet(ObjetMap.Levier).id;
            RegleMap Regle(string id, EvenementMap quand, params ActionMap[] alors) => new() { id = id, quand = quand, alors = alors };
            var bon = new EvenementMap { type = EvenementMap.Courant };
            m_Map.regles = new[]
            {
                Regle("vide", bon),
                Regle("Majuscule", bon, new ActionMap { type = ActionMap.Courant }),
                Regle("a", new EvenementMap { type = "hasard" }, new ActionMap { type = ActionMap.Courant }),
                Regle("a", new EvenementMap { type = EvenementMap.Objet, cible = "fantome" }, new ActionMap { type = "exploser" }),
                Regle("b", new EvenementMap { type = EvenementMap.Zone, cible = "cave" }, new ActionMap { type = ActionMap.Ouvrir, cible = levier }),
                Regle("c", bon, new ActionMap { type = ActionMap.Etat, cible = levier, nombre = 7 }),
                Regle("d", bon, new ActionMap { type = ActionMap.Bonus, cible = "or" }),
                Regle("e", bon, new ActionMap { type = ActionMap.Message, texte = "<b>gros</b>" }),
                Regle("f", bon, new ActionMap { type = ActionMap.Brouillard, nombre = 100000 }),
                Regle("g", bon, new ActionMap { type = ActionMap.Bombardement, nombre = -1 }),
                Regle("h", bon, new ActionMap { type = ActionMap.Points, nombre = -500 }),
                Regle("i", bon, new ActionMap { type = ActionMap.Compteur, cible = "", nombre = 1 })
            };
            foreach (var attendu in new[]
            {
                "« vide » : elle ne fait rien", "« Majuscule » : identifiant incorrect", "type « hasard » inconnu", "« a » en double",
                "l'objet « fantome » n'existe pas", "type « exploser » inconnu", "la zone « cave » n'existe pas", $"la porte « {levier} » n'existe pas",
                "il faut un levier qui existe et un état 0 ou 1", "bonus « or » inconnu", "caractère interdit", "durée du brouillard", "nombre d'obus",
                "« h », action : nombre incorrect", "compteur incorrect"
            })
                Signale(attendu);
            m_Map.regles = Enumerable.Repeat(m_Map.regles[1], 1000).ToArray();
            Signale("Trop de règles");
        }

        [Test]
        public void PiecesEntassees()
        {
            m_Map.pieces = Enumerable.Repeat(m_Map.pieces[0], ValidateurMap.PiecesMaximum).ToArray();
            Signale("au même endroit");
        }

        [Test]
        public void ListesAbimees()
        {
            m_Map.pieces = null;
            m_Map.departs[4] = null;
            m_Map.ambiance = null;
            Signale("Liste abîmée : pièces");
            Signale("Liste abîmée : départs");
            Signale("L'ambiance manque");
            m_Map = null;
            Signale("vide");
        }

        /// <summary>Une map écrite pour nuire : elle est refusée vite, avec des messages courts et sans balises.</summary>
        [Test]
        public void FichierHostileRefuse()
        {
            var geant = new string('<', 100000);
            foreach (var piece in m_Map.pieces)
                piece.piece = geant;
            m_Map.nom = "<size=900>Bouh</size>";
            m_Map.zones[1].id = geant;
            m_Map.ambiance.ciel = "red";
            m_Map.ambiance.densiteBrouillard = float.NaN;
            m_Map.lumieres[0].intensite = float.MaxValue;
            m_Map.objets[0].prix = int.MinValue;

            var chrono = System.Diagnostics.Stopwatch.StartNew();
            var messages = Valider();
            Assert.Less(chrono.ElapsedMilliseconds, 2000);
            Assert.That(messages.Count, Is.InRange(5, 50));
            Assert.IsTrue(messages.TrueForAll(m => m.Length < 300 && !m.Contains('<')));
            Signale("caractère interdit");
            Signale("Couleur du ciel");
            Signale("Densité du brouillard");
        }

        static float MapEnCases(float metres) => metres / MapDefinition.Case;
    }
}
