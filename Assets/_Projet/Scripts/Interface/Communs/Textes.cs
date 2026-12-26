using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Interface
{
    /// <summary>Phrases et formats communs à plusieurs écrans.</summary>
    public static class Textes
    {
        public const string PortInvalide = "Le port est un nombre entre 1 et 65535. 7777 convient presque toujours.";

        public const string AidePareFeu =
            "Si Windows demande l'autorisation du pare-feu, accepte. Par Internet, ouvre aussi ce port UDP sur ta box, "
            + "vers ce PC, et donne ton adresse publique.";

        static readonly NumberFormatInfo s_Nombres = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "," };

        public static string Nombre(int valeur) => valeur.ToString("#,0", s_Nombres);

        public static string Nombre(float valeur, string format) => valeur.ToString(format, s_Nombres);

        public static string Compter(int nombre, string un, string plusieurs) => $"{Nombre(nombre)} {(nombre < 2 ? un : plusieurs)}";

        public static bool LirePort(string texte, out ushort port) =>
            ushort.TryParse(texte?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port > 0;

        /// <summary>Adresse à retenir : le port n'y figure que s'il n'est pas celui d'origine.</summary>
        public static string Adresse(string adresse, ushort port)
        {
            if (port == AdressesReseau.PortParDefaut)
                return adresse;
            return adresse.Contains(':') ? $"[{adresse}]:{port}" : $"{adresse}:{port}";
        }

        /// <summary>Ce que l'hôte donne à ses amis. Lit les cartes réseau : à ne pas appeler à chaque image.</summary>
        public static string AdressesHote(ushort port)
        {
            var adresses = AdressesReseau.Locales();
            var texte = new StringBuilder();
            texte.Append(adresses.Count > 1 ? "Adresses de ce PC : " : "Adresse de ce PC : ");
            texte.Append(adresses.Count == 0 ? "aucun réseau trouvé" : Lister(adresses));
            return texte.Append("\nPort : ").Append(port).Append(" (UDP)").ToString();
        }

        public static string Situation(FicheJoueur fiche) => !fiche.Connecte ? "Déconnecté" : fiche.Situation switch
        {
            SituationJoueur.Debout => "Debout",
            SituationJoueur.ATerre => "À terre",
            SituationJoueur.Mort => "Mort",
            _ => "En attente"
        };

        /// <summary>Pourquoi le serveur a refusé un achat ou une ouverture.</summary>
        public static string Refus(ReponseServeur reponse) => reponse switch
        {
            ReponseServeur.PointsInsuffisants => "Pas assez de points",
            ReponseServeur.DejaOuvert => "Déjà ouvert",
            ReponseServeur.MunitionsPleines => "Munitions déjà au maximum",
            ReponseServeur.TropLoin => "Trop loin",
            ReponseServeur.DejaPris => "Trop tard, il n'y a plus rien ici",
            _ => "Impossible maintenant"
        };

        static string Lister(List<string> adresses)
        {
            const int maximum = 3; // une carte virtuelle par logiciel : la liste entière n'aiderait pas
            return string.Join(", ", adresses.GetRange(0, System.Math.Min(maximum, adresses.Count)));
        }
    }
}
