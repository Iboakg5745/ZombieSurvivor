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

        readonly double[] m_Ecarts = new double[k_Memoire];
        int m_Nombre;
        double m_Ecart;

        public bool Prete => m_Nombre > 0;

        public void Recevoir(double heureServeur, double heureLocale)
        {
            m_Ecarts[m_Nombre++ % k_Memoire] = heureServeur - heureLocale;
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
