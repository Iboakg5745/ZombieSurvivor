using System.Globalization;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Ouvrir aux amis la partie en cours, puis leur donner l'adresse.</summary>
    public sealed class EcranOuvrir : Ecran
    {
        readonly TextField m_Port;
        readonly Label m_Titre;
        readonly Label m_Message;
        readonly Label m_Aide;
        readonly Button m_Valider;
        readonly Button m_Retour;

        protected override VisualElement Premier => Jeu.Liaison.EstOuverte ? m_Retour : m_Valider;

        public EcranOuvrir(Menus menus) : base(menus, "ecranOuvrir")
        {
            m_Port = Champ("portOuvrir", 5, Valider);
            m_Titre = Trouver<Label>("titreOuvrir");
            m_Message = Trouver<Label>("messageOuvrir");
            m_Aide = Trouver<Label>("aideOuvrir");
            m_Valider = Bouton("validerOuvrir", Valider);
            m_Retour = Bouton("retourOuvrir", Retour);
        }

        protected override void Ouvrir()
        {
            m_Port.value = Jeu.Options.port.ToString(CultureInfo.InvariantCulture);
            Dire(m_Message, null);
            Decrire();
        }

        void Decrire()
        {
            var ouverte = Jeu.Liaison.EstOuverte;
            m_Titre.text = ouverte ? "Partie ouverte" : "Ouvrir aux amis";
            m_Port.EnableInClassList("cache", ouverte);
            m_Valider.EnableInClassList("cache", ouverte);
            m_Aide.text = ouverte
                ? $"{Textes.AdressesHote(Jeu.Liaison.Reseau.Port)}\n\n{Textes.AidePareFeu}"
                : $"Une fois ouverte, la partie ne s'arrête plus pendant les menus.\n\n{Textes.AidePareFeu}";
        }

        void Valider()
        {
            if (!Textes.LirePort(m_Port.value, out var port))
            {
                Dire(m_Message, Textes.PortInvalide);
                return;
            }
            if (!Jeu.OuvrirAuxAmis(port, out var erreur))
            {
                Dire(m_Message, erreur);
                return;
            }
            Jeu.Options.port = port;
            Jeu.Options.Enregistrer();
            Dire(m_Message, null);
            Decrire();
            m_Retour.Focus();
        }
    }
}
