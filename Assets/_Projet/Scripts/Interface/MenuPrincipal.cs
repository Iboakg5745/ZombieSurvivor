using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Interface
{
    /// <summary>Menu principal minimal : mode d'affichage et sortie du jeu.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuPrincipal : MonoBehaviour
    {
        [SerializeField] MaitreDuJeu m_Jeu;

        Button m_BoutonVr;
        Button m_BoutonQuitter;
        Label m_Etat;

        void OnEnable()
        {
            var racine = GetComponent<UIDocument>().rootVisualElement;
            m_BoutonVr = racine.Q<Button>("boutonVr");
            m_BoutonQuitter = racine.Q<Button>("boutonQuitter");
            m_Etat = racine.Q<Label>("etat");

            // Les boutons d'abord : si la suite échoue, on peut encore jouer et quitter.
            m_BoutonVr.clicked += m_Jeu.BasculerVr;
            m_BoutonQuitter.clicked += Quitter;
            Afficher(m_Jeu.Session.Etat);
            m_BoutonVr.schedule.Execute(() => m_BoutonVr.Focus()); // clavier et manette

            racine.Q<Label>("version").text = $"Version {Application.version}";
            racine.Q<Label>("identite").text = Decrire(m_Jeu.Identite);
        }

        void Update() => Afficher(m_Jeu.Session.Etat);

        void OnDisable()
        {
            m_BoutonVr.clicked -= m_Jeu.BasculerVr;
            m_BoutonQuitter.clicked -= Quitter;
        }

        void Quitter() => m_Jeu.QuitterLeJeu();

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

        void Afficher(EtatVr etat)
        {
            var etaitDesactive = !m_BoutonVr.enabledSelf;
            m_BoutonVr.SetEnabled(etat != EtatVr.Demarrage);
            if (etaitDesactive && m_BoutonVr.enabledSelf)
                m_BoutonVr.Focus(); // un bouton désactivé perd le focus : on le rend au clavier et à la manette
            m_BoutonVr.text = etat == EtatVr.Active ? "Revenir sur écran plat" : "Passer en VR";
            m_Etat.EnableInClassList("etat--erreur", etat == EtatVr.Echec);
            m_Etat.text = etat switch
            {
                EtatVr.Demarrage or EtatVr.Echec => m_Jeu.Session.Message,
                EtatVr.Active => "VR active. Pour l'instant, ce menu reste sur l'écran du PC.",
                _ => "Mode écran plat"
            };
        }
    }
}
