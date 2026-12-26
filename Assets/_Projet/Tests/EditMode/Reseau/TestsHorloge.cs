using System;
using NUnit.Framework;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>L'heure du serveur vue par un joueur : elle décide de ce qu'il voit et de ce que valent ses tirs.</summary>
    public sealed class TestsHorloge
    {
        const double k_Periode = 1d / 15d;
        const double k_Ecart = 250d;
        const double k_Trajet = 0.04d;

        readonly Random m_Hasard = new(5);
        HorlogeServeur m_Horloge;
        double m_Heure;

        [SetUp]
        public void Preparer()
        {
            m_Horloge = new HorlogeServeur();
            m_Heure = 10d;
        }

        /// <summary>Reçoit des messages réguliers. Renvoie la plus grande erreur sur l'heure du serveur.</summary>
        /// <param name="ecart">Heure du serveur moins heure du joueur.</param>
        /// <param name="retard">Retard ajouté au trajet normal, en secondes.</param>
        double Recevoir(int messages, double ecart, double retard = 0d, double gigue = 0.02d)
        {
            var erreur = 0d;
            for (var i = 0; i < messages; i++)
            {
                m_Heure += k_Periode;
                m_Horloge.Recevoir(m_Heure + ecart - k_Trajet - retard - m_Hasard.NextDouble() * gigue, m_Heure);
                erreur = Math.Max(erreur, Math.Abs(m_Horloge.Maintenant(m_Heure) - (m_Heure + ecart - k_Trajet)));
            }
            return erreur;
        }

        [Test]
        public void LaGigueNeDeplacePasLHeure()
        {
            Recevoir(10, k_Ecart);
            Assert.Less(Recevoir(300, k_Ecart), 0.02d);
        }

        [Test]
        public void ApresUnArretDuJeuDeLHoteLHeureEstJusteEnMoinsDUneSeconde()
        {
            Recevoir(100, k_Ecart);
            var apres = k_Ecart - 2d; // l'hôte s'est figé : son horloge a perdu deux secondes
            Recevoir(10, apres);
            Assert.Less(Recevoir(60, apres), 0.05d);
        }

        [Test]
        public void QuelquesMessagesTresEnRetardNeChangentRien()
        {
            Recevoir(100, k_Ecart);
            Assert.Less(Recevoir(7, k_Ecart, 0.6d), 0.05d, "Un court ralentissement du réseau.");
            Assert.Less(Recevoir(60, k_Ecart), 0.05d);
        }

        [Test]
        public void QuandLeReseauRedevientRapideLHeureRevientToutDeSuite()
        {
            Recevoir(100, k_Ecart);
            Recevoir(30, k_Ecart, 0.6d);
            Recevoir(1, k_Ecart);
            Assert.Less(Recevoir(60, k_Ecart), 0.05d);
        }
    }
}
