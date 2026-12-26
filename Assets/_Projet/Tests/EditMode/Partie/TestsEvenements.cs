using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Bonus, défis, brouillard, bombardement et repères.</summary>
    public sealed class TestsEvenements
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Premier => m_Partie.Postes[0];
        PartieDeTest.Poste Second => m_Partie.Postes[1];
        ReglagesPartie Regles => m_Partie.Reglages;

        /// <summary>Partie où l'objet 0 est un levier qui donne ce bonus à l'équipe, autant de fois que l'on veut.</summary>
        PartieDeTest AvecBonus(GenreBonus bonus, int joueurs = 2, System.Action<PartieDeTest> regler = null, params ObjetMap[] autres)
        {
            var levier = new ObjetMap { id = "levier", type = ObjetMap.Levier };
            return m_Partie = PartieDeTest.Avec(autres.Prepend(levier).ToArray(), joueurs, p =>
            {
                p.Map.Definition.regles = new[]
                {
                    new RegleMap
                    {
                        id = "bonus", repeter = true,
                        quand = new EvenementMap { type = EvenementMap.Objet, cible = "levier", nombre = 1 },
                        alors = new[]
                        {
                            new ActionMap { type = ActionMap.Bonus, cible = bonus.ToString().ToLowerInvariant() },
                            new ActionMap { type = ActionMap.Etat, cible = "levier", nombre = 0 }
                        }
                    }
                };
                regler?.Invoke(p);
            });
        }

        void Donner() => Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));

        void Tirer(ZoneCorps zone = ZoneCorps.Torse)
        {
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(Premier, out _) >= 0);
            Premier.Jeu.Tirer(0, m_Partie.Viser(Premier, zone), m_Partie.Heure);
            m_Partie.Avancer(0.3f);
        }

        [Test]
        public void LeRavitaillementRemplitTout()
        {
            AvecBonus(GenreBonus.Ravitaillement);
            Second.Pose.Pieds = Vector3.back * 50f;
            // Vide l'arme puis la recharge : la réserve baisse.
            var pleine = Premier.Jeu.Arme(0).Reserve;
            for (var i = 0; i < 200 && Premier.Jeu.Arme(0).Reserve == pleine; i++)
            {
                if (Premier.Jeu.PeutTirer(0, m_Partie.Heure))
                    Premier.Jeu.Tirer(0, new TirJoueur { Origine = Premier.Pose.Yeux, Direction = Vector3.back }, m_Partie.Heure);
                else if (!Mecanique.PeutTirer(Premier.Jeu.Arme(0)) && Mecanique.ProchainGeste(Premier.Jeu.Arme(0), m_Partie.Pistolet) is { } geste)
                    Premier.Jeu.Faire(0, geste);
                m_Partie.UneImage();
            }
            m_Partie.Avancer(0.1f);
            Assert.Less(Premier.Jeu.Arme(0).Reserve, pleine);
            Donner();
            foreach (var poste in m_Partie.Postes)
            {
                Assert.AreEqual(m_Partie.Pistolet.ReserveAuNiveau(0), poste.Jeu.Arme(0).Reserve, "Pour toute l'équipe, même loin.");
                Assert.AreEqual(4, poste.Fiche.Grenades);
            }
        }

        [Test]
        public void LaColereTueEnUneBalle()
        {
            AvecBonus(GenreBonus.Colere, 1, p => { p.Pistolet.degats = 1f; p.Reglages.viePlafond = p.Reglages.vieBase = 5000f; });
            Tirer();
            Assert.IsEmpty(Premier.Morts);
            Donner();
            Tirer();
            Assert.AreEqual(1, Premier.Morts.Count);
            Donner();
            Assert.That(Premier.Jeu.Monde.FinBonus[(int)GenreBonus.Colere] - m_Partie.Heure, Is.InRange(37d, 40d), "Deux bonus s'ajoutent.");
            m_Partie.Avancer(40f);
            Assert.IsFalse(Premier.Jeu.Monde.Actif(GenreBonus.Colere, m_Partie.Heure));
            Tirer();
            Assert.AreEqual(1, Premier.Morts.Count);
        }

        [Test]
        public void LaDoubleSoldeDoubleLesPointsGagnes()
        {
            AvecBonus(GenreBonus.DoubleSolde, 1, p => p.Pistolet.degats = 1f);
            var points = Premier.Fiche.Points;
            Tirer();
            Assert.AreEqual(points + 8, Premier.Fiche.Points);
            Donner();
            Tirer();
            Assert.AreEqual(points + 8 + 16, Premier.Fiche.Points);
        }

        [Test]
        public void LaSalveTueToutLeMondeEtRecompenseLEquipe()
        {
            AvecBonus(GenreBonus.Salve);
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs.Count(m => m.Actif) >= 4);
            m_Partie.Avancer(0.5f);
            var restants = Premier.Jeu.Restants;
            var vivants = m_Partie.Map.Marcheurs.Count(m => m.Actif);
            Donner();
            Assert.AreEqual(vivants, Second.Morts.Count);
            Assert.AreEqual(restants - vivants, Premier.Jeu.Restants, "Ils comptent dans le round.");
            Assert.AreEqual(50300, Premier.Fiche.Points);
            Assert.AreEqual(50300, Second.Fiche.Points);
            Assert.AreEqual(0, Premier.Fiche.Eliminations);
        }

        [Test]
        public void LesPlanchesReviennentPartout()
        {
            AvecBonus(GenreBonus.Planches, 1, p => p.Reglages.vivantsBase = 1,
                new ObjetMap { id = "nord", type = ObjetMap.Barricade, z = 20f, rotation = 180f },
                new ObjetMap { id = "est", type = ObjetMap.Barricade, x = 8f, z = 20f, rotation = 180f });
            m_Partie.AvancerJusqua(() => Premier.Jeu.Monde.Objets.Skip(1).Any(o => o.Etat < 3));
            Donner();
            Assert.GreaterOrEqual(Premier.Jeu.Monde.Objets.Skip(1).Min(o => o.Etat), 4);
        }

        [Test]
        public void LaTrousseReleveEtSoigne()
        {
            AvecBonus(GenreBonus.Trousse, 2, p => p.Zombie.degats = 0f);
            Premier.Pose.Pieds = new Vector3(0f, 0f, 1f);
            var loin = Second.Pose.Pieds;
            Premier.Pose.Pieds = Vector3.back * 60f;
            m_Partie.Zombie.degats = 1000f;
            m_Partie.AvancerJusqua(() => Second.Fiche.Situation == SituationJoueur.ATerre, 60f);
            m_Partie.Zombie.degats = 0f;
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
            Premier.Pose.Pieds = loin;
            m_Partie.Avancer(0.1f);
            Donner();
            Assert.AreEqual(SituationJoueur.Debout, Second.Fiche.Situation);
            Assert.AreEqual(100, Second.Fiche.Vie);
        }

        [Test]
        public void UnBonusTombeSeRamasseEnMarchantEtDisparait()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Reglages.chanceBonus = 1f;
                p.Reglages.bonusParRound = 2;
                p.Reglages.vivantsBase = 6;
            });
            var ramasses = new List<ChoseAuSol>();
            var perdus = new List<ChoseAuSol>();
            Premier.Jeu.ChoseRetiree += (chose, joueur) => (joueur == 0 ? ramasses : perdus).Add(chose);
            for (var i = 0; i < 3; i++)
                Tirer();
            Assert.AreEqual(2, Premier.Jeu.AuSol.Count, "Pas plus de deux par round.");
            Assert.IsTrue(Premier.Jeu.AuSol.All(c => c.Genre == GenreAuSol.Bonus));

            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
            Premier.Pose.Pieds = Vector3.back * 60f;
            m_Partie.Avancer(1f);
            Assert.IsEmpty(ramasses);
            var premier = Premier.Jeu.AuSol[0];
            Premier.Pose.Pieds = premier.Position;
            m_Partie.Avancer(0.2f);
            Assert.IsTrue(ramasses.Any(c => c.Numero == premier.Numero), "Marcher dessus suffit.");

            Premier.Pose.Pieds = Vector3.zero;
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = false;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            Premier.Pose.Pieds = Vector3.zero;
            Assert.IsEmpty(perdus);
            Tirer();
            Premier.Pose.Pieds = Vector3.back * 60f;
            var restants = Premier.Jeu.AuSol.Count;
            Assert.Greater(restants, 0);
            m_Partie.Avancer(Regles.dureeBonusAuSol + 0.5f);
            Assert.AreEqual(restants, perdus.Count);
            Assert.IsEmpty(Premier.Jeu.AuSol);
        }

        [Test]
        public void ChaqueDefiFinitPareilPourTous()
        {
            // Un tir dans la tête au pistolet réussit tous les défis, sauf celui du couteau.
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Pistolet.reserveDepart = p.Pistolet.reserveMaximale = 5000;
                p.Reglages.premierRoundDefi = 1;
                p.Reglages.chanceDefi = 1f;
                p.Reglages.totalBase = 12f;
                p.Reglages.totalParRound = p.Reglages.totalCarre = 0f;
                p.Reglages.intervalle = 0.1f;
                p.Zombie.vitesseMarche = Vector2.one * 5f;
            });
            var vus = new HashSet<GenreDefi>();
            for (var round = 1; round <= 25 && vus.Count < 5; round++)
            {
                m_Partie.JusquAuRound(round);
                m_Partie.UneImage();
                var defi = Premier.Jeu.Monde.Defi;
                Assert.AreNotEqual(GenreDefi.Aucun, defi.Genre);
                Assert.LessOrEqual(defi.Objectif, 12, "Jamais plus que le round n'a d'ennemis.");
                vus.Add(defi.Genre);
                Premier.Annonces.Clear();
                var points = Premier.Fiche.Points;
                m_Partie.FinirLeRound();
                m_Partie.UneImage();
                var reussi = defi.Genre != GenreDefi.Couteau;
                var annonce = Premier.Annonces.Single();
                Assert.AreEqual(reussi ? GenreAnnonce.DefiReussi : GenreAnnonce.DefiManque, annonce.Genre, defi.Genre.ToString());
                Assert.AreEqual(points + 12 * 90 + (reussi ? 500 : 0), Premier.Fiche.Points, defi.Genre.ToString());
                Assert.AreEqual(GenreDefi.Aucun, Premier.Jeu.Monde.Defi.Genre);
            }
            Assert.AreEqual(5, vus.Count, string.Join(", ", vus));
        }

        [Test]
        public void TomberFaitPerdreLeDefiSansChute()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Reglages.premierRoundDefi = 1;
                p.Reglages.chanceDefi = 1f;
                p.Reglages.totalBase = 1f;
                p.Reglages.totalParRound = p.Reglages.totalCarre = 0f;
                p.Zombie.vitesseMarche = Vector2.one * 5f;
            });
            for (var round = 1; Premier.Jeu.Monde.Defi.Genre != GenreDefi.SansChute; round++)
            {
                m_Partie.FinirLeRound();
                m_Partie.JusquAuRound(round + 1);
                m_Partie.UneImage();
            }
            Premier.Annonces.Clear();
            m_Partie.Zombie.degats = 1000f;
            m_Partie.AvancerJusqua(() => Premier.Fiche.Situation == SituationJoueur.ATerre);
            Assert.AreEqual(GenreAnnonce.DefiManque, Premier.Annonces.Single().Genre);
        }

        [Test]
        public void LeBrouillardEtLesObusViennentAvecLesRounds()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p => { p.Reglages.premierRoundEvenement = 1; p.Reglages.chanceBrouillard = 1f; });
            Assert.AreEqual(GenreAnnonce.Brouillard, Premier.Annonces.Single().Genre);
            Assert.That(Premier.Jeu.Monde.FinBrouillard - m_Partie.Heure, Is.InRange(74d, 75d));

            m_Partie.Dispose();
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p =>
            {
                p.Reglages.premierRoundEvenement = 1;
                p.Reglages.chanceBombardement = 1f;
                p.Reglages.obusBombardement = 6;
                p.Reglages.degatsObusJoueur = 0f;
                p.Reglages.vivantsBase = 0;
            });
            m_Partie.Avancer(15f);
            Assert.AreEqual(6, Premier.Lances.Count);
            Assert.IsTrue(Premier.Finis.All(f => f.Projectile.Genre == GenreProjectile.Obus && f.Explosion != null));
            foreach (var obus in Premier.Lances)
            {
                Assert.AreEqual(Regles.dureeChuteObus, obus.Fin - obus.Debut, 0.01, "Le temps de s'écarter.");
                Assert.That(Vector3.Distance(obus.Depart, Vector3.zero), Is.InRange(2.9f, 12.1f), "Près d'un joueur, jamais sur lui.");
            }
            Assert.AreEqual(100, Premier.Fiche.Vie);
        }

        [Test]
        public void UnRepereEstVuDeTousSansPouvoirInonder()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 2);
            var recus = new List<Marque>();
            Second.Jeu.MarquePosee += recus.Add;
            for (var i = 0; i < 10; i++)
                Premier.Jeu.Marquer(GenreMarque.Danger, new Vector3(i, 0f, 2f));
            m_Partie.Avancer(0.1f);
            var marque = recus.Single();
            Assert.AreEqual((0, GenreMarque.Danger), ((int)marque.Joueur, marque.Genre));
            Assert.Less(Vector3.Distance(marque.Position, new Vector3(0f, 0f, 2f)), 0.05f);
            m_Partie.Avancer(0.3f);
            Second.Jeu.Marquer(GenreMarque.Lieu, Vector3.zero);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(1, recus[1].Joueur);
        }
    }
}
