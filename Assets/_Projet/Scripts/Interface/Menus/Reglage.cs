using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Une ligne des options. Toute la ligne prend le focus : gauche et droite changent la valeur, valider passe à la
    /// suivante. La souris et le pointeur VR agissent directement sur la partie droite.
    /// </summary>
    public abstract class Reglage : VisualElement
    {
        protected Reglage(string nom, string aide)
        {
            focusable = true;
            AddToClassList("reglage");
            var textes = new VisualElement { pickingMode = PickingMode.Ignore };
            textes.AddToClassList("reglage__textes");
            textes.Add(Etiquette(nom, "reglage__nom"));
            if (!string.IsNullOrEmpty(aide))
                textes.Add(Etiquette(aide, "reglage__aide"));
            Add(textes);

            RegisterCallback<NavigationMoveEvent>(e =>
            {
                var sens = e.direction switch
                {
                    NavigationMoveEvent.Direction.Left => -1,
                    NavigationMoveEvent.Direction.Right => 1,
                    _ => 0
                };
                if (sens == 0 || !Changer(sens))
                    return;
                e.StopPropagation();
                focusController.IgnoreEvent(e); // sinon le focus partirait aussi sur le côté
            });
            RegisterCallback<NavigationSubmitEvent>(_ => Valider());
        }

        /// <summary>Relit la valeur, changée ailleurs ou remise à celle d'origine.</summary>
        public virtual void Relire() { }

        /// <summary>Faux si cette ligne ne se règle pas de gauche à droite.</summary>
        protected virtual bool Changer(int sens) => false;

        protected virtual void Valider() { }

        protected static Label Etiquette(string texte, string classe)
        {
            var etiquette = new Label(texte) { pickingMode = PickingMode.Ignore };
            etiquette.AddToClassList(classe);
            return etiquette;
        }

        protected static VisualElement Bloc(VisualElement parent, string classe, bool visable = false)
        {
            var bloc = new VisualElement { pickingMode = visable ? PickingMode.Position : PickingMode.Ignore };
            bloc.AddToClassList(classe);
            parent.Add(bloc);
            return bloc;
        }
    }

    /// <summary>Nombre entre deux bornes, avec une glissière.</summary>
    public sealed class ReglageNombre : Reglage
    {
        readonly Func<float> m_Lire;
        readonly Action<float> m_Ecrire;
        readonly Func<float, string> m_Format;
        readonly float m_Minimum;
        readonly float m_Maximum;
        readonly float m_Pas;
        readonly VisualElement m_Glissiere;
        readonly VisualElement m_Plein;
        readonly VisualElement m_Curseur;
        readonly Label m_Valeur;

        public ReglageNombre(string nom, string aide, float minimum, float maximum, float pas, Func<float> lire,
            Action<float> ecrire, Func<float, string> format) : base(nom, aide)
        {
            (m_Minimum, m_Maximum, m_Pas, m_Lire, m_Ecrire, m_Format) = (minimum, maximum, pas, lire, ecrire, format);
            m_Glissiere = Bloc(this, "glissiere", true);
            m_Plein = Bloc(Bloc(m_Glissiere, "glissiere__rail"), "glissiere__plein");
            m_Curseur = Bloc(m_Glissiere, "glissiere__curseur");
            m_Valeur = Etiquette(string.Empty, "reglage__valeur");
            Add(m_Valeur);

            m_Glissiere.RegisterCallback<PointerDownEvent>(e =>
            {
                m_Glissiere.CapturePointer(e.pointerId);
                Placer(e.localPosition.x);
            });
            m_Glissiere.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (m_Glissiere.HasPointerCapture(e.pointerId))
                    Placer(e.localPosition.x);
            });
            m_Glissiere.RegisterCallback<PointerUpEvent>(e => m_Glissiere.ReleasePointer(e.pointerId));
            m_Glissiere.RegisterCallback<PointerCancelEvent>(e => m_Glissiere.ReleasePointer(e.pointerId));
            Relire();
        }

        public override void Relire()
        {
            var valeur = m_Lire();
            var part = Length.Percent(Mathf.InverseLerp(m_Minimum, m_Maximum, valeur) * 100f);
            m_Plein.style.width = part;
            m_Curseur.style.left = part;
            m_Valeur.text = m_Format(valeur);
        }

        protected override bool Changer(int sens)
        {
            Regler(m_Lire() + sens * m_Pas);
            return true;
        }

        void Placer(float x) => Regler(Mathf.Lerp(m_Minimum, m_Maximum, x / m_Glissiere.layout.width));

        void Regler(float valeur)
        {
            m_Ecrire(Mathf.Clamp(Mathf.Round(valeur / m_Pas) * m_Pas, m_Minimum, m_Maximum));
            Relire();
        }
    }

    /// <summary>Choix entre deux possibilités, écrites toutes les deux.</summary>
    public sealed class ReglageChoix : Reglage
    {
        readonly Func<bool> m_Lire;
        readonly Action<bool> m_Ecrire;
        readonly Label m_Vrai;
        readonly Label m_Faux;

        public ReglageChoix(string nom, string aide, string vrai, string faux, Func<bool> lire, Action<bool> ecrire) : base(nom, aide)
        {
            (m_Lire, m_Ecrire) = (lire, ecrire);
            var choix = Bloc(this, "choix");
            m_Vrai = Case(choix, vrai, true);
            m_Faux = Case(choix, faux, false);
            Relire();
        }

        public override void Relire()
        {
            m_Vrai.EnableInClassList("choix__case--choisie", m_Lire());
            m_Faux.EnableInClassList("choix__case--choisie", !m_Lire());
        }

        protected override bool Changer(int sens)
        {
            Choisir(sens < 0);
            return true;
        }

        protected override void Valider() => Choisir(!m_Lire());

        void Choisir(bool valeur)
        {
            m_Ecrire(valeur);
            Relire();
        }

        Label Case(VisualElement parent, string texte, bool valeur)
        {
            var etiquette = new Label(texte);
            etiquette.AddToClassList("choix__case");
            etiquette.RegisterCallback<PointerDownEvent>(_ => Choisir(valeur));
            parent.Add(etiquette);
            return etiquette;
        }
    }
}
