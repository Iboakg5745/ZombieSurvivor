using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Interface
{
    /// <summary>Menu principal minimal : mode d'affichage et sortie du jeu.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuPrincipal : MonoBehaviour
    {
        [SerializeField] TrackedPoseDriver m_SuiviTete;

        Button m_BoutonVr;
        Button m_BoutonQuitter;
        Label m_Etat;
        Vector3 m_PositionEcranPlat;
        Quaternion m_RotationEcranPlat;

        public SessionVr Session { get; private set; }

        void Awake() => UtiliserSession(new SessionVr(new MoteurOpenXr()));

        void OnEnable()
        {
            var racine = GetComponent<UIDocument>().rootVisualElement;
            m_BoutonVr = racine.Q<Button>("boutonVr");
            m_BoutonQuitter = racine.Q<Button>("boutonQuitter");
            m_Etat = racine.Q<Label>("etat");

            var arguments = ArgumentsLancement.DuProcessus();
            var identite = IdentiteJoueur.Charger(Application.persistentDataPath, arguments);
            racine.Q<Label>("version").text = $"Version {Application.version}";
            racine.Q<Label>("identite").text =
                $"Joueur {identite.Id.ToString("N")[..8]}{(identite.EstForce ? " (forcé)" : "")}";

            m_BoutonVr.clicked += BasculerVr;
            m_BoutonQuitter.clicked += Quitter;
            Afficher(Session.Etat);
            m_BoutonVr.schedule.Execute(() => m_BoutonVr.Focus()); // clavier et manette
        }

        void OnDisable()
        {
            m_BoutonVr.clicked -= BasculerVr;
            m_BoutonQuitter.clicked -= Quitter;
        }

        void OnDestroy()
        {
            Session.EtatChange -= Afficher;
            Session.Arreter();
        }

        /// <summary>Remplace la session VR, par exemple par une fausse session dans les tests.</summary>
        public void UtiliserSession(SessionVr session)
        {
            if (Session != null)
            {
                Session.EtatChange -= Afficher;
                Session.Arreter();
            }
            Session = session;
            Session.EtatChange += Afficher;
        }

        public void BasculerVr()
        {
            if (Session.Etat == EtatVr.Active)
                Session.Arreter();
            else
                StartCoroutine(Session.Demarrer());
        }

        public void Quitter() => Quitter(0);

        public void Quitter(int code)
        {
            Session.Arreter();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }

        void Afficher(EtatVr etat)
        {
            SuivreLaTete(etat == EtatVr.Active);
            if (m_Etat == null)
                return;

            var etaitDesactive = !m_BoutonVr.enabledSelf;
            m_BoutonVr.SetEnabled(etat != EtatVr.Demarrage);
            if (etaitDesactive && m_BoutonVr.enabledSelf)
                m_BoutonVr.Focus(); // un bouton désactivé perd le focus : on le rend au clavier et à la manette
            m_BoutonVr.text = etat == EtatVr.Active ? "Revenir sur écran plat" : "Passer en VR";
            m_Etat.EnableInClassList("etat--erreur", etat == EtatVr.Echec);
            m_Etat.text = etat switch
            {
                EtatVr.Demarrage => "Recherche du casque…",
                EtatVr.Active => "VR active. Pour l'instant, ce menu reste sur l'écran du PC.",
                EtatVr.Echec => SessionVr.MessageAucunCasque,
                _ => "Mode écran plat"
            };
        }

        void SuivreLaTete(bool actif)
        {
            if (m_SuiviTete == null || m_SuiviTete.enabled == actif)
                return;

            var camera = m_SuiviTete.transform;
            if (actif)
                camera.GetLocalPositionAndRotation(out m_PositionEcranPlat, out m_RotationEcranPlat);
            m_SuiviTete.enabled = actif;
            if (!actif)
                camera.SetLocalPositionAndRotation(m_PositionEcranPlat, m_RotationEcranPlat);
        }
    }
}
