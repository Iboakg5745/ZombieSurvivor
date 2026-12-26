using System;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Question avant une action qu'on ne peut pas annuler.</summary>
    public sealed class EcranConfirmation : Ecran
    {
        readonly Label m_Titre;
        readonly Label m_Texte;
        readonly Button m_Oui;
        readonly Button m_Non;
        Action m_Action;

        protected override VisualElement Premier => m_Non;

        public EcranConfirmation(Menus menus) : base(menus, "ecranConfirmation")
        {
            m_Titre = Trouver<Label>("titreConfirmation");
            m_Texte = Trouver<Label>("texteConfirmation");
            m_Non = Bouton("non", Retour);
            m_Oui = Bouton("oui", () =>
            {
                Menus.Revenir();
                m_Action();
            });
        }

        public void Preparer(string titre, string texte, string oui, Action action)
        {
            m_Titre.text = titre;
            m_Texte.text = texte;
            m_Oui.text = oui;
            m_Action = action;
        }
    }
}
