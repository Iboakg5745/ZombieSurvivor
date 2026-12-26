using System;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Estime, chez un client, l'heure du serveur d'après l'heure écrite dans ses messages.
    /// Garde le message le plus rapide des dernières secondes, donc le moins retardé par le réseau,
    /// et corrige doucement pour ne pas faire sauter les mouvements.
    /// </summary>
    public sealed class HorlogeServeur
    {
        const int k_Memoire = 48;
        const double k_SautImmediat = 0.25;
        const double k_Rattrapage = 0.05; // part de l'écart corrigée à chaque message

        /// <summary>Messages de suite très en retard avant de croire que l'horloge du serveur a vraiment reculé.</summary>
        const int k_RetardsAvantOubli = 8;

        readonly double[] m_Ecarts = new double[k_Memoire];
        int m_Nombre;
        int m_Retards;
        double m_Ecart;

        public bool Prete => m_Nombre > 0;

        public void Recevoir(double heureServeur, double heureLocale)
        {
            var ecart = heureServeur - heureLocale;
            // Le jeu de l'hôte s'est figé un moment : son horloge a pris du retard, les anciens messages ne valent plus rien.
            m_Retards = m_Nombre > 0 && ecart < m_Ecart - k_SautImmediat ? m_Retards + 1 : 0;
            if (m_Retards >= k_RetardsAvantOubli)
                m_Nombre = m_Retards = 0;
            m_Ecarts[m_Nombre++ % k_Memoire] = ecart;
            var meilleur = double.MinValue;
            for (var i = 0; i < Math.Min(m_Nombre, k_Memoire); i++)
                meilleur = Math.Max(meilleur, m_Ecarts[i]);

            if (m_Nombre == 1 || Math.Abs(meilleur - m_Ecart) > k_SautImmediat)
                m_Ecart = meilleur;
            else
                m_Ecart += (meilleur - m_Ecart) * k_Rattrapage;
        }

        /// <summary>Heure du serveur telle qu'un message instantané l'apporterait maintenant.</summary>
        public double Maintenant(double heureLocale) => heureLocale + m_Ecart;
    }
}
