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
        sealed class FauxMoteur : IMoteurXr
        {
            public bool RuntimePresent = true;
            public bool CasquePresent = true;
            public bool Exception;
            public int Arrets;

            public bool EstInitialise { get; private set; }
            public bool AffichageActif { get; private set; }

            public IEnumerator Initialiser()
            {
                yield return null;
                if (Exception)
                    throw new InvalidOperationException("panne simulée");
                EstInitialise = RuntimePresent;
            }

            public void DemarrerAffichage() => AffichageActif = CasquePresent;

            public void Arreter()
            {
                Arrets++;
                EstInitialise = AffichageActif = false;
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
            session.Arreter();

            CollectionAssert.AreEqual(new[] { EtatVr.Demarrage, EtatVr.Active, EtatVr.Arretee }, etats);
            Assert.AreEqual(1, moteur.Arrets);
        }

        [TestCase(false, false, TestName = "Échec sans runtime VR")]
        [TestCase(true, false, TestName = "Échec avec runtime mais sans casque")]
        public void EchecRevientSurEcranPlat(bool runtime, bool casque)
        {
            var moteur = new FauxMoteur { RuntimePresent = runtime, CasquePresent = casque };
            var session = Creer(moteur);

            Derouler(session.Demarrer());

            Assert.AreEqual(EtatVr.Echec, session.Etat);
            Assert.AreEqual(1, moteur.Arrets);
            Assert.IsFalse(moteur.EstInitialise);
        }

        [Test]
        public void UnePanneDuRuntimeNeBloquePasLeJeu()
        {
            LogAssert.Expect(LogType.Warning, new Regex("panne simulée"));
            var session = Creer(new FauxMoteur { Exception = true });

            Derouler(session.Demarrer());

            Assert.AreEqual(EtatVr.Echec, session.Etat);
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
        public void ArreterPendantLeDemarrageAnnule()
        {
            var session = Creer(new FauxMoteur());
            var etapes = session.Demarrer();
            etapes.MoveNext();

            session.Arreter();
            Derouler(etapes);

            Assert.AreEqual(EtatVr.Arretee, session.Etat);
        }
    }
}
