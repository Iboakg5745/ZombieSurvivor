using System;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;

namespace ZombieSurvivor.Interface
{
    /// <summary>Un écran des menus. Un seul est visible à la fois.</summary>
    public abstract class Ecran
    {
        readonly VisualElement m_Ecran;
        VisualElement m_DernierFocus;

        protected Menus Menus { get; }
        protected MaitreDuJeu Jeu => Menus.Jeu;

        /// <summary>Premier élément choisi à l'ouverture.</summary>
        protected abstract VisualElement Premier { get; }
        public bool Visible { get; private set; }

        protected Ecran(Menus menus, string nom)
        {
            Menus = menus;
            m_Ecran = menus.Racine.Q(nom);
        }

        /// <param name="neuf">Faux quand on revient d'un écran ouvert depuis celui-ci.</param>
        public void Montrer(bool neuf)
        {
            Visible = true;
            m_Ecran.RemoveFromClassList("cache");
            if (neuf)
            {
                m_DernierFocus = null;
                Ouvrir();
            }
            Avancer();
            PrendreFocus();
        }

        public void Cacher()
        {
            m_DernierFocus = m_Ecran.focusController?.focusedElement as VisualElement;
            m_DernierFocus?.Blur();
            Visible = false;
            m_Ecran.AddToClassList("cache");
            Quitter();
        }

        public void PrendreFocus()
        {
            var cible = m_DernierFocus is { canGrabFocus: true } && m_Ecran.Contains(m_DernierFocus) ? m_DernierFocus : Premier;
            // L'écran vient de réapparaître : son style n'est à jour qu'à la prochaine mise en page.
            m_Ecran.schedule.Execute(() =>
            {
                if (Visible && m_Ecran.focusController.focusedElement == null)
                    cible.Focus();
            });
        }

        /// <summary>Échap, bouton B ou bouton Retour.</summary>
        public virtual void Retour() => Menus.Revenir();

        /// <summary>L'écran s'ouvre : remplir ses champs.</summary>
        protected virtual void Ouvrir() { }

        /// <summary>L'écran disparaît.</summary>
        public virtual void Quitter() { }

        /// <summary>Une fois par image tant que l'écran est visible.</summary>
        public virtual void Avancer() { }

        protected T Trouver<T>(string nom) where T : VisualElement =>
            m_Ecran.Q<T>(nom) ?? throw new InvalidOperationException($"« {nom} » manque dans Menus.uxml.");

        protected Button Bouton(string nom, Action action)
        {
            var bouton = Trouver<Button>(nom);
            bouton.clicked += action;
            return bouton;
        }

        /// <summary>Champ de texte : Entrée valide l'écran, et le clavier affiché s'ouvre si l'appareil n'en a pas.</summary>
        protected TextField Champ(string nom, int longueur, Action valider)
        {
            var champ = Trouver<TextField>(nom);
            champ.maxLength = longueur;
            champ.selectAllOnMouseUp = false;
            champ.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is not (UnityEngine.KeyCode.Return or UnityEngine.KeyCode.KeypadEnter))
                    return;
                e.StopPropagation();
                valider();
            }, TrickleDown.TrickleDown);
            champ.RegisterCallback<PointerDownEvent>(_ =>
            {
                if (Menus.ClavierAffiche)
                    Menus.Ecrire(champ);
            }, TrickleDown.TrickleDown);
            return champ;
        }

        /// <summary>Montre un texte, ou cache l'élément s'il est vide.</summary>
        protected static void Dire(Label etiquette, string texte)
        {
            etiquette.text = texte;
            etiquette.EnableInClassList("cache", string.IsNullOrEmpty(texte));
        }
    }
}
