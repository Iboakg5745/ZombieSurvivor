using System.Collections.Generic;
using ZombieSurvivor.Armes;

namespace ZombieSurvivor.Partie
{
    // Mes armes. Chaque geste agit tout de suite ici, puis part au serveur, qui a le dernier mot.
    public sealed partial class ClientPartie
    {
        struct Geste
        {
            public ushort Numero;
            public byte Emplacement;
            public byte Arme;
            public ActionArme Action;
        }

        readonly CatalogueArmes m_CatalogueArmes;
        readonly EtatArme[] m_Armes = { EtatArme.Aucune, EtatArme.Aucune, EtatArme.Aucune };
        readonly Queue<Geste> m_EnRoute = new();
        ushort m_DernierGeste;
        double m_DernierTir = double.NegativeInfinity;
        double m_DernierCouteau = double.NegativeInfinity;

        /// <summary>État d'une de mes armes, avec les gestes que le serveur n'a pas encore confirmés.</summary>
        public EtatArme Arme(int emplacement) => m_Armes[emplacement];

        /// <summary>Données d'une de mes armes, ou null si l'emplacement est vide.</summary>
        public DonneesArme DonneesArme(int emplacement) => m_CatalogueArmes[m_Armes[emplacement].Arme];

        /// <summary>Vrai si mon joueur peut se servir de cette arme : à terre, seulement d'un pistolet.</summary>
        public bool Utilisable(int emplacement)
        {
            var arme = DonneesArme(emplacement);
            return arme != null && (Moi.Situation == SituationJoueur.Debout
                || Moi.Situation == SituationJoueur.ATerre && arme.famille == FamilleArme.Pistolet);
        }

        /// <summary>Geste de rechargement ou de culasse. Faux si l'arme ne le permet pas.</summary>
        public bool Faire(int emplacement, ActionArme action)
        {
            if (action == ActionArme.Tirer || !Utilisable(emplacement)
                || !Mecanique.Appliquer(ref m_Armes[emplacement], action, DonneesArme(emplacement)))
                return false;

            var geste = Noter(emplacement, action);
            m_Lien.Envoyer(Message(VersServeur.Geste).Court(geste.Numero).Octet(geste.Emplacement).Octet(geste.Arme)
                .Octet((byte)action), true);
            return true;
        }

        /// <summary>Vrai si l'arme partirait maintenant : cartouche dans la chambre, culasse fermée, cadence respectée.</summary>
        public bool PeutTirer(int emplacement, double heure) => Utilisable(emplacement)
            && Mecanique.PeutTirer(m_Armes[emplacement])
            && heure >= m_DernierTir + DonneesArme(emplacement).IntervalleTir;

        /// <summary>
        /// Tire. L'appelant a déjà rempli l'origine, la direction et les ennemis touchés, du plus proche au plus loin.
        /// </summary>
        public bool Tirer(int emplacement, TirJoueur tir, double heure)
        {
            if (!PeutTirer(emplacement, heure)
                || !Mecanique.Appliquer(ref m_Armes[emplacement], ActionArme.Tirer, DonneesArme(emplacement)))
                return false;

            m_DernierTir = heure;
            var geste = Noter(emplacement, ActionArme.Tirer);
            tir.Geste = geste.Numero;
            tir.Emplacement = geste.Emplacement;
            tir.Arme = geste.Arme;
            Dater(tir, heure);
            Message(VersServeur.Tir);
            tir.EcrirePourServeur(m_Message);
            m_Lien.Envoyer(m_Message, true);
            return true;
        }

        public bool PeutPoignarder(double heure, float intervalle) =>
            Moi.Situation == SituationJoueur.Debout && heure >= m_DernierCouteau + intervalle;

        /// <summary>Coup de couteau qui touche un ennemi, le premier de la liste.</summary>
        public void Poignarder(TirJoueur coup, double heure)
        {
            m_DernierCouteau = heure;
            coup.Arme = TirJoueur.Couteau;
            Dater(coup, heure);
            Message(VersServeur.Couteau);
            coup.EcrirePourServeur(m_Message);
            m_Lien.Envoyer(m_Message, true);
        }

        void Dater(TirJoueur tir, double heure)
        {
            tir.Heure = HeureServeur(heure);
            tir.Retard = (float)RetardEnnemis;
        }

        Geste Noter(int emplacement, ActionArme action)
        {
            var geste = new Geste
            {
                Numero = ++m_DernierGeste,
                Emplacement = (byte)emplacement,
                Arme = m_Armes[emplacement].Arme,
                Action = action
            };
            m_EnRoute.Enqueue(geste);
            return geste;
        }

        /// <summary>Reprend l'état du serveur, puis refait les gestes qu'il n'avait pas encore reçus.</summary>
        void AccorderArmes()
        {
            var fiche = Moi;
            for (var i = 0; i < m_Armes.Length; i++)
                m_Armes[i] = i == m_Jetee ? EtatArme.Aucune : fiche.Armes[i];
            while (m_EnRoute.Count > 0 && (short)(m_EnRoute.Peek().Numero - fiche.DernierGeste) <= 0)
                m_EnRoute.Dequeue();
            foreach (var geste in m_EnRoute)
            {
                if (m_Armes[geste.Emplacement].Arme == geste.Arme)
                    Mecanique.Appliquer(ref m_Armes[geste.Emplacement], geste.Action, m_CatalogueArmes[geste.Arme]);
            }
        }
    }
}
