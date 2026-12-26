using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Fait circuler les messages entre le serveur et les joueurs : en mémoire pour l'hôte, par le réseau pour ses
    /// amis. Une partie en solo a donc le même serveur qu'une partie à plusieurs, mais n'ouvre aucun port.
    /// </summary>
    public sealed class Liaison : IEnvoiServeur, ILienServeur
    {
        /// <summary>Numéro de connexion de l'hôte lui-même. Ses invités commencent à 1.</summary>
        const int k_Hote = 0;

        readonly FileMessages m_VersServeur = new();
        readonly FileMessages m_VersMoi = new();
        readonly Dictionary<int, DemandeConnexion> m_Invites = new();
        bool m_Invite;
        double m_Heure;

        /// <summary>Connexion avec les autres PC. Ses réglages de retard et de perte servent aux essais.</summary>
        public ServiceReseau Reseau { get; } = new();

        /// <summary>Partie hébergée par ce PC, ou null chez un invité et entre deux parties.</summary>
        public ServeurPartie Serveur { get; private set; }

        /// <summary>Vrai si des amis peuvent rejoindre ce PC.</summary>
        public bool EstOuverte => Reseau.EstHote;
        public int Invites => m_Invites.Count;

        /// <summary>Message du serveur pour le joueur de ce PC. Les octets ne valent que pendant l'appel.</summary>
        public event Action<byte[], int> Message;

        /// <summary>Chez un invité : la connexion est finie, voici pourquoi.</summary>
        public event Action<string> Coupure;

        public bool Ouvrir(ushort port, out string erreur) => Reseau.Ouvrir(port, Examiner, out erreur);

        public void Rejoindre(string adresse, ushort port, DemandeConnexion moi)
        {
            m_Invite = true;
            Reseau.Rejoindre(adresse, port, moi.EnOctets());
        }

        /// <summary>Commence une partie : y fait entrer l'hôte, puis tous les invités déjà connectés.</summary>
        public void Commencer(ServeurPartie serveur, DemandeConnexion moi)
        {
            Serveur = serveur;
            serveur.Relier(k_Hote, moi, true);
            foreach (var (client, demande) in m_Invites.ToArray())
                Accueillir(client, demande);
        }

        /// <summary>Arrête la partie et garde les invités connectés pour la suivante.</summary>
        public void Interrompre()
        {
            Serveur = null;
            m_VersServeur.Vider();
            m_VersMoi.Vider();
        }

        /// <param name="raison">Montrée aux invités.</param>
        public void Fermer(string raison)
        {
            Interrompre();
            m_Invite = false;
            m_Invites.Clear();
            Reseau.Fermer(raison);
        }

        /// <summary>Lit tout ce qui est arrivé, fait avancer la partie hébergée, puis livre les réponses.</summary>
        public void Avancer(double heure, float dt)
        {
            m_Heure = heure;
            Reseau.Actualiser(heure);
            while (Reseau.Suivant(out var evenement))
                Traiter(evenement);
            while (Serveur != null && m_VersServeur.Retirer(heure, out _, out var octets, out var longueur))
                Serveur.Recevoir(k_Hote, octets, longueur);
            Serveur?.Avancer(heure, dt);
            while (m_VersMoi.Retirer(heure, out _, out var octets, out var longueur))
                Message?.Invoke(octets, longueur);
        }

        void IEnvoiServeur.Envoyer(int client, TamponEcriture message, bool fiable)
        {
            if (client == k_Hote)
                m_VersMoi.Deposer(k_Hote, message.Octets, message.Longueur, fiable, m_Heure);
            else
                Reseau.Envoyer(client, message.Octets, message.Longueur, fiable, m_Heure);
        }

        void IEnvoiServeur.Deconnecter(int client, string raison) => Renvoyer(client, raison);

        void ILienServeur.Envoyer(TamponEcriture message, bool fiable)
        {
            if (m_Invite)
                Reseau.Envoyer(k_Hote, message.Octets, message.Longueur, fiable, m_Heure);
            else
                m_VersServeur.Deposer(k_Hote, message.Octets, message.Longueur, fiable, m_Heure);
        }

        void Traiter(in EvenementReseau evenement)
        {
            switch (evenement.Type)
            {
                case TypeEvenement.Arrivee:
                    var demande = DemandeConnexion.Lire(evenement.Octets); // déjà lue sans erreur par Examiner
                    m_Invites[evenement.Client] = demande;
                    if (Serveur != null)
                        Accueillir(evenement.Client, demande);
                    break;
                case TypeEvenement.Depart:
                    m_Invites.Remove(evenement.Client);
                    Serveur?.Delier(evenement.Client);
                    break;
                case TypeEvenement.Message when m_Invite:
                    Message?.Invoke(evenement.Octets, evenement.Longueur);
                    break;
                case TypeEvenement.Message:
                    Serveur?.Recevoir(evenement.Client, evenement.Octets, evenement.Longueur);
                    break;
                case TypeEvenement.Coupure:
                    Coupure?.Invoke(evenement.Raison);
                    break;
            }
        }

        /// <summary>Raison de refuser un invité, ou null. Pendant un chargement, la réponse attend le début de la partie.</summary>
        string Examiner(byte[] octets)
        {
            try
            {
                var demande = DemandeConnexion.Lire(octets);
                return Serveur?.Examiner(demande);
            }
            catch (InvalidDataException erreur)
            {
                Debug.LogWarning($"Demande de connexion illisible : {erreur.Message}");
                return "Version différente : l'hôte ne comprend pas ta demande. Installez la même version du jeu.";
            }
        }

        void Accueillir(int client, DemandeConnexion demande)
        {
            if (!m_Invites.ContainsKey(client))
                return; // remplacé entre-temps par une nouvelle connexion du même joueur
            var refus = Serveur.Relier(client, demande);
            if (refus != null)
                Renvoyer(client, refus);
        }

        void Renvoyer(int client, string raison)
        {
            m_Invites.Remove(client);
            Reseau.Deconnecter(client, raison);
        }
    }
}
