using System.IO;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Partie
{
    // Lecture et envoi des messages.
    public sealed partial class ServeurPartie
    {
        /// <summary>Une fiche change souvent en combat : pas plus d'un envoi par dixième de seconde et par joueur.</summary>
        const double k_PeriodeFiche = 0.1d;

        readonly TamponEcriture m_Message = new();
        readonly TamponLecture m_Lecture = new();
        double m_ProchainsEnnemis;
        double m_ProchainesPoses;

        /// <summary>Traite un message d'un joueur. Un message abîmé ou inconnu est ignoré.</summary>
        public void Recevoir(int client, byte[] octets, int longueur)
        {
            var joueur = Trouver(client);
            if (joueur == null)
                return;
            try
            {
                Traiter(joueur, m_Lecture.Lire(octets, longueur));
            }
            catch (InvalidDataException)
            {
                // Rien à défaire : chaque message est lu en entier avant d'agir.
            }
        }

        void Traiter(JoueurServeur joueur, TamponLecture message)
        {
            var type = (VersServeur)message.Octet();
            if (type == VersServeur.Pret)
            {
                RecevoirPret(joueur, message.Identifiant());
                return;
            }
            if (!joueur.Pret)
                return; // reste d'une partie précédente, encore en route

            switch (type)
            {
                case VersServeur.Pose:
                    RecevoirPose(joueur, message);
                    break;
                case VersServeur.Geste:
                    RecevoirGeste(joueur, message);
                    break;
                case VersServeur.Tir:
                    RecevoirTir(joueur, message);
                    break;
                case VersServeur.Couteau:
                    RecevoirCouteau(joueur, message);
                    break;
                case VersServeur.Utiliser:
                    RecevoirUtiliser(joueur, message);
                    break;
                case VersServeur.Reanimer:
                    var numero = message.Octet();
                    RecevoirReanimer(joueur, numero, message.Booleen());
                    break;
                case VersServeur.Jeter:
                    RecevoirJeter(joueur, message);
                    break;
                case VersServeur.Ramasser:
                    RecevoirRamasser(joueur, message);
                    break;
                case VersServeur.Lancer:
                    RecevoirLancer(joueur, message);
                    break;
                case VersServeur.Donner:
                    RecevoirDonner(joueur, message);
                    break;
                case VersServeur.Marquer:
                    RecevoirMarquer(joueur, message);
                    break;
            }
        }

        void RecevoirPose(JoueurServeur joueur, TamponLecture message)
        {
            var placement = message.Octet();
            var heure = message.Naturel();
            var pose = PoseJoueur.Lire(message);
            if (placement != joueur.Placement || heure <= joueur.HeurePose || !joueur.Fiche.EnVie)
                return;
            joueur.HeurePose = heure;
            joueur.Pose = pose;
        }

        /// <summary>Note qu'une fiche a changé. Urgent : à envoyer dès cette image.</summary>
        static void Changer(JoueurServeur joueur, bool urgent = false)
        {
            joueur.Modifiee = true;
            joueur.Urgente |= urgent;
        }

        void EnvoyerEtats()
        {
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Modifiee || !joueur.Urgente && m_Heure < joueur.ProchaineFiche)
                    continue;
                EnvoyerFiche(joueur);
            }

            if (m_Heure >= m_ProchainesPoses)
            {
                m_ProchainesPoses = Suivante(m_ProchainesPoses, PeriodePoses);
                EnvoyerPoses();
            }
            if (m_Heure >= m_ProchainsEnnemis)
            {
                m_ProchainsEnnemis = Suivante(m_ProchainsEnnemis, PeriodeEnnemis);
                EnvoyerEnnemis();
            }
        }

        void EnvoyerFiche(JoueurServeur joueur)
        {
            joueur.Modifiee = joueur.Urgente = false;
            joueur.ProchaineFiche = m_Heure + k_PeriodeFiche;
            Message(VersClient.Fiche);
            joueur.Fiche.Ecrire(m_Message);
            Diffuser(true);
        }

        /// <summary>Garde un rythme régulier quelle que soit la durée des images, sans rattraper un long arrêt.</summary>
        double Suivante(double prevue, double periode) => prevue + periode > m_Heure ? prevue + periode : m_Heure + periode;

        void EnvoyerPoses()
        {
            var nombre = 0;
            foreach (var joueur in m_Joueurs)
                nombre += joueur.Fiche.EnVie && joueur.HeurePose > 0 ? 1 : 0;
            if (nombre == 0)
                return;

            Message(VersClient.Poses).Octet((byte)nombre);
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Fiche.EnVie || joueur.HeurePose == 0)
                    continue;
                m_Message.Octet(joueur.Fiche.Numero).Naturel(joueur.HeurePose);
                joueur.Pose.Ecrire(m_Message);
            }
            Diffuser(false);
        }

        /// <summary>
        /// Tous les ennemis vivants dans un seul message, qui tient dans un paquet : 13 octets, puis 10 par ennemi.
        /// Envoyé même sans ennemi, car il donne aussi l'heure du serveur.
        /// </summary>
        void EnvoyerEnnemis()
        {
            Message(VersClient.Ennemis).Temps(m_Heure).Court(m_Round.Restants).Octet((byte)m_Ennemis.Vivants);
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (m_Ennemis.EstVivant(id))
                    m_Ennemis.Etat(id).Ecrire(m_Message);
            }
            Diffuser(false);
        }

        void DiffuserRound()
        {
            Message(VersClient.Round);
            m_Round.Ecrire(m_Message);
            Diffuser(true);
        }

        /// <summary>Tout l'état de la partie. Le joueur oublie ce qu'il savait et repart de là.</summary>
        void EnvoyerBienvenue(JoueurServeur joueur)
        {
            var map = m_Map.Definition;
            Message(VersClient.Bienvenue).Identifiant(Id).Octet(joueur.Fiche.Numero).Temps(m_Heure)
                .Texte(map.id).Texte(map.nom).Entier(map.version).Texte(m_Map.Empreinte);
            m_Round.Ecrire(m_Message);
            m_Message.Octet((byte)m_Joueurs.Count);
            foreach (var autre in m_Joueurs)
                autre.Fiche.Ecrire(m_Message);
            m_Monde.Ecrire(m_Message);
            m_Message.Octet((byte)m_AuSol.Count);
            foreach (var chose in m_AuSol)
                chose.Ecrire(m_Message);
            m_Message.Octet((byte)m_Projectiles.Count);
            foreach (var projectile in m_Projectiles)
                projectile.Donnees.Ecrire(m_Message);
            Envoyer(joueur, true);
        }

        /// <summary>Faux si cette demande a déjà été traitée. Un achat ou un ramassage ne peut pas compter deux fois.</summary>
        static bool NouvelleDemande(JoueurServeur joueur, ushort numero)
        {
            if ((short)(numero - joueur.DerniereDemande) <= 0)
                return false;
            joueur.DerniereDemande = numero;
            return true;
        }

        /// <param name="objet">Objet de la map concerné, ou <see cref="Personne"/>.</param>
        /// <param name="emplacement">Emplacement de l'arme à prendre en main si la réponse est oui, ou <see cref="Personne"/>.</param>
        void Repondre(JoueurServeur joueur, ReponseServeur reponse, byte objet = Personne, byte emplacement = Personne)
        {
            if (joueur.Modifiee)
                EnvoyerFiche(joueur); // avant la réponse : le joueur prend tout de suite en main ce qu'il vient de recevoir
            Message(VersClient.Reponse).Octet((byte)reponse).Octet(objet)
                .Octet(reponse == ReponseServeur.Accepte ? emplacement : Personne);
            Envoyer(joueur, true);
        }

        TamponEcriture Message(VersClient type) => m_Message.Vider().Octet((byte)type);

        void Envoyer(JoueurServeur joueur, bool fiable)
        {
            if (joueur.Client >= 0)
                m_Envoi.Envoyer(joueur.Client, m_Message, fiable);
        }

        /// <summary>
        /// Envoie à tous. Un joueur qui charge encore la map reçoit seulement le fiable, qu'il garde de côté :
        /// les positions ne lui serviraient à rien.
        /// </summary>
        void Diffuser(bool fiable, JoueurServeur sauf = null)
        {
            foreach (var joueur in m_Joueurs)
            {
                if (joueur != sauf && (fiable || joueur.Pret))
                    Envoyer(joueur, fiable);
            }
        }
    }
}
