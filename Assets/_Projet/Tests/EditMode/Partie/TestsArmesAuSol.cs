using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Jeter, ramasser, échanger une arme : elle n'est jamais perdue ni dupliquée.</summary>
    public sealed class TestsArmesAuSol
    {
        const int k_Pistolet = 0;
        const int k_Fusil = 1;

        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Premier => m_Partie.Postes[0];
        PartieDeTest.Poste Second => m_Partie.Postes[1];

        void Commencer(int joueurs)
        {
            m_Partie = new PartieDeTest(joueurs);
            m_Partie.Zombie.degats = 0f;
            m_Partie.Reglages.pointsDepart = 5000;
            m_Partie.Nouvelle();
            foreach (var poste in m_Partie.Postes)
                Assert.IsNull(m_Partie.Relier(poste));
            m_Partie.JusquAuRound(1);
            foreach (var poste in m_Partie.Postes)
                poste.Pose.Pieds = Vector3.right * poste.Client * 0.5f;
            m_Partie.Avancer(0.1f);
        }

        void Acheter(PartieDeTest.Poste poste)
        {
            poste.Jeu.Utiliser(MapFactice.ArmeAuMur, 0);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(k_Fusil, poste.Jeu.Arme(1).Arme);
        }

        /// <summary>Lâche une arme à ses pieds.</summary>
        void Jeter(PartieDeTest.Poste poste, int emplacement)
        {
            Assert.IsTrue(poste.Jeu.Jeter(emplacement, poste.Pose.Pieds + Vector3.up, Vector3.zero));
            m_Partie.Avancer(0.1f);
        }

        ReponseServeur Ramasser(PartieDeTest.Poste poste, int numero, int emplacement = 0)
        {
            poste.Reponses.Clear();
            poste.Jeu.Ramasser(numero, emplacement);
            m_Partie.Avancer(0.1f);
            return poste.Reponses.Single();
        }

        int Compter(int arme) => m_Partie.Postes.Sum(p => p.Fiche.Armes.Count(a => !a.EstVide && a.Arme == arme))
                                 + Premier.Jeu.AuSol.Count(c => c.Arme.Arme == arme);

        [Test]
        public void UnAmiRamasseLArmeAvecSesMunitions()
        {
            Commencer(2);
            Acheter(Premier);
            Premier.Jeu.Tirer(1, new TirJoueur { Origine = Premier.Pose.Yeux, Direction = Vector3.back }, m_Partie.Heure);
            Assert.IsTrue(Premier.Jeu.Jeter(1, Premier.Pose.Pieds + Vector3.up, Vector3.zero), "Juste après un tir encore en route.");
            Assert.IsTrue(Premier.Jeu.Arme(1).EstVide, "Elle quitte la main sans attendre l'hôte.");
            m_Partie.Avancer(0.1f);

            var chose = Second.Jeu.AuSol.Single();
            Assert.AreEqual(GenreAuSol.Arme, chose.Genre);
            Assert.AreEqual(4, chose.Arme.Magasin, "Le dernier tir compte.");
            Assert.AreEqual(20, chose.Arme.Reserve);
            Assert.IsTrue(Premier.Fiche.Armes[1].EstVide);

            Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Second, chose.Numero));
            Assert.AreEqual(k_Fusil, Second.Jeu.Arme(1).Arme);
            Assert.AreEqual(4, Second.Jeu.Arme(1).Magasin);
            Assert.AreEqual(20, Second.Jeu.Arme(1).Reserve);
            Assert.IsEmpty(Premier.Jeu.AuSol);
            Assert.IsEmpty(Second.Jeu.AuSol);
        }

        [Test]
        public void DeuxJoueursNeRamassentPasLaMemeArme()
        {
            Commencer(3);
            Acheter(Premier);
            Jeter(Premier, 1);
            var numero = Premier.Jeu.AuSol.Single().Numero;
            foreach (var poste in m_Partie.Postes.Skip(1))
                poste.Jeu.Ramasser(numero, 0);
            m_Partie.Avancer(0.1f);

            var reponses = m_Partie.Postes.Skip(1).SelectMany(p => p.Reponses).ToArray();
            CollectionAssert.AreEquivalent(new[] { ReponseServeur.Accepte, ReponseServeur.DejaPris }, reponses);
            Assert.AreEqual(1, Compter(k_Fusil));
        }

        [Test]
        public void UneArmeDisparaitApresTrenteSecondes()
        {
            Commencer(2);
            Acheter(Premier);
            Jeter(Premier, 1);
            m_Partie.Avancer(29.5f);
            Assert.AreEqual(1, Second.Jeu.AuSol.Count);
            var chose = Second.Jeu.AuSol.Single();
            Assert.AreEqual(0.4f, chose.Fin - Second.Jeu.HeureServeur(m_Partie.Heure), 0.15f);
            m_Partie.Avancer(0.7f);
            Assert.IsEmpty(Second.Jeu.AuSol);
            Assert.AreEqual(ReponseServeur.DejaPris, Ramasser(Second, chose.Numero));
            Assert.AreEqual(0, Compter(k_Fusil));
        }

        [Test]
        public void LaRejeterLanceUnNouveauDelai()
        {
            Commencer(2);
            Acheter(Premier);
            Jeter(Premier, 1);
            m_Partie.Avancer(25f);
            Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Second, Second.Jeu.AuSol.Single().Numero));
            m_Partie.Avancer(10f);
            Assert.AreEqual(1, Compter(k_Fusil), "Dans une main, elle ne disparaît plus.");
            Jeter(Second, 1);
            m_Partie.Avancer(25f);
            Assert.AreEqual(1, Premier.Jeu.AuSol.Count);
            m_Partie.Avancer(6f);
            Assert.IsEmpty(Premier.Jeu.AuSol);
        }

        [Test]
        public void LesDeuxEmplacementsPleinsOnEchange()
        {
            Commencer(2);
            Acheter(Premier);
            Acheter(Second);
            Second.Jeu.Tirer(0, new TirJoueur { Origine = Second.Pose.Yeux, Direction = Vector3.back }, m_Partie.Heure);
            m_Partie.Avancer(0.1f);
            var magasin = Second.Jeu.Arme(0).Magasin;
            Jeter(Premier, 1);

            // Il a déjà un fusil : le fusil au sol prend la place du sien, jamais celle du pistolet en main.
            Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Second, Premier.Jeu.AuSol.Single().Numero));
            Assert.AreEqual(k_Pistolet, Second.Jeu.Arme(0).Arme);
            Assert.AreEqual(k_Fusil, Second.Jeu.Arme(1).Arme);
            Assert.AreEqual(2, Compter(k_Fusil));

            // Le premier jette aussi son pistolet, puis prend le fusil : le pistolet reste au sol pour un autre.
            Jeter(Premier, 0);
            Assert.IsFalse(Enumerable.Range(0, FicheJoueur.Emplacements).Any(Premier.Jeu.Utilisable), "Plus rien en main.");
            var pistolet = Second.Jeu.AuSol.Single(c => c.Arme.Arme == k_Pistolet);
            Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Second, pistolet.Numero));
            Assert.AreNotEqual(magasin, Second.Jeu.Arme(0).Magasin);
            Assert.AreEqual(magasin, Premier.Jeu.AuSol.Single(c => c.Arme.Arme == k_Pistolet).Arme.Magasin, "Le sien tombe, tel quel.");
            Assert.AreEqual(2, Compter(k_Pistolet));
        }

        [Test]
        public void SansPlaceLArmeEnMainTombe()
        {
            Commencer(2);
            var troisieme = ScriptableObject.CreateInstance<DonneesArme>();
            troisieme.id = "autre";
            troisieme.prix = 10;
            m_Partie.Armes.armes = new[] { m_Partie.Pistolet, m_Partie.Fusil, troisieme };
            try
            {
                Acheter(Premier);
                Acheter(Second);
                m_Partie.Map.Definition.objets[MapFactice.ArmeAuMur].arme = "autre";
                Premier.Jeu.Utiliser(MapFactice.ArmeAuMur, 1);
                m_Partie.Avancer(0.1f);
                Assert.AreEqual(2, Premier.Jeu.Arme(1).Arme);
                Assert.AreEqual(k_Fusil, Premier.Jeu.AuSol.Single().Arme.Arme, "Le fusil remplacé tombe à ses pieds.");
                m_Partie.Avancer(m_Partie.Reglages.dureeAuSol + 0.2f);
                Jeter(Premier, 1);
                Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Second, Second.Jeu.AuSol.Single().Numero, 1));
                Assert.AreEqual(2, Second.Jeu.Arme(1).Arme);
                Assert.AreEqual(k_Fusil, Second.Jeu.AuSol.Single().Arme.Arme, "Le fusil qu'il tenait prend sa place au sol.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(troisieme);
            }
        }

        [Test]
        public void PartirApresAvoirJeteNeDupliqueRien()
        {
            Commencer(2);
            Acheter(Second);
            Second.Jeu.Jeter(1, Second.Pose.Pieds + Vector3.up, Vector3.zero);
            m_Partie.Livrer(); // la demande arrive, puis le jeu de ce joueur plante aussitôt
            var part = Second;
            m_Partie.Partir(part);
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(1, Premier.Jeu.AuSol.Count);

            var revenu = m_Partie.Revenir(part);
            m_Partie.Avancer(0.3f);
            Assert.IsTrue(revenu.Fiche.Armes[1].EstVide, "Jetée avant le départ, elle n'est plus dans l'état gardé.");
            Assert.AreEqual(1, revenu.Jeu.AuSol.Count, "Celui qui arrive voit ce qui est au sol.");
            var (attendue, vue) = (Premier.Jeu.AuSol.Single(), revenu.Jeu.AuSol.Single());
            Assert.AreEqual(attendue.Numero, vue.Numero);
            Assert.AreEqual(attendue.Fin, vue.Fin);
            Assert.AreEqual(attendue.Arme, vue.Arme);
            Assert.AreEqual(1, Compter(k_Fusil));
        }

        [Test]
        public void UneNouvellePartieVideLeSol()
        {
            Commencer(2);
            Acheter(Premier);
            Jeter(Premier, 1);
            m_Partie.Nouvelle();
            foreach (var poste in m_Partie.Postes)
                Assert.IsNull(m_Partie.Relier(poste));
            m_Partie.Avancer(0.3f);
            Assert.IsEmpty(Premier.Jeu.AuSol);
            Assert.IsEmpty(Second.Jeu.AuSol);
        }

        [Test]
        public void UneDemandeRecueDeuxFoisNeCompteQuUneFois()
        {
            Commencer(1);
            Acheter(Premier);
            var message = new TamponEcriture().Octet((byte)VersServeur.Jeter).Court(100).Octet(1).Octet(k_Fusil)
                .Exact(Vector3.up).Exact(Vector3.zero);
            for (var i = 0; i < 3; i++)
                Premier.Envoyer(message, true);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(1, Premier.Jeu.AuSol.Count);
            Assert.AreEqual(1, Premier.Reponses.Count(r => r == ReponseServeur.Accepte) - 1, "L'achat, puis un seul jet.");
        }

        [Test]
        public void TropLoinOuATerreOnNeToucheARien()
        {
            Commencer(2);
            Acheter(Premier);
            Jeter(Premier, 1);
            var numero = Premier.Jeu.AuSol.Single().Numero;
            Second.Pose.Pieds = new Vector3(12f, 0f, 0f);
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(ReponseServeur.TropLoin, Ramasser(Second, numero));

            m_Partie.Zombie.degats = 1000f;
            m_Partie.Zombie.vitesseMarche = Vector2.one * 5f;
            m_Partie.AvancerJusqua(() => Second.Fiche.Situation == SituationJoueur.ATerre || Premier.Fiche.Situation == SituationJoueur.ATerre, 60f);
            var tombe = Second.Fiche.Situation == SituationJoueur.ATerre ? Second : Premier;
            Assert.IsFalse(tombe.Jeu.Jeter(0, Vector3.up, Vector3.zero));
            var reponse = Ramasser(tombe, numero);
            Assert.That(reponse, Is.EqualTo(ReponseServeur.Impossible).Or.EqualTo(ReponseServeur.DejaPris));
        }

        /// <summary>L'arme lancée finit toujours devant le joueur, au sol, même si son message est absurde.</summary>
        [Test]
        public void LArmeTombeAuSolPresDuJoueur()
        {
            Commencer(1);
            foreach (var elan in new[] { new Vector3(0f, 1.5f, -4f), new Vector3(0f, 0f, -1000f), Vector3.up * 1e30f })
            {
                Assert.IsTrue(Premier.Jeu.Jeter(0, Premier.Pose.Pieds + new Vector3(0.2f, 1.2f, -0.4f), elan));
                m_Partie.Avancer(0.1f);
                var chose = Premier.Jeu.AuSol.Single();
                Assert.AreEqual(0f, chose.Position.y, 0.02f);
                Assert.Less(Vector3.Distance(chose.Position, Premier.Pose.Pieds), 8f, elan.ToString());
                Premier.Pose.Pieds = chose.Position;
                m_Partie.Avancer(0.1f);
                Assert.AreEqual(ReponseServeur.Accepte, Ramasser(Premier, chose.Numero));
            }

            // Un nombre abîmé fait rejeter le message entier : l'arme reste au joueur.
            Premier.Envoyer(new TamponEcriture().Octet((byte)VersServeur.Jeter).Court(500).Octet(0).Octet(k_Pistolet)
                .Exact(Vector3.up).Exact(new Vector3(float.NaN, 0f, 0f)), true);
            m_Partie.Avancer(0.1f);
            Assert.IsEmpty(Premier.Jeu.AuSol);
            Assert.IsFalse(Premier.Fiche.Armes[0].EstVide);
        }

        [Test]
        public void UnRefusRendLArmeALaMain()
        {
            Commencer(1);
            Premier.Envoyes.Retard = 0.2d;
            Assert.IsTrue(Premier.Jeu.Jeter(0, Vector3.up, Vector3.zero));
            // L'hôte l'a mis à terre pendant le trajet du message : il refuse.
            m_Partie.Zombie.degats = 1000f;
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Placer(Premier.Pose.Pieds + Vector3.forward * 0.6f);
            Premier.Envoyes.Retard = 0.2d;
            Assert.IsTrue(Premier.Jeu.Arme(0).EstVide);
            m_Partie.AvancerJusqua(() => !Premier.Jeu.DemandeEnCours, 3f);
            var auSol = Premier.Jeu.AuSol.Count;
            Assert.AreEqual(auSol == 0, !Premier.Jeu.Arme(0).EstVide, "Dans la main ou au sol, jamais aux deux endroits.");
        }

        [Test]
        public void LeSolNePeutPasDeborder()
        {
            Commencer(1);
            Premier.Fiche.Points = 0;
            var arme = Premier.Jeu.Arme(0);
            for (ushort i = 0; i < 60; i++)
            {
                Acheter(Premier);
                Jeter(Premier, 1);
                m_Partie.Reglages.dureeAuSol = 1000f;
                m_Partie.Reglages.porteeObjets = 100f;
                if (Premier.Fiche.Points < 1000)
                    break;
            }
            Assert.LessOrEqual(Premier.Jeu.AuSol.Count, 48);
            Assert.AreEqual(arme, Premier.Jeu.Arme(0));
        }

        [Test]
        public void UneChoseAuSolTraverseLeReseauIntacte()
        {
            var chose = new ChoseAuSol
            {
                Numero = 777,
                Genre = GenreAuSol.Arme,
                Arme = new EtatArme { Arme = 1, Magasin = 3, Reserve = 17, Chambre = Chambre.Cartouche, ChargeurEnPlace = true },
                Depart = new Vector3(1f, 2f, 3f),
                Position = new Vector3(-4f, 0.5f, 6f),
                Lacet = 123f,
                Debut = 10.5d,
                Fin = 40.5d
            };
            var message = new TamponEcriture();
            chose.Ecrire(message);
            var lue = ChoseAuSol.Lire(new TamponLecture().Lire(message.Octets, message.Longueur));
            Assert.AreEqual(chose.Numero, lue.Numero);
            Assert.AreEqual(chose.Arme, lue.Arme);
            Assert.Less(Vector3.Distance(chose.Position, lue.Position), 0.02f);
            Assert.Less(Vector3.Distance(chose.Depart, lue.Depart), 0.02f);
            Assert.AreEqual(chose.Lacet, lue.Lacet, 0.01f);
            Assert.AreEqual(chose.Debut, lue.Debut);
            Assert.AreEqual(chose.Fin, lue.Fin);
        }
    }
}
