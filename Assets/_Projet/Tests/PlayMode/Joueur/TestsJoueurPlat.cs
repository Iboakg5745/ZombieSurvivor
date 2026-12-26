using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Le joueur sur écran plat, touche par touche, dans une vraie partie avancée à la main.</summary>
    public sealed class TestsJoueurPlat
    {
        BancVr m_Banc;
        EntreesJoueur m_Entrees;

        EtatArme Fusil => m_Banc.Client.Arme(1);

        [SetUp]
        public void Installer()
        {
            m_Banc = new BancVr();
            m_Banc.Entrer(false, Vector3.zero, 0f);
            m_Entrees = EntreesJoueur.Aucune;
            ((JoueurPlat)m_Banc.Joueur).Source = () => m_Entrees;
            m_Banc.Attendre(0.3f);
        }

        [TearDown]
        public void Ranger() => m_Banc.Dispose();

        /// <summary>Se place devant l'arme murale et la regarde.</summary>
        void AllerDevantLArme()
        {
            m_Banc.Joueur.Placer(new Vector3(-0.8f, 0f, 0f), -90f);
            m_Entrees.Regard = new Vector2(0f, -12f);
            m_Banc.UneImage();
            m_Entrees.Regard = Vector2.zero;
            m_Banc.Images(3);
            Assert.AreEqual(ActionObjet.AcheterArme, m_Banc.Joueur.Interaction.Offre.Action);
        }

        void AcheterLeFusil()
        {
            AllerDevantLArme();
            m_Entrees.DebutUtiliser = true;
            m_Banc.UneImage();
            m_Entrees.DebutUtiliser = false;
            m_Banc.Jusqua(() => m_Banc.Joueur.Emplacement == 1, "fusil en main");
            m_Banc.Attendre(1.5f);
        }

        void Tirer()
        {
            m_Entrees.DebutTir = true;
            m_Banc.UneImage();
            m_Entrees.DebutTir = false;
            Assert.AreEqual(Chambre.Douille, Fusil.Chambre);
        }

        [Test]
        public void UnDoubleAppuiNAchetePasDesMunitionsEnPlus([Values(0d, 0.1d)] double retard)
        {
            m_Banc.Retarder(retard);
            AllerDevantLArme();
            for (var i = 0; i < 3; i++) // trois appuis en un peu plus de deux dixièmes de seconde
            {
                m_Entrees.DebutUtiliser = true;
                m_Banc.UneImage();
                m_Entrees.DebutUtiliser = false;
                m_Banc.Attendre(0.08f);
            }
            m_Banc.Attendre(0.6f);
            Assert.AreEqual(5000 - m_Banc.Fusil.prix, m_Banc.Client.Moi.Points, "Une seule fois l'arme, pas de munitions.");

            m_Entrees.DebutUtiliser = true; // plus tard, le même appui achète bien des munitions
            m_Banc.UneImage();
            m_Entrees.DebutUtiliser = false;
            m_Banc.Attendre(0.5f);
            Assert.AreEqual(5000 - m_Banc.Fusil.prix - m_Banc.Fusil.prixMunitions, m_Banc.Client.Moi.Points);
        }

        [Test]
        public void RechargerPendantLeVerrouGarnitAussiLeMagasin([Values] bool recharger)
        {
            AcheterLeFusil();
            Tirer();
            m_Banc.Images(5);
            m_Entrees.Recharger = recharger;
            m_Banc.UneImage();
            m_Entrees.Recharger = false;
            m_Banc.Attendre(4f);
            Assert.IsTrue(Mecanique.PeutTirer(Fusil), Fusil.ToString());
            Assert.AreEqual(recharger ? 5 : 4, Fusil.Chargees);
        }

        [Test]
        public void PasserEnVrEtRevenirGardeLArmeEnMain()
        {
            AcheterLeFusil();
            foreach (var vr in new[] { true, false })
            {
                m_Banc.Entrer(vr, m_Banc.Joueur.Pieds, m_Banc.Joueur.Lacet);
                m_Banc.Attendre(0.3f);
                Assert.AreEqual(1, m_Banc.Joueur.DerniereArme);
            }
            Assert.AreEqual(1, m_Banc.Joueur.Emplacement);
        }

        /// <summary>Ce que les autres voient : la lame-chargeur dans la main droite, et rien pendant un simple coup de verrou.</summary>
        [Test]
        public void LaPoseDitQuelleMainTientLesMunitions()
        {
            AcheterLeFusil();
            var tenus = new HashSet<(ObjetTenu Gauche, ObjetTenu Droite)>();
            Tirer();
            Noter(1.5f);
            CollectionAssert.AreEquivalent(new[] { (ObjetTenu.AvantMain, ObjetTenu.Arme1) }, tenus, "Verrou.");

            m_Entrees.Recharger = true;
            m_Banc.UneImage();
            m_Entrees.Recharger = false;
            Noter(4f);
            CollectionAssert.AreEquivalent(new[] { (ObjetTenu.AvantMain, ObjetTenu.Arme1), (ObjetTenu.Arme1, ObjetTenu.Munitions) },
                tenus, "Lame-chargeur.");

            void Noter(float duree)
            {
                for (var fin = m_Banc.Heure + duree; m_Banc.Heure < fin;)
                {
                    m_Banc.UneImage();
                    tenus.Add((m_Banc.Pose.TenuGauche, m_Banc.Pose.TenuDroite));
                }
            }
        }
    }
}
