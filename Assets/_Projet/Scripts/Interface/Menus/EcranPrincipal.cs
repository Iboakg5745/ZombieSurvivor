using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Interface
{
    /// <summary>Premier écran du jeu.</summary>
    public sealed class EcranPrincipal : Ecran
    {
        readonly Button m_Seul;
        readonly Button m_Vr;
        readonly Label m_EtatVr;
        readonly Label m_Message;

        protected override VisualElement Premier => m_Seul;

        public EcranPrincipal(Menus menus) : base(menus, "ecranPrincipal")
        {
            m_Seul = Bouton("boutonSeul", Jeu.JouerSeul);
            Bouton("boutonCreer", () => Menus.Montrer(Menus.Creer));
            Bouton("boutonRejoindre", () => Menus.Montrer(Menus.Rejoindre));
            Bouton("boutonOptions", () => Menus.Montrer(Menus.Options));
            m_Vr = Bouton("boutonVr", Jeu.BasculerVr);
            Bouton("boutonQuitter", () => Jeu.QuitterLeJeu());
            m_EtatVr = Trouver<Label>("etat");
            m_Message = Trouver<Label>("message");
            Trouver<Label>("version").text = $"Version {Application.version}";
            Trouver<Label>("identite").text = Decrire(Jeu.Identite);
        }

        protected override void Ouvrir() => Dire(m_Message, Jeu.Message);

        public override void Avancer() => Menus.DecrireVr(m_Vr, m_EtatVr);

        public override void Retour() =>
            Menus.Demander("Quitter le jeu ?", "Tu vas revenir au bureau de Windows.", "Quitter", () => Jeu.QuitterLeJeu());

        static string Decrire(IdentiteJoueur identite)
        {
            var origine = identite.Origine switch
            {
                OrigineIdentite.Forcee => " (forcé)",
                OrigineIdentite.Temporaire => " (temporaire)",
                _ => string.Empty
            };
            return $"Joueur {identite.Id.ToString("N")[..8]}{origine}";
        }
    }
}
