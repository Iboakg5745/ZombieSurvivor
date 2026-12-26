using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Rounds, combat, points et achats, à travers les vrais messages.</summary>
    public sealed class TestsRegles
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Commencer(int joueurs = 1, int round = 1)
        {
            m_Partie = new PartieDeTest(joueurs);
            m_Partie.JusquAuRound(round);
            return m_Partie.Postes[0];
        }

        /// <summary>Attend un ennemi sous les yeux du joueur.</summary>
        EtatEnnemi AttendreEnnemi(PartieDeTest.Poste poste)
        {
            EtatEnnemi etat = default;
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(poste, out etat) >= 0, 60f);
            return etat;
        }

        [Test]
        public void ChaqueJoueurApparaitDeboutAvecLEquipementDeDepart()
        {
            m_Partie = new PartieDeTest(4);
            m_Partie.Avancer(0.2f);

            foreach (var poste in m_Partie.Postes)
            {
                Assert.AreEqual(SituationJoueur.Debout, poste.Fiche.Situation);
                Assert.AreEqual(500, poste.Fiche.Points);
                Assert.AreEqual(0, poste.Jeu.Arme(0).Arme);
                Assert.AreEqual(8, poste.Jeu.Arme(0).Chargees);
                Assert.IsTrue(poste.Jeu.Arme(1).EstVide);
                Assert.AreEqual(4, poste.Jeu.Joueurs.Count);
            }
            Assert.AreEqual(4, m_Partie.Postes.Select(p => p.Pose.Pieds).Distinct().Count(), "Chacun a son départ.");
        }

        [Test]
        public void LeSalonAttendQueLHoteLance()
        {
            m_Partie = new PartieDeTest(2, true);
            m_Partie.Avancer(20f);
            Assert.AreEqual(PhaseRound.Salon, m_Partie.Postes[1].Jeu.Round.Phase);
            Assert.AreEqual(SituationJoueur.Debout, m_Partie.Postes[1].Fiche.Situation, "On se promène en attendant.");

            m_Partie.Serveur.Lancer();
            m_Partie.JusquAuRound(1);
        }

        [Test]
        public void LePremierRoundAttendCeluiQuiChargeEncore()
        {
            m_Partie = new PartieDeTest(2);
            var lent = m_Partie.Postes[1];
            lent.Envoyes.Retard = 5d;
            m_Partie.Avancer(4f);
            Assert.AreEqual(0d, m_Partie.Serveur.Round.Echeance, "Le compte à rebours attend le second joueur.");

            m_Partie.Avancer(3f);
            Assert.AreEqual(1, m_Partie.Serveur.Round.Numero);
            Assert.AreEqual(SituationJoueur.Debout, lent.Fiche.Situation);
        }

        [Test]
        public void LancerDepuisLeSalonAttendAussiCeluiQuiChargeEncore()
        {
            m_Partie = new PartieDeTest(1, true);
            m_Partie.Avancer(30f); // longtemps dans le salon, puis un ami arrive au dernier moment
            var lent = m_Partie.Arriver("Lent");
            lent.Envoyes.Retard = 5d;
            m_Partie.Serveur.Lancer();
            m_Partie.Avancer(4f);
            Assert.AreEqual(0d, m_Partie.Serveur.Round.Echeance, "Le compte à rebours attend l'ami.");

            m_Partie.Avancer(3f);
            Assert.AreEqual(1, m_Partie.Serveur.Round.Numero);
            Assert.AreEqual(SituationJoueur.Debout, lent.Fiche.Situation);
        }

        [Test]
        public void AucunRoundNeCommenceSansPersonneSurLaMap()
        {
            m_Partie = new PartieDeTest(2);
            var (hote, invite) = (m_Partie.Postes[0], m_Partie.Postes[1]);
            hote.Envoyes.Retard = 40d; // l'hôte charge encore quand son ami, seul prêt, s'en va
            m_Partie.AvancerJusqua(() => m_Partie.Serveur.Round.Echeance > 0d, 35f);
            m_Partie.Partir(invite);
            m_Partie.Avancer(5f);
            Assert.AreEqual(0, m_Partie.Serveur.Round.Numero);

            m_Partie.Avancer(15f);
            Assert.AreEqual(1, m_Partie.Serveur.Round.Numero);
            Assert.AreEqual(SituationJoueur.Debout, hote.Fiche.Situation, "Il joue au lieu de regarder un round sans fin.");
        }

        [Test]
        public void LesFormulesDonnentLesValeursDeLaSpecification()
        {
            var r = ScriptableObject.CreateInstance<ReglagesPartie>();
            Assert.AreEqual(24, r.VivantsMaximum(1));
            Assert.AreEqual(30, r.VivantsMaximum(2));
            Assert.AreEqual(64, r.VivantsMaximum(8));
            Assert.AreEqual(12, r.Total(1, 1)); // 8 + 4 + 0,15
            Assert.AreEqual(63, r.Total(10, 1)); // 8 + 40 + 15
            Assert.AreEqual(284, r.Total(10, 8), 1); // × 4,5
            Assert.AreEqual(100f, r.VieEnnemi(1));
            Assert.AreEqual(700f, r.VieEnnemi(9));
            Assert.AreEqual(770f, r.VieEnnemi(10), 0.1f);
            Assert.AreEqual(r.viePlafond, r.VieEnnemi(5000), "Un round extrême ne dépasse pas le plafond.");
            Assert.AreEqual(ushort.MaxValue, r.Total(5000, 8));
            Assert.AreEqual(0f, r.PartCoureurs(1));
            Assert.Greater(r.PartCoureurs(8), r.PartCoureurs(4));
            UnityEngine.Object.DestroyImmediate(r);
        }

        [Test]
        public void TuerToutLeMondePasseAuRoundSuivant()
        {
            var poste = Commencer();
            m_Partie.Reglages.vie = 1000;
            Assert.AreEqual(12, poste.Jeu.Round.Total);
            Assert.AreEqual(12, poste.Jeu.Restants);

            m_Partie.FinirLeRound();
            Assert.AreEqual(0, m_Partie.Serveur.EnnemisVivants);
            Assert.AreEqual(12, poste.Fiche.Eliminations);
            Assert.AreEqual(12, poste.Morts.Count, "Chaque mort est annoncée une seule fois.");

            m_Partie.JusquAuRound(2);
            Assert.AreEqual(17, poste.Jeu.Round.Total); // 8 + 8 + 0,6
        }

        [Test]
        public void JamaisPlusDeVivantsQueLePlafond()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Reglages.vivantsPlafond = 5;
            m_Partie.Reglages.intervalle = 0.05f;
            m_Partie.Reglages.vie = 1000000;
            m_Partie.JusquAuRound(1);
            Assert.AreEqual(5, VivantsAuPlus());
        }

        [Test]
        public void LHoteChoisitUnPlafondPlusBasEtLeChangeEnCoursDePartie()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Reglages.intervalle = 0.05f;
            m_Partie.Reglages.vie = 1000000;
            m_Partie.Serveur.PlafondVivants = 3;
            m_Partie.JusquAuRound(1);
            Assert.AreEqual(3, VivantsAuPlus());
            Assert.AreEqual(12, m_Partie.Serveur.Round.Total, "Il en reste autant à tuer.");

            m_Partie.Serveur.PlafondVivants = 7;
            Assert.AreEqual(7, VivantsAuPlus());
        }

        /// <summary>Plus grand nombre d'ennemis vivants vu pendant dix secondes.</summary>
        int VivantsAuPlus()
        {
            var maximum = 0;
            for (var i = 0; i < 600; i++)
            {
                m_Partie.UneImage();
                maximum = Mathf.Max(maximum, m_Partie.Serveur.EnnemisVivants);
            }
            return maximum;
        }

        [Test]
        public void AucuneApparitionSousLesYeuxNiCollee()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Map.Rideau = false;
            m_Partie.JusquAuRound(1);
            m_Partie.Avancer(10f);
            Assert.AreEqual(0, m_Partie.Serveur.EnnemisVivants, "Tous les points sont visibles.");

            m_Partie.Map.Rideau = true;
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(1, m_Partie.Serveur.EnnemisVivants);

            m_Partie.Postes[0].Pose.Pieds = new Vector3(2f, 0f, 18f); // derrière le rideau, tout près des points
            m_Partie.Avancer(5f);
            Assert.AreEqual(1, m_Partie.Serveur.EnnemisVivants, "Personne n'apparaît collé au joueur.");
        }

        [Test]
        public void SansPointCacheUnEnnemiFinitParArriverDansLeDos()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Map.Rideau = false;
            m_Partie.JusquAuRound(1);
            m_Partie.Postes[0].Pose = PartieDeTest.Debout(Vector3.zero, 180f); // à 20 m des points, dos tourné
            m_Partie.Avancer(5f);
            Assert.AreEqual(0, m_Partie.Serveur.EnnemisVivants, "Il pourrait se retourner : on attend un meilleur point.");
            m_Partie.Avancer(2f);
            Assert.AreEqual(1, m_Partie.Serveur.EnnemisVivants, "Le round ne reste pas en panne.");
        }

        [Test]
        public void LesZonesFermeesNeServentPas()
        {
            m_Partie = new PartieDeTest();
            m_Partie.JusquAuRound(1);
            m_Partie.Avancer(12f);
            Assert.IsTrue(m_Partie.Map.Marcheurs.All(m => m.Position.x < 20f), "La zone du fond est fermée.");
        }

        [Test]
        public void UnTirConsommeUneCartoucheEtRapporteDesPoints()
        {
            var poste = Commencer();
            AttendreEnnemi(poste);
            Assert.IsTrue(poste.Jeu.Tirer(0, m_Partie.Viser(poste), m_Partie.Heure));
            Assert.AreEqual(7, poste.Jeu.Arme(0).Chargees, "L'effet est immédiat chez le tireur.");

            m_Partie.Avancer(0.3f);
            Assert.AreEqual(7, poste.Fiche.Armes[0].Chargees);
            Assert.AreEqual(508, poste.Fiche.Points);
            Assert.AreEqual(0, m_Partie.Serveur.TirsRefuses);
        }

        [Test]
        public void UneBalleEnPleineTeteRapportePlus()
        {
            var poste = Commencer();
            m_Partie.Pistolet.degats = 1000f;
            AttendreEnnemi(poste);
            poste.Jeu.Tirer(0, m_Partie.Viser(poste, ZoneCorps.Tete), m_Partie.Heure);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(500 + 50 + 40, poste.Fiche.Points);
            Assert.AreEqual(1, poste.Fiche.TirsTete);
            Assert.AreEqual(ZoneCorps.Tete, poste.Morts[0].Zone);
            Assert.AreEqual(11, poste.Jeu.Restants);
        }

        [Test]
        public void LeCouteauTueEtRespecteSaCadence()
        {
            var poste = Commencer();
            EtatEnnemi etat = default;
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(poste, out etat) >= 0
                && (etat.Position - poste.Pose.Pieds).magnitude < 1.8f, 60f);

            poste.Jeu.Poignarder(m_Partie.Viser(poste), m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(1, poste.Fiche.Eliminations);
            Assert.AreEqual(500 + 50 + 70, poste.Fiche.Points);

            // Un jeu modifié qui frappe sans attendre.
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(poste, out etat) >= 0
                && (etat.Position - poste.Pose.Pieds).magnitude < 1.8f, 60f);
            m_Partie.Reglages.degatsCouteau = 1f;
            var points = poste.Fiche.Points;
            for (var i = 0; i < 5; i++)
                poste.Jeu.Poignarder(m_Partie.Viser(poste), m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(points + 8, poste.Fiche.Points, "Un seul coup compte.");
        }

        /// <summary>Joueur collé au rideau, un ennemi arrêté juste de l'autre côté, à portée de main.</summary>
        PartieDeTest.Poste SeparerParLeRideau()
        {
            var poste = Commencer();
            poste.Pose.Pieds = new Vector3(0f, 0f, 4.6f);
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs.Any(m => m.Actif && m.Position.z < 5.6f), 60f);
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
            m_Partie.Avancer(2f);
            return poste;
        }

        [Test]
        public void UnEnnemiNeFrappePasATraversUnMur()
        {
            var poste = SeparerParLeRideau();
            Assert.AreEqual(100, poste.Fiche.Vie);
            m_Partie.Map.Rideau = false;
            m_Partie.Avancer(2f);
            Assert.Less(poste.Fiche.Vie, 100, "Sans le mur, le même ennemi frappe.");
        }

        [Test]
        public void LeCouteauNeTraversePasUnMur()
        {
            var poste = SeparerParLeRideau();
            m_Partie.Zombie.degats = 0f;
            m_Partie.Map.Rideau = false;
            var coup = m_Partie.Viser(poste);
            m_Partie.Map.Rideau = true;
            poste.Jeu.Poignarder(coup, m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(0, poste.Fiche.Eliminations);

            m_Partie.Map.Rideau = false;
            poste.Jeu.Poignarder(m_Partie.Viser(poste), m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(1, poste.Fiche.Eliminations, "Sans le mur, le même coup tue.");
        }

        [Test]
        public void LeServeurRefuseLesTirsImpossibles()
        {
            var poste = Commencer();
            AttendreEnnemi(poste);
            m_Partie.Pistolet.cadence = 60000f; // chez ce joueur seulement : le contrôle suit la vraie cadence
            var normal = m_Partie.Viser(poste);
            poste.Jeu.Tirer(0, normal, m_Partie.Heure);
            m_Partie.Pistolet.cadence = 600f;
            m_Partie.Avancer(0.1f);
            var points = poste.Fiche.Points;

            // Cadence dépassée.
            m_Partie.Pistolet.cadence = 60000f;
            poste.Jeu.Tirer(0, m_Partie.Viser(poste), m_Partie.Heure + 0.02d);
            m_Partie.Pistolet.cadence = 600f;
            m_Partie.UneImage();
            m_Partie.Pistolet.cadence = 60000f;
            poste.Jeu.Tirer(0, m_Partie.Viser(poste), m_Partie.Heure + 0.03d);
            m_Partie.Pistolet.cadence = 600f;
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(1, m_Partie.Serveur.TirsRefuses, "Deux tirs trop proches : le second est refusé.");
            Assert.AreEqual(points + 8, poste.Fiche.Points);
            Assert.AreEqual(poste.Fiche.Armes[0], poste.Jeu.Arme(0), "Après un refus, le joueur reprend l'état du serveur.");

            // Origine loin du joueur.
            m_Partie.Avancer(0.3f);
            var loin = m_Partie.Viser(poste);
            loin.Origine += Vector3.right * 10f;
            poste.Jeu.Tirer(0, loin, m_Partie.Heure);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(2, m_Partie.Serveur.TirsRefuses);

            // Balle qui passe à côté, mais qui prétend toucher.
            var aCote = m_Partie.Viser(poste);
            aCote.Direction = Quaternion.Euler(0f, 40f, 0f) * aCote.Direction;
            points = poste.Fiche.Points;
            poste.Jeu.Tirer(0, aCote, m_Partie.Heure);
            m_Partie.Avancer(0.3f);
            Assert.AreEqual(points, poste.Fiche.Points, "Le tir part, mais ne touche rien.");
        }

        [Test]
        public void UnMurArreteLesBalles()
        {
            var poste = Commencer();
            m_Partie.AvancerJusqua(() => m_Partie.Serveur.EnnemisVivants > 0);
            m_Partie.Avancer(1.5f); // l'ennemi est encore derrière le rideau
            m_Partie.Map.Rideau = false;
            var tir = m_Partie.Viser(poste);
            m_Partie.Map.Rideau = true;
            poste.Jeu.Tirer(0, tir, m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(500, poste.Fiche.Points);
        }

        [Test]
        public void UnFusilTraverseSansDepasserSaLimite()
        {
            var poste = Commencer();
            m_Partie.Reglages.intervalle = 0.05f;
            m_Partie.Fusil.penetration = 2;
            m_Partie.Zombie.vitesseMarche = Vector2.one * 3f;
            poste.Jeu.Moi.Points = 0;
            Acheter(poste, MapFactice.ArmeAuMur);
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(poste, out var e) >= 0
                && (e.Position - poste.Pose.Pieds).magnitude < 3f, 60f);

            // Annonce tous les ennemis affichés comme touchés par la même balle.
            var tir = m_Partie.Viser(poste);
            var premier = tir.Touches[0];
            for (var i = 0; i < 5; i++)
                tir.Ajouter(premier);
            var avant = poste.Fiche.Eliminations;
            poste.Jeu.Tirer(1, tir, m_Partie.Heure);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(avant + 1, poste.Fiche.Eliminations, "Le même ennemi ne meurt pas deux fois.");
        }

        void Acheter(PartieDeTest.Poste poste, int objet, int emplacement = 0)
        {
            var reponses = poste.Reponses.Count;
            poste.Jeu.Utiliser(objet, emplacement);
            m_Partie.AvancerJusqua(() => poste.Reponses.Count > reponses, 2f);
        }

        [Test]
        public void DeuxJoueursNePaientPasDeuxFoisLaMemePorte()
        {
            using var partie = new PartieDeTest();
            partie.Reglages.pointsDepart = 2000;
            partie.Nouvelle();
            partie.Postes.Clear();
            var a = partie.Arriver("A");
            var b = partie.Arriver("B");
            partie.Avancer(0.5f);

            a.Jeu.Utiliser(MapFactice.Porte, 0);
            b.Jeu.Utiliser(MapFactice.Porte, 0);
            partie.Avancer(0.2f);
            CollectionAssert.AreEquivalent(new[] { ReponseServeur.Accepte, ReponseServeur.DejaOuvert },
                a.Reponses.Concat(b.Reponses));
            Assert.AreEqual(4000 - 750, a.Fiche.Points + b.Fiche.Points);
            Assert.IsTrue(partie.Map.Ouverts.Contains(MapFactice.Porte));
            Assert.IsTrue((a.Jeu.Monde.Objets[MapFactice.Porte].Etat == EtatObjet.Fait) && (b.Jeu.Monde.Objets[MapFactice.Porte].Etat == EtatObjet.Fait));
        }

        [Test]
        public void UneDemandeRejoueeNAchetePasDeuxFois()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Avancer(0.2f);
            var poste = m_Partie.Postes[0];
            var message = new TamponEcriture().Octet((byte)VersServeur.Utiliser).Court(1).Octet(MapFactice.ArmeAuMur).Octet(0);
            for (var i = 0; i < 3; i++)
                m_Partie.Serveur.Recevoir(poste.Client, message.Octets, message.Longueur);
            m_Partie.Avancer(0.2f);
            Assert.AreEqual(100, poste.Fiche.Points);
            Assert.AreEqual(1, poste.Reponses.Count);
        }

        [Test]
        public void LesArmesMuralesVendentLArmePuisDesMunitions()
        {
            m_Partie = new PartieDeTest();
            m_Partie.Avancer(0.2f);
            var poste = m_Partie.Postes[0];
            var recue = EtatArme.Aucune;
            poste.Jeu.Reponse += (_, _, emplacement) => recue = emplacement >= 0 ? poste.Jeu.Arme(emplacement) : recue;
            Acheter(poste, MapFactice.ArmeAuMur);
            Assert.AreEqual(1, recue.Arme, "L'arme doit être là avant la réponse : le joueur la prend en main à ce moment.");
            Assert.AreEqual(100, poste.Fiche.Points);
            Assert.AreEqual(1, poste.Jeu.Arme(1).Arme, "L'arme va dans l'emplacement libre.");
            Assert.AreEqual(5, poste.Jeu.Arme(1).Chargees);

            Acheter(poste, MapFactice.ArmeAuMur);
            Assert.AreEqual(ReponseServeur.PointsInsuffisants, poste.Reponses.Last());

            m_Partie.Fusil.prixMunitions = 100;
            Acheter(poste, MapFactice.ArmeAuMur);
            Assert.AreEqual(ReponseServeur.Accepte, poste.Reponses.Last());
            Assert.AreEqual(40, poste.Jeu.Arme(1).Reserve);
            Assert.AreEqual(0, poste.Fiche.Points);

            Acheter(poste, MapFactice.ArmeAuMur);
            Assert.AreEqual(ReponseServeur.MunitionsPleines, poste.Reponses.Last());

            poste.Pose.Pieds = new Vector3(20f, 0f, 0f);
            m_Partie.Avancer(0.1f);
            Acheter(poste, MapFactice.ArmeAuMur);
            Assert.AreEqual(ReponseServeur.TropLoin, poste.Reponses.Last());

            Acheter(poste, 250);
            Assert.AreEqual(ReponseServeur.Impossible, poste.Reponses.Last());
        }

        [Test]
        public void LaViebaissePuisRemonteApresUnDelai()
        {
            var poste = Commencer();
            m_Partie.Zombie.vitesseMarche = Vector2.one * 4f;
            m_Partie.AvancerJusqua(() => poste.Fiche.Vie < 100, 60f);
            Assert.AreEqual(66, poste.Fiche.Vie);

            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
            poste.Pose.Pieds = new Vector3(-30f, 0f, 0f);
            m_Partie.Avancer(4f);
            Assert.AreEqual(66, poste.Fiche.Vie, "Pas de régénération avant le délai.");
            m_Partie.Avancer(3f);
            Assert.AreEqual(100, poste.Fiche.Vie);
        }

        [Test]
        public void UnEnnemiBloqueReapparaitAilleursSansChangerLeCompte()
        {
            var poste = Commencer();
            m_Partie.AvancerJusqua(() => m_Partie.Serveur.EnnemisVivants >= 3);
            var restants = poste.Jeu.Restants;
            var coinces = m_Partie.Map.Marcheurs.ToArray();
            m_Partie.Reglages.vivantsPlafond = 3;
            foreach (var marcheur in coinces)
                marcheur.Coince = true;

            var positions = coinces.Select(m => m.Position).ToArray();
            m_Partie.Avancer(m_Partie.Reglages.delaiBlocage + 3f);
            Assert.IsTrue(coinces.Zip(positions, (m, p) => m.Position != p || !m.Actif).Any(change => change),
                "Au moins un ennemi coincé a été replacé.");
            Assert.AreEqual(restants, poste.Jeu.Restants);
            Assert.AreEqual(restants, m_Partie.Serveur.Round.Restants);
        }

        [Test]
        public void UnMessageAbimeEstIgnore()
        {
            var poste = Commencer();
            var hasard = new System.Random(7);
            var octets = new byte[64];
            var lecture = new TamponLecture();
            for (var i = 0; i < 20000; i++)
            {
                hasard.NextBytes(octets);
                octets[0] = (byte)hasard.Next(1, 12); // jamais « Pret », rejoué sans effet de toute façon
                m_Partie.Serveur.Recevoir(poste.Client, octets, hasard.Next(octets.Length));
                try
                {
                    poste.Jeu.Recevoir(lecture.Lire(octets, hasard.Next(octets.Length)), m_Partie.Heure);
                }
                catch (System.IO.InvalidDataException)
                {
                    // Prévu : l'appelant l'ignore.
                }
            }
            m_Partie.Avancer(1f);
            Assert.AreNotEqual(PhaseRound.Salon, m_Partie.Serveur.Round.Phase);
        }
    }
}
