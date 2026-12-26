using UnityEngine;
using UnityEngine.InputSystem.XR;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// La seule caméra du jeu et son point d'attache au sol. Le menu, le joueur sur écran plat et le joueur en VR
    /// s'en servent à tour de rôle. En VR, seul le suivi du casque bouge la caméra par rapport à cet objet.
    /// </summary>
    public sealed class OrigineJoueur : MonoBehaviour
    {
        [SerializeField] Camera m_Camera;
        [SerializeField] TrackedPoseDriver m_SuiviTete;

        Vector3 m_PositionMenu;
        Quaternion m_RotationMenu;
        float m_ChampMenu;

        public Camera Camera => m_Camera;
        public bool EnVr => m_SuiviTete.enabled;

        void Awake()
        {
            m_Camera.transform.GetLocalPositionAndRotation(out m_PositionMenu, out m_RotationMenu);
            m_ChampMenu = m_Camera.fieldOfView;
        }

        /// <summary>Donne la caméra au casque, ou la reprend.</summary>
        public void SuivreLeCasque(bool actif)
        {
            m_SuiviTete.enabled = actif;
            if (!actif)
                ReplacerCamera();
        }

        /// <summary>Remet la caméra à sa place dans le décor du menu.</summary>
        public void RevenirAuMenu()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!EnVr)
                ReplacerCamera();
        }

        void ReplacerCamera()
        {
            m_Camera.transform.SetLocalPositionAndRotation(m_PositionMenu, m_RotationMenu);
            // En VR, URP remplace aussi le champ de vision par celui du casque et ne le remet pas.
            m_Camera.fieldOfView = m_ChampMenu;
        }
    }
}
