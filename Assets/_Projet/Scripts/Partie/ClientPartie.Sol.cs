using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    // Ce qui est au sol, et les demandes pour jeter ou ramasser.
    public sealed partial class ClientPartie
    {
        readonly List<ChoseAuSol> m_AuSol = new();

        /// <summary>Emplacement dont l'arme vient d'être jetée : il paraît vide sans attendre la réponse. Sinon -1.</summary>
        int m_Jetee = -1;

        public IReadOnlyList<ChoseAuSol> AuSol => m_AuSol;

        public event Action<ChoseAuSol> ChosePosee;

        /// <summary>Une chose n'est plus au sol. Reçoit le joueur qui l'a prise, ou <see cref="ServeurPartie.Personne"/>.</summary>
        public event Action<ChoseAuSol, byte> ChoseRetiree;

        /// <summary>Emplacement où j'ai cette arme, ou -1.</summary>
        public int EmplacementDe(int arme) => Array.FindIndex(m_Armes, a => !a.EstVide && a.Arme == arme);

        public bool TrouverAuSol(int numero, out ChoseAuSol chose)
        {
            foreach (var candidate in m_AuSol)
            {
                chose = candidate;
                if (candidate.Numero == numero)
                    return true;
            }
            chose = default;
            return false;
        }

        /// <summary>Jette une arme. Elle quitte la main tout de suite ; le serveur décide où elle tombe.</summary>
        /// <param name="depart">Position de l'arme quand on la lâche.</param>
        /// <param name="elan">Vitesse donnée, en m/s.</param>
        public bool Jeter(int emplacement, Vector3 depart, Vector3 elan)
        {
            if (DemandeEnCours || Moi.Situation != SituationJoueur.Debout || m_Armes[emplacement].EstVide)
                return false;
            Demander(VersServeur.Jeter).Octet((byte)emplacement).Octet(m_Armes[emplacement].Arme).Exact(depart).Exact(elan);
            m_Lien.Envoyer(m_Message, true);
            m_Jetee = emplacement;
            m_Armes[emplacement] = EtatArme.Aucune;
            return true;
        }

        /// <summary>Demande à ramasser une chose. La réponse arrive par <see cref="Reponse"/>.</summary>
        /// <param name="emplacement">Arme en main, échangée si tous les emplacements sont pris.</param>
        public void Ramasser(int numero, int emplacement)
        {
            Demander(VersServeur.Ramasser).Court((ushort)numero).Octet((byte)emplacement);
            m_Lien.Envoyer(m_Message, true);
        }

        void RecevoirSol(TamponLecture message)
        {
            var chose = ChoseAuSol.Lire(message);
            m_AuSol.Add(chose);
            ChosePosee?.Invoke(chose);
        }

        void RecevoirSolRetire(TamponLecture message)
        {
            var numero = message.Court();
            var joueur = message.Octet();
            var indice = m_AuSol.FindIndex(c => c.Numero == numero);
            if (indice < 0)
                return;
            var chose = m_AuSol[indice];
            m_AuSol.RemoveAt(indice);
            ChoseRetiree?.Invoke(chose, joueur);
        }
    }
}
