using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Mêmes règles avec un ami loin : retard, messages en désordre et perdus.</summary>
    public sealed class TestsMauvaisReseau
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        static void Eloigner(PartieDeTest.Poste poste, double retard, double gigue = 0d, double perte = 0d)
        {
            foreach (var file in new[] { poste.Recus, poste.Envoyes })
            {
                file.Retard = retard;
                file.Gigue = gigue;
                file.Perte = perte;
            }
        }

        [Test]
        public void LaFileGardeLOrdreDesMessagesFiables()
        {
            var file = new FileMessages { Retard = 0.05d, Gigue = 0.1d, Perte = 0.5d };
            for (byte i = 0; i < 200; i++)
                file.Deposer(0, new[] { i }, 1, i % 2 == 0, i * 0.01d);

            var attendu = 0;
            var legers = 0;
            while (file.Retirer(100d, out _, out var octets, out _))
            {
                if (octets[0] % 2 != 0)
                {
                    legers++;
                    continue;
                }
                Assert.AreEqual(attendu, octets[0]);
                attendu += 2;
            }
            Assert.AreEqual(200, attendu, "Aucun message fiable perdu.");
            Assert.That(legers, Is.InRange(25, 75), "Environ la moitié des autres est perdue.");
        }

        [TestCase(0.05)]
        [TestCase(0.1)]
        public void UnAmiEloigneToucheCeQuIlVoit(double retard)
        {
            m_Partie = new PartieDeTest(2);
            m_Partie.Zombie.vitesseMarche = Vector2.one * 4f; // rapide : un simple test sur la position actuelle échouerait
            m_Partie.Reglages.toleranceTir = 0.25f;
            m_Partie.Zombie.degats = 0f;
            m_Partie.Zombie.vie = 1000f; // aucun ne meurt : une balle dans un cadavre ne rapporterait rien
            m_Partie.ViseeMinimale = 2f; // seulement ceux qui courent encore
            var ami = m_Partie.Postes[1];
            Eloigner(ami, retard, 0.01d, 0.02d);
            m_Partie.JusquAuRound(1);

            var tirs = 0;
            for (var i = 0; i < 60 * 25; i++)
            {
                m_Partie.UneImage();
                if (m_Partie.EnnemiVisible(ami, out _) < 0 || !ami.Jeu.PeutTirer(0, m_Partie.Heure))
                    continue;
                ami.Jeu.Tirer(0, m_Partie.Viser(ami), m_Partie.Heure);
                tirs++;
                m_Partie.Avancer(0.15f);
                if (ami.Jeu.Arme(0).Chargees > 0)
                    continue;
                while (Mecanique.ProchainGeste(ami.Jeu.Arme(0), m_Partie.Pistolet) is { } geste)
                    ami.Jeu.Faire(0, geste);
            }
            m_Partie.Avancer(1f);

            Assert.Greater(tirs, 8);
            Assert.AreEqual(0, m_Partie.Serveur.TirsRefuses);
            Assert.AreEqual(500 + tirs * 8, ami.Fiche.Points, $"{tirs} tirs : chaque balle doit compter.");
        }

        [Test]
        public void LesMunitionsRestentIdentiquesDesDeuxCotes()
        {
            m_Partie = new PartieDeTest(2);
            var ami = m_Partie.Postes[1];
            m_Partie.Avancer(0.2f);
            Eloigner(ami, 0.12d, 0.05d, 0.2d);
            var hasard = new System.Random(3);
            var tir = new TirJoueur { Direction = Vector3.back };
            for (var i = 0; i < 2000; i++)
            {
                m_Partie.UneImage();
                tir.Origine = ami.Pose.Yeux;
                tir.Nombre = 0;
                if (hasard.Next(8) == 0)
                    ami.Jeu.Faire(0, (ActionArme)hasard.Next(1, 6));
                else if (ami.Jeu.PeutTirer(0, m_Partie.Heure))
                    ami.Jeu.Tirer(0, tir, m_Partie.Heure);
                else if (Mecanique.ProchainGeste(ami.Jeu.Arme(0), m_Partie.Pistolet) is { } geste)
                    ami.Jeu.Faire(0, geste);
            }
            var predit = ami.Jeu.Arme(0);
            m_Partie.Avancer(1f);
            Assert.AreEqual(predit, ami.Fiche.Armes[0], "Le serveur arrive au même état que le joueur.");
            Assert.AreEqual(predit, ami.Jeu.Arme(0));
            Assert.AreEqual(0, m_Partie.Serveur.TirsRefuses);
        }

        [Test]
        public void UnRoundEntierSeJoueAvecDesPertes()
        {
            m_Partie = new PartieDeTest(0);
            m_Partie.Zombie.degats = 0f;
            // Avec ce retard, beaucoup de balles partent sur un ennemi déjà mort.
            m_Partie.Pistolet.reserveDepart = m_Partie.Pistolet.reserveMaximale = 500;
            m_Partie.Arriver("Hôte");
            m_Partie.Arriver("Ami");
            foreach (var poste in m_Partie.Postes)
                Eloigner(poste, 0.08d, 0.04d, 0.1d);
            m_Partie.JusquAuRound(1);
            m_Partie.FinirLeRound();
            m_Partie.Avancer(1f);
            var (a, b) = (m_Partie.Postes[0].Jeu, m_Partie.Postes[1].Jeu);
            Assert.AreEqual(a.Round.Numero, b.Round.Numero);
            Assert.AreEqual(a.Joueurs[0].Points, b.Joueurs[0].Points);
            Assert.AreEqual(m_Partie.Postes[0].Morts.Count, m_Partie.Postes[1].Morts.Count);
        }

        [Test]
        public void LesAutresJoueursBougentSansAccoups()
        {
            m_Partie = new PartieDeTest(2);
            var (a, b) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            m_Partie.Avancer(0.3f);
            Eloigner(a, 0.05d, 0.02d, 0.03d);
            Eloigner(b, 0.05d, 0.02d, 0.03d);
            m_Partie.Avancer(1f);

            var precedente = Vector3.zero;
            var plusGrand = 0f;
            for (var i = 0; i < 600; i++)
            {
                b.Pose.Pieds += Vector3.left * (5f * PartieDeTest.Image);
                m_Partie.UneImage();
                Assert.IsTrue(a.Jeu.Pose(1, m_Partie.Heure, out var vue));
                if (i > 60)
                    plusGrand = Mathf.Max(plusGrand, (vue.Pieds - precedente).magnitude);
                precedente = vue.Pieds;
            }
            Assert.Less(plusGrand, 5f * PartieDeTest.Image * 3f, "Pas de saut de plus de trois images.");
            Assert.Less((precedente - b.Pose.Pieds).magnitude, 5f * 0.3f, "L'affichage suit avec moins de 0,3 s de retard.");
        }

        [Test]
        public void UneTeleportationNeTraversePasLaMap()
        {
            m_Partie = new PartieDeTest(2);
            m_Partie.Avancer(0.5f);
            var (a, b) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            b.Pose.Pieds = new Vector3(50f, 0f, 0f);
            for (var i = 0; i < 40; i++)
            {
                m_Partie.UneImage();
                if (a.Jeu.Pose(1, m_Partie.Heure, out var vue))
                    Assert.IsTrue(vue.Pieds.x < 2f || vue.Pieds.x > 49f, $"Vu en route à x = {vue.Pieds.x}");
            }
        }

        [Test]
        public void LesFormatsDeMessageSontSymetriques()
        {
            var ecriture = new TamponEcriture();
            var lecture = new TamponLecture();
            var pose = PartieDeTest.Debout(new Vector3(12.5f, 1.25f, -7f), 200f);
            pose.Posture = Posture.EnVr | Posture.Gaucher;
            pose.TenuDroite = ObjetTenu.Arme1;
            pose.DoigtsDroite = new Vector2(1f, 0.4f);
            pose.Ecrire(ecriture);
            Assert.AreEqual(53, ecriture.Longueur);
            var relue = PoseJoueur.Lire(lecture.Lire(ecriture.Octets, ecriture.Longueur));
            Assert.AreEqual(0, lecture.Restant);
            Assert.Less((relue.Pieds - pose.Pieds).magnitude, 0.01f);
            Assert.Less((relue.MainDroite - pose.MainDroite).magnitude, 0.001f);
            Assert.Less(Quaternion.Angle(relue.RotationTete, pose.RotationTete), 0.3f);
            Assert.AreEqual(pose.Posture, relue.Posture);
            Assert.AreEqual(pose.TenuDroite, relue.TenuDroite);
            Assert.AreEqual(0.4f, relue.DoigtsDroite.y, 0.01f);

            var fiche = new FicheJoueur
            {
                Numero = 6, Pseudo = "Zoé", Connecte = true, Situation = SituationJoueur.ATerre, SeReleveSeul = true,
                Vie = 12, VieMaximale = 150, Points = 123456, Reanimateur = 3, FinATerre = 12.5, FinReanimation = 99.25,
                EmplacementsOuverts = 3, DernierGeste = 65000, Eliminations = 7
            };
            fiche.Armes[1] = new EtatArme { Arme = 1, Magasin = 4, Reserve = 300, Chambre = Chambre.Douille, CulasseOuverte = true };
            fiche.Ecrire(ecriture.Vider());
            var lue = new FicheJoueur();
            lue.Lire(lecture.Lire(ecriture.Octets, ecriture.Longueur));
            Assert.AreEqual(0, lecture.Restant);
            var copie = new FicheJoueur();
            copie.Copier(lue);
            foreach (var champ in typeof(FicheJoueur).GetFields())
            {
                if (champ.IsLiteral)
                    continue;
                Assert.AreEqual(champ.GetValue(fiche), champ.GetValue(lue), champ.Name);
                Assert.AreEqual(champ.GetValue(fiche), champ.GetValue(copie), champ.Name + " (copie)");
            }
        }
    }
}
