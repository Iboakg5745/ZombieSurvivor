using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsSessionVr
    {
        public enum Panne
        {
            Aucune,
            Initialisation,
            Affichage,
            Arret
        }

        sealed class FauxMoteur : IMoteurXr
        {
            public bool RuntimePresent = true;
            public bool CasquePresent = true;
            public Panne Panne;
            public int Initialisations;
            public int Arrets;

            public bool EstInitialise { get; private set; }
            public bool AffichageActif { get; private set; }

            public IEnumerator Initialiser()
            {
                Initialisations++;
                yield return null;
                Casser(Panne.Initialisation);
                EstInitialise = RuntimePresent;
            }

            public void DemarrerAffichage()
            {
                Casser(Panne.Affichage);
                AffichageActif = CasquePresent;
            }

            public void Arreter()
            {
                Arrets++;
                FermerDepuisLeCasque();
                Casser(Panne.Arret);
            }

            public void FermerDepuisLeCasque() => EstInitialise = AffichageActif = false;

            void Casser(Panne etape)
            {
                if (Panne == etape)
                    throw new InvalidOperationException("panne simulée");
            }
        }

        float m_Temps;

        SessionVr Creer(FauxMoteur moteur)
        {
            m_Temps = 0f;
            return new SessionVr(moteur, 5f, () => m_Temps += 1f);
        }

        static void Derouler(IEnumerator etapes)
        {
            for (var i = 0; i < 1000; i++)
            {
                if (!etapes.MoveNext())
                    return;
            }
            Assert.Fail("Le démarrage de la VR ne se termine jamais.");
        }

        [Test]
        public void DemarrePuisSArrete()
        {
            var moteur = new FauxMoteur();
            var session = Creer(moteur);
            var etats = new List<EtatVr>();
            session.EtatChange += etats.Add;

            Derouler(session.Demarrer());
            session.Surveiller();
            session.Arreter();

            CollectionAssert.AreEqual(new[] { EtatVr.Demarrage, EtatVr.Active, EtatVr.Arretee }, etats);
            Assert.AreEqual(1, moteur.Arrets);
        }

        [TestCase(false, false, SessionVr.MessageAucunCasque, TestName = "Échec sans runtime VR")]
        [TestCase(true, false, SessionVr.MessageAffichageAbsent, TestName = "Échec avec runtime mais sans affichage")]
        public void EchecRevientSurEcranPlat(bool runtime, bool casque, string message)
        {
            var moteur = new FauxMoteur { RuntimePresent = runtime, CasquePresent = casque };
            var session = Creer(moteur);

            Derouler(session.Demarrer());

            Assert.AreEqual(EtatVr.Echec, session.Etat);
            Assert.AreEqual(message, session.Message);
            Assert.AreEqual(1, moteur.Arrets);
            Assert.IsFalse(moteur.EstInitialise);
        }

        [Test]
        public void AttendQueLeCasqueSoitPorte()
        {
            var moteur = new FauxMoteur { CasquePresent = false };
            var session = Creer(moteur);
            var etapes = session.Demarrer();
            etapes.MoveNext();
            Assert.AreEqual(SessionVr.MessageRecherche, session.Message);
            while (session.Message == SessionVr.MessageRecherche && etapes.MoveNext()) { }

            Assert.AreEqual(EtatVr.Demarrage, session.Etat);
            Assert.AreEqual(SessionVr.MessageAttente, session.Message);

            moteur.CasquePresent = true;
            moteur.DemarrerAffichage();
            Derouler(etapes);
            Assert.AreEqual(EtatVr.Active, session.Etat);
            Assert.IsEmpty(session.Message);
        }

        [Test]
        public void DebrancherPendantLAttenteEstUneCoupure()
        {
            var moteur = new FauxMoteur { CasquePresent = false };
            var session = Creer(moteur);
            var etapes = session.Demarrer();
            while (session.Message != SessionVr.MessageAttente)
                Assert.IsTrue(etapes.MoveNext());

            moteur.FermerDepuisLeCasque();
            Derouler(etapes);

            Assert.AreEqual(EtatVr.Echec, session.Etat);
            Assert.AreEqual(SessionVr.MessageCoupure, session.Message);
        }

        [TestCase(Panne.Initialisation, EtatVr.Echec)]
        [TestCase(Panne.Affichage, EtatVr.Echec)]
        [TestCase(Panne.Arret, EtatVr.Arretee)]
        public void UnePanneDuRuntimeNeBloquePasLeJeu(Panne panne, EtatVr etatFinal)
        {
            LogAssert.Expect(LogType.Warning, new Regex("panne simulée"));
            var session = Creer(new FauxMoteur { Panne = panne });

            Derouler(session.Demarrer());
            session.Arreter();

            Assert.AreEqual(etatFinal, session.Etat);
        }

        [Test]
        public void PeutReessayerApresUnEchec()
        {
            var moteur = new FauxMoteur { CasquePresent = false };
            var session = Creer(moteur);
            Derouler(session.Demarrer());

            moteur.CasquePresent = true;
            Derouler(session.Demarrer());

            Assert.AreEqual(EtatVr.Active, session.Etat);
        }

        [Test]
        public void FermerLaVrDepuisLeCasqueRevientSurEcranPlat()
        {
            var moteur = new FauxMoteur();
            var session = Creer(moteur);
            Derouler(session.Demarrer());

            moteur.FermerDepuisLeCasque();
            session.Surveiller();

            Assert.AreEqual(EtatVr.Echec, session.Etat);
            Assert.AreEqual(SessionVr.MessageCoupure, session.Message);

            Derouler(session.Demarrer());
            Assert.AreEqual(EtatVr.Active, session.Etat, "On doit pouvoir relancer la VR.");
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ArreterPendantLeDemarrageAnnule(int images)
        {
            var session = Creer(new FauxMoteur());
            var etapes = session.Demarrer();
            for (var i = 0; i < images; i++)
                etapes.MoveNext();

            session.Arreter();
            Derouler(etapes);

            Assert.AreEqual(EtatVr.Arretee, session.Etat);
        }

        [Test]
        public void UnDemarrageAnnuleNeReprendPasAvecLeSuivant()
        {
            var moteur = new FauxMoteur();
            var session = Creer(moteur);
            var annule = session.Demarrer();
            annule.MoveNext();
            session.Arreter();

            var suivant = session.Demarrer();
            suivant.MoveNext();
            Derouler(annule);
            Assert.AreEqual(EtatVr.Demarrage, session.Etat);
            Derouler(suivant);

            Assert.AreEqual(EtatVr.Active, session.Etat);
            Assert.AreEqual(1, moteur.Initialisations);
        }
    }
}
