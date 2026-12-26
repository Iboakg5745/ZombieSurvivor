using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Partie;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Tous les menus du jeu, sur l'écran du PC ou sur le panneau VR. Suit l'état du jeu, garde la pile des écrans
    /// ouverts et s'occupe du retour en arrière et du focus.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Menus : MonoBehaviour
    {
        /// <summary>Laisse voir la fin de la partie avant le tableau.</summary>
        const float k_AttenteFin = 3.5f;

        /// <summary>Après un changement de touche, l'appui qui vient de servir ne doit pas aussi valider un bouton.</summary>
        const float k_ReposTouches = 0.25f;

        [SerializeField] MaitreDuJeu m_Jeu;

        readonly List<Ecran> m_Pile = new();
        VisualElement m_Racine;
        EcranPrincipal m_Principal;
        EcranRejoindre m_Rejoindre;
        EcranAttente m_Attente;
        EcranPause m_Pause;
        EcranFin m_Fin;
        EcranConfirmation m_Confirmation;
        ClavierPanneau m_Clavier;
        EtatJeu m_Etat;
        int m_ImageRetour;
        float m_Termine;
        float m_FinBlocage;
        bool m_FocusPointeur;

        public MaitreDuJeu Jeu => m_Jeu;
        public VisualElement Racine => m_Racine;
        public EcranCreer Creer { get; private set; }
        public EcranOuvrir Ouvrir { get; private set; }
        public EcranOptions Options { get; private set; }
        public Ecran Rejoindre => m_Rejoindre;

        /// <summary>Écran visible, ou null si aucun menu n'est ouvert.</summary>
        public Ecran Actuel => m_Pile.Count > 0 ? m_Pile[^1] : null;

        /// <summary>L'utilisateur ne tape pas sur un vrai clavier : les champs ouvrent un clavier affiché.</summary>
        public bool ClavierAffiche => m_Jeu.Origine.EnVr || m_Jeu.Commandes.Manette;

        void OnEnable()
        {
            m_Racine = GetComponent<UIDocument>().rootVisualElement.Q("racine");
            m_Clavier = new ClavierPanneau();
            m_Principal = new EcranPrincipal(this);
            Creer = new EcranCreer(this);
            m_Rejoindre = new EcranRejoindre(this);
            m_Attente = new EcranAttente(this);
            m_Pause = new EcranPause(this);
            Ouvrir = new EcranOuvrir(this);
            m_Fin = new EcranFin(this);
            Options = new EcranOptions(this);
            m_Confirmation = new EcranConfirmation(this);
            m_Racine.Add(m_Clavier);

            Filtrer<NavigationMoveEvent>();
            Filtrer<NavigationSubmitEvent>();
            Filtrer<NavigationCancelEvent>();
            Filtrer<PointerDownEvent>();
            Filtrer<PointerUpEvent>();
            Filtrer<KeyDownEvent>();
            m_Racine.RegisterCallback<PointerOverEvent>(DonnerFocus);
            m_Racine.RegisterCallback<ClickEvent>(e => Sonner(e, true), TrickleDown.TrickleDown);
            m_Racine.RegisterCallback<NavigationSubmitEvent>(Valider, TrickleDown.TrickleDown);
            m_Racine.RegisterCallback<NavigationCancelEvent>(_ => Reculer());
            m_Racine.RegisterCallback<FocusInEvent>(e => Sonner(e, false));

            m_Etat = m_Jeu.Etat;
            m_Pile.Clear();
            Suivre();
        }

        void Update()
        {
            if (m_Etat != m_Jeu.Etat)
                Suivre();

            var enPartie = m_Jeu.Etat == EtatJeu.EnPartie;
            if (m_Jeu.Commandes.Pause.WasPressedThisFrame())
            {
                if (Actuel == null)
                    OuvrirPause();
                else
                    Reculer();
            }
            if (enPartie)
                SuivreLaPartie();

            Actuel?.Avancer();
            m_Jeu.MenuOuvert = enPartie && Actuel != null;
            Racine.EnableInClassList("racine--voile", enPartie && Actuel != null);
            Racine.EnableInClassList("racine--opaque", m_Jeu.Etat == EtatJeu.Chargement);
            if (Actuel != null && !Options.EnCapture && m_Racine.focusController.focusedElement == null)
                Actuel.PrendreFocus(); // un clic dans le vide ou un bouton désactivé ne doit pas perdre le clavier
        }

        void OnDisable() => Options.Quitter();

        void OnApplicationFocus(bool actif)
        {
            // En solo, rien ne doit se passer pendant qu'on regarde une autre fenêtre.
            if (!actif && !m_Jeu.Automatique && m_Jeu.EstHote && !m_Jeu.Liaison.EstOuverte && !m_Jeu.Origine.EnVr)
                OuvrirPause();
        }

        public void OuvrirPause()
        {
            if (m_Jeu.Etat != EtatJeu.EnPartie || Actuel != null || Time.frameCount <= m_ImageRetour + 1 || m_Jeu.Monde.Client.Round.Phase == PhaseRound.Termine)
                return;
            Montrer(m_Pause);
            m_ImageRetour = Time.frameCount;
        }

        /// <summary>Ouvre un écran par-dessus l'actuel.</summary>
        public void Montrer(Ecran ecran)
        {
            Actuel?.Cacher();
            m_Pile.Add(ecran);
            ecran.Montrer(true);
        }

        /// <summary>Revient à l'écran précédent, ou au jeu.</summary>
        public void Revenir()
        {
            if (m_Pile.Count == 0)
                return;
            m_Clavier.Fermer();
            Actuel.Cacher();
            m_Pile.RemoveAt(m_Pile.Count - 1);
            Actuel?.Montrer(false);
        }

        public void Fermer()
        {
            m_Clavier.Fermer();
            Actuel?.Cacher();
            m_Pile.Clear();
        }

        public void Demander(string titre, string texte, string oui, Action action)
        {
            m_Confirmation.Preparer(titre, texte, oui, action);
            Montrer(m_Confirmation);
        }

        public void Ecrire(TextField champ) => m_Clavier.Ouvrir(champ);

        /// <summary>Pendant qu'on change une touche, aucun appui ne doit agir sur le menu.</summary>
        public void Reposer() => m_FinBlocage = Time.realtimeSinceStartup + k_ReposTouches;

        /// <summary>Même texte et même état pour le bouton VR du menu et de la pause.</summary>
        public void DecrireVr(Button bouton, Label etat)
        {
            var session = m_Jeu.Session;
            bouton.SetEnabled(session.Etat != EtatVr.Demarrage);
            bouton.text = session.Etat == EtatVr.Active ? "Revenir sur écran plat" : "Passer en VR";
            etat.EnableInClassList("conflit", session.Etat == EtatVr.Echec);
            etat.text = session.Etat switch
            {
                EtatVr.Demarrage or EtatVr.Echec => session.Message,
                EtatVr.Active => "VR active",
                _ => "Mode écran plat"
            };
        }

        /// <summary>L'état du jeu a changé : montre l'écran qui va avec.</summary>
        void Suivre()
        {
            var avant = m_Etat;
            m_Etat = m_Jeu.Etat;
            m_Termine = 0f;
            Fermer();
            switch (m_Etat)
            {
                case EtatJeu.Menu:
                    Montrer(m_Principal);
                    if (avant == EtatJeu.Connexion)
                        Montrer(m_Rejoindre); // l'adresse est encore là : on corrige et on réessaie
                    break;
                case EtatJeu.Connexion or EtatJeu.Chargement:
                    Montrer(m_Attente);
                    break;
            }
        }

        void SuivreLaPartie()
        {
            var phase = m_Jeu.Monde.Client.Round.Phase;
            if (phase == PhaseRound.Salon && Actuel == null && m_Jeu.EstHote && Keyboard.current?.enterKey.wasPressedThisFrame == true)
                m_Jeu.Lancer();
            if (phase != PhaseRound.Termine)
                return;
            m_Termine += Time.unscaledDeltaTime;
            if (m_Termine < k_AttenteFin || m_Pile.Contains(m_Fin))
                return;
            Fermer();
            Montrer(m_Fin);
        }

        /// <summary>Échap arrive deux fois, par le jeu et par l'interface : une image ne recule que d'un écran.</summary>
        void Reculer()
        {
            if (Time.frameCount <= m_ImageRetour + 1)
                return;
            m_ImageRetour = Time.frameCount;
            if (m_Clavier.Fermer())
                return;
            Actuel?.Retour();
        }

        /// <summary>À la manette, valider un champ ouvre le clavier affiché.</summary>
        void Valider(NavigationSubmitEvent e)
        {
            if (e.target is not VisualElement element || !ClavierAffiche)
                return;
            var champ = element as TextField ?? element.GetFirstAncestorOfType<TextField>();
            if (champ == null)
                return;
            Ecrire(champ);
            e.StopPropagation();
            m_Racine.focusController.IgnoreEvent(e);
        }

        /// <summary>La souris et le clavier partagent un seul élément choisi.</summary>
        void DonnerFocus(PointerOverEvent e)
        {
            if (m_Racine.focusController.focusedElement is TextField || e.pressedButtons != 0)
                return;
            for (var element = e.target as VisualElement; element != null && element != m_Racine; element = element.parent)
            {
                if (!element.canGrabFocus || element is not (Button or Reglage))
                    continue;
                m_FocusPointeur = true;
                element.Focus();
                m_FocusPointeur = false;
                return;
            }
        }

        void Sonner(EventBase e, bool clic)
        {
            if (!m_FocusPointeur && e is FocusInEvent focus)
                Options.Suivre(focus.target as VisualElement);
            if (Actuel == null || clic && e.target is not Button)
                return;
            var sons = m_Jeu.Contenu.sons;
            m_Jeu.Sons.JouerInterface(clic ? sons.clic : sons.survol, m_Jeu.Options.volumeInterface * (clic ? 1f : 0.4f));
        }

        void Filtrer<T>() where T : EventBase<T>, new() => m_Racine.RegisterCallback<T>(e =>
        {
            if (!Options.EnCapture && Time.realtimeSinceStartup >= m_FinBlocage)
                return;
            e.StopImmediatePropagation();
            m_Racine.focusController.IgnoreEvent(e);
        }, TrickleDown.TrickleDown);
    }
}
