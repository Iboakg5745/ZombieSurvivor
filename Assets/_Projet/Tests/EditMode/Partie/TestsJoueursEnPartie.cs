using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>À terre, réanimation, mort, arrivées, départs, retours et nouvelle partie.</summary>
    public sealed class TestsJoueursEnPartie
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest Commencer(int joueurs)
        {
            m_Partie = new PartieDeTest(joueurs);
            m_Partie.Zombie.degats = 1000f;
            m_Partie.Zombie.vitesseMarche = Vector2.one * 5f;
            m_Partie.JusquAuRound(1);
            return m_Partie;
        }

        /// <summary>Met les autres hors d'atteinte et attend que ce joueur tombe.</summary>
        void FaireTomber(PartieDeTest.Poste poste)
        {
            foreach (var autre in m_Partie.Postes)
            {
                if (autre != poste)
                    autre.Pose.Pieds = new Vector3(-100f, 0f, 0f);
            }
            m_Partie.AvancerJusqua(() => poste.Fiche.Situation != SituationJoueur.Debout, 60f);
            GelerLesEnnemis(true);
        }

        void GelerLesEnnemis(bool gel)
        {
            m_Partie.Zombie.degats = gel ? 0f : 1000f;
            m_Partie.Reglages.vivantsPlafond = gel ? 1 : 64;
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = gel;
        }

        [Test]
        public void UnAllieReanimeEtGagneDesPoints()
        {
            Commencer(2);
            var (blesse, aide) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            FaireTomber(blesse);
            Assert.AreEqual(SituationJoueur.ATerre, blesse.Fiche.Situation);
            Assert.IsTrue(blesse.Jeu.Utilisable(0), "À terre, le pistolet reste utilisable.");

            aide.Pose.Pieds = blesse.Pose.Pieds + Vector3.right;
            m_Partie.Avancer(0.1f);
            aide.Jeu.Reanimer(0, true);
            m_Partie.Avancer(1f);
            Assert.AreEqual(1, blesse.Fiche.Reanimateur);
            var restant = blesse.Fiche.AgonieRestante(m_Partie.Heure);
            m_Partie.Avancer(1f);
            Assert.AreEqual(restant, blesse.Fiche.AgonieRestante(m_Partie.Heure), 1e-6, "Le temps restant est en pause.");

            // S'éloigner annule, sans faire perdre le temps restant.
            aide.Pose.Pieds += Vector3.right * 5f;
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(-1, blesse.Fiche.Reanimateur);
            Assert.AreEqual(restant, blesse.Fiche.AgonieRestante(m_Partie.Heure), 0.3);

            aide.Pose.Pieds = blesse.Pose.Pieds + Vector3.right;
            m_Partie.Avancer(0.1f);
            var points = aide.Fiche.Points;
            aide.Jeu.Reanimer(0, true);
            m_Partie.Avancer(m_Partie.Reglages.dureeReanimation + 0.2f);
            Assert.AreEqual(SituationJoueur.Debout, blesse.Fiche.Situation);
            Assert.AreEqual(60, blesse.Fiche.Vie);
            Assert.AreEqual(points + 100, aide.Fiche.Points);
            Assert.AreEqual(1, aide.Fiche.Reanimations);
        }

        [Test]
        public void SansPistoletOnEnRecoitUnATerre()
        {
            Commencer(2);
            var blesse = m_Partie.Postes[0];
            // Remplace le pistolet par le fusil, comme après un achat les deux emplacements pris.
            m_Partie.Armes.armeDepart = m_Partie.Fusil;
            m_Partie.Nouvelle();
            foreach (var poste in m_Partie.Postes)
                Assert.IsNull(m_Partie.Relier(poste));
            m_Partie.Avancer(0.2f);
            m_Partie.Armes.armeDepart = m_Partie.Pistolet;
            m_Partie.JusquAuRound(1);
            GelerLesEnnemis(false);
            FaireTomber(blesse);

            Assert.AreEqual(1, blesse.Jeu.Arme(0).Arme);
            Assert.IsFalse(blesse.Jeu.Utilisable(0), "Le fusil ne sert pas à terre.");
            Assert.AreEqual(0, blesse.Jeu.Arme(1).Arme, "Pistolet prêté.");
            Assert.IsTrue(blesse.Jeu.Utilisable(1));

            var aide = m_Partie.Postes[1];
            aide.Pose.Pieds = blesse.Pose.Pieds + Vector3.right;
            m_Partie.Avancer(0.1f);
            aide.Jeu.Reanimer(0, true);
            m_Partie.Avancer(m_Partie.Reglages.dureeReanimation + 0.2f);
            Assert.AreEqual(SituationJoueur.Debout, blesse.Fiche.Situation);
            Assert.IsTrue(blesse.Jeu.Arme(1).EstVide, "Le pistolet prêté repart.");
        }

        [Test]
        public void SansAideOnMeurtEtOnRevientAuRoundSuivant()
        {
            Commencer(2);
            var (vivant, mort) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            mort.Pose.Pieds = Vector3.zero;
            m_Partie.Avancer(0.1f);
            mort.Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(1, mort.Jeu.Arme(1).Arme);
            var points = mort.Fiche.Points;

            FaireTomber(mort);
            m_Partie.Avancer(m_Partie.Reglages.dureeAgonie + 0.5f);
            Assert.AreEqual(SituationJoueur.Mort, mort.Fiche.Situation);
            Assert.AreEqual(PhaseRound.EnCours, vivant.Jeu.Round.Phase, "La partie continue avec le dernier debout.");

            vivant.Pose.Pieds = Vector3.zero;
            m_Partie.Pistolet.degats = 1000f;
            GelerLesEnnemis(false);
            m_Partie.Zombie.degats = 0f;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(SituationJoueur.Debout, mort.Fiche.Situation);
            Assert.AreEqual(points, mort.Fiche.Points, "Les points restent.");
            Assert.AreEqual(0, mort.Jeu.Arme(0).Arme);
            Assert.IsTrue(mort.Jeu.Arme(1).EstVide, "Seul l'équipement de départ revient.");
        }

        [Test]
        public void SeulOnSeReleveUnNombreLimiteDeFois()
        {
            Commencer(1);
            m_Partie.Reglages.protectionReleve = 0f;
            var poste = m_Partie.Postes[0];
            for (var fois = 1; fois <= 2; fois++)
            {
                m_Partie.AvancerJusqua(() => poste.Fiche.Situation == SituationJoueur.ATerre, 60f);
                Assert.IsTrue(poste.Fiche.SeReleveSeul);
                Assert.AreEqual(2 - fois, poste.Fiche.ReanimationsSeul);
                m_Partie.AvancerJusqua(() => poste.Fiche.Situation == SituationJoueur.Debout, 10f);
            }
            m_Partie.AvancerJusqua(() => poste.Jeu.Round.Phase == PhaseRound.Termine, 60f);
            Assert.AreEqual(3, poste.Fiche.Chutes);
        }

        [Test]
        public void LaPartieFinitQuandPersonneNEstDebout()
        {
            Commencer(2);
            m_Partie.Avancer(0.5f);
            foreach (var poste in m_Partie.Postes)
                poste.Pose.Pieds = Vector3.zero;
            m_Partie.AvancerJusqua(() => m_Partie.Serveur.Round.Phase == PhaseRound.Termine, 60f);
            m_Partie.Avancer(0.2f);
            Assert.IsTrue(m_Partie.Postes.All(p => p.Jeu.Round.Phase == PhaseRound.Termine));
            var vivants = m_Partie.Serveur.EnnemisVivants;
            m_Partie.Avancer(5f);
            Assert.AreEqual(vivants, m_Partie.Serveur.EnnemisVivants, "Plus rien n'apparaît.");
        }

        [Test]
        public void UnJoueurPartiOuEnAttenteNeBloquePasLaFin()
        {
            Commencer(3);
            var (hote, parti, dernier) = (m_Partie.Postes[0], m_Partie.Postes[1], m_Partie.Postes[2]);
            FaireTomber(hote);
            m_Partie.Partir(parti);
            var enAttente = m_Partie.Arriver("Retardataire");
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(SituationJoueur.Attente, enAttente.Fiche.Situation);
            Assert.AreEqual(PhaseRound.EnCours, m_Partie.Serveur.Round.Phase);

            m_Partie.Partir(dernier);
            m_Partie.Avancer(0.3f);
            Assert.IsTrue(hote.Fiche.SeReleveSeul, "Resté seul, il se relève sans aide.");
            Assert.AreEqual(PhaseRound.EnCours, m_Partie.Serveur.Round.Phase);

            m_Partie.Reglages.reanimationsSeul = 0;
            m_Partie.Reglages.protectionReleve = 0f;
            GelerLesEnnemis(false);
            m_Partie.AvancerJusqua(() => m_Partie.Serveur.Round.Phase == PhaseRound.Termine, 120f);
            Assert.AreEqual(SituationJoueur.Attente, enAttente.Fiche.Situation);
        }

        [Test]
        public void UnNouveauEnCoursDeRoundRegardePuisJoue()
        {
            Commencer(1);
            m_Partie.Zombie.degats = 0f;
            m_Partie.Pistolet.degats = 1000f;
            var nouveau = m_Partie.Arriver("Nouveau");
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(SituationJoueur.Attente, nouveau.Fiche.Situation);
            Assert.AreEqual(1, nouveau.Jeu.Round.Numero);
            Assert.Greater(m_Partie.Postes[0].Jeu.Joueurs.Count, 1, "Les autres le voient dans la liste.");

            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(SituationJoueur.Debout, nouveau.Fiche.Situation);
            Assert.AreEqual(500, nouveau.Fiche.Points);
            Assert.AreEqual(8, nouveau.Jeu.Arme(0).Chargees);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RevenirRendToutLEtatAuRoundSuivant(bool aTerre)
        {
            Commencer(2);
            var (reste, part) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            m_Partie.Pistolet.degats = 1000f;
            part.Pose.Pieds = Vector3.zero;
            m_Partie.Avancer(0.1f);
            part.Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.Avancer(0.2f);
            part.Jeu.Tirer(0, new TirJoueur { Origine = part.Pose.Yeux, Direction = Vector3.back }, m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            if (aTerre)
                FaireTomber(part);
            else
                GelerLesEnnemis(true);
            var avant = part.Fiche;
            var armes = avant.Armes.ToArray();

            m_Partie.Partir(part);
            m_Partie.Avancer(3f);
            Assert.IsFalse(reste.Jeu.Joueurs[1].Connecte);
            var revenu = m_Partie.Revenir(part);
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(1, revenu.Jeu.Numero, "Même numéro qu'avant.");
            Assert.AreEqual(SituationJoueur.Attente, revenu.Fiche.Situation);

            reste.Pose.Pieds = Vector3.zero;
            GelerLesEnnemis(false);
            m_Partie.Zombie.degats = 0f;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(SituationJoueur.Debout, revenu.Fiche.Situation);
            Assert.AreEqual(avant.Points, revenu.Fiche.Points);
            Assert.AreEqual(avant.Chutes, revenu.Fiche.Chutes);
            CollectionAssert.AreEqual(armes, revenu.Fiche.Armes, "Armes et munitions identiques.");
        }

        [Test]
        public void PartirMortSuitLaRegleNormale()
        {
            Commencer(2);
            var (reste, part) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            m_Partie.Pistolet.degats = 1000f;
            part.Pose.Pieds = Vector3.zero;
            m_Partie.Avancer(0.1f);
            part.Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.Avancer(0.2f);
            FaireTomber(part);
            m_Partie.Avancer(m_Partie.Reglages.dureeAgonie + 0.5f);
            Assert.AreEqual(SituationJoueur.Mort, part.Fiche.Situation);

            m_Partie.Partir(part);
            var revenu = m_Partie.Revenir(part);
            reste.Pose.Pieds = Vector3.zero;
            GelerLesEnnemis(false);
            m_Partie.Zombie.degats = 0f;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(SituationJoueur.Debout, revenu.Fiche.Situation);
            Assert.AreEqual(100, revenu.Fiche.Points, "Les points restent.");
            Assert.IsTrue(revenu.Jeu.Arme(1).EstVide, "L'arme achetée est perdue.");
        }

        [Test]
        public void RevenirAvantLaFinDeLAncienneConnexionLaRemplace()
        {
            Commencer(2);
            var ancien = m_Partie.Postes[1];
            var revenu = m_Partie.Revenir(ancien);
            Assert.AreEqual("Le même joueur s'est reconnecté.", ancien.RaisonDepart);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(2, m_Partie.Serveur.Connectes);
            Assert.AreEqual(1, revenu.Jeu.Numero);

            // L'ancienne connexion expire enfin : elle ne doit pas faire sortir le joueur revenu.
            m_Partie.Serveur.Delier(ancien.Client);
            Assert.AreEqual(2, m_Partie.Serveur.Connectes);
        }

        /// <summary>Le jeu d'un ami plante et redémarre avant que l'hôte ait vu la coupure : son horloge repart de zéro.</summary>
        [Test]
        public void UnJoueurRevenuTresViteBougeEncoreChezLesAutres()
        {
            Commencer(2);
            m_Partie.Zombie.degats = 0f;
            m_Partie.Pistolet.degats = 1000f;
            var (reste, ancien) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            m_Partie.Avancer(1f);
            Assert.IsTrue(reste.Jeu.Pose(1, m_Partie.Heure, out _));

            var revenu = m_Partie.Revenir(ancien);
            revenu.Decalage = -80d;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(SituationJoueur.Debout, revenu.Fiche.Situation);

            revenu.Pose.Pieds += Vector3.left * 1.5f;
            m_Partie.Avancer(0.5f);
            Assert.IsTrue(reste.Jeu.Pose(1, m_Partie.Heure, out var vue), "Il est de nouveau visible.");
            Assert.Less((vue.Pieds - revenu.Pose.Pieds).magnitude, 0.05f, "Il n'est pas figé à son ancienne place.");
        }

        [Test]
        public void LesEntreesImpossiblesSontRefuseesAvecUneRaison()
        {
            Commencer(2);
            m_Partie.Reglages.joueursMaximum = 2;
            var pleine = Assert.Throws<InvalidOperationException>(() => m_Partie.Arriver("Trop"));
            StringAssert.Contains("pleine", pleine.Message);

            m_Partie.Reglages.joueursMaximum = 8;
            var demande = new DemandeConnexion { Version = "0.0.1/0", Joueur = Guid.NewGuid(), Pseudo = "Vieux" };
            StringAssert.Contains("Version différente", m_Partie.Serveur.Examiner(demande));

            var hote = m_Partie.Postes[0].Demande;
            StringAssert.Contains("-playerId", m_Partie.Serveur.Examiner(hote));
        }

        [Test]
        public void UneNouvellePartieRepartDeZeroPourTous()
        {
            Commencer(2);
            m_Partie.Pistolet.degats = 1000f;
            m_Partie.Zombie.degats = 0f;
            var ancienne = m_Partie.Serveur.Id;
            m_Partie.Postes[1].Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.FinirLeRound();
            var ancienJeu = m_Partie.Postes[1].Jeu;

            m_Partie.Nouvelle();
            foreach (var poste in m_Partie.Postes)
                Assert.IsNull(m_Partie.Relier(poste));
            m_Partie.Avancer(0.3f);

            Assert.AreNotEqual(ancienne, m_Partie.Serveur.Id);
            foreach (var poste in m_Partie.Postes)
            {
                Assert.AreEqual(m_Partie.Serveur.Id, poste.Jeu.Id);
                Assert.AreNotSame(ancienJeu, poste.Jeu);
                Assert.AreEqual(0, poste.Jeu.Round.Numero);
                foreach (var fiche in poste.Jeu.Joueurs)
                {
                    Assert.AreEqual(500, fiche.Points);
                    Assert.AreEqual(0, fiche.Eliminations);
                    Assert.AreEqual(2, fiche.ReanimationsSeul);
                    Assert.AreEqual(8, fiche.Armes[0].Chargees);
                    Assert.IsTrue(fiche.Armes[1].EstVide);
                    Assert.AreEqual(SituationJoueur.Debout, fiche.Situation);
                }
                Assert.IsFalse((poste.Jeu.Monde.Objets[MapFactice.Porte].Etat == EtatObjet.Fait));
            }
            Assert.AreEqual(0, m_Partie.Serveur.EnnemisVivants);
        }

        [Test]
        public void UnAncienJoueurDUneAutrePartieRepartDeZero()
        {
            Commencer(2);
            var part = m_Partie.Postes[1];
            part.Pose.Pieds = Vector3.zero;
            m_Partie.Avancer(0.1f);
            part.Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.Avancer(0.2f);
            m_Partie.Partir(part);

            m_Partie.Nouvelle();
            Assert.IsNull(m_Partie.Relier(m_Partie.Postes[0]));
            var revenu = m_Partie.Revenir(part);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(500, revenu.Fiche.Points);
            Assert.IsTrue(revenu.Jeu.Arme(1).EstVide);
        }
    }
}
