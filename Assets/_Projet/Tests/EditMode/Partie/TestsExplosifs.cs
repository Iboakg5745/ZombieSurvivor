using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Grenades, leurres, mines, mortier et piège.</summary>
    public sealed class TestsExplosifs
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Premier => m_Partie.Postes[0];
        PartieDeTest.Poste Second => m_Partie.Postes[1];
        ReglagesPartie Regles => m_Partie.Reglages;

        static ObjetMap Etabli(string fabrique) => new() { id = "etabli-" + fabrique, type = ObjetMap.Etabli, fabrique = fabrique };

        static void SansEnnemi(PartieDeTest partie) => partie.Reglages.vivantsBase = partie.Reglages.vivantsParJoueur = 0;

        /// <summary>Tous les ennemis arrivent du même point, en (0, 20).</summary>
        static void UnSeulChemin(PartieDeTest partie) =>
            partie.Map.Definition.apparitions = partie.Map.Definition.apparitions.Take(1).ToArray();

        bool Lancer(PartieDeTest.Poste poste, GenreProjectile genre, Vector3 elan)
        {
            var lance = poste.Jeu.Lancer(genre, poste.Pose.Pieds + new Vector3(0.2f, 1.2f, 0.4f), elan);
            m_Partie.Avancer(0.05f);
            return lance;
        }

        /// <summary>Attend que le premier ennemi arrive à cette distance, puis les arrête tous.</summary>
        void ArreterLesEnnemisA(float z)
        {
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs.Any(m => m.Actif && m.Position.z < z));
            m_Partie.Reglages.vivantsPlafond = 1;
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
        }

        [Test]
        public void UneGrenadeTueLeGroupeEtRapporteLesPoints()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 2, UnSeulChemin);
            ArreterLesEnnemisA(8f);
            var (points, grenades) = (Premier.Fiche.Points, Premier.Fiche.Grenades);
            Assert.IsTrue(Lancer(Premier, GenreProjectile.Grenade, new Vector3(0f, 3f, 6f)));
            Assert.AreEqual(grenades - 1, Premier.Fiche.Grenades);
            Assert.AreEqual(1, Second.Jeu.Projectiles.Count, "L'ami la voit partir.");

            m_Partie.Avancer(Regles.meche - 0.2f);
            Assert.IsEmpty(Premier.Morts, "Elle n'explose pas avant la fin de la mèche.");
            m_Partie.Avancer(0.3f);
            Assert.IsNotEmpty(Premier.Morts);
            Assert.AreEqual(points + Premier.Morts.Count * 50, Premier.Fiche.Points);
            Assert.AreEqual(Premier.Morts.Count, Premier.Fiche.Eliminations);
            var (projectile, explosion) = Second.Finis.Single();
            Assert.AreEqual(GenreProjectile.Grenade, projectile.Genre);
            Assert.That(explosion.Value.z, Is.InRange(5f, 10f));
            Assert.AreEqual(100, Premier.Fiche.Vie, "Assez loin pour ne pas se blesser.");
        }

        [Test]
        public void UnExplosifBlesseSonLanceurJamaisUnAmi()
        {
            m_Partie = PartieDeTest.Avec(new[] { new ObjetMap { id = "gilet", type = ObjetMap.Atout, atout = "gilet" } }, 2, SansEnnemi);
            m_Partie.Reglages.delaiRegeneration = 100f;
            Lancer(Premier, GenreProjectile.Grenade, Vector3.zero);
            m_Partie.Avancer(Regles.meche);
            Assert.That(Premier.Fiche.Vie, Is.InRange(30, 45), "110 × 0,6 au centre.");
            Assert.AreEqual(100, Second.Fiche.Vie);

            // Réglé à zéro, on ne se blesse plus du tout.
            m_Partie.Reglages.degatsSurSoi = 0f;
            Lancer(Second, GenreProjectile.Grenade, Vector3.zero);
            m_Partie.Avancer(Regles.meche);
            Assert.AreEqual(100, Second.Fiche.Vie);

            // Avec le gilet non plus.
            m_Partie.Reglages.degatsSurSoi = 1f;
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Second, 0));
            Lancer(Second, GenreProjectile.Grenade, Vector3.zero);
            m_Partie.Avancer(Regles.meche);
            Assert.AreEqual(100, Second.Fiche.Vie);
            Assert.AreEqual(3, Second.Finis.Count);
        }

        [Test]
        public void LeServeurRefuseLesLancersImpossibles()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, SansEnnemi);
            var grenades = Premier.Fiche.Grenades;
            Assert.IsFalse(Lancer(Premier, GenreProjectile.Mine, Vector3.zero), "Il n'en a pas.");
            Assert.IsFalse(Premier.Jeu.Lancer(GenreProjectile.Obus, Vector3.zero, Vector3.zero));

            // Deux lancers trop rapprochés : le second ne compte pas, et la grenade reste au joueur.
            Premier.Jeu.Lancer(GenreProjectile.Grenade, Vector3.up, Vector3.zero);
            Premier.Jeu.Lancer(GenreProjectile.Grenade, Vector3.up, Vector3.zero);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(grenades - 1, Premier.Fiche.Grenades);
            Assert.AreEqual(1, Premier.Lances.Count);

            // Une main à cent mètres et un élan de fusée : ramenés près du joueur, et à la force d'un bras.
            m_Partie.Avancer(0.5f);
            Premier.Jeu.Lancer(GenreProjectile.Grenade, Vector3.forward * 100f, Vector3.forward * 500f);
            m_Partie.Avancer(0.1f);
            var lance = Premier.Lances.Last();
            Assert.Less(Vector3.Distance(lance.Depart, Premier.Pose.Yeux), 3f);
            Assert.AreEqual(18f, lance.Elan.magnitude, 0.01f);

            m_Partie.Avancer(0.5f);
            Assert.AreEqual(grenades - 2, Premier.Fiche.Grenades);
            Assert.IsTrue(Lancer(Premier, GenreProjectile.Grenade, Vector3.zero));
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(0, Premier.Fiche.Grenades);
            Assert.IsFalse(Lancer(Premier, GenreProjectile.Grenade, Vector3.zero));
        }

        [Test]
        public void UneMineAttendUnEnnemiPuisExplose()
        {
            m_Partie = PartieDeTest.Avec(new[] { Etabli("mine") }, 1, p => { UnSeulChemin(p); p.Reglages.vivantsBase = 1; });
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));
            Assert.IsTrue(Lancer(Premier, GenreProjectile.Mine, new Vector3(0f, 2f, 3f)));
            Assert.AreEqual(GenreEquipement.Aucun, Premier.Fiche.Equipement);
            var points = Premier.Fiche.Points;

            // Marcher dessus ne fait rien au joueur.
            var pieds = Premier.Pose.Pieds;
            Premier.Pose.Pieds = new Vector3(0f, 0f, 2f);
            m_Partie.Avancer(2f);
            Assert.IsEmpty(Premier.Finis);
            Premier.Pose.Pieds = pieds + Vector3.back * 4f;
            m_Partie.AvancerJusqua(() => Premier.Finis.Count > 0);
            Assert.IsNotNull(Premier.Finis[0].Explosion);
            Assert.AreEqual(1, Premier.Morts.Count);
            Assert.AreEqual(points + 50, Premier.Fiche.Points);
        }

        [Test]
        public void QuatreMinesParJoueurAuPlus()
        {
            m_Partie = PartieDeTest.Avec(new[] { Etabli("mine") }, 1, p =>
            {
                UnSeulChemin(p);
                p.Pistolet.degats = 1000f;
                p.Reglages.totalBase = 1f;
                p.Reglages.totalParRound = p.Reglages.totalCarre = 0f;
            });
            for (var round = 1; round <= 5; round++)
            {
                m_Partie.JusquAuRound(round);
                Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));
                Assert.IsTrue(Lancer(Premier, GenreProjectile.Mine, Vector3.left * 2f));
                m_Partie.FinirLeRound();
            }
            Assert.AreEqual(4, Premier.Jeu.Projectiles.Count);
            Assert.AreEqual(Premier.Lances[0].Numero, Premier.Finis.Single().Projectile.Numero, "La plus ancienne laisse sa place.");
            Assert.IsNull(Premier.Finis[0].Explosion);
        }

        [Test]
        public void UnLeurreAttireLesEnnemisPuisDisparait()
        {
            m_Partie = PartieDeTest.Avec(new[] { Etabli("leurre") }, 1, UnSeulChemin);
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs.Any(m => m.Actif && m.Position.z < 14f));
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));
            Lancer(Premier, GenreProjectile.Leurre, new Vector3(9f, 5f, 0f));
            var ennemi = m_Partie.Map.Marcheurs.First(m => m.Actif);
            m_Partie.Avancer(Regles.dureeLeurre - 1f);
            Assert.Greater(ennemi.Position.x, 2f, "Il marche vers le leurre, pas vers le joueur.");
            var loin = ennemi.Position.x;
            m_Partie.Avancer(1.2f);
            Assert.IsNull(Premier.Finis.Single().Explosion, "Il s'arrête sans exploser.");
            m_Partie.Avancer(3f);
            Assert.Less(ennemi.Position.x, loin + 1f);
            m_Partie.AvancerJusqua(() => Vector3.Distance(ennemi.Position, Premier.Pose.Pieds) < 2f);
        }

        [Test]
        public void LeMortierViseUnGroupePuisSeRecharge()
        {
            m_Partie = PartieDeTest.Avec(new[] { new ObjetMap { id = "mortier", type = ObjetMap.Mortier } }, 2, UnSeulChemin);
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs.Count(m => m.Actif) >= 3);
            ArreterLesEnnemisA(20.5f);
            var points = Premier.Fiche.Points;
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));
            Assert.AreEqual(points - 750, Premier.Fiche.Points);
            Assert.AreEqual(ReponseServeur.PasPret, m_Partie.Utiliser(Second, 0));
            Assert.AreEqual(3, Second.Jeu.Projectiles.Count, "Chacun voit où les obus vont tomber.");

            m_Partie.Avancer(Regles.dureeChuteObus + 1f);
            Assert.GreaterOrEqual(Premier.Morts.Count, 2);
            Assert.IsTrue(Premier.Morts.All(m => m.Tueur == 0));
            Assert.AreEqual(100, Premier.Fiche.Vie);
            Assert.AreEqual((byte)EtatMachine.Recharge, Second.Jeu.Monde.Objets[0].Etat);
            Assert.AreEqual(ReponseServeur.PasPret, m_Partie.Utiliser(Premier, 0));
            m_Partie.Avancer(Regles.rechargeMortier);
            Assert.AreEqual((byte)EtatMachine.Prete, Second.Jeu.Monde.Objets[0].Etat);
        }

        [Test]
        public void LeMortierSansCibleNeCouteRien()
        {
            m_Partie = PartieDeTest.Avec(new[] { new ObjetMap { id = "mortier", type = ObjetMap.Mortier } }, 1, SansEnnemi);
            Assert.AreEqual(ReponseServeur.SansCible, m_Partie.Utiliser(Premier, 0));
            Assert.AreEqual(50000, Premier.Fiche.Points);
        }

        [Test]
        public void LePiegeTueCeQuiPasseEtBlesseLesJoueurs()
        {
            m_Partie = PartieDeTest.Avec(new[]
            {
                new ObjetMap { id = "piege", type = ObjetMap.Piege, volume = new BoiteMap { x = -4f, y = 0f, z = 18f, largeur = 8f, hauteur = 6f, profondeur = 4f } }
            }, 1, p => { UnSeulChemin(p); p.Reglages.delaiRegeneration = 100f; });
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, 0));
            var points = Premier.Fiche.Points;
            Assert.AreEqual(50000 - 1000, points);
            Assert.AreEqual(ReponseServeur.PasPret, m_Partie.Utiliser(Premier, 0));
            m_Partie.AvancerJusqua(() => Premier.Morts.Count >= 2);
            Assert.That(m_Partie.Map.Marcheurs.Where(m => m.Actif).Min(m => m.Position.z), Is.GreaterThan(8.8f), "Personne ne le traverse.");
            Assert.IsTrue(Premier.Morts.All(m => m.Tueur == ServeurPartie.Personne));
            Assert.AreEqual(points, Premier.Fiche.Points, "Un piège ne rapporte rien.");

            Premier.Pose.Pieds = new Vector3(0f, 0f, 10f);
            m_Partie.Avancer(0.6f);
            Assert.That(Premier.Fiche.Vie, Is.InRange(70, 85));
            Premier.Pose.Pieds = Vector3.zero;
            m_Partie.Avancer(Regles.dureePiege + 0.2f);
            Assert.AreEqual((byte)EtatMachine.Recharge, Premier.Jeu.Monde.Objets[0].Etat);
            m_Partie.Avancer(Regles.rechargePiege);
            Assert.AreEqual((byte)EtatMachine.Prete, Premier.Jeu.Monde.Objets[0].Etat);
        }

        [Test]
        public void CeluiQuiArriveVoitLeMondeCommeLesAutres()
        {
            m_Partie = PartieDeTest.Avec(new[]
            {
                Etabli("mine"), new ObjetMap { id = "courant", type = ObjetMap.Interrupteur }, new ObjetMap { id = "bidon", type = ObjetMap.Composant },
                new ObjetMap { id = "caisse", type = ObjetMap.Caisse }
            }, 1, SansEnnemi);
            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(Premier, i));
                m_Partie.Avancer(1.5f); // deux gestes à maintenir ne peuvent pas se suivre d'un coup
            }
            Lancer(Premier, GenreProjectile.Mine, Vector3.right);
            var tard = m_Partie.Arriver("Retardataire");
            m_Partie.Avancer(0.2f);
            CollectionAssert.AreEqual(Premier.Jeu.Monde.Objets, tard.Jeu.Monde.Objets);
            Assert.IsTrue(tard.Jeu.Monde.Courant);
            Assert.AreEqual(Premier.Jeu.Projectiles.Single(), tard.Jeu.Projectiles.Single());
        }

        [Test]
        public void ChaqueRoundRendUneGrenade()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 1, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Reglages.totalBase = 1f;
                p.Reglages.totalParRound = p.Reglages.totalCarre = 0f;
            });
            foreach (var (round, attendu) in new[] { (1, 3), (2, 4), (3, 4) })
            {
                m_Partie.JusquAuRound(round);
                m_Partie.Avancer(0.1f);
                Assert.AreEqual(attendu, Premier.Fiche.Grenades);
                m_Partie.FinirLeRound();
            }
        }
    }
}
