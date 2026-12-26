using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Clavier affiché dans le panneau, pour la VR et la manette. Il écrit directement à la fin du champ choisi :
    /// le focus peut donc rester sur ses propres touches.
    /// </summary>
    public sealed class ClavierPanneau : VisualElement
    {
        static readonly string[] s_Rangees = { "1234567890", "azertyuiop", "qsdfghjklm", "wxcvbn.-_:" };

        TextField m_Champ;
        Button m_Premiere;
        bool m_Majuscules;

        public ClavierPanneau()
        {
            AddToClassList("clavier");
            AddToClassList("cache");
            foreach (var rangee in s_Rangees)
            {
                var ligne = Ligne();
                foreach (var caractere in rangee)
                {
                    var touche = new Button { text = caractere.ToString() };
                    touche.clicked += () => Ajouter(touche.text);
                    touche.AddToClassList("clavier__touche");
                    ligne.Add(touche);
                    m_Premiere ??= touche;
                }
            }
            var bas = Ligne();
            Large(bas, "Majuscules", () => Changer(!m_Majuscules));
            Large(bas, "Espace", () => Ajouter(" "));
            Large(bas, "Effacer", () =>
            {
                if (m_Champ.value.Length > 0)
                    m_Champ.value = m_Champ.value[..^1];
            });
            Large(bas, "Terminé", () => Fermer());
        }

        public void Ouvrir(TextField champ)
        {
            m_Champ = champ;
            Changer(false);
            RemoveFromClassList("cache");
            // Le champ prend le focus pendant l'appui en cours : on le reprend après, pour la manette.
            schedule.Execute(() => m_Premiere.Focus()).StartingIn(50);
        }

        /// <summary>Range le clavier et rend le focus au champ. Faux s'il n'était pas ouvert.</summary>
        public bool Fermer()
        {
            if (m_Champ == null)
                return false;
            AddToClassList("cache");
            m_Champ.Focus();
            m_Champ = null;
            return true;
        }

        void Ajouter(string texte)
        {
            if (m_Champ.maxLength < 0 || m_Champ.value.Length < m_Champ.maxLength)
                m_Champ.value += texte;
        }

        void Changer(bool majuscules)
        {
            m_Majuscules = majuscules;
            this.Query<Button>(className: "clavier__touche").ForEach(touche =>
            {
                if (touche.text.Length == 1)
                    touche.text = majuscules ? touche.text.ToUpperInvariant() : touche.text.ToLowerInvariant();
            });
        }

        VisualElement Ligne()
        {
            var ligne = new VisualElement();
            ligne.AddToClassList("clavier__rangee");
            Add(ligne);
            return ligne;
        }

        static void Large(VisualElement ligne, string texte, System.Action action)
        {
            var touche = new Button(action) { text = texte };
            touche.AddToClassList("clavier__touche");
            touche.AddToClassList("clavier__touche--large");
            ligne.Add(touche);
        }
    }
}
