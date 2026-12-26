using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Jeter et ramasser une arme par de vrais gestes : une touche sur écran plat, le bras en VR.</summary>
    public sealed class TestsJeterRamasser
    {
        BancVr m_Banc;
        EntreesJoueur m_Entrees;

        JoueurVr Vr => m_Banc.Vr;
        ChoseAuSol AuSol => m_Banc.Client.AuSol.Single();

        [SetUp]
        public void Installer() => m_Banc = new BancVr(2);

        [TearDown]
        public void Ranger() => m_Banc.Dispose();

        void EcranPlat()
        {
            m_Banc.Entrer(false, new Vector3(0f, 0f, -2f), 180f);
            m_Entrees = EntreesJoueur.Aucune;
            ((JoueurPlat)m_Banc.Joueur).Source = () => m_Entrees;
            m_Banc.Attendre(0.4f);
        }

        /// <summary>Prend le pistolet à la hanche, bras vers l'avant.</summary>
        void PrendreLePistolet()
        {
            m_Banc.Saisir(m_Banc.Droite, m_Banc.SurSoi(Vr.Mesures.hanche));
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false));
            m_Banc.Aller(m_Banc.Droite, m_Banc.SurSoi(new Vector3(0.2f, -0.35f, 0.3f)), Quaternion.identity);
            m_Banc.Attendre(0.2f);
        }

        [Test]
        public void SurEcranPlatUneToucheJetteEtUtiliserRamasse()
        {
            EcranPlat();
            Assert.AreEqual(0, m_Banc.Joueur.Emplacement);
            m_Entrees.Jeter = true;
            m_Banc.UneImage();
            m_Entrees.Jeter = false;
            Assert.AreEqual(-1, m_Banc.Joueur.Emplacement, "Plus rien en main, tout de suite.");
            m_Banc.Attendre(0.3f);
            Assert.IsTrue(m_Banc.Client.Moi.Armes[0].EstVide);
            Assert.AreEqual(1, m_Banc.Ami.AuSol.Count, "Les autres la voient.");

            // Elle est tombée devant : on avance jusqu'à elle en la regardant.
            var pieds = m_Banc.Joueur.Pieds;
            Assert.Greater(Vector3.Dot(AuSol.Position - pieds, Vector3.back), 0.8f, "Vers l'avant.");
            m_Banc.Joueur.Placer(AuSol.Position + Vector3.forward * 0.9f, 180f);
            m_Entrees.Regard = new Vector2(0f, -60f);
            m_Banc.UneImage();
            m_Entrees.Regard = Vector2.zero;
            m_Banc.Images(3);
            Assert.AreEqual(TypeInteraction.ArmeAuSol, m_Banc.Joueur.Interaction.Type);
            Assert.IsFalse(m_Banc.Joueur.Interaction.Echange);
            m_Entrees.DebutUtiliser = true;
            m_Banc.UneImage();
            m_Entrees.DebutUtiliser = false;
            m_Banc.Jusqua(() => m_Banc.Joueur.Emplacement == 0, "pistolet repris en main");
            Assert.IsEmpty(m_Banc.Client.AuSol);
        }

        [Test]
        public void EnVrUnLancerJetteLArmeEtUneMainBaisseeLaRamasse()
        {
            PrendreLePistolet();
            // Le bras part vers l'avant à 4 m/s, la main s'ouvre pendant le geste.
            var devant = m_Banc.Droite.Paume;
            for (var i = 0; i < 9; i++)
            {
                m_Banc.Droite.Paume = devant += Vector3.forward * (4f * BancVr.Image);
                if (i == 7)
                    m_Banc.Droite.Etat.Poignee = 0f;
                m_Banc.UneImage();
            }
            Assert.AreEqual(PriseVr.Rien, Vr.Tient(false));
            m_Banc.Attendre(0.3f);
            Assert.IsTrue(m_Banc.Client.Moi.Armes[0].EstVide);
            Assert.Greater(AuSol.Position.z, Vr.Pieds.z + 0.5f, "Vers l'avant.");

            Vr.Placer(new Vector3(AuSol.Position.x, 0f, AuSol.Position.z - 0.45f), 0f);
            m_Banc.Attendre(0.2f);
            m_Banc.Aller(m_Banc.Gauche, AuSol.Position + Vector3.up * 0.8f); // debout, le bras baissé
            m_Banc.Images(2);
            Assert.AreEqual(TypeInteraction.ArmeAuSol, Vr.Interaction.Type);
            m_Banc.Serrer(m_Banc.Gauche);
            m_Banc.Jusqua(() => Vr.Tient(true) == PriseVr.Poignee, "pistolet dans la main gauche");
            Assert.IsEmpty(m_Banc.Client.AuSol);
        }

        [Test]
        public void EnVrLacherSansElanRangeLArme([Values] bool versLeCorps)
        {
            PrendreLePistolet();
            var main = m_Banc.Droite.Paume;
            for (var i = 0; i < 9; i++)
            {
                if (versLeCorps) // un geste vif, mais qui revient vers la hanche
                    m_Banc.Droite.Paume = main += new Vector3(0f, -1f, -3f) * BancVr.Image;
                if (i == 7)
                    m_Banc.Droite.Etat.Poignee = 0f;
                m_Banc.UneImage();
            }
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(PriseVr.Rien, Vr.Tient(false));
            Assert.IsFalse(m_Banc.Client.Moi.Armes[0].EstVide);
            Assert.IsEmpty(m_Banc.Client.AuSol);
        }

        /// <summary>Une arme aux pieds du joueur ne doit pas voler la place du pistolet à la hanche.</summary>
        [Test]
        public void EnVrUneArmeAuxPiedsNeGenePasLesEtuis()
        {
            m_Banc.PiedsAmi = new Vector3(0.6f, 0f, 0f);
            m_Banc.Attendre(0.2f);
            Assert.IsTrue(m_Banc.Ami.Jeter(0, m_Banc.PiedsAmi + Vector3.up, Vector3.zero));
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(1, m_Banc.Client.AuSol.Count);
            m_Banc.Saisir(m_Banc.Droite, m_Banc.SurSoi(Vr.Mesures.hanche));
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false));
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(1, m_Banc.Client.AuSol.Count, "Le pistolet de l'ami est resté par terre.");
        }
    }
}
