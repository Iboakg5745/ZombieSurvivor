using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;

namespace ZombieSurvivor.Interface
{
    /// <summary>Fin de partie : rounds tenus et tableau des joueurs.</summary>
    public sealed class EcranFin : Ecran
    {
        readonly Label m_Titre;
        readonly Label m_Texte;
        readonly Button m_Rejouer;
        readonly Button m_Quitter;
        readonly TableauJoueurs m_Tableau = new();

        protected override VisualElement Premier => Jeu.EstHote ? m_Rejouer : m_Quitter;

        public EcranFin(Menus menus) : base(menus, "ecranFin")
        {
            m_Titre = Trouver<Label>("titreFin");
            m_Texte = Trouver<Label>("texteFin");
            m_Rejouer = Bouton("rejouer", Jeu.Relancer);
            m_Quitter = Bouton("quitterFin", Jeu.Quitter);
            Trouver<VisualElement>("tableauFin").Add(m_Tableau);
        }

        protected override void Ouvrir()
        {
            var client = Jeu.Monde.Client;
            var tues = 0;
            foreach (var fiche in client.Joueurs)
                tues += fiche.Eliminations;
            var plusieurs = client.Joueurs.Count > 1;
            m_Titre.text = $"{(plusieurs ? "Vous êtes tombés" : "Tu es tombé")} au round {client.Round.Numero}";
            m_Texte.text = $"{client.MapNom} : {Textes.Compter(tues, "zombie abattu", "zombies abattus")}."
                + (Jeu.EstHote ? string.Empty : "\nL'hôte peut relancer une partie : reste ici pour la jouer.");
            m_Rejouer.EnableInClassList("cache", !Jeu.EstHote);
        }

        public override void Avancer()
        {
            if (Jeu.Etat == EtatJeu.EnPartie)
                m_Tableau.Actualiser(Jeu.Monde.Client);
        }

        /// <summary>Rien derrière cet écran : on choisit de rejouer ou de quitter.</summary>
        public override void Retour() { }
    }
}
