using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;

namespace ZombieSurvivor.Interface
{
    /// <summary>Connexion à un ami, puis chargement de la map.</summary>
    public sealed class EcranAttente : Ecran
    {
        readonly Label m_Titre;
        readonly Label m_Texte;
        readonly VisualElement m_Barre;
        readonly VisualElement m_Plein;
        readonly Button m_Annuler;

        protected override VisualElement Premier => m_Annuler;

        public EcranAttente(Menus menus) : base(menus, "ecranAttente")
        {
            m_Titre = Trouver<Label>("titreAttente");
            m_Texte = Trouver<Label>("texteAttente");
            m_Barre = Trouver<VisualElement>("barre");
            m_Plein = Trouver<VisualElement>("barrePlein");
            m_Annuler = Bouton("annuler", Retour);
        }

        public override void Avancer()
        {
            var connexion = Jeu.Etat == EtatJeu.Connexion;
            m_Titre.text = connexion ? "Connexion…" : "Chargement…";
            m_Texte.text = Jeu.Message;
            m_Barre.EnableInClassList("cache", connexion);
            m_Plein.style.width = Length.Percent(Mathf.Clamp01(Jeu.Progression) * 100f);
        }

        public override void Retour() => Jeu.Quitter();
    }
}
