using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>Achats et machines de la map : ce que l'on paie, ce que l'on reçoit, et jamais deux fois.</summary>
    public sealed class TestsEconomie
    {
        PartieDeTest m_Partie;

        [TearDown]
        public void Nettoyer() => m_Partie?.Dispose();

        PartieDeTest.Poste Premier => m_Partie.Postes[0];
        PartieDeTest.Poste Second => m_Partie.Postes[1];
        ReglagesPartie Regles => m_Partie.Reglages;

        static ObjetMap Objet(string type, string id = null) => new() { id = id ?? type.ToLowerInvariant(), type = type };

        static ObjetMap Comptoir(string atout, bool courant = false) => new() { id = atout, type = ObjetMap.Atout, atout = atout, courant = courant };

        EtatObjet Etat(int objet, PartieDeTest.Poste poste = null) => (poste ?? Premier).Jeu.Monde.Objets[objet];

        void Accepte(PartieDeTest.Poste poste, int objet, int enMain = 0) =>
            Assert.AreEqual(ReponseServeur.Accepte, m_Partie.Utiliser(poste, objet, enMain));

        /// <summary>Refusé pour cette raison, sans rien coûter.</summary>
        void Refuse(ReponseServeur raison, PartieDeTest.Poste poste, int objet, int enMain = 0)
        {
            var points = poste.Fiche.Points;
            Assert.AreEqual(raison, m_Partie.Utiliser(poste, objet, enMain));
            Assert.AreEqual(points, poste.Fiche.Points, "Un refus ne coûte rien.");
        }

        [Test]
        public void LeCourantAlimenteLesMachinesPourTous()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Interrupteur), Comptoir("the-noir", true) }, 2);
            Assert.IsFalse(Premier.Jeu.Monde.Courant);
            Refuse(ReponseServeur.SansCourant, Premier, 1);

            Accepte(Second, 0);
            Assert.IsTrue(Premier.Jeu.Monde.Courant && Second.Jeu.Monde.Courant);
            Assert.AreEqual(1, Premier.Annonces.Count(a => a.Genre == GenreAnnonce.Courant));
            Refuse(ReponseServeur.Impossible, Premier, 0);

            Accepte(Premier, 1);
            Assert.AreEqual(50000 - 2000, Premier.Fiche.Points);
            Assert.IsTrue(Premier.Fiche.A(Atout.TheNoir));
            Assert.IsFalse(Second.Fiche.A(Atout.TheNoir));
            Refuse(ReponseServeur.DejaPossede, Premier, 1);
        }

        [Test]
        public void SansInterrupteurToutMarcheDesLeDebut()
        {
            m_Partie = PartieDeTest.Avec(new[] { Comptoir("the-noir", true) });
            Accepte(Premier, 0);
        }

        [Test]
        public void ChaqueAtoutChangeLeJoueurEtSeLimiteAQuatre()
        {
            m_Partie = PartieDeTest.Avec(new[] { "cuirasse", "sacoche", "gilet", "fiole", "semelles" }.Select(a => Comptoir(a)).ToArray());
            var grenades = Premier.Fiche.Grenades;
            var sursis = Premier.Fiche.ReanimationsSeul;
            for (var i = 0; i < 4; i++)
                Accepte(Premier, i);
            Assert.AreEqual(175, Premier.Fiche.Vie);
            Assert.AreEqual(175, Premier.Fiche.VieMaximale);
            Assert.AreEqual(3, Premier.Fiche.EmplacementsOuverts);
            Assert.AreEqual(grenades + 2, Premier.Fiche.Grenades);
            Assert.AreEqual(sursis + 1, Premier.Fiche.ReanimationsSeul);
            Assert.AreEqual(50000 - 2500 - 4000 - 2000 - 1500, Premier.Fiche.Points);
            Refuse(ReponseServeur.TropDAtouts, Premier, 4);
        }

        [Test]
        public void LaMortFaitPerdreLesAtoutsPasLesPoints()
        {
            m_Partie = PartieDeTest.Avec(new[] { Comptoir("cuirasse"), Comptoir("sacoche") }, 2,
                p => { p.Pistolet.degats = 1000f; p.Reglages.dureeAgonie = 2f; });
            Accepte(Second, 0);
            Accepte(Second, 1);
            var points = Second.Fiche.Points;

            Premier.Pose.Pieds = new Vector3(-100f, 0f, 0f);
            m_Partie.Zombie.degats = 1000f;
            m_Partie.AvancerJusqua(() => Second.Fiche.Situation == SituationJoueur.Mort, 90f);
            m_Partie.Zombie.degats = 0f;
            Premier.Pose.Pieds = Vector3.zero;
            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            m_Partie.Avancer(0.2f);

            Assert.AreEqual(SituationJoueur.Debout, Second.Fiche.Situation);
            Assert.AreEqual(0, Second.Fiche.NombreAtouts);
            Assert.AreEqual(100, Second.Fiche.VieMaximale);
            Assert.AreEqual(2, Second.Fiche.EmplacementsOuverts);
            Assert.AreEqual(points, Second.Fiche.Points);
        }

        [Test]
        public void LaCaisseProposeUneArmeACeluiQuiAPaye()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Caisse) }, 2, p => p.Reglages.chancesNiveau = Vector2.zero);
            Assert.AreEqual((byte)EtatCaisse.Fermee, Etat(0).Etat);
            Accepte(Premier, 0);
            Assert.AreEqual(50000 - 950, Premier.Fiche.Points);
            Assert.AreEqual((byte)EtatCaisse.Tirage, Etat(0, Second).Etat);
            Refuse(ReponseServeur.Impossible, Second, 0);

            m_Partie.Avancer(Regles.dureeTirage);
            var offre = Etat(0, Second);
            Assert.AreEqual((byte)EtatCaisse.Proposee, offre.Etat);
            Assert.AreEqual(1, offre.Valeur, "Il a déjà le pistolet : la caisse donne l'autre arme.");
            Refuse(ReponseServeur.PasAToi, Second, 0);

            var paye = Premier.Fiche.Points;
            Accepte(Premier, 0);
            Assert.AreEqual(paye, Premier.Fiche.Points, "L'arme est déjà payée.");
            Assert.AreEqual(offre.Valeur, Premier.Jeu.Arme(1).Arme);
            Assert.AreEqual(offre.Detail, Premier.Jeu.Arme(1).Niveau);
            Assert.AreEqual((byte)EtatCaisse.Fermee, Etat(0).Etat);

            // Une arme que personne ne prend disparaît, et la caisse resservira.
            Accepte(Second, 0);
            m_Partie.Avancer(Regles.dureeTirage + Regles.dureeOffre + 0.2f);
            Assert.AreEqual((byte)EtatCaisse.Fermee, Etat(0).Etat);
            Assert.IsTrue(Second.Jeu.Arme(1).EstVide);
        }

        [Test]
        public void LaCaissePartAilleursEtRembourse()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Caisse, "a"), Objet(ObjetMap.Caisse, "b") }, 1,
                p => { p.Reglages.tiragesSurs = 0; p.Reglages.chanceDepart = 1f; });
            var ici = Etat(0).Etat == (byte)EtatCaisse.Fermee ? 0 : 1;
            Assert.AreEqual((byte)EtatCaisse.Absente, Etat(1 - ici).Etat, "Une seule caisse à la fois.");
            Refuse(ReponseServeur.Impossible, Premier, 1 - ici);

            Accepte(Premier, ici);
            m_Partie.Avancer(Regles.dureeTirage);
            Assert.AreEqual((byte)EtatCaisse.Depart, Etat(ici).Etat);
            Assert.AreEqual(50000, Premier.Fiche.Points, "Rien reçu : remboursé.");
            m_Partie.Avancer(Regles.dureeDepart + 0.1f);
            Assert.AreEqual((byte)EtatCaisse.Absente, Etat(ici).Etat);
            Assert.AreEqual((byte)EtatCaisse.Fermee, Etat(1 - ici).Etat);
            Assert.AreEqual(1, Premier.Annonces.Count(a => a.Genre == GenreAnnonce.Caisse));
        }

        [Test]
        public void LaCaisseNApparaitPasDansUneZoneFermee()
        {
            for (var essai = 0; essai < 8; essai++)
            {
                m_Partie?.Dispose();
                m_Partie = PartieDeTest.Avec(new[]
                {
                    Objet(ObjetMap.Caisse, "a"), new ObjetMap { id = "b", type = ObjetMap.Caisse, x = 100f }, new ObjetMap { id = "c", type = ObjetMap.Caisse, x = 100f }
                }, 1, p => p.Map.Zones = point => point.x > 20f ? 1 : 0);
                Assert.AreEqual((byte)EtatCaisse.Fermee, Etat(0).Etat);
            }
        }

        [Test]
        public void LaForgeAmelioreLArmeEnMainTroisFois()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Forge), new ObjetMap { id = "mur", type = ObjetMap.ArmeMurale, arme = "pistolet" } });
            Refuse(ReponseServeur.MainVide, Premier, 0, ServeurPartie.Personne);
            Refuse(ReponseServeur.MainVide, Premier, 0, 1);
            Premier.Jeu.Tirer(0, new TirJoueur { Origine = Premier.Pose.Yeux, Direction = Vector3.back }, m_Partie.Heure);
            var reste = 50000;
            foreach (var (niveau, prix) in new[] { (1, 3000), (2, 6000), (3, 12000) })
            {
                Accepte(Premier, 0);
                reste -= prix;
                Assert.AreEqual(reste, Premier.Fiche.Points);
                var arme = Premier.Jeu.Arme(0);
                Assert.AreEqual(niveau, arme.Niveau);
                Assert.AreEqual(m_Partie.Pistolet.ReserveAuNiveau(niveau), arme.Reserve, "Elle revient pleine.");
                Assert.Greater(m_Partie.Pistolet.FacteurAuNiveau(niveau), m_Partie.Pistolet.FacteurAuNiveau(niveau - 1));
            }
            Refuse(ReponseServeur.NiveauMaximal, Premier, 0);
        }

        [Test]
        public void UneArmeAmelioreeFaitPlusDeDegats()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Forge) }, 1, p =>
            {
                p.Pistolet.degats = 45f;
                p.Reglages.vieBase = 100f;
                p.Reglages.vivantsBase = 1;
            });
            m_Partie.AvancerJusqua(() => m_Partie.EnnemiVisible(Premier, out _) >= 0);
            Accepte(Premier, 0);
            Assert.Greater(45f * m_Partie.Pistolet.FacteurAuNiveau(1) * 2f, 100f);
            for (var i = 0; i < 2; i++)
            {
                Premier.Jeu.Tirer(0, m_Partie.Viser(Premier), m_Partie.Heure);
                m_Partie.Avancer(0.3f);
            }
            Assert.AreEqual(1, Premier.Morts.Count, "Deux balles suffisent, contre trois sans la forge.");
        }

        [Test]
        public void LEtabliDemandeToutesLesPiecesPuisSertUneFoisParRound()
        {
            m_Partie = PartieDeTest.Avec(new[]
            {
                new ObjetMap { id = "etabli", type = ObjetMap.Etabli, fabrique = "mine", composants = new[] { "bidon", "poudre" } },
                Objet(ObjetMap.Composant, "bidon"), Objet(ObjetMap.Composant, "poudre")
            }, 2, p => p.Pistolet.degats = 1000f);
            Refuse(ReponseServeur.PiecesManquantes, Premier, 0);
            Accepte(Premier, 1);
            Refuse(ReponseServeur.Impossible, Second, 1);
            Refuse(ReponseServeur.PiecesManquantes, Premier, 0);
            Accepte(Second, 2);

            Accepte(Premier, 0);
            Assert.AreEqual((GenreEquipement.Mine, 1), (Premier.Fiche.Equipement, (int)Premier.Fiche.NombreEquipement));
            Refuse(ReponseServeur.ProchainRound, Premier, 0);
            Accepte(Second, 0);
            Assert.AreEqual(GenreEquipement.Mine, Second.Fiche.Equipement, "Fabriqué une fois, il sert à toute l'équipe.");

            m_Partie.FinirLeRound();
            m_Partie.JusquAuRound(2);
            Accepte(Premier, 0);
            Assert.AreEqual(2, Premier.Fiche.NombreEquipement);
        }

        [Test]
        public void LeMarchandNeVendQuUneChose()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Marchand) }, 2, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Reglages.premierRoundMarchand = 1;
                p.Reglages.chanceMarchand = 1f;
                p.Reglages.attenteEntre = 200f;
            });
            Refuse(ReponseServeur.Impossible, Premier, 0);
            m_Partie.FinirLeRound();
            m_Partie.Avancer(0.1f);
            Assert.AreEqual(EtatObjet.Fait, Etat(0).Etat);
            Assert.AreEqual(1, Second.Annonces.Count(a => a.Genre == GenreAnnonce.Marchand));

            var points = Premier.Fiche.Points + Second.Fiche.Points;
            Premier.Reponses.Clear();
            Second.Reponses.Clear();
            Premier.Jeu.Utiliser(0, 0);
            Second.Jeu.Utiliser(0, 0);
            m_Partie.Avancer(0.1f);
            CollectionAssert.AreEquivalent(new[] { ReponseServeur.Accepte, ReponseServeur.Impossible }, Premier.Reponses.Concat(Second.Reponses));
            Assert.AreEqual(points - 1500, Premier.Fiche.Points + Second.Fiche.Points);
            Assert.AreEqual(0, Etat(0, Second).Etat, "Il repart une fois sa marchandise vendue.");
        }

        [Test]
        public void LEtabliFabriqueAussiUneArme()
        {
            m_Partie = PartieDeTest.Avec(new[]
            {
                new ObjetMap { id = "etabli", type = ObjetMap.Etabli, fabrique = "fusil", composants = new[] { "canon" } }, Objet(ObjetMap.Composant, "canon")
            }, 2);
            Refuse(ReponseServeur.PiecesManquantes, Premier, 0);
            Accepte(Premier, 1);
            Accepte(Premier, 0);
            var fusil = m_Partie.Armes.Numero("fusil");
            Assert.AreEqual(fusil, Premier.Jeu.Arme(1).Arme, "Rangé dans l'emplacement libre.");
            Refuse(ReponseServeur.ProchainRound, Premier, 0);
            Accepte(Second, 0);
            Assert.AreEqual(fusil, Second.Jeu.Arme(1).Arme);
        }

        /// <summary>Il vend des armes de niveau 2 : ni payer pour perdre un niveau, ni reprendre à la caisse une arme moins bonne.</summary>
        [Test]
        public void UneArmeAmelioreeNePerdJamaisSonNiveau()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Marchand), Objet(ObjetMap.Forge), Objet(ObjetMap.Caisse) }, 1,
                p => p.Reglages.chancesNiveau = Vector2.zero);
            var changer = typeof(ServeurPartie).GetMethod("ChangerObjet", BindingFlags.Instance | BindingFlags.NonPublic);
            void Mettre(int objet, EtatObjet etat)
            {
                changer.Invoke(m_Partie.Serveur, new object[] { objet, etat });
                m_Partie.Avancer(0.1f);
            }
            var pistolet = (byte)m_Partie.Armes.Numero("pistolet");
            var etal = new EtatObjet(EtatObjet.Fait, 0d, ServeurPartie.Personne, (byte)OffreMarchand.Arme, pistolet);
            Mettre(0, etal);
            Accepte(Premier, 1);
            Accepte(Premier, 0);
            Assert.AreEqual(2, Premier.Jeu.Arme(0).Niveau, "Niveau 1 : l'arme du marchand est meilleure.");

            Mettre(0, etal);
            var points = Premier.Fiche.Points;
            Refuse(ReponseServeur.DejaPossede, Premier, 0);
            Assert.AreEqual(points, Premier.Fiche.Points);

            Mettre(2, new EtatObjet((byte)EtatCaisse.Proposee, m_Partie.Heure + 60d, Premier.Jeu.Numero, pistolet, 1));
            Accepte(Premier, 2);
            Assert.AreEqual(2, Premier.Jeu.Arme(0).Niveau);
        }

        [Test]
        public void LeMarchandRepartTropTard()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Marchand) }, 1, p =>
            {
                p.Pistolet.degats = 1000f;
                p.Reglages.premierRoundMarchand = 1;
                p.Reglages.chanceMarchand = 1f;
                p.Reglages.attenteEntre = 200f;
                p.Reglages.dureeMarchand = 5f;
            });
            m_Partie.FinirLeRound();
            m_Partie.Avancer(5.2f);
            Refuse(ReponseServeur.Impossible, Premier, 0);
        }

        [Test]
        public void DonnerDesPointsNEnCreePas()
        {
            m_Partie = PartieDeTest.Avec(new ObjetMap[0], 2, p => p.Reglages.pointsDepart = 700);
            ReponseServeur Donner(int ami)
            {
                Premier.Reponses.Clear();
                Premier.Jeu.Donner(ami);
                m_Partie.Avancer(0.1f);
                return Premier.Reponses.Single();
            }
            Assert.AreEqual(ReponseServeur.Impossible, Donner(0), "Pas à soi-même.");
            Assert.AreEqual(ReponseServeur.Impossible, Donner(7));
            Assert.AreEqual(ReponseServeur.Accepte, Donner(1));
            Assert.AreEqual((200, 1200), (Premier.Fiche.Points, Second.Fiche.Points));
            Assert.AreEqual(1, Second.Annonces.Count(a => a.Genre == GenreAnnonce.Don && a.Valeur == 0));
            Assert.IsEmpty(Premier.Annonces);
            m_Partie.Avancer(1f);
            Assert.AreEqual(ReponseServeur.PointsInsuffisants, Donner(1));
            Second.Pose.Pieds = Vector3.right * 20f;
            m_Partie.Avancer(1f);
            Assert.AreEqual(ReponseServeur.TropLoin, Donner(1));
            Assert.AreEqual((200, 1200), (Premier.Fiche.Points, Second.Fiche.Points));
        }

        [Test]
        public void LaCaisseDeGrenadesRemplitLaMusette()
        {
            m_Partie = PartieDeTest.Avec(new[] { Objet(ObjetMap.Grenades), Comptoir("gilet") });
            Accepte(Premier, 0);
            Assert.AreEqual((4, 50000 - 250), ((int)Premier.Fiche.Grenades, Premier.Fiche.Points));
            Refuse(ReponseServeur.MunitionsPleines, Premier, 0);
            Accepte(Premier, 1);
            Assert.AreEqual(6, Premier.Fiche.Grenades);
            Refuse(ReponseServeur.MunitionsPleines, Premier, 0);
        }

        [Test]
        public void LesEnnemisArrachentLesPlanchesAvantDePasser()
        {
            // Les ennemis arrivent du nord, en (0, 20) et (4, 20), et marchent droit vers le joueur en (0, 0).
            m_Partie = PartieDeTest.Avec(new[] { new ObjetMap { id = "planches", type = ObjetMap.Barricade, z = 20f, rotation = 180f } }, 1,
                p => { p.Reglages.vivantsBase = 1; p.Map.Definition.apparitions = p.Map.Definition.apparitions.Take(1).ToArray(); });
            Assert.AreEqual(5, Etat(0).Etat);
            Refuse(ReponseServeur.Impossible, Premier, 0);

            var ennemi = m_Partie.Map.Marcheurs;
            m_Partie.AvancerJusqua(() => Etat(0).Etat < 5);
            Assert.That(ennemi[0].Position.z, Is.InRange(10f, 12f), "Il s'arrête devant les planches.");
            var debut = m_Partie.Heure;
            m_Partie.AvancerJusqua(() => Etat(0).Etat == 0);
            Assert.That(m_Partie.Heure - debut, Is.InRange(4 * 1.1 - 0.3, 4 * 1.1 + 3d), "Une planche à la fois.");
            Assert.Greater(ennemi[0].Position.z, 9.5f);
            m_Partie.AvancerJusqua(() => ennemi[0].Position.z < 8f);
        }

        [Test]
        public void ReparerRapporteJusquALaLimiteDuRound()
        {
            m_Partie = PartieDeTest.Avec(new[] { new ObjetMap { id = "planches", type = ObjetMap.Barricade, z = 20f, rotation = 180f } }, 1, p =>
            {
                p.Reglages.vivantsBase = 1;
                p.Reglages.planchesPayees = 2;
                p.Map.Definition.apparitions = p.Map.Definition.apparitions.Take(1).ToArray();
            });
            m_Partie.AvancerJusqua(() => Etat(0).Etat == 0);
            foreach (var marcheur in m_Partie.Map.Marcheurs)
                marcheur.Coince = true;
            m_Partie.Reglages.intervalleArrachage = 1000f;
            m_Partie.AvancerJusqua(() => m_Partie.Map.Marcheurs[0].Position.z < 100f);
            var points = Premier.Fiche.Points;
            Accepte(Premier, 0);
            Refuse(ReponseServeur.Impossible, Premier, 0); // trop tôt : il faut le temps de clouer
            m_Partie.Avancer(Regles.dureePlanche);
            Accepte(Premier, 0);
            m_Partie.Avancer(Regles.dureePlanche);
            Accepte(Premier, 0);
            Assert.AreEqual(points + 20, Premier.Fiche.Points, "La troisième planche ne rapporte plus rien.");
        }

        [Test]
        public void RevenirRendAtoutsGrenadesEtEquipement()
        {
            m_Partie = PartieDeTest.Avec(new[]
            {
                Comptoir("the-noir"), new ObjetMap { id = "etabli", type = ObjetMap.Etabli, fabrique = "leurre" }, Objet(ObjetMap.Grenades)
            }, 2);
            for (var i = 0; i < 3; i++)
                Accepte(Second, i);
            var ancien = Second;
            m_Partie.Partir(ancien);
            m_Partie.Avancer(1f);
            var retour = m_Partie.Revenir(ancien);
            m_Partie.Avancer(0.5f);
            Assert.AreEqual(ancien.Fiche.Points, retour.Fiche.Points);
            Assert.IsTrue(retour.Fiche.A(Atout.TheNoir));
            Assert.AreEqual((4, GenreEquipement.Leurre, 1), ((int)retour.Fiche.Grenades, retour.Fiche.Equipement, (int)retour.Fiche.NombreEquipement));
        }
    }
}
