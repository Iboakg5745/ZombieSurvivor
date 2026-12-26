using System.Globalization;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>Ouvrir une partie à plusieurs depuis le menu.</summary>
    public sealed class EcranCreer : Ecran
    {
        readonly TextField m_Pseudo;
        readonly TextField m_Port;
        readonly Label m_Message;
        readonly Label m_Aide;

        protected override VisualElement Premier => m_Pseudo;

        public EcranCreer(Menus menus) : base(menus, "ecranCreer")
        {
            m_Pseudo = Champ("pseudoCreer", DemandeConnexion.PseudoMaximum, Valider);
            m_Port = Champ("portCreer", 5, Valider);
            m_Message = Trouver<Label>("messageCreer");
            m_Aide = Trouver<Label>("aideCreer");
            Bouton("validerCreer", Valider);
            Bouton("retourCreer", Retour);
        }

        protected override void Ouvrir()
        {
            m_Pseudo.value = Jeu.Options.pseudo;
            m_Port.value = Jeu.Options.port.ToString(CultureInfo.InvariantCulture);
            m_Aide.text = Textes.AidePareFeu;
            Dire(m_Message, null);
        }

        void Valider()
        {
            if (!Textes.LirePort(m_Port.value, out var port))
            {
                Dire(m_Message, Textes.PortInvalide);
                return;
            }
            Jeu.Options.pseudo = DemandeConnexion.Nettoyer(m_Pseudo.value);
            Jeu.Options.port = port;
            Jeu.Options.Enregistrer();
            Jeu.CreerPartie(port);
            if (Jeu.Etat == EtatJeu.Menu)
                Dire(m_Message, Jeu.Message);
        }
    }
}
