using System;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Un ami qui rejoint la partie de ce jeu par le vrai réseau, sans second programme ni affichage.</summary>
    public sealed class AmiSimule : ILienServeur
    {
        readonly ServiceReseau m_Reseau = new();
        readonly MaitreDuJeu m_Jeu;

        public ClientPartie Client { get; private set; }
        public string Coupure { get; private set; }

        /// <summary>Où il se tient.</summary>
        public Vector3 Pieds;

        public AmiSimule(MaitreDuJeu jeu, ushort port, string pseudo)
        {
            m_Jeu = jeu;
            m_Reseau.Rejoindre("127.0.0.1", port, new DemandeConnexion
            {
                Version = DemandeConnexion.VersionDuJeu(Application.version),
                Joueur = Guid.NewGuid(),
                Pseudo = pseudo
            }.EnOctets());
        }

        /// <summary>Une fois par image.</summary>
        public void Avancer()
        {
            var heure = Time.timeAsDouble;
            m_Reseau.Actualiser(heure);
            while (m_Reseau.Suivant(out var evenement))
            {
                if (evenement.Type == TypeEvenement.Coupure)
                    Coupure = evenement.Raison;
                else if (evenement.Type == TypeEvenement.Message)
                    Recevoir(evenement.Octets, evenement.Longueur, heure);
            }
            Client?.EnvoyerPose(new PoseJoueur
            {
                Pieds = Pieds,
                Tete = Vector3.up * 1.65f,
                RotationTete = Quaternion.identity,
                RotationGauche = Quaternion.identity,
                RotationDroite = Quaternion.identity,
                RotationArme = Quaternion.identity
            }, heure);
        }

        public void Partir() => m_Reseau.Fermer(null);

        void ILienServeur.Envoyer(TamponEcriture message, bool fiable) =>
            m_Reseau.Envoyer(0, message.Octets, message.Longueur, fiable, Time.timeAsDouble);

        void Recevoir(byte[] octets, int longueur, double heure)
        {
            if (!ClientPartie.EstBienvenue(octets, longueur))
            {
                Client.Recevoir(new TamponLecture().Lire(octets, longueur), heure);
                return;
            }
            Client = new ClientPartie(this, m_Jeu.Contenu.armes, octets, longueur, heure);
            Client.Placement += (pieds, _) => Pieds = pieds;
            Client.EnvoyerPret();
        }
    }
}
