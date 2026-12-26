using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Le joueur VR, par de vrais mouvements de tête et de mains, dans une vraie partie. Ne dit rien du confort ni de
    /// la justesse des mesures dans un vrai casque.
    /// </summary>
    public sealed class TestsJoueurVr
    {
        static readonly Vector3 k_Devant = new(0.12f, 1.35f, 0.45f);

        BancVr m_Banc;

        JoueurVr Vr => m_Banc.Vr;
        MesuresVr Mesures => Vr.Mesures;
        EtatArme Arme(int emplacement = 0) => m_Banc.Client.Arme(emplacement);
        Transform Tenue => Vr.ArmeTenue.transform;

        [SetUp]
        public void Installer() => m_Banc = new BancVr();

        [TearDown]
        public void Ranger() => m_Banc.Dispose();

        // --- Repère et déplacement ---

        [Test]
        public void LePlacementMetLesPiedsAuBonEndroitOuQueSoitLeJoueurDansSaPiece()
        {
            m_Banc.Tete = new Vector3(1.2f, BancVr.Yeux, -0.8f);
            m_Banc.RotationTete = Quaternion.Euler(10f, 130f, 0f);
            m_Banc.Images(3);
            Vr.Placer(new Vector3(-4f, 0f, -5f), 90f);
            m_Banc.Images(5);

            Proche(new Vector3(-4f, 0f, -5f), AuSol(ReperesVr.Axe(Vr.Tete)), 0.02f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(90f, Vr.Tete.rotation.eulerAngles.y), 1f);
            Assert.AreEqual(BancVr.Yeux, Vr.Tete.position.y, 0.08f);
            Proche(m_Banc.Origine.Camera.transform.position, Vr.Tete.position, 0.001f);
        }

        [Test]
        public void TournerAuJoystickPivoteAutourDeLaTete()
        {
            m_Banc.Tete = new Vector3(0.9f, BancVr.Yeux, 0.5f);
            m_Banc.Images(60);
            var avant = Vr.Tete;
            m_Banc.Droite.Etat.Joystick = Vector2.right;
            m_Banc.Images(30);
            Proche(avant.position, Vr.Tete.position, 0.01f);
            Assert.AreEqual(m_Banc.Options.angleCran, Mathf.DeltaAngle(avant.rotation.eulerAngles.y, Vr.Tete.rotation.eulerAngles.y), 0.5f,
                "Un seul cran tant que le joystick n'est pas revenu au centre.");

            m_Banc.Droite.Etat.Joystick = Vector2.zero;
            m_Banc.UneImage();
            m_Banc.Options.rotationParCrans = false;
            avant = Vr.Tete;
            m_Banc.Droite.Etat.Joystick = Vector2.left;
            m_Banc.Attendre(0.5f);
            Assert.AreEqual(-m_Banc.Options.vitesseRotation * 0.5f, Mathf.DeltaAngle(avant.rotation.eulerAngles.y, Vr.Tete.rotation.eulerAngles.y), 3f);
        }

        [Test]
        public void LeJoystickAvanceVersLeRegardOuVersLaMainEtLeMurArrete()
        {
            m_Banc.Gauche.Etat.Joystick = Vector2.up;
            m_Banc.Attendre(0.5f);
            Assert.Greater(Vr.Pieds.z, 0.8f);
            Assert.Greater(Vr.Vignette, 0.1f, "La vignette accompagne le déplacement.");
            m_Banc.Attendre(2f);
            Assert.AreEqual(MapDeTest.Mur - m_Banc.Contenu.joueur.rayon, Vr.Pieds.z, 0.06f, "Le mur arrête le corps.");
            Proche(Vr.Pieds, AuSol(ReperesVr.Axe(Vr.Tete)), 0.03f);
            Assert.AreEqual(0f, Vr.Noir, 0.01f);

            m_Banc.Options.directionMain = true;
            m_Banc.Gauche.Rotation = Quaternion.Euler(0f, 180f, 0f);
            m_Banc.Attendre(0.5f);
            Assert.Less(Vr.Pieds.z, 2.2f);
        }

        [Test]
        public void MarcherVraimentDansUnMurAssombritSansPousserLaVue()
        {
            Vr.Placer(new Vector3(0f, 0f, 2.2f), 0f);
            m_Banc.Images(30);
            var origine = m_Banc.Origine.transform.position;
            for (var i = 0; i < 90; i++)
            {
                m_Banc.Tete += Vector3.forward * 0.015f;
                m_Banc.UneImage();
            }
            var attendu = m_Banc.Origine.transform.position;
            Assert.AreEqual(origine.x, attendu.x, 0.001f);
            Assert.AreEqual(origine.z, attendu.z, 0.001f, "La vue ne doit pas être repoussée par le mur.");
            Assert.Less(Vr.Pieds.z, MapDeTest.Mur, "Le corps reste du bon côté.");
            Assert.AreEqual(1f, Vr.Noir, 0.01f, "De l'autre côté du mur, on ne voit rien.");

            m_Banc.Gauche.Etat.Joystick = Vector2.down;
            m_Banc.UneImage();
            m_Banc.Gauche.Etat.Joystick = Vector2.zero;
            m_Banc.Attendre(0.6f);
            Proche(Vr.Pieds, AuSol(ReperesVr.Axe(Vr.Tete)), 0.05f);
            Assert.AreEqual(0f, Vr.Noir, 0.01f, "Le joystick ramène la vue sur le corps.");
        }

        [Test]
        public void SauterSAccroupirEtJouerAssis()
        {
            m_Banc.Presser(m_Banc.Gauche, b => m_Banc.Gauche.Etat.Secondaire = b);
            m_Banc.Attendre(0.2f);
            Assert.Greater(Vr.Pieds.y, 0.4f);
            Assert.IsTrue(m_Banc.Pose.A(Posture.EnLAir));
            m_Banc.Attendre(1f);
            Assert.AreEqual(0f, Vr.Pieds.y, 0.06f);

            m_Banc.Presser(m_Banc.Gauche, b => m_Banc.Gauche.Etat.Principal = b);
            m_Banc.Attendre(0.8f);
            Assert.AreEqual(m_Banc.Contenu.joueur.yeuxAccroupi, Vr.Tete.position.y - Vr.Pieds.y, 0.08f);
            Assert.IsTrue(m_Banc.Pose.A(Posture.Accroupi));
            m_Banc.Presser(m_Banc.Gauche, b => m_Banc.Gauche.Etat.Principal = b);

            m_Banc.Options.assis = true;
            m_Banc.Tete = new Vector3(0f, 1.15f, 0f);
            m_Banc.Attendre(0.8f);
            m_Banc.Origine.Recalibrer(m_Banc.Options, m_Banc.Contenu.joueur.yeux);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(m_Banc.Contenu.joueur.yeux, Vr.Tete.position.y - Vr.Pieds.y, 0.06f);
            Assert.IsFalse(m_Banc.Pose.A(Posture.Accroupi));
        }

        [Test]
        public void UnZombieBloqueSansJamaisPousserUnJoueurImmobile()
        {
            m_Banc.Zombie.degats = 0f;
            m_Banc.Amener(new Vector3(0f, 0f, 0.4f));
            var origine = m_Banc.Origine.transform.position;
            m_Banc.Attendre(0.5f);
            Assert.Less(Vector3.Distance(origine, m_Banc.Origine.transform.position), 0.001f);

            m_Banc.Map.Marcheurs[0].Position = new Vector3(0f, 0f, 1.5f);
            m_Banc.Gauche.Etat.Joystick = Vector2.up;
            m_Banc.Attendre(1f);
            Assert.Less(Vr.Pieds.z, 1.2f, "On ne traverse pas un zombie.");
        }

        // --- Armes ---

        [Test]
        public void LePistoletSePrendALaHancheEtSeRangeEnLeLachant()
        {
            PrendrePistolet();
            Proche(Vr.ArmeTenue.prise.position, Vr.Paume(false).position, 0.02f);
            Assert.AreEqual(ObjetTenu.Arme0, m_Banc.Pose.TenuDroite);
            Assert.Less(Vector3.Angle(Tenue.forward, Vector3.forward), 3f, "Main droite, canon droit devant.");

            m_Banc.Serrer(m_Banc.Droite, false);
            Assert.IsNull(Vr.ArmeTenue);
            Assert.AreEqual(ObjetTenu.Rien, m_Banc.Pose.TenuDroite);
            Assert.AreEqual(-1, Vr.Emplacement);
        }

        [Test]
        public void ServiParAppuiLArmeResteEnMainJusquAuSuivant()
        {
            m_Banc.Options.serrerEnMaintenant = false;
            PrendrePistolet();
            m_Banc.Serrer(m_Banc.Droite, false);
            m_Banc.Attendre(0.5f);
            Assert.AreEqual(0, Vr.Emplacement);
            m_Banc.Serrer(m_Banc.Droite);
            Assert.AreEqual(-1, Vr.Emplacement);
        }

        [Test]
        public void GaucherToutSInverse()
        {
            m_Banc.Options.gaucher = true;
            m_Banc.UneImage();
            var hanche = Mesures.hanche;
            hanche.x = -hanche.x;
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(hanche));
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(true));
            Assert.IsTrue(m_Banc.Pose.A(Posture.Gaucher));
            Assert.AreEqual(ObjetTenu.Arme0, m_Banc.Pose.TenuGauche);
            var repere = Vr.Poignet;
            Assert.Greater(Vector3.Dot(repere.forward, Vector3.right), 0.9f, "La montre passe au poignet droit.");
            Assert.Greater(Vector3.Dot(repere.up, Vector3.down), 0.9f, "Bras devant soi, paume vers le sol, elle se lit à l'endroit.");

            m_Banc.Droite.Etat.Joystick = Vector2.up;
            m_Banc.Attendre(0.4f);
            Assert.Greater(Vr.Pieds.z, 0.5f);
        }

        [Test]
        public void ADeuxMainsLeFusilSAligneSurLesMains()
        {
            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            m_Banc.Saisir(m_Banc.Gauche, Vr.ArmeTenue.priseAvant.position);
            Assert.AreEqual(PriseVr.Avant, Vr.Tient(true));
            Assert.AreEqual(ObjetTenu.AvantMain, m_Banc.Pose.TenuGauche);

            m_Banc.Aller(m_Banc.Gauche, k_Devant + new Vector3(-0.15f, 0.1f, 0.35f));
            m_Banc.Attendre(0.4f);
            var voulue = Vr.Paume(true).position - Vr.Paume(false).position;
            var dessinee = Vr.ArmeTenue.priseAvant.position - Vr.ArmeTenue.prise.position;
            Assert.Less(Vector3.Angle(voulue, dessinee), 1f);
            Proche(Vr.ArmeTenue.prise.position, Vr.Paume(false).position, 0.01f);

            // La main d'arme lâche la poignée : le fusil reste dans l'autre, sans sauter.
            var avant = Tenue.position;
            m_Banc.Serrer(m_Banc.Droite, false);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(1, Vr.Emplacement);
            Proche(avant, Tenue.position, 0.02f);
            m_Banc.Serrer(m_Banc.Gauche, false);
            Assert.AreEqual(-1, Vr.Emplacement);
        }

        [Test]
        public void LeReculBougeLArmeEtJamaisLaVue()
        {
            PrendrePistolet();
            var vue = m_Banc.Origine.transform.position;
            m_Banc.Gachette(m_Banc.Droite);
            m_Banc.Images(4);
            Assert.AreEqual(6, Arme().Magasin);
            Assert.Greater(Tenue.forward.y, 0.01f);
            Proche(vue, m_Banc.Origine.transform.position, 0.0001f);
            m_Banc.Attendre(1f);
            Assert.Less(Mathf.Abs(Tenue.forward.y), 0.01f, "L'arme revient.");
        }

        [Test]
        public void LOptionSecoussesAZeroSupprimeLeRecul()
        {
            m_Banc.Options.forceSecousses = 0f;
            PrendrePistolet();
            m_Banc.Gachette(m_Banc.Droite);
            m_Banc.Images(4);
            Assert.AreEqual(6, Arme().Magasin);
            Assert.Less(Mathf.Abs(Tenue.forward.y), 0.001f);
        }

        [Test]
        public void UneBalleToucheCeQueViseLeCanonMaisPasATraversUnMur()
        {
            m_Banc.Zombie.degats = 0f;
            PrendrePistolet();
            m_Banc.Amener(new Vector3(0.12f, 0f, 2f));
            var touches = 0;
            Vr.Actions.Touche += _ => touches++;
            m_Banc.Gachette(m_Banc.Droite);
            Assert.AreEqual(1, touches);

            // Le canon passe à travers le mur, le zombie est derrière.
            m_Banc.Map.Marcheurs[0].Position = new Vector3(0.12f, 0f, 5f);
            m_Banc.Attendre(0.4f);
            Vr.Placer(new Vector3(0f, 0f, 2.6f), 0f);
            m_Banc.Attendre(0.4f);
            Assert.Greater(Vr.ArmeTenue.bouche.position.z, MapDeTest.Mur + 0.2f);
            m_Banc.Gachette(m_Banc.Droite);
            Assert.AreEqual(1, touches);
        }

        // --- Rechargement ---

        [Test]
        public void PistoletRechargeALaMain()
        {
            PrendrePistolet();
            for (var i = 0; i < 8; i++)
            {
                m_Banc.Gachette(m_Banc.Droite);
                m_Banc.Attendre(0.3f);
            }
            Assert.IsTrue(Arme().CulasseOuverte, "Vide, la glissière reste en arrière.");

            m_Banc.Presser(m_Banc.Droite, b => m_Banc.Droite.Etat.Principal = b);
            Assert.IsFalse(Arme().ChargeurEnPlace);
            MettreUnChargeur();
            Assert.AreEqual(7, Arme().Magasin);

            m_Banc.Presser(m_Banc.Droite, b => m_Banc.Droite.Etat.Secondaire = b);
            Assert.IsTrue(Mecanique.PeutTirer(Arme()), Arme().ToString());
            var reserve = Arme().Reserve;
            m_Banc.Attendre(0.5f);
            Assert.AreEqual(m_Banc.Client.Moi.Armes[0], Arme(), "Le serveur est d'accord.");
            Assert.AreEqual(28, reserve);
        }

        [Test]
        public void LaGlissiereSeTireALaMain([Values] bool relacheeParLaMain)
        {
            PrendrePistolet();
            m_Banc.Presser(m_Banc.Droite, b => m_Banc.Droite.Etat.Principal = b);
            m_Banc.Gachette(m_Banc.Droite); // la cartouche de la chambre part, sans chargeur
            MettreUnChargeur();
            Assert.AreEqual(Chambre.Vide, Arme().Chambre);

            var culasse = Vr.ArmeTenue.priseCulasse.position + Vector3.up * 0.04f;
            m_Banc.Saisir(m_Banc.Gauche, culasse);
            Assert.AreEqual(PriseVr.Culasse, Vr.Tient(true));
            m_Banc.Aller(m_Banc.Gauche, culasse + Vector3.back * 0.06f);
            Assert.IsTrue(Arme().CulasseOuverte);
            Assert.Greater(Vr.ArmeTenue.Ouverture, 0.95f);
            if (relacheeParLaMain)
                m_Banc.Serrer(m_Banc.Gauche, false);
            else
                m_Banc.Aller(m_Banc.Gauche, culasse);
            Assert.IsTrue(Mecanique.PeutTirer(Arme()), Arme().ToString());
        }

        [Test]
        public void LeVerrouSeManoeuvreApresChaqueTir([Values] bool parLaMainDArme)
        {
            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            m_Banc.Saisir(m_Banc.Gauche, Vr.ArmeTenue.priseAvant.position);
            m_Banc.Gachette(m_Banc.Droite);
            Assert.AreEqual(Chambre.Douille, Arme(1).Chambre);
            m_Banc.Attendre(0.5f);
            m_Banc.Gachette(m_Banc.Droite);
            Assert.AreEqual(Chambre.Douille, Arme(1).Chambre, "Sans verrou manœuvré, rien ne part.");

            var main = parLaMainDArme ? m_Banc.Droite : m_Banc.Gauche;
            Verrou(main, true);
            Assert.IsTrue(Arme(1).CulasseOuverte);
            Verrou(main, false);
            Assert.IsTrue(Mecanique.PeutTirer(Arme(1)), Arme(1).ToString());
            Assert.AreEqual(3, Arme(1).Magasin);

            if (parLaMainDArme)
            {
                m_Banc.Saisir(m_Banc.Droite, Vr.ArmeTenue.prise.position, Quaternion.identity);
                Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false), "La main reprend la poignée.");
                m_Banc.Attendre(0.3f);
                m_Banc.Gachette(m_Banc.Droite);
                Assert.AreEqual(Chambre.Douille, Arme(1).Chambre);
            }
        }

        [Test]
        public void LeFusilSeGarnitParLameChargeur()
        {
            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            for (var i = 0; i < 5; i++)
            {
                m_Banc.Attendre(0.3f);
                m_Banc.Gachette(m_Banc.Droite);
                Verrou(m_Banc.Gauche, true);
                if (i < 4)
                    Verrou(m_Banc.Gauche, false);
            }
            Assert.AreEqual(0, Arme(1).Magasin);
            Assert.IsTrue(Arme(1).CulasseOuverte);

            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(PocheGauche()));
            Assert.AreEqual(PriseVr.Munitions, Vr.Tient(true));
            Assert.AreEqual(ObjetTenu.Munitions, m_Banc.Pose.TenuGauche);
            var chargeur = Vr.ArmeTenue.chargeur.position;
            var paume = Tenue.rotation * Quaternion.Euler(0f, 0f, -65f);
            m_Banc.Aller(m_Banc.Gauche, chargeur + Tenue.up * 0.13f, paume);
            Assert.AreEqual(0, Arme(1).Magasin, "Posée, pas encore poussée.");
            m_Banc.Aller(m_Banc.Gauche, chargeur + Tenue.up * 0.04f, paume);
            Assert.AreEqual(5, Arme(1).Magasin);
            Assert.AreEqual(30, Arme(1).Reserve);

            Verrou(m_Banc.Gauche, false);
            Assert.IsTrue(Mecanique.PeutTirer(Arme(1)), Arme(1).ToString());
            m_Banc.Attendre(0.5f);
            Assert.AreEqual(m_Banc.Client.Moi.Armes[1], Arme(1));
        }

        [Test]
        public void ToutLacherAuMilieuDUnRechargementNeBloqueRien()
        {
            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            m_Banc.Gachette(m_Banc.Droite);
            Verrou(m_Banc.Gauche, true);
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(PocheGauche()));
            m_Banc.Serrer(m_Banc.Droite, false);
            Assert.AreEqual(-1, Vr.Emplacement);
            Assert.AreEqual(PriseVr.Rien, Vr.Tient(true));

            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            Assert.IsTrue(Arme(1).CulasseOuverte);
            Verrou(m_Banc.Gauche, false);
            Assert.IsTrue(Mecanique.PeutTirer(Arme(1)), Arme(1).ToString());
        }

        // --- Couteau ---

        [Test]
        public void UnCoupFrancBlesseMaisPasDesSecousses()
        {
            m_Banc.Zombie.degats = 0f;
            m_Banc.Contenu.reglages.vieBase = 100000f;
            var touches = 0;
            Vr.Actions.Touche += _ => touches++;
            var couteau = Mesures.couteau;
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(couteau));
            Assert.AreEqual(PriseVr.Couteau, Vr.Tient(true));
            m_Banc.Amener(new Vector3(0f, 0f, 0.8f));

            var lame = Quaternion.Euler(50f, 0f, 0f); // le poignet couché : la lame pointe vers l'avant
            var pres = new Vector3(-0.1f, 1.15f, 0.45f);
            m_Banc.Aller(m_Banc.Gauche, pres, lame, 1f);
            for (var i = 0; i < 90; i++) // la lame dans le zombie, secouée de 6 cm, 7 fois par seconde
            {
                m_Banc.Gauche.Paume = m_Banc.DansLaPiece(pres + Vector3.right * (0.06f * Mathf.Sin(i * BancVr.Image * Mathf.PI * 14f)));
                m_Banc.UneImage();
            }
            Assert.AreEqual(0, touches, "Secouer la main ne donne rien.");

            Frapper();
            Assert.AreEqual(1, touches);
            m_Banc.Attendre(1f);
            Assert.AreEqual(1, touches, "Une lame immobile dans le zombie ne coupe plus.");
            Frapper();
            Assert.AreEqual(2, touches);
            Frapper();
            Assert.AreEqual(2, touches, "Trop tôt : la cadence est limitée.");

            void Frapper()
            {
                m_Banc.Aller(m_Banc.Gauche, new Vector3(-0.5f, 1.3f, 0.35f), lame, 0.2f);
                m_Banc.Aller(m_Banc.Gauche, new Vector3(0.3f, 1.15f, 0.45f), Quaternion.Euler(0f, 30f, 0f) * lame, 0.2f);
            }
        }

        // --- Map et alliés ---

        [Test]
        public void LArmeMuraleSeDecrocheEtArriveDansLaMain()
        {
            Vr.Placer(new Vector3(-1.5f, 0f, 0f), -90f);
            m_Banc.Attendre(0.3f);
            m_Banc.Aller(m_Banc.Droite, MapDeTest.PlaceArme + Vector3.right * 0.1f, Quaternion.Euler(0f, -90f, 0f));
            Assert.AreEqual(ActionObjet.AcheterArme, Vr.Interaction.Offre.Action);
            Assert.AreEqual(-1, Vr.Emplacement, "Rien sans serrer.");
            m_Banc.Serrer(m_Banc.Droite);
            m_Banc.Attendre(0.2f);
            Assert.AreEqual(1, Vr.Emplacement);
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false));
            Assert.AreEqual(4600, m_Banc.Client.Moi.Points);
        }

        [Test]
        public void LaPorteSOuvreMainTendue()
        {
            Vr.Placer(new Vector3(1.6f, 0f, 0f), 90f);
            m_Banc.Attendre(0.3f);
            m_Banc.Serrer(m_Banc.Gauche);
            m_Banc.Attendre(0.2f);
            Assert.IsFalse((m_Banc.Client.Monde.Objets[MapDeTest.Porte].Etat == EtatObjet.Fait), "Main le long du corps.");
            m_Banc.Saisir(m_Banc.Gauche, new Vector3(2.1f, 1.3f, 0f));
            m_Banc.Attendre(0.2f);
            Assert.IsTrue((m_Banc.Client.Monde.Objets[MapDeTest.Porte].Etat == EtatObjet.Fait));
        }

        [Test]
        public void ReanimerDemandeDeGarderLaMainSerree()
        {
            m_Banc.Dispose();
            m_Banc = new BancVr(2);
            m_Banc.Zombie.degats = 1000f;
            m_Banc.PiedsAmi = new Vector3(0f, 0f, 1.2f);
            Vr.Placer(new Vector3(0f, 0f, -20f), 0f);
            m_Banc.Amener(m_Banc.PiedsAmi + Vector3.forward * 0.6f);
            m_Banc.Jusqua(() => m_Banc.Client.Joueurs[1].Situation == SituationJoueur.ATerre, "ami à terre");
            foreach (var marcheur in m_Banc.Map.Marcheurs)
                marcheur.Position = new Vector3(0f, 0f, 60f);
            m_Banc.Attendre(1.5f);
            Vr.Placer(new Vector3(0f, 0f, 0.3f), 0f);
            m_Banc.Attendre(0.3f);

            m_Banc.Tete = new Vector3(0f, 1f, 0f);
            m_Banc.Aller(m_Banc.Droite, new Vector3(0f, 0.5f, 0.9f));
            Assert.AreEqual(TypeInteraction.Reanimer, Vr.Interaction.Type);
            m_Banc.Serrer(m_Banc.Droite);
            m_Banc.Attendre(1f);
            Assert.AreEqual(0, m_Banc.Client.Joueurs[1].Reanimateur);
            m_Banc.Serrer(m_Banc.Droite, false);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(-1, m_Banc.Client.Joueurs[1].Reanimateur, "Lâcher interrompt.");
            m_Banc.Serrer(m_Banc.Droite);
            m_Banc.Attendre(m_Banc.Contenu.reglages.dureeReanimation + 0.5f);
            Assert.AreEqual(SituationJoueur.Debout, m_Banc.Client.Joueurs[1].Situation);
        }

        [Test]
        public void TomberEnReanimantNEmpechePasDeRecommencer()
        {
            m_Banc.Dispose();
            m_Banc = new BancVr(3);
            m_Banc.Zombie.degats = 1000f;
            m_Banc.PiedsAmi = new Vector3(0f, 0f, 1.2f);
            Vr.Placer(new Vector3(0f, 0f, -20f), 0f);
            m_Banc.Amener(m_Banc.PiedsAmi + Vector3.forward * 0.6f);
            m_Banc.Jusqua(() => m_Banc.Client.Joueurs[1].Situation == SituationJoueur.ATerre, "ami à terre");
            EloignerLesZombies();
            Vr.Placer(new Vector3(0f, 0f, 0.3f), 0f);
            m_Banc.Attendre(0.3f);
            m_Banc.Tete = new Vector3(0f, 1f, 0f);
            m_Banc.Saisir(m_Banc.Droite, new Vector3(0f, 0.5f, 0.9f));
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(0, m_Banc.Client.Joueurs[1].Reanimateur);

            // Frappé en pleine réanimation.
            m_Banc.Amener(new Vector3(0f, 0f, -0.5f));
            m_Banc.Jusqua(() => m_Banc.Client.Moi.Situation == SituationJoueur.ATerre, "chute");
            m_Banc.Attendre(0.2f);
            Assert.AreNotEqual(PriseVr.Allie, Vr.Tient(false));
            Assert.AreEqual(-1, m_Banc.Client.Joueurs[1].Reanimateur, "À terre, on ne réanime plus.");

            // Le troisième le relève : il peut s'occuper de nouveau de son ami.
            EloignerLesZombies();
            m_Banc.PiedsAutre = Vr.Pieds + Vector3.left;
            m_Banc.Attendre(0.2f);
            m_Banc.Autre.Reanimer(0, true);
            m_Banc.Jusqua(() => m_Banc.Client.Moi.Situation == SituationJoueur.Debout, "relevé", m_Banc.Contenu.reglages.dureeReanimation + 1f);
            m_Banc.Saisir(m_Banc.Droite, new Vector3(0f, 0.5f, 0.9f));
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(PriseVr.Allie, Vr.Tient(false));
            Assert.AreEqual(0, m_Banc.Client.Joueurs[1].Reanimateur);
        }

        /// <summary>Hors de portée, mais pas assez loin pour que le serveur les fasse réapparaître ailleurs.</summary>
        void EloignerLesZombies()
        {
            foreach (var marcheur in m_Banc.Map.Marcheurs)
                marcheur.Position = new Vector3(0f, 0f, 45f);
        }

        [Test]
        public void TomberAvecUnFusilDonneLePistolet()
        {
            m_Banc.Contenu.reglages.reanimationsSeul = 2;
            PrendreFusil();
            m_Banc.Zombie.degats = 1000f;
            m_Banc.Amener(new Vector3(0f, 0f, 0.8f));
            m_Banc.Jusqua(() => m_Banc.Client.Moi.Situation == SituationJoueur.ATerre, "chute");
            m_Banc.Images(2);
            Assert.AreEqual(0, Vr.Emplacement);
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false));
            Assert.AreEqual(BancVr.Yeux, Vr.Tete.position.y - Vr.Pieds.y, 0.06f, "La caméra reste à la hauteur de la tête.");
        }

        // --- États ---

        [Test]
        public void MenuOuvertOuPauseLesMainsSuiventSansRienFaire([Values] bool pause)
        {
            PrendrePistolet();
            m_Banc.Actif = false;
            m_Banc.Pause = pause;
            m_Banc.Gauche.Etat.Joystick = Vector2.up;
            m_Banc.Tete += Vector3.right * 0.2f;
            m_Banc.Aller(m_Banc.Droite, k_Devant + new Vector3(0.2f, 0.1f, 0f));
            m_Banc.Gachette(m_Banc.Droite);
            Assert.AreEqual(7, Arme().Magasin);
            Assert.AreEqual(0f, Vr.Pieds.z, 0.05f);
            Proche(Vr.Paume(false).position, Vr.ArmeTenue.prise.position, 0.02f);
            Assert.AreEqual(0.2f, Vr.Tete.position.x, 0.01f);
            Assert.AreEqual(0.2f, Vr.Pieds.x, 0.05f);
        }

        [Test]
        public void UneManettePerdueNeSautePasEtGardeLArme()
        {
            PrendrePistolet();
            var place = m_Banc.Pose.MainDroite;
            m_Banc.Droite.Etat.Suivie = m_Banc.Droite.Etat.Active = false;
            m_Banc.Droite.Etat.Poignee = 0f;
            m_Banc.Droite.Paume = Vector3.zero;
            m_Banc.Attendre(0.2f);
            Proche(place, m_Banc.Pose.MainDroite, 0.02f);

            var precedente = m_Banc.Pose.MainDroite;
            var saut = 0f;
            for (var i = 0; i < 200; i++)
            {
                if (i == 120)
                {
                    m_Banc.Droite.Paume = m_Banc.DansLaPiece(k_Devant);
                    m_Banc.Droite.Etat = new EtatManette { Suivie = true, Active = true, Poignee = 1f };
                }
                m_Banc.UneImage();
                saut = Mathf.Max(saut, Vector3.Distance(precedente, m_Banc.Pose.MainDroite));
                precedente = m_Banc.Pose.MainDroite;
            }
            Assert.Less(saut, 0.09f, "Aucun saut, ni à la perte ni au retour.");
            Assert.AreEqual(0, Vr.Emplacement);
            Proche(k_Devant, Vr.Paume(false).position, 0.01f);
        }

        [Test]
        public void PasserSurEcranPlatPuisRevenirGardeLaPositionEtLesArmes()
        {
            PrendrePistolet();
            m_Banc.Gachette(m_Banc.Droite);
            m_Banc.Gauche.Etat.Joystick = Vector2.up;
            m_Banc.Attendre(0.4f);
            m_Banc.Gauche.Etat.Joystick = Vector2.zero;
            m_Banc.Attendre(0.4f);
            var pieds = Vr.Pieds;
            var arme = Arme();

            m_Banc.Entrer(false, pieds, Vr.Lacet);
            m_Banc.Attendre(0.3f);
            Assert.AreEqual(0, m_Banc.Joueur.Emplacement);
            Proche(pieds, m_Banc.Joueur.Pieds, 0.05f);

            m_Banc.Tete = new Vector3(2f, BancVr.Yeux, 1f);
            m_Banc.Entrer(true, m_Banc.Joueur.Pieds, m_Banc.Joueur.Lacet);
            m_Banc.Attendre(0.3f);
            Proche(pieds, Vr.Pieds, 0.06f);
            Assert.AreEqual(arme, Arme());
        }

        [Test]
        public void AucuneAllocationParImage()
        {
            PrendreFusil();
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            m_Banc.Saisir(m_Banc.Gauche, Vr.ArmeTenue.priseAvant.position);
            m_Banc.Attendre(0.5f);
            Vr.Avancer(m_Banc.Heure, BancVr.Image, true);
            var mesure = Recorder.Get("GC.Alloc");
            mesure.FilterToCurrentThread();
            mesure.enabled = false;
            mesure.enabled = true;
            var temoin = new object();
            mesure.enabled = false;
            Assert.Greater(mesure.sampleBlockCount, 0, $"La mesure ne marche pas : {temoin}.");
            mesure.enabled = true;
            for (var i = 0; i < 50; i++)
            {
                Vr.Avancer(m_Banc.Heure, BancVr.Image, true);
                Vr.Montrer(m_Banc.Heure, BancVr.Image);
            }
            mesure.enabled = false;
            Assert.AreEqual(0, mesure.sampleBlockCount);
        }

        // --- Gestes ---

        void PrendrePistolet()
        {
            m_Banc.Saisir(m_Banc.Droite, m_Banc.SurSoi(Mesures.hanche));
            Assert.AreEqual(PriseVr.Poignee, Vr.Tient(false));
            Assert.AreEqual(0, Vr.Emplacement);
            m_Banc.Aller(m_Banc.Droite, k_Devant, Quaternion.identity);
            m_Banc.Attendre(0.3f);
        }

        /// <summary>Achète le fusil s'il le faut, puis le prend dans le dos.</summary>
        void PrendreFusil()
        {
            if (Arme(1).EstVide)
            {
                Vr.Placer(new Vector3(-1f, 0f, 0f), 0f);
                m_Banc.UneImage();
                m_Banc.Client.Utiliser(MapDeTest.ArmeAuMur, 0);
                m_Banc.Attendre(0.1f);
                m_Banc.Serrer(m_Banc.Droite, false);
                m_Banc.Attendre(1.5f);
                Vr.Placer(Vector3.zero, 0f);
                m_Banc.Attendre(0.3f);
            }
            Assert.AreEqual(-1, Vr.Emplacement);
            m_Banc.Saisir(m_Banc.Droite, m_Banc.SurSoi(Mesures.dos));
            Assert.AreEqual(1, Vr.Emplacement);
        }

        Vector3 PocheGauche()
        {
            var poche = Mesures.poche;
            poche.x = -poche.x;
            return poche;
        }

        void MettreUnChargeur()
        {
            m_Banc.Saisir(m_Banc.Gauche, m_Banc.SurSoi(PocheGauche()));
            Assert.AreEqual(PriseVr.Munitions, Vr.Tient(true));
            var modele = Vr.ArmeTenue;
            var sortie = modele.transform.rotation * modele.sortieChargeur;
            var paume = modele.transform.rotation * Quaternion.Euler(0f, 0f, 90f);
            m_Banc.Aller(m_Banc.Gauche, modele.chargeur.position + sortie * 0.13f, paume);
            m_Banc.Aller(m_Banc.Gauche, modele.chargeur.position + sortie * 0.045f, paume);
            Assert.IsTrue(Arme().ChargeurEnPlace);
            m_Banc.Serrer(m_Banc.Gauche, false);
        }

        /// <summary>Relève et tire le verrou, ou le repousse et le rabat, comme une vraie main.</summary>
        void Verrou(BancVr.Manette main, bool ouvrir)
        {
            m_Banc.Saisir(main, Vr.ArmeTenue.priseCulasse.position);
            var gauche = main == m_Banc.Gauche;
            Assert.AreEqual(PriseVr.Culasse, Vr.Tient(gauche));
            var arme = Tenue;
            var bas = new Vector3(0.0486f, 0.0094f, 0.0945f);
            var haut = new Vector3(0.0376f, 0.0956f, 0.0945f);
            var arriere = haut + Vector3.back * 0.108f;
            if (ouvrir)
            {
                Mener(haut);
                Mener(arriere);
            }
            else
            {
                Mener(haut);
                Mener(bas);
            }
            m_Banc.Serrer(main, false);

            void Mener(Vector3 local) => m_Banc.Aller(main, arme.TransformPoint(local), null, 0.15f);
        }

        static Vector3 AuSol(Vector3 point) => new(point.x, 0f, point.z);

        static void Proche(Vector3 attendu, Vector3 obtenu, float ecart) =>
            Assert.Less(Vector3.Distance(attendu, obtenu), ecart, $"Attendu {attendu:F3}, obtenu {obtenu:F3}.");
    }
}
