using System.Globalization;
using UnityEngine.UIElements;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Interface
{
    /// <summary>Rejoindre un ami par son adresse. Se rouvre avec la raison quand la connexion échoue.</summary>
    public sealed class EcranRejoindre : Ecran
    {
        readonly TextField m_Pseudo;
        readonly TextField m_Adresse;
        readonly TextField m_Port;
        readonly Label m_Message;
        readonly Label m_TitreAdresses;
        readonly VisualElement m_Adresses;

        protected override VisualElement Premier => m_Adresse;

        public EcranRejoindre(Menus menus) : base(menus, "ecranRejoindre")
        {
            m_Pseudo = Champ("pseudoRejoindre", DemandeConnexion.PseudoMaximum, Valider);
            m_Adresse = Champ("adresse", 253, Valider);
            m_Port = Champ("portRejoindre", 5, Valider);
            m_Message = Trouver<Label>("messageRejoindre");
            m_TitreAdresses = Trouver<Label>("titreAdresses");
            m_Adresses = Trouver<VisualElement>("adresses");
            Bouton("validerRejoindre", Valider);
            Bouton("retourRejoindre", Retour);
        }

        protected override void Ouvrir()
        {
            var options = Jeu.Options;
            m_Pseudo.value = options.pseudo;
            if (string.IsNullOrEmpty(m_Adresse.value) && options.adresses.Count > 0)
                m_Adresse.value = options.adresses[0];
            if (string.IsNullOrEmpty(m_Port.value))
                m_Port.value = AdressesReseau.PortParDefaut.ToString(CultureInfo.InvariantCulture);
            Dire(m_Message, Jeu.Message);

            m_Adresses.Clear();
            m_TitreAdresses.EnableInClassList("cache", options.adresses.Count == 0);
            foreach (var adresse in options.adresses)
            {
                var bouton = new Button(() => m_Adresse.value = adresse) { text = adresse };
                bouton.AddToClassList("bouton");
                bouton.AddToClassList("adresse");
                m_Adresses.Add(bouton);
            }
        }

        void Valider()
        {
            if (!Textes.LirePort(m_Port.value, out var portSaisi))
            {
                Dire(m_Message, Textes.PortInvalide);
                return;
            }
            if (!AdressesReseau.Lire(m_Adresse.value, portSaisi, out var adresse, out var port))
            {
                Dire(m_Message, "Adresse illisible. Exemples : 192.168.1.20, monserveur.fr, 88.12.34.56:7777.");
                return;
            }
            Jeu.Options.pseudo = DemandeConnexion.Nettoyer(m_Pseudo.value);
            Jeu.Options.RetenirAdresse(Textes.Adresse(adresse, port));
            Jeu.Options.Enregistrer();
            Jeu.Rejoindre(adresse, port);
        }
    }
}
