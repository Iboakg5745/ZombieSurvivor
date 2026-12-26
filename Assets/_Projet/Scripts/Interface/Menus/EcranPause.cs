using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>Menu pendant une partie.</summary>
    public sealed class EcranPause : Ecran
    {
        readonly Button m_Reprendre;
        readonly Button m_Lancer;
        readonly Button m_OuvrirAmis;
        readonly Button m_Recommencer;
        readonly Button m_Vr;
        readonly Label m_EtatVr;
        readonly Label m_Map;
        readonly Label m_Note;
        readonly TableauJoueurs m_Tableau = new();

        protected override VisualElement Premier => m_Reprendre;

        public EcranPause(Menus menus) : base(menus, "ecranPause")
        {
            m_Reprendre = Bouton("reprendre", Retour);
            m_Lancer = Bouton("lancer", () =>
            {
                Jeu.Lancer();
                Menus.Fermer();
            });
            m_OuvrirAmis = Bouton("ouvrir", () => Menus.Montrer(Menus.Ouvrir));
            Bouton("optionsPause", () => Menus.Montrer(Menus.Options));
            m_Vr = Bouton("vrPause", Jeu.BasculerVr);
            m_Recommencer = Bouton("recommencer", Recommencer);
            Bouton("quitterPause", QuitterLaPartie);
            m_EtatVr = Trouver<Label>("etatPause");
            m_Map = Trouver<Label>("mapPause");
            m_Note = Trouver<Label>("notePause");
            Trouver<VisualElement>("tableauPause").Add(m_Tableau);
        }

        protected override void Ouvrir() => m_Map.text = Jeu.Monde.Client.MapNom;

        public override void Avancer()
        {
            Menus.DecrireVr(m_Vr, m_EtatVr);
            if (Jeu.Etat != EtatJeu.EnPartie)
                return; // l'écran est remplacé à l'image suivante
            var client = Jeu.Monde.Client;
            var ouverte = Jeu.Liaison.EstOuverte;
            m_Lancer.EnableInClassList("cache", !Jeu.EstHote || client.Round.Phase != PhaseRound.Salon);
            m_OuvrirAmis.EnableInClassList("cache", !Jeu.EstHote);
            m_OuvrirAmis.text = ouverte ? "Adresse pour les amis" : "Ouvrir aux amis";
            m_Recommencer.EnableInClassList("cache", !Jeu.EstHote);
            m_Note.text = Jeu.EstHote && !ouverte
                ? "Le jeu est arrêté."
                : "La partie continue derrière ce menu : mets-toi à l'abri.";
            m_Tableau.Actualiser(client);
        }

        void Recommencer() => Menus.Demander("Recommencer ?",
            Jeu.Liaison.Invites > 0
                ? "La partie repart du premier round pour tout le monde. Tes amis restent connectés."
                : "La partie repart du premier round.",
            "Recommencer", Jeu.Relancer);

        void QuitterLaPartie() => Menus.Demander("Quitter la partie ?",
            Jeu.EstHote
                ? Jeu.Liaison.Invites > 0
                    ? "Tu es l'hôte : la partie s'arrête pour tout le monde."
                    : "Ta progression dans cette partie sera perdue."
                : "Les autres continuent sans toi. Tu pourras revenir et retrouver tes points.",
            "Quitter la partie", Jeu.Quitter);
    }
}
