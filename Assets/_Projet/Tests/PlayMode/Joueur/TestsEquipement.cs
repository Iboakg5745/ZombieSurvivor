using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Grenades, équipement, gestes à maintenir, tyrolienne et repères : au clavier ou à la manette par les commandes,
    /// en VR par de vrais gestes.
    /// </summary>
    public sealed class TestsEquipement
    {
        const int k_Etabli = 2;
        const int k_Planches = 3;
        const int k_Cable = 4;

        BancVr m_Banc;
        EntreesJoueur m_Entrees;

        JoueurVr Vr => m_Banc.Vr;
        FicheJoueur Moi => m_Banc.Client.Moi;

        /// <summary>À gauche : l'arme murale. À droite : la porte. Derrière : un établi, une barricade et une tyrolienne.</summary>
        [SetUp]
        public void Installer()
        {
            m_Banc = new BancVr(2, Meubler);
            // Le début d'un round donne une grenade : les comptes partent de là.
            m_Banc.Jusqua(() => m_Banc.Client.Round.Phase == PhaseRound.EnCours, "premier round");
            m_Banc.Attendre(0.1f);
        }

        static void Meubler(MapDeTest map)
        {
            map.Definition.objets = map.Definition.objets.Concat(new[]
            {
                new ObjetMap { id = "etabli", type = ObjetMap.Etabli, fabrique = "leurre" },
                new ObjetMap { id = "planches", type = ObjetMap.Barricade, x = -4f, z = -20f },
                new ObjetMap { id = "cable", type = ObjetMap.Tyrolienne, arrivee = new PointMap { x = 40f, z = -40f, rotation = 90f } },
                new ObjetMap { id = "etabli-vide", type = ObjetMap.Etabli, fabrique = "mine", composants = new[] { "bidon", "poudre" } },
                new ObjetMap { id = "bidon", type = ObjetMap.Composant },
                new ObjetMap { id = "poudre", type = ObjetMap.Composant }
            }).ToArray();
            map.Places[k_Etabli] = new Vector3(0f, 1f, -10f);
            map.Places[k_Planches] = new Vector3(-2f, 1.2f, -10f);
            map.Places[k_Cable] = new Vector3(3f, 1.2f, -10f);
            map.Places[k_Cable + 1] = new Vector3(6f, 1f, -10f);
            map.Places[k_Cable + 2] = map.Places[k_Cable + 3] = new Vector3(20f, 1f, 20f);
        }

        [TearDown]
        public void Ranger() => m_Banc.Dispose();

        void EcranPlat(Vector3 pieds, float lacet)
        {
            m_Banc.Entrer(false, pieds, lacet);
            m_Entrees = EntreesJoueur.Aucune;
            ((JoueurPlat)m_Banc.Joueur).Source = () => m_Entrees;
            m_Banc.Attendre(0.4f);
        }

        /// <summary>Appuie une seule image.</summary>
        void Appuyer(System.Action<bool> touche)
        {
            touche(true);
            m_Banc.UneImage();
            touche(false);
        }

        [Test]
        public void SurEcranPlatUneToucheLanceLaGrenadeDevantSoi()
        {
            EcranPlat(new Vector3(0f, 0f, -2f), 180f);
            var grenades = Moi.Grenades;
            Appuyer(v => m_Entrees.Grenade = v);
            var vue = false;
            for (var i = 0; i < 30; i++)
            {
                m_Banc.UneImage();
                vue |= m_Banc.Pose.TenuGauche == ObjetTenu.Grenade;
            }
            Assert.IsTrue(vue, "Les autres voient la grenade dans la main gauche.");
            m_Banc.Attendre(0.1f);
            var lancee = m_Banc.Ami.Projectiles.Single();
            Assert.AreEqual(GenreProjectile.Grenade, lancee.Genre);
            Assert.Less(lancee.Elan.z, -10f, "Droit devant, à bonne vitesse.");
            Assert.AreEqual(grenades - 1, Moi.Grenades);
            Assert.AreEqual(0, m_Banc.Joueur.Emplacement, "L'arme reste en main.");

            // Une touche gardée ou martelée ne vide pas la musette d'un coup.
            for (var i = 0; i < 5; i++)
                Appuyer(v => m_Entrees.Grenade = v);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(grenades - 1, Moi.Grenades);
        }

        [Test]
        public void UnGesteAMaintenirDoitAllerJusquAuBout()
        {
            EcranPlat(new Vector3(0f, 0f, -8.6f), 180f);
            m_Entrees.Regard = new Vector2(0f, -25f);
            m_Banc.UneImage();
            m_Entrees.Regard = Vector2.zero;
            m_Banc.Images(3);
            Assert.AreEqual(ActionObjet.Fabriquer, m_Banc.Joueur.Interaction.Offre.Action);

            m_Entrees.DebutUtiliser = m_Entrees.Utiliser = true;
            m_Banc.UneImage();
            m_Entrees.DebutUtiliser = false;
            m_Banc.Attendre(1.5f);
            Assert.That(m_Banc.Joueur.Actions.Avancement, Is.InRange(0.4f, 0.6f));
            m_Entrees.Utiliser = false; // lâché à mi-chemin : tout est à refaire
            m_Banc.Attendre(0.2f);
            Assert.AreEqual(0f, m_Banc.Joueur.Actions.Avancement);
            m_Entrees.Utiliser = true;
            m_Banc.Attendre(2f);
            Assert.AreEqual(GenreEquipement.Aucun, Moi.Equipement);
            m_Banc.Attendre(1.3f);
            Assert.AreEqual(GenreEquipement.Leurre, Moi.Equipement);
            m_Entrees.Utiliser = false;

            Appuyer(v => m_Entrees.Equipement = v);
            m_Banc.Attendre(0.4f);
            Assert.AreEqual(GenreProjectile.Leurre, m_Banc.Ami.Projectiles.Single().Genre);
            Assert.AreEqual(GenreEquipement.Aucun, Moi.Equipement);
        }

        [Test]
        public void LaTyrolienneEmmeneLeJoueurSansTournerSaVue()
        {
            EcranPlat(new Vector3(1.4f, 0f, -10f), 90f);
            Appuyer(v => { m_Entrees.DebutUtiliser = v; });
            m_Banc.Attendre(0.3f);
            var plusHaut = 0f;
            for (var i = 0; i < 90 * 5; i++)
            {
                m_Banc.UneImage();
                plusHaut = Mathf.Max(plusHaut, m_Banc.Joueur.Pieds.y);
            }
            Assert.Greater(plusHaut, 1f, "Suspendu au fil.");
            Assert.Less(Vector3.Distance(m_Banc.Joueur.Pieds, new Vector3(20f, 0f, -20f)), 1.5f);
            Assert.AreEqual(90f, m_Banc.Joueur.Lacet, 0.5f);
            Assert.AreEqual(5000, Moi.Points);
        }

        [Test]
        public void MarquerMontreAuxAutresCeQueLOnVise()
        {
            EcranPlat(new Vector3(0f, 0f, 0f), 0f);
            Marque? recue = null;
            m_Banc.Ami.MarquePosee += marque => recue = marque;
            Appuyer(v => m_Entrees.Marquer = v);
            m_Banc.Attendre(0.2f);
            Assert.AreEqual(GenreMarque.Lieu, recue.Value.Genre);
            Assert.AreEqual(MapDeTest.Mur, recue.Value.Position.z, 0.15f, "Sur le mur d'en face.");

            m_Banc.Joueur.Placer(Vector3.zero, -90f);
            m_Entrees.Regard = new Vector2(0f, -10f);
            m_Banc.UneImage();
            m_Entrees.Regard = Vector2.zero;
            m_Banc.Attendre(0.3f);
            var ennemi = m_Banc.Amener(new Vector3(-5f, 0f, 0f));
            Appuyer(v => m_Entrees.Marquer = v);
            m_Banc.Attendre(0.2f);
            Assert.AreEqual(GenreMarque.Danger, recue.Value.Genre);
            Assert.Less(Mathf.Abs(recue.Value.Position.x - ennemi.x), 0.6f);
        }

        // --- VR ---

        void PrendreLaGrenade()
        {
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(Vr.Mesures.grenade));
            Assert.AreEqual(PriseVr.Grenade, Vr.Tient(true));
        }

        [Test]
        public void EnVrLaGrenadeSePrendSurLaPoitrineEtPartAvecLeBras()
        {
            var grenades = Moi.Grenades;
            PrendreLaGrenade();
            m_Banc.UneImage();
            Assert.AreEqual(ObjetTenu.Grenade, m_Banc.Pose.TenuGauche);
            m_Banc.Aller(m_Banc.Gauche, m_Banc.SurSoi(new Vector3(-0.25f, 0.05f, 0.1f)));

            // Le bras part vers l'avant à 5 m/s, la main s'ouvre pendant le geste.
            var main = m_Banc.Gauche.Paume;
            for (var i = 0; i < 9; i++)
            {
                m_Banc.Gauche.Paume = main += new Vector3(0f, 1f, 5f) * BancVr.Image;
                if (i == 7)
                    m_Banc.Gauche.Etat.Poignee = 0f;
                m_Banc.UneImage();
            }
            m_Banc.Attendre(0.1f);
            Assert.AreEqual(PriseVr.Rien, Vr.Tient(true));
            Assert.AreEqual(grenades - 1, Moi.Grenades);
            var lancee = m_Banc.Ami.Projectiles.Single();
            Assert.That(lancee.Elan.z, Is.InRange(6f, 10f), "Un peu plus fort que la main.");
        }

        [Test]
        public void EnVrOuvrirLaMainSansElanRangeLaGrenade()
        {
            var grenades = Moi.Grenades;
            PrendreLaGrenade();
            m_Banc.Aller(m_Banc.Gauche, m_Banc.SurSoi(new Vector3(-0.25f, -0.3f, 0.45f)));
            m_Banc.Attendre(0.3f);
            m_Banc.Serrer(m_Banc.Gauche, false);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(PriseVr.Rien, Vr.Tient(true));
            Assert.AreEqual(grenades, Moi.Grenades);
            Assert.IsEmpty(m_Banc.Ami.Projectiles);
        }

        [Test]
        public void EnVrUnePoigneeSerreeFaitLesGestesLongs()
        {
            Vr.Placer(new Vector3(0f, 0f, -9f), 180f);
            m_Banc.Attendre(0.3f);
            m_Banc.Saisir(m_Banc.Droite, new Vector3(0f, 1.1f, -9.6f));
            Assert.AreEqual(ActionObjet.Fabriquer, Vr.Interaction.Offre.Action);
            m_Banc.Attendre(1.5f);
            Assert.That(Vr.Actions.Avancement, Is.InRange(0.4f, 0.6f));
            Assert.AreEqual(GenreEquipement.Aucun, Moi.Equipement);
            m_Banc.Attendre(1.8f);
            Assert.AreEqual(GenreEquipement.Leurre, Moi.Equipement);

            // Il arrive à la ceinture, derrière la hanche : la main gauche l'y prend.
            m_Banc.Serrer(m_Banc.Droite, false);
            Vr.Placer(Vector3.zero, 0f);
            m_Banc.Attendre(0.3f);
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(Vr.Mesures.equipement));
            Assert.AreEqual(PriseVr.Equipement, Vr.Tient(true));
        }

        [Test]
        public void EnVrLaTyrolienneNeDeplaceJamaisLaVueToutDoucement()
        {
            Vr.Placer(new Vector3(1.8f, 0f, -10f), 90f);
            m_Banc.Attendre(0.3f);
            m_Banc.Saisir(m_Banc.Droite, new Vector3(2.4f, 1.3f, -10f));
            Assert.AreEqual(ActionObjet.Glisser, Vr.Interaction.Offre.Action);
            var sauts = 0;
            var avant = Vr.Pieds;
            for (var i = 0; i < 60; i++)
            {
                m_Banc.UneImage();
                var pas = Vector3.Distance(Vr.Pieds, avant);
                avant = Vr.Pieds;
                if (pas > 1f)
                    sauts++;
                else
                    Assert.Less(pas, 0.02f, "Soit immobile, soit déjà arrivé.");
            }
            Assert.AreEqual(1, sauts);
            Assert.Less(Vector3.Distance(Vr.Pieds, new Vector3(20f, 0f, -20f)), 0.5f);
        }

        [Test]
        public void EnVrLeClicDuJoystickMarque()
        {
            Marque? recue = null;
            m_Banc.Ami.MarquePosee += marque => recue = marque;
            m_Banc.Presser(m_Banc.Droite, v => m_Banc.Droite.Etat.ClicJoystick = v);
            m_Banc.Attendre(0.2f);
            Assert.AreEqual(GenreMarque.Lieu, recue.Value.Genre);
            Assert.AreEqual(MapDeTest.Mur, recue.Value.Position.z, 0.15f);
        }

        [Test]
        public void AucuneAllocationAvecToutesLesMachines([Values] bool vr)
        {
            if (vr)
                PrendreLaGrenade();
            else
            {
                EcranPlat(new Vector3(6f, 0f, -8.6f), 180f);
                Assert.AreEqual(ReponseServeur.PiecesManquantes, m_Banc.Joueur.Interaction.Offre.Reponse);
            }
            m_Banc.Attendre(0.5f);
            var mesure = Recorder.Get("GC.Alloc");
            mesure.FilterToCurrentThread();
            mesure.enabled = false;
            mesure.enabled = true;
            for (var i = 0; i < 50; i++)
            {
                m_Banc.Joueur.Avancer(m_Banc.Heure, BancVr.Image, true);
                m_Banc.Joueur.Montrer(m_Banc.Heure, BancVr.Image);
            }
            mesure.enabled = false;
            Assert.AreEqual(0, mesure.sampleBlockCount);
        }
    }
}
