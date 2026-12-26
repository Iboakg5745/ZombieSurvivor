using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ZombieSurvivor.Reseau
{
    /// <summary>Lecture des adresses tapées par les joueurs, et adresses de ce PC.</summary>
    public static class AdressesReseau
    {
        public const ushort PortParDefaut = 7777;

        /// <summary>
        /// Lit « 192.168.1.20 », « monserveur.fr:7778 » ou « [2a01::1]:7777 ». Un port collé à l'adresse
        /// passe avant l'autre : on peut coller tel quel ce qu'un ami a envoyé.
        /// </summary>
        public static bool Lire(string texte, ushort portSinon, out string adresse, out ushort port)
        {
            adresse = (texte ?? string.Empty).Trim();
            port = portSinon;
            var finPort = adresse.LastIndexOf(':');
            // Plusieurs « : » sans crochets : une adresse IPv6 seule, sans port.
            if (finPort >= 0 && (adresse.IndexOf(':') == finPort || adresse[..finPort].EndsWith("]")))
            {
                if (!ushort.TryParse(adresse[(finPort + 1)..], out port) || port == 0)
                    return false;
                adresse = adresse[..finPort];
            }
            adresse = adresse.Trim('[', ']', ' ');
            return port != 0 && System.Uri.CheckHostName(adresse) != System.UriHostNameType.Unknown;
        }

        /// <summary>Adresses IPv4 de ce PC, les plus utiles d'abord : celles d'une connexion reliée à une box.</summary>
        public static List<string> Locales()
        {
            var trouvees = new List<(bool Box, string Adresse)>();
            foreach (var carte in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (carte.OperationalStatus != OperationalStatus.Up
                    || carte.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                var proprietes = carte.GetIPProperties();
                var box = proprietes.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                    && !g.Address.Equals(System.Net.IPAddress.Any));
                foreach (var adresse in proprietes.UnicastAddresses)
                {
                    if (adresse.Address.AddressFamily == AddressFamily.InterNetwork)
                        trouvees.Add((box, adresse.Address.ToString()));
                }
            }
            return trouvees.OrderByDescending(a => a.Box).ThenBy(a => a.Adresse.StartsWith("169.254."))
                .Select(a => a.Adresse).Distinct().ToList();
        }
    }
}
