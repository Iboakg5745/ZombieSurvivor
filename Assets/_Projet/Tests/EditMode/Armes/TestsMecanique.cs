using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.EditMode.Armes
{
    public sealed class TestsMecanique
    {
        DonneesArme m_Pistolet;
        DonneesArme m_Fusil;

        [SetUp]
        public void Preparer()
        {
            m_Pistolet = Creer(Mecanisme.ChargeurAmovible, 7, 10);
            m_Fusil = Creer(Mecanisme.VerrouLameChargeur, 5, 8);
        }

        [TearDown]
        public void Nettoyer()
        {
            Object.DestroyImmediate(m_Pistolet);
            Object.DestroyImmediate(m_Fusil);
        }

        static DonneesArme Creer(Mecanisme mecanisme, int capacite, int reserve)
        {
            var arme = ScriptableObject.CreateInstance<DonneesArme>();
            arme.mecanisme = mecanisme;
            arme.capacite = capacite;
            arme.reserveDepart = reserve;
            return arme;
        }

        DonneesArme Arme(Mecanisme mecanisme) => mecanisme == Mecanisme.ChargeurAmovible ? m_Pistolet : m_Fusil;

        static void Faire(ref EtatArme etat, DonneesArme arme, params ActionArme[] gestes)
        {
            foreach (var geste in gestes)
                Assert.IsTrue(Mecanique.Appliquer(ref etat, geste, arme), $"{geste} refusé : {etat}");
        }

        static void Refuser(EtatArme etat, DonneesArme arme, params ActionArme[] gestes)
        {
            foreach (var geste in gestes)
            {
                var apres = etat;
                Assert.IsFalse(Mecanique.Appliquer(ref apres, geste, arme), $"{geste} accepté : {etat}");
                Assert.AreEqual(etat, apres, $"{geste} refusé, mais l'état a changé");
            }
        }

        [Test]
        public void PistoletNeufEstPleinEtPret()
        {
            var etat = Mecanique.Neuve(3, m_Pistolet);
            Assert.AreEqual(3, etat.Arme);
            Assert.AreEqual(8, etat.Chargees);
            Assert.AreEqual(Mecanique.ChargeMaximale(m_Pistolet), etat.Chargees);
            Assert.AreEqual(10, etat.Reserve);
            Assert.IsTrue(Mecanique.PeutTirer(etat));
            Assert.IsNull(Mecanique.ProchainGeste(etat, m_Pistolet));
        }

        [Test]
        public void PistoletRechambreSeulPuisResteOuvertVide()
        {
            var etat = Mecanique.Neuve(0, m_Pistolet);
            for (var i = 0; i < 7; i++)
            {
                Faire(ref etat, m_Pistolet, ActionArme.Tirer);
                Assert.AreEqual(Chambre.Cartouche, etat.Chambre);
                Assert.IsFalse(etat.CulasseOuverte);
            }
            Faire(ref etat, m_Pistolet, ActionArme.Tirer);
            Assert.AreEqual(Chambre.Vide, etat.Chambre);
            Assert.IsTrue(etat.CulasseOuverte, "le chargeur vide retient la glissière");
            Refuser(etat, m_Pistolet, ActionArme.Tirer, ActionArme.OuvrirCulasse, ActionArme.InsererChargeur, ActionArme.GarnirMagasin);
        }

        [Test]
        public void PistoletTireSansChargeurLaBalleChambree()
        {
            var etat = Mecanique.Neuve(0, m_Pistolet);
            Faire(ref etat, m_Pistolet, ActionArme.EjecterChargeur, ActionArme.Tirer);
            Assert.AreEqual(0, etat.Chargees);
            Assert.IsFalse(etat.CulasseOuverte, "sans chargeur, rien ne retient la glissière");
            Assert.AreEqual(17, etat.Reserve, "les cartouches du chargeur sorti reviennent en réserve");
            Refuser(etat, m_Pistolet, ActionArme.Tirer, ActionArme.EjecterChargeur, ActionArme.FermerCulasse);
        }

        [Test]
        public void PistoletVideSeRechargeEnTroisGestes()
        {
            var etat = Mecanique.Neuve(0, m_Pistolet);
            while (etat.Chargees > 0)
                Faire(ref etat, m_Pistolet, ActionArme.Tirer);
            var gestes = Recharger(ref etat, m_Pistolet);
            CollectionAssert.AreEqual(new[] { ActionArme.EjecterChargeur, ActionArme.InsererChargeur, ActionArme.FermerCulasse }, gestes);
            Assert.AreEqual(7, etat.Chargees);
            Assert.AreEqual(3, etat.Reserve);
        }

        [Test]
        public void PistoletEntameGardeSaBalleChambree()
        {
            var etat = Mecanique.Neuve(0, m_Pistolet);
            Faire(ref etat, m_Pistolet, ActionArme.Tirer, ActionArme.Tirer, ActionArme.Tirer);
            var gestes = Recharger(ref etat, m_Pistolet);
            CollectionAssert.AreEqual(new[] { ActionArme.EjecterChargeur, ActionArme.InsererChargeur }, gestes);
            Assert.AreEqual(8, etat.Chargees);
            Assert.AreEqual(7, etat.Reserve);
        }

        [Test]
        public void OuvrirLaCulasseRendLaCartoucheChambree()
        {
            var etat = Mecanique.Neuve(0, m_Pistolet);
            Faire(ref etat, m_Pistolet, ActionArme.OuvrirCulasse);
            Assert.AreEqual(Chambre.Vide, etat.Chambre);
            Assert.AreEqual(11, etat.Reserve);
            Faire(ref etat, m_Pistolet, ActionArme.FermerCulasse);
            Assert.AreEqual(Chambre.Cartouche, etat.Chambre);
            Assert.AreEqual(6, etat.Magasin);
        }

        [Test]
        public void SansReserveAucunChargeurAMettre()
        {
            var etat = new EtatArme { Reserve = 0 };
            Refuser(etat, m_Pistolet, ActionArme.InsererChargeur);
            Assert.IsNull(Mecanique.ProchainGeste(etat, m_Pistolet));
        }

        [Test]
        public void FusilSeManoeuvreApresChaqueTir()
        {
            var etat = Mecanique.Neuve(1, m_Fusil);
            Assert.AreEqual(5, etat.Chargees);
            Faire(ref etat, m_Fusil, ActionArme.Tirer);
            Assert.AreEqual(Chambre.Douille, etat.Chambre);
            Refuser(etat, m_Fusil, ActionArme.Tirer, ActionArme.FermerCulasse, ActionArme.GarnirMagasin,
                ActionArme.EjecterChargeur, ActionArme.InsererChargeur);
            Faire(ref etat, m_Fusil, ActionArme.OuvrirCulasse);
            Assert.AreEqual(Chambre.Vide, etat.Chambre);
            Assert.AreEqual(8, etat.Reserve, "un étui tiré ne revient pas en réserve");
            Refuser(etat, m_Fusil, ActionArme.Tirer, ActionArme.OuvrirCulasse);
            Faire(ref etat, m_Fusil, ActionArme.FermerCulasse, ActionArme.Tirer);
        }

        [Test]
        public void FusilVideSeRechargeAvecUneLame()
        {
            var etat = Mecanique.Neuve(1, m_Fusil);
            for (var i = 0; i < 5; i++)
            {
                Faire(ref etat, m_Fusil, ActionArme.Tirer);
                if (i < 4)
                    Faire(ref etat, m_Fusil, ActionArme.OuvrirCulasse, ActionArme.FermerCulasse);
            }
            Assert.AreEqual(0, etat.Chargees);
            var gestes = Recharger(ref etat, m_Fusil);
            CollectionAssert.AreEqual(new[] { ActionArme.OuvrirCulasse, ActionArme.GarnirMagasin, ActionArme.FermerCulasse }, gestes);
            Assert.AreEqual(5, etat.Chargees);
            Assert.AreEqual(3, etat.Reserve);
        }

        [Test]
        public void FusilSansReserveManoeuvreLesCartouchesRestantes()
        {
            var etat = Mecanique.Neuve(1, m_Fusil);
            etat.Reserve = 0;
            Faire(ref etat, m_Fusil, ActionArme.Tirer);
            var gestes = Recharger(ref etat, m_Fusil);
            CollectionAssert.AreEqual(new[] { ActionArme.OuvrirCulasse, ActionArme.FermerCulasse }, gestes);
            Assert.IsTrue(Mecanique.PeutTirer(etat));
        }

        [Test]
        public void SansArmeAucunGesteNEstPossible()
        {
            Refuser(EtatArme.Aucune, m_Pistolet, (ActionArme[])Enum.GetValues(typeof(ActionArme)));
            Assert.IsNull(Mecanique.ProchainGeste(EtatArme.Aucune, m_Pistolet));
            Assert.IsFalse(Mecanique.PeutTirer(EtatArme.Aucune));
            Refuser(Mecanique.Neuve(0, m_Pistolet), null, ActionArme.Tirer);
        }

        [Test]
        public void AucuneCartoucheNiCreeeNiPerdueDansTousLesEtats([Values] Mecanisme mecanisme)
        {
            var arme = Arme(mecanisme);
            var etats = EtatsAtteignables(arme);
            Assert.Greater(etats.Count, 50);
            foreach (var depart in etats)
                foreach (ActionArme geste in Enum.GetValues(typeof(ActionArme)))
                {
                    var etat = depart;
                    var accepte = Mecanique.Appliquer(ref etat, geste, arme);
                    var tiree = accepte && geste == ActionArme.Tirer ? 1 : 0;
                    Assert.AreEqual(Total(depart) - tiree, Total(etat), $"{geste} depuis {depart} donne {etat}");
                    Assert.LessOrEqual(etat.Magasin, arme.capacite);
                    if (!accepte)
                        Assert.AreEqual(depart, etat);
                }
        }

        [Test]
        public void ProchainGesteMeneToujoursAUneArmePrete([Values] Mecanisme mecanisme)
        {
            var arme = Arme(mecanisme);
            foreach (var depart in EtatsAtteignables(arme))
            {
                var etat = depart;
                Recharger(ref etat, arme);
                Assert.AreEqual(Total(depart), Total(etat), $"depuis {depart}");
                Assert.AreEqual(Total(depart) > 0, Mecanique.PeutTirer(etat), $"depuis {depart}, fini sur {etat}");
                if (etat.Reserve > 0)
                    Assert.GreaterOrEqual(etat.Chargees, arme.capacite, $"depuis {depart}, fini sur {etat}");
            }
        }

        [Test]
        public void EtatIdentiqueApresLeReseau([Values] Mecanisme mecanisme)
        {
            foreach (var etat in EtatsAtteignables(Arme(mecanisme)))
                Assert.AreEqual(etat, AllerRetour(etat));
            Assert.AreEqual(EtatArme.Aucune, AllerRetour(EtatArme.Aucune));
            var plein = new EtatArme { Arme = 254, Magasin = 255, Reserve = ushort.MaxValue, Chambre = Chambre.Douille, ChargeurEnPlace = true, CulasseOuverte = true };
            Assert.AreEqual(plein, AllerRetour(plein));
        }

        static int Total(in EtatArme etat) => etat.Chargees + etat.Reserve;

        /// <summary>Suit ProchainGeste jusqu'au bout. Échoue si un geste est refusé ou si la suite ne finit pas.</summary>
        static List<ActionArme> Recharger(ref EtatArme etat, DonneesArme arme)
        {
            var depart = etat;
            var gestes = new List<ActionArme>();
            while (Mecanique.ProchainGeste(etat, arme) is { } geste)
            {
                Assert.Less(gestes.Count, 8, $"le rechargement ne finit pas, depuis {depart}");
                Faire(ref etat, arme, geste);
                gestes.Add(geste);
            }
            return gestes;
        }

        static HashSet<EtatArme> EtatsAtteignables(DonneesArme arme)
        {
            var neuve = Mecanique.Neuve(0, arme);
            var vus = new HashSet<EtatArme> { neuve };
            var aVoir = new Queue<EtatArme>(vus);
            while (aVoir.Count > 0)
            {
                var depart = aVoir.Dequeue();
                foreach (ActionArme geste in Enum.GetValues(typeof(ActionArme)))
                {
                    var etat = depart;
                    if (Mecanique.Appliquer(ref etat, geste, arme) && vus.Add(etat))
                        aVoir.Enqueue(etat);
                }
            }
            return vus;
        }

        static EtatArme AllerRetour(EtatArme etat)
        {
            var message = new TamponEcriture();
            etat.Ecrire(message);
            var lecture = new TamponLecture().Lire(message.Octets, message.Longueur);
            var recu = EtatArme.Lire(lecture);
            Assert.AreEqual(0, lecture.Restant, "message mal découpé");
            return recu;
        }
    }
}
