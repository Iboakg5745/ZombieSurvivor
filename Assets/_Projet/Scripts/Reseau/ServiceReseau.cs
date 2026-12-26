using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using ZombieSurvivor.Coeur;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Reseau
{
    public enum TypeEvenement
    {
        /// <summary>Chez l'hôte : un joueur accepté. Les octets sont sa demande de connexion.</summary>
        Arrivee,

        /// <summary>Chez l'hôte : un joueur est parti, ou sa connexion est perdue.</summary>
        Depart,
        Message,

        /// <summary>Chez l'invité : l'hôte a accepté.</summary>
        Connecte,

        /// <summary>Chez l'invité : fin de la connexion, avec sa raison en clair.</summary>
        Coupure
    }

    public struct EvenementReseau
    {
        public TypeEvenement Type;

        /// <summary>Numéro de la connexion : 1 et plus pour les invités, 0 pour l'hôte.</summary>
        public int Client;
        public byte[] Octets;
        public int Longueur;
        public string Raison;
    }

    /// <summary>
    /// Connexion directe en UDP entre l'hôte et ses invités. Ne connaît que des octets : les règles du jeu sont
    /// ailleurs. Tout ce qui arrive attend dans une file, lue par <see cref="Suivant"/> au moment choisi.
    /// </summary>
    public sealed class ServiceReseau
    {
        /// <summary>Taille maximale d'un message non fiable : un seul paquet, jamais découpé en route.</summary>
        public const int LongueurLegere = 1200;

        // Distingue nos raisons de celles que NGO écrit lui-même, en anglais.
        const char k_Marque = '§';

        readonly Queue<EvenementReseau> m_Evenements = new();
        readonly Stack<byte[]> m_Libres = new();
        readonly Dictionary<ulong, byte[]> m_Acceptes = new();
        readonly HashSet<ulong> m_Presents = new();
        readonly FileMessages m_SortieFiable = new();
        readonly FileMessages m_SortieLegere = new();
        NetworkManager m_Reseau;
        UnityTransport m_Transport;
        Task<IPAddress[]> m_Recherche;
        (string Adresse, ushort Port, byte[] Demande) m_Cible;
        byte[] m_EnLecture;
        bool m_Connecte;

        /// <summary>Essais : retard et retard variable ajoutés à l'envoi, en secondes, et part des messages légers perdus.</summary>
        public double Retard, Gigue, Perte;

        public bool EstHote { get; private set; }
        public ushort Port { get; private set; }

        /// <summary>Délai avant de déclarer un hôte injoignable, en secondes.</summary>
        public float DelaiConnexion = 8f;

        /// <summary>Ouvre ce PC aux invités, sur toutes ses connexions.</summary>
        /// <param name="examiner">Reçoit la demande d'un invité. Renvoie null pour accepter, sinon la raison du refus.</param>
        public bool Ouvrir(ushort port, Func<byte[], string> examiner, out string erreur)
        {
            Fermer(null);
            erreur = VerifierPort(port);
            if (erreur != null)
                return false;

            var reseau = Creer();
            m_Transport.SetConnectionData(true, "127.0.0.1", port, "0.0.0.0");
            reseau.ConnectionApprovalCallback = (demande, reponse) =>
            {
                var refus = examiner(demande.Payload);
                reponse.Approved = refus == null;
                reponse.CreatePlayerObject = false;
                reponse.Reason = refus == null ? null : k_Marque + refus;
                if (refus == null)
                    m_Acceptes[demande.ClientNetworkId] = demande.Payload;
            };
            reseau.OnClientConnectedCallback += SiActuel(reseau, Arriver);
            reseau.OnClientDisconnectCallback += SiActuel(reseau, Partir);
            if (!reseau.StartServer())
            {
                Detruire();
                erreur = $"Impossible d'ouvrir la partie sur le port {port} (UDP).";
                return false;
            }
            Ecouter(reseau);
            EstHote = true;
            Port = port;
            return true;
        }

        /// <summary>
        /// Rejoint un hôte. Le résultat arrive par <see cref="Suivant"/> : <see cref="TypeEvenement.Connecte"/>
        /// ou <see cref="TypeEvenement.Coupure"/>.
        /// </summary>
        /// <param name="adresse">Adresse IP ou nom de domaine.</param>
        public void Rejoindre(string adresse, ushort port, byte[] demande)
        {
            Fermer(null);
            m_Cible = (adresse, port, demande);
            if (IPAddress.TryParse(adresse, out _))
                Connecter(adresse);
            else
                m_Recherche = Dns.GetHostAddressesAsync(adresse);
        }

        /// <summary>À appeler une fois par image, avant de lire les événements.</summary>
        public void Actualiser(double heure)
        {
            if (m_Recherche is { IsCompleted: true })
            {
                var recherche = m_Recherche;
                m_Recherche = null;
                // L'hôte écoute en IPv4 : cette adresse d'abord quand le domaine a les deux.
                var trouvee = recherche.IsCompletedSuccessfully
                    ? recherche.Result.OrderBy(a => a.AddressFamily != AddressFamily.InterNetwork).FirstOrDefault()
                    : null;
                if (trouvee != null)
                    Connecter(trouvee.ToString());
                else
                    Couper($"Adresse introuvable : « {m_Cible.Adresse} ».");
            }

            while (m_SortieFiable.Retirer(heure, out var client, out var octets, out var longueur))
                EnvoyerMaintenant(client, octets, longueur, true);
            while (m_SortieLegere.Retirer(heure, out var client, out var octets, out var longueur))
                EnvoyerMaintenant(client, octets, longueur, false);
        }

        /// <summary>Prochain événement, dans l'ordre. Ses octets ne valent que jusqu'au prochain appel.</summary>
        public bool Suivant(out EvenementReseau evenement)
        {
            if (m_EnLecture != null)
                m_Libres.Push(m_EnLecture);
            m_EnLecture = null;
            if (!m_Evenements.TryDequeue(out evenement))
                return false;
            if (evenement.Type == TypeEvenement.Message)
                m_EnLecture = evenement.Octets;
            return true;
        }

        /// <param name="client">Invité destinataire. Ignoré chez un invité : tout va à l'hôte.</param>
        /// <param name="fiable">Vrai : arrive toujours, et dans l'ordre. Faux : peut se perdre.</param>
        public void Envoyer(int client, byte[] octets, int longueur, bool fiable, double heure)
        {
            if (Retard <= 0d && Gigue <= 0d && Perte <= 0d)
            {
                EnvoyerMaintenant(client, octets, longueur, fiable);
                return;
            }
            var sortie = fiable ? m_SortieFiable : m_SortieLegere;
            (sortie.Retard, sortie.Gigue, sortie.Perte) = (Retard, Gigue, Perte);
            sortie.Deposer(client, octets, longueur, fiable, heure);
        }

        /// <summary>Chez l'hôte : renvoie un invité, avec une raison qu'il verra.</summary>
        public void Deconnecter(int client, string raison)
        {
            if (EstHote && m_Presents.Contains((ulong)client))
                m_Reseau.DisconnectClient((ulong)client, k_Marque + raison);
        }

        /// <summary>Aller-retour avec l'autre côté, en millisecondes. Chez l'hôte, avec cet invité.</summary>
        public int Ping(int client = 0) =>
            m_Transport != null && m_Reseau.IsListening ? (int)m_Transport.GetCurrentRtt((ulong)client) : 0;

        /// <summary>Ferme la connexion. Les invités reçoivent la raison ; aucun événement n'arrive plus ici.</summary>
        public void Fermer(string raison)
        {
            m_Recherche = null;
            if (m_Reseau != null)
            {
                if (EstHote)
                {
                    foreach (var client in m_Presents)
                        m_Reseau.DisconnectClient(client, k_Marque + raison);
                }
                Detruire();
            }
            m_Acceptes.Clear();
            m_Presents.Clear();
            m_Evenements.Clear();
            m_SortieFiable.Vider();
            m_SortieLegere.Vider();
        }

        NetworkManager Creer()
        {
            var objet = new GameObject("Réseau"); // à la racine : NGO refuse de démarrer sous un autre objet
            m_Transport = objet.AddComponent<UnityTransport>();
            m_Transport.ConnectTimeoutMS = 500;
            m_Transport.MaxConnectAttempts = Mathf.Max(1, Mathf.CeilToInt(DelaiConnexion * 2f));
            m_Transport.DisconnectTimeoutMS = 10000;
            m_Transport.MaxPacketQueueSize = 512; // une image très longue ne doit pas perdre les paquets de tout le monde
            m_Reseau = objet.AddComponent<NetworkManager>();
            m_Reseau.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = m_Transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ForceSamePrefabs = false
            };
            return m_Reseau;
        }

        void Connecter(string adresse)
        {
            var reseau = Creer();
            m_Transport.SetConnectionData(true, adresse, m_Cible.Port);
            reseau.NetworkConfig.ConnectionData = m_Cible.Demande;
            reseau.OnClientConnectedCallback += SiActuel(reseau, _ =>
            {
                m_Connecte = true;
                m_Evenements.Enqueue(new EvenementReseau { Type = TypeEvenement.Connecte });
            });
            var couper = SiActuel(reseau, _ => Couper(null));
            reseau.OnClientDisconnectCallback += couper;
            reseau.OnClientStopped += _ => couper(0);
            if (reseau.StartClient())
                Ecouter(reseau);
            else
                Couper($"Adresse incorrecte : « {m_Cible.Adresse} ».");
        }

        /// <summary>
        /// Arrête la connexion actuelle. NGO finit à la fin de l'image, pour envoyer les derniers messages :
        /// son objet est détruit à ce moment-là, sans plus rien nous dire.
        /// </summary>
        void Detruire()
        {
            var reseau = m_Reseau;
            m_Reseau = null;
            m_Transport = null;
            EstHote = m_Connecte = false;
            Port = 0;
            if (reseau == null)
                return;

            reseau.OnServerStopped += _ => Object.Destroy(reseau.gameObject);
            reseau.OnClientStopped += _ => Object.Destroy(reseau.gameObject);
            if (reseau.IsServer || reseau.IsClient)
                reseau.Shutdown();
            else
                Object.Destroy(reseau.gameObject);
        }

        /// <summary>Une connexion fermée vit encore jusqu'à la fin de l'image : elle ne doit pas agir sur la suivante.</summary>
        Action<ulong> SiActuel(NetworkManager reseau, Action<ulong> suite) => client =>
        {
            if (reseau == m_Reseau)
                suite(client);
        };

        void Ecouter(NetworkManager reseau) => reseau.CustomMessagingManager.OnUnnamedMessage += (client, lecteur) =>
        {
            if (reseau == m_Reseau)
                Recevoir(client, lecteur);
        };

        void Arriver(ulong client)
        {
            if (!m_Acceptes.Remove(client, out var demande))
                return;
            m_Presents.Add(client);
            m_Evenements.Enqueue(new EvenementReseau
            {
                Type = TypeEvenement.Arrivee, Client = (int)client, Octets = demande, Longueur = demande.Length
            });
        }

        void Partir(ulong client)
        {
            m_Acceptes.Remove(client);
            if (m_Presents.Remove(client))
                m_Evenements.Enqueue(new EvenementReseau { Type = TypeEvenement.Depart, Client = (int)client });
        }

        void Recevoir(ulong client, FastBufferReader lecteur)
        {
            var longueur = lecteur.Length - lecteur.Position;
            var octets = m_Libres.Count > 0 ? m_Libres.Pop() : new byte[2048];
            if (octets.Length < longueur)
                octets = new byte[longueur];
            lecteur.ReadBytesSafe(ref octets, longueur);
            m_Evenements.Enqueue(new EvenementReseau
            {
                Type = TypeEvenement.Message, Client = (int)client, Octets = octets, Longueur = longueur
            });
        }

        void EnvoyerMaintenant(int client, byte[] octets, int longueur, bool fiable)
        {
            if (m_Reseau == null || m_Reseau.ShutdownInProgress || !(EstHote ? m_Presents.Contains((ulong)client) : m_Connecte))
                return;
            if (!fiable && longueur > LongueurLegere)
                throw new ArgumentException($"Message léger de {longueur} octets : {LongueurLegere} au maximum.");

            using var message = new FastBufferWriter(longueur, Allocator.Temp);
            message.WriteBytesSafe(octets, longueur);
            m_Reseau.CustomMessagingManager.SendUnnamedMessage(
                EstHote ? (ulong)client : NetworkManager.ServerClientId, message,
                fiable ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.Unreliable);
        }

        /// <summary>Chez l'invité : annonce la fin de la connexion.</summary>
        void Couper(string raison)
        {
            raison ??= RaisonCoupure();
            Detruire();
            m_Evenements.Enqueue(new EvenementReseau { Type = TypeEvenement.Coupure, Raison = raison });
        }

        string RaisonCoupure()
        {
            var raison = m_Reseau.DisconnectReason;
            if (!string.IsNullOrEmpty(raison) && raison[0] == k_Marque)
                return raison[1..];
            if (m_Connecte)
            {
                return m_Transport.DisconnectEvent == NetworkTransport.DisconnectEvents.ClosedByRemote
                    ? "L'hôte a quitté la partie."
                    : "Connexion perdue : l'hôte ne répond plus.";
            }
            return m_Transport.DisconnectEvent == NetworkTransport.DisconnectEvents.ClosedByRemote
                ? "L'hôte a refusé la connexion sans donner de raison. Vos versions du jeu sont peut-être différentes."
                : $"Serveur injoignable : {m_Cible.Adresse}, port {m_Cible.Port} (UDP). Vérifie l'adresse, "
                  + "que la partie est ouverte, et le pare-feu ou la box de l'hôte.";
        }

        /// <summary>Essaie le port avant NGO, dont l'échec remplit le journal d'erreurs.</summary>
        static string VerifierPort(ushort port)
        {
            try
            {
                using var essai = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                essai.ExclusiveAddressUse = true;
                essai.Bind(new IPEndPoint(IPAddress.Any, port));
                return null;
            }
            catch (SocketException erreur)
            {
                return erreur.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? $"Le port {port} (UDP) est déjà utilisé sur ce PC. Choisis-en un autre."
                    : $"Windows refuse le port {port} (UDP). Choisis-en un autre.";
            }
        }
    }
}
