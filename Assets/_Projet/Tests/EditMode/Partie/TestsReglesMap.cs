using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Moteur « Quand → Si → Alors » : chaque déclencheur, chaque condition, chaque effet.</summary>
    public sealed class TestsReglesMap
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Premier => m_Partie.Postes[0];

        static readonly ObjetMap[] k_Objets =
        {
            new() { id = "levier", type = ObjetMap.Levier },
            new() { id = "porte", type = ObjetMap.Porte, prix = 750, ouvre = new[] { "fond" } },
            new() { id = "courant", type = ObjetMap.Interrupteur }
        };

        static RegleMap Regle(EvenementMap quand, ActionMap alors, params ConditionMap[] si) =>
            new() { id = "regle", quand = quand, si = si, alors = new[] { alors } };

        static EvenementMap Quand(string type, int nombre = 0, string cible = null) => new() { type = type, nombre = nombre, cible = cible };
        static ConditionMap Si(string type, int nombre = 0, string cible = null, bool inverse = false) =>
            new() { type = type, nombre = nombre, cible = cible, inverse = inverse };
        static ActionMap Dire(string texte) => new() { type = ActionMap.Message, texte = texte };

        void Jouer(params RegleMap[] regles) => Jouer(null, regles);

        void Jouer(System.Action<PartieDeTest> regler, params RegleMap[] regles) =>
            m_Partie = PartieDeTest.Avec(k_Objets, 1, p =>
            {
                p.Map.Definition.regles = regles;
                p.Pistolet.degats = 1000f;
                p.Reglages.totalBase = 4f;
                p.Reglages.totalParRound = p.Reglages.totalCarre = 0f;
                regler?.Invoke(p);
            });

        int Dits(string texte) => Premier.Annonces.Count(a => a.Genre == GenreAnnonce.Texte && a.Texte == texte);

        void Utiliser(int objet) => Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, objet));

        [Test]
        public void UnObjetLeCourantEtUnTirDeRoundDeclenchent()
        {
            Jouer(
                Regle(Quand(EvenementMap.Objet, 1, "levier"), Dire("levier")),
                Regle(Quand(EvenementMap.Objet, 1, "porte"), Dire("porte")),
                Regle(Quand(EvenementMap.Courant), Dire("courant")),
                Regle(Quand(EvenementMap.Round, 2), Dire("round 2")),
                Regle(Quand(EvenementMap.FinRound), Dire("fin d'un round")),
                Regle(Quand(EvenementMap.Tues, 3), Dire("trois")));
            Assert.IsEmpty(Premier.Annonces);
            Utiliser(0);
            Assert.AreEqual(1, Dits("levier"));
            Assert.AreEqual(0, Dits("porte"));
            Utiliser(1);
            Assert.AreEqual(1, Dits("porte"));
            Utiliser(2);
            Assert.AreEqual(1, Dits("courant"));

            m_Partie.FinirLeRound();
            m_Partie.UneImage();
            Assert.AreEqual((1, 1, 0), (Dits("trois"), Dits("fin d'un round"), Dits("round 2")));
            m_Partie.JusquAuRound(2);
            m_Partie.UneImage();
            Assert.AreEqual(1, Dits("round 2"));
            m_Partie.FinirLeRound();
            m_Partie.UneImage();
            Assert.AreEqual(1, Dits("fin d'un round"), "Sans « répéter », une règle ne sert qu'une fois.");
        }

        [Test]
        public void EntrerDansUneZoneDeclenche()
        {
            var regle = Regle(Quand(EvenementMap.Zone, 0, "fond"), Dire("fond"));
            regle.repeter = true;
            Jouer(p => p.Map.Zones = point => point.x > 10f ? 1 : 0, regle);
            Assert.AreEqual(0, Dits("fond"));
            for (var i = 1; i <= 2; i++)
            {
                Premier.Pose.Pieds = Vector3.right * 14f;
                m_Partie.Avancer(1f);
                Assert.AreEqual(i, Dits("fond"), "Une fois par entrée, pas à chaque image.");
                Premier.Pose.Pieds = Vector3.zero;
                m_Partie.Avancer(1f);
            }
        }

        [Test]
        public void ToutesLesConditionsDoiventEtreVraies()
        {
            var quand = Quand(EvenementMap.Objet, 1, "levier");
            void Verifier(bool attendu, params ConditionMap[] si)
            {
                m_Partie?.Dispose();
                Jouer(Regle(quand, Dire("oui"), si));
                Utiliser(0);
                Assert.AreEqual(attendu ? 1 : 0, Dits("oui"), string.Join(", ", si.Select(c => c.type)));
            }

            Verifier(true);
            Verifier(true, Si(ConditionMap.Round, 1), Si(ConditionMap.Joueurs, 1), Si(ConditionMap.Objet, 1, "levier"));
            Verifier(false, Si(ConditionMap.Round, 2));
            Verifier(true, Si(ConditionMap.Round, 2, null, true));
            Verifier(false, Si(ConditionMap.Joueurs, 2));
            Verifier(false, Si(ConditionMap.Round, 1), Si(ConditionMap.Courant));
            Verifier(true, Si(ConditionMap.Courant, 0, null, true));
            Verifier(false, Si(ConditionMap.Objet, 1, "porte"));
            Verifier(false, Si(ConditionMap.ZoneOuverte, 0, "fond"));
            Verifier(true, Si(ConditionMap.ZoneOuverte, 0, "depart"));
            Verifier(false, Si(ConditionMap.Compteur, 1, "essai"));
            Verifier(true, Si(ConditionMap.Compteur, 0, "essai"));
        }

        [Test]
        public void UneConditionFausseLaisseUneAutreChance()
        {
            Jouer(
                Regle(Quand(EvenementMap.Objet, 1, "levier"), Dire("alimenté"), Si(ConditionMap.Courant)),
                new RegleMap
                {
                    id = "retour", repeter = true, quand = Quand(EvenementMap.Objet, 1, "levier"),
                    alors = new[] { new ActionMap { type = ActionMap.Etat, cible = "levier", nombre = 0 } }
                });
            Utiliser(0);
            Assert.AreEqual(0, Dits("alimenté"));
            Utiliser(2);
            Utiliser(0);
            Assert.AreEqual(1, Dits("alimenté"));
        }

        [Test]
        public void ChaqueActionFaitSonEffet()
        {
            Jouer(p => { p.Reglages.vivantsBase = 0; p.Reglages.degatsObusJoueur = 0f; }, new RegleMap
            {
                id = "tout", quand = Quand(EvenementMap.Objet, 1, "levier"),
                alors = new[]
                {
                    new ActionMap { type = ActionMap.Ouvrir, cible = "porte" },
                    new ActionMap { type = ActionMap.Courant },
                    new ActionMap { type = ActionMap.Points, nombre = 250 },
                    new ActionMap { type = ActionMap.Bonus, cible = "doubleSolde" },
                    new ActionMap { type = ActionMap.Brouillard, nombre = 30 },
                    new ActionMap { type = ActionMap.Bombardement, nombre = 2 },
                    new ActionMap { type = ActionMap.Etat, cible = "levier", nombre = 0 },
                    Dire("fini")
                }
            });
            Utiliser(0);
            var monde = Premier.Jeu.Monde;
            Assert.AreEqual((0, 1), ((int)monde.Objets[0].Etat, (int)monde.Objets[1].Etat));
            Assert.IsTrue(m_Partie.Map.Ouverts.Contains(1));
            Assert.IsTrue(monde.Courant);
            Assert.AreEqual(50250, Premier.Fiche.Points, "La porte s'ouvre sans être payée.");
            Assert.IsTrue(monde.Actif(GenreBonus.DoubleSolde, m_Partie.Heure));
            Assert.That(monde.FinBrouillard - m_Partie.Heure, Is.InRange(29d, 30d));
            Assert.AreEqual(1, Dits("fini"));
            m_Partie.Avancer(8f);
            Assert.AreEqual(2, Premier.Lances.Count);
            Assert.AreEqual(ReponseServeur.DejaOuvert, m_Partie.Utiliser(Premier, 1));
        }

        [Test]
        public void UnCompteurRelieDesEtapesSansOrdre()
        {
            ActionMap Compter() => new() { type = ActionMap.Compteur, cible = "etapes", nombre = 1 };
            Jouer(
                Regle(Quand(EvenementMap.Objet, 1, "levier"), Compter()),
                Regle(Quand(EvenementMap.Courant), Compter()),
                Regle(Quand(EvenementMap.Compteur, 2, "etapes"), new ActionMap { type = ActionMap.Ouvrir, cible = "porte" }));
            Utiliser(2);
            Assert.IsEmpty(m_Partie.Map.Ouverts);
            Utiliser(0);
            Assert.IsTrue(m_Partie.Map.Ouverts.Contains(1));
        }

        [Test]
        public void DeuxReglesQuiSeRelancentNeFigentPasLeJeu()
        {
            RegleMap Changer(int de, int vers) => new()
            {
                id = "r" + de, repeter = true, quand = Quand(EvenementMap.Objet, de, "levier"),
                alors = new[] { new ActionMap { type = ActionMap.Etat, cible = "levier", nombre = vers } }
            };
            Jouer(Changer(1, 0), Changer(0, 1));
            Utiliser(0);
            m_Partie.Avancer(1f);
            Assert.AreEqual(PhaseRound.EnCours, Premier.Jeu.Round.Phase);
        }

        [Test]
        public void UneNouvellePartieOublieLesReglesFaites()
        {
            Jouer(Regle(Quand(EvenementMap.Round, 1), Dire("début")));
            Assert.AreEqual(1, Dits("début"));
            Premier.Annonces.Clear();
            m_Partie.Nouvelle();
            Assert.IsNull(m_Partie.Relier(Premier));
            m_Partie.Avancer(0.2f);
            m_Partie.JusquAuRound(1);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(1, Dits("début"));
        }
    }
}
