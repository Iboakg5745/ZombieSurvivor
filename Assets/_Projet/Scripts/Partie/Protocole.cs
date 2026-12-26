using System;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    /// <summary>Messages d'un joueur vers le serveur. Premier octet de chaque message.</summary>
    public enum VersServeur : byte
    {
        /// <summary>Map chargée : le joueur peut apparaître.</summary>
        Pret,
        Pose,
        Geste,
        Tir,
        Couteau,
        Utiliser,
        Reanimer,
        Jeter,
        Ramasser,

        /// <summary>Lance une grenade ou un équipement.</summary>
        Lancer,

        /// <summary>Donne des points à un joueur.</summary>
        Donner,
        Marquer
    }

    /// <summary>Messages du serveur vers un joueur. Premier octet de chaque message.</summary>
    public enum VersClient : byte
    {
        /// <summary>Début d'une partie : tout l'état nécessaire. Remplace tout ce que le joueur savait.</summary>
        Bienvenue,
        Fiche,
        Round,
        Objet,
        Poses,
        Ennemis,
        EnnemiMort,
        Tir,
        Blessure,
        Placement,
        Reponse,

        /// <summary>Une chose est tombée au sol, puis n'y est plus.</summary>
        SolPose,
        SolRetire,

        /// <summary>Courant, bonus, défi et brouillard.</summary>
        Monde,
        Annonce,

        /// <summary>Un projectile part, puis explose ou disparaît.</summary>
        Projectile,
        Explosion,
        ProjectileRetire,
        Marque
    }

    /// <summary>Réponse à une demande d'achat ou d'utilisation.</summary>
    public enum ReponseServeur : byte
    {
        Accepte,
        PointsInsuffisants,
        DejaOuvert,
        MunitionsPleines,
        TropLoin,
        Impossible,

        /// <summary>Un autre joueur a été plus rapide, ou la chose a disparu.</summary>
        DejaPris,

        /// <summary>Porte qu'aucun achat n'ouvre.</summary>
        Verrouille,
        SansCourant,

        /// <summary>L'arme de la caisse est à celui qui a payé.</summary>
        PasAToi,
        DejaPossede,
        TropDAtouts,
        MainVide,
        NiveauMaximal,

        /// <summary>Piège ou mortier en marche, ou qui se recharge.</summary>
        PasPret,
        PiecesManquantes,
        ProchainRound,

        /// <summary>Le mortier ne voit aucun ennemi loin des joueurs.</summary>
        SansCible
    }

    public enum PhaseRound : byte
    {
        /// <summary>Partie à plusieurs pas encore lancée par l'hôte : on se retrouve et on se promène.</summary>
        Salon,

        /// <summary>Compte à rebours avant le prochain round.</summary>
        Attente,
        EnCours,

        /// <summary>Plus aucun joueur debout : la partie est finie.</summary>
        Termine
    }

    public struct EtatRound
    {
        public ushort Numero;
        public PhaseRound Phase;

        /// <summary>Ennemis à tuer dans ce round, et ceux qui restent.</summary>
        public ushort Total;
        public ushort Restants;

        /// <summary>Heure du serveur où commence le prochain round. Zéro tant qu'elle n'est pas fixée.</summary>
        public double Echeance;

        public void Ecrire(TamponEcriture message) => message
            .Court(Numero).Octet((byte)Phase).Court(Total).Court(Restants).Temps(Echeance);

        public static EtatRound Lire(TamponLecture message) => new()
        {
            Numero = message.Court(),
            Phase = (PhaseRound)message.Octet(),
            Total = message.Court(),
            Restants = message.Court(),
            Echeance = message.Temps()
        };
    }

    /// <summary>Ce qu'un joueur envoie pour entrer dans une partie.</summary>
    public sealed class DemandeConnexion
    {
        /// <summary>À augmenter à chaque changement des messages.</summary>
        public const int Protocole = 3;
        public const int PseudoMaximum = 20;

        public string Version;
        public Guid Joueur;
        public string Pseudo;

        public static string VersionDuJeu(string versionApplication) => $"{versionApplication}/{Protocole}";

        /// <summary>Enlève ce qui casserait l'affichage. Un pseudo vide devient « Joueur ».</summary>
        public static string Nettoyer(string pseudo)
        {
            var propre = new System.Text.StringBuilder(PseudoMaximum);
            foreach (var c in pseudo ?? string.Empty)
            {
                if (!char.IsControl(c) && c is not ('<' or '>') && propre.Length < PseudoMaximum)
                    propre.Append(c);
            }
            var texte = propre.ToString().Trim();
            return texte.Length == 0 ? "Joueur" : texte;
        }

        public byte[] EnOctets()
        {
            var message = new TamponEcriture().Texte(Version).Identifiant(Joueur).Texte(Pseudo);
            var octets = new byte[message.Longueur];
            Array.Copy(message.Octets, octets, message.Longueur);
            return octets;
        }

        /// <exception cref="System.IO.InvalidDataException">Demande abîmée ou d'un autre jeu.</exception>
        public static DemandeConnexion Lire(byte[] octets)
        {
            var message = new TamponLecture().Lire(octets, octets.Length);
            return new DemandeConnexion
            {
                Version = message.Texte(64),
                Joueur = message.Identifiant(),
                Pseudo = Nettoyer(message.Texte())
            };
        }
    }
}
