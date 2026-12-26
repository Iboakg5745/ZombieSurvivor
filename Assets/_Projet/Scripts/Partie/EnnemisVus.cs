using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Partie
{
    /// <summary>
    /// Ennemis tels qu'un joueur les connaît. Les messages arrivent quinze fois par seconde et peuvent se perdre :
    /// on affiche un peu dans le passé, entre deux états reçus.
    /// </summary>
    public sealed class EnnemisVus
    {
        /// <summary>Les numéros d'ennemis vont de 0 à cette valeur, exclue.</summary>
        public const int Maximum = SimulationEnnemis.Places;

        /// <summary>Sans nouvelles depuis ce temps, l'ennemi n'est plus là : il a été replacé ailleurs.</summary>
        const double k_Oubli = 0.5d;

        sealed class Place
        {
            public readonly Historique<EtatEnnemi> Etats = new(12, EtatEnnemi.Melanger);
            public byte Generation = byte.MaxValue;
            public bool Mort;
            public double Debut;
        }

        readonly Place[] m_Places = new Place[SimulationEnnemis.Places];
        double m_DernierMessage;

        public EnnemisVus()
        {
            for (var i = 0; i < m_Places.Length; i++)
                m_Places[i] = new Place();
        }

        public void Recevoir(double heure, TamponLecture message, int nombre)
        {
            for (var i = 0; i < nombre; i++)
            {
                var etat = EtatEnnemi.Lire(message);
                if (etat.Id >= m_Places.Length)
                    continue;

                var place = m_Places[etat.Id];
                if (etat.Generation != place.Generation)
                {
                    if (!place.Etats.Vide && heure < place.Etats.DerniereHeure)
                        continue; // message en retard, sur l'ennemi précédent
                    place.Etats.Effacer();
                    place.Generation = etat.Generation;
                    place.Mort = false;
                    place.Debut = heure;
                }
                place.Etats.Ajouter(heure, etat);
            }
            m_DernierMessage = System.Math.Max(m_DernierMessage, heure);
        }

        /// <summary>Le serveur annonce une mort. Faux si cet ennemi n'était plus affiché.</summary>
        public bool Tuer(int id, byte generation)
        {
            if (id >= m_Places.Length || m_Places[id].Generation != generation || m_Places[id].Mort)
                return false;
            m_Places[id].Mort = true;
            return true;
        }

        /// <summary>Dernier état reçu pour cette place, sans le retard d'affichage. À lire après <see cref="Lire"/>.</summary>
        public EtatEnnemi Dernier(int id)
        {
            m_Places[id].Etats.Lire(double.MaxValue, out var etat);
            return etat;
        }

        /// <summary>État à afficher pour cette place, ou faux s'il n'y a pas d'ennemi vivant.</summary>
        /// <param name="heure">Heure affichée, déjà en retard sur celle du serveur.</param>
        public bool Lire(int id, double heure, out EtatEnnemi etat)
        {
            var place = m_Places[id];
            etat = default;
            return !place.Mort && !place.Etats.Vide && heure >= place.Debut
                && place.Etats.DerniereHeure >= m_DernierMessage - k_Oubli && place.Etats.Lire(heure, out etat);
        }
    }
}
