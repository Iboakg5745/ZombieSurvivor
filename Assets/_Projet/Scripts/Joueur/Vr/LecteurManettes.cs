using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Lit le casque et les manettes par l'Input System. Les commandes sont désignées par leur rôle : les profils
    /// Touch et Touch Plus, donc Quest 3 et 3S par tous les chemins vers le PC, marchent sans distinction.
    /// </summary>
    public sealed class LecteurManettes : IDisposable
    {
        sealed class Manette
        {
            readonly InputAction m_Suivi;
            readonly InputAction m_Position;
            readonly InputAction m_Rotation;
            readonly InputAction m_Poignee;
            readonly InputAction m_Gachette;
            readonly InputAction m_Joystick;
            readonly InputAction m_Clic;
            readonly InputAction m_Principal;
            readonly InputAction m_Secondaire;

            public Manette(InputActionMap carte, string main)
            {
                m_Suivi = Valeur("trackingState", "Integer");
                m_Position = Valeur("devicePosition", "Vector3");
                m_Rotation = Valeur("deviceRotation", "Quaternion");
                m_Poignee = Valeur("{Grip}", "Axis");
                m_Gachette = Valeur("{Trigger}", "Axis");
                m_Joystick = Valeur("{Primary2DAxis}", "Vector2");
                m_Clic = Bouton("{Primary2DAxisClick}");
                m_Principal = Bouton("{PrimaryButton}");
                m_Secondaire = Bouton("{SecondaryButton}");

                InputAction Valeur(string commande, string type) => carte.AddAction($"{main} {commande}", InputActionType.Value,
                    $"<XRController>{{{main}}}/{commande}", expectedControlLayout: type);
                InputAction Bouton(string commande) => carte.AddAction($"{main} {commande}", InputActionType.Button,
                    $"<XRController>{{{main}}}/{commande}");
            }

            public EtatManette Lire()
            {
                var suivi = Suivi(m_Suivi);
                return new EtatManette
                {
                    Active = suivi != InputTrackingState.None,
                    Suivie = (suivi & k_Pose) == k_Pose && Existe(m_Rotation.ReadValue<Quaternion>()),
                    Position = m_Position.ReadValue<Vector3>(),
                    Rotation = m_Rotation.ReadValue<Quaternion>(),
                    Poignee = m_Poignee.ReadValue<float>(),
                    Gachette = m_Gachette.ReadValue<float>(),
                    Joystick = m_Joystick.ReadValue<Vector2>(),
                    ClicJoystick = m_Clic.IsPressed(),
                    Principal = m_Principal.IsPressed(),
                    Secondaire = m_Secondaire.IsPressed()
                };
            }
        }

        const InputTrackingState k_Pose = InputTrackingState.Position | InputTrackingState.Rotation;

        readonly InputActionMap m_Carte = new("VR");
        readonly InputAction m_SuiviTete;
        readonly InputAction m_PositionTete;
        readonly InputAction m_RotationTete;
        readonly Manette m_Gauche;
        readonly Manette m_Droite;

        readonly InputSettings.BackgroundBehavior m_SansFenetre;

        public LecteurManettes()
        {
            // Casque sur la tête, la fenêtre du PC n'est souvent plus au premier plan : les manettes doivent marcher quand même.
            m_SansFenetre = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            m_SuiviTete = m_Carte.AddAction("Suivi tête", InputActionType.Value, "<XRHMD>/trackingState", expectedControlLayout: "Integer");
            m_PositionTete = m_Carte.AddAction("Position tête", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlLayout: "Vector3");
            m_RotationTete = m_Carte.AddAction("Rotation tête", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlLayout: "Quaternion");
            m_Gauche = new Manette(m_Carte, "LeftHand");
            m_Droite = new Manette(m_Carte, "RightHand");
            m_Carte.Enable();
        }

        public EntreesVr Lire()
        {
            var rotation = m_RotationTete.ReadValue<Quaternion>();
            return new EntreesVr
            {
                Duree = Mathf.Min(Time.unscaledDeltaTime, 0.1f),
                TeteSuivie = (Suivi(m_SuiviTete) & k_Pose) == k_Pose && Existe(rotation),
                PositionTete = m_PositionTete.ReadValue<Vector3>(),
                RotationTete = rotation,
                Gauche = m_Gauche.Lire(),
                Droite = m_Droite.Lire()
            };
        }

        public void Dispose()
        {
            m_Carte.Dispose();
            InputSystem.settings.backgroundBehavior = m_SansFenetre;
        }

        static InputTrackingState Suivi(InputAction action) => (InputTrackingState)action.ReadValue<int>();

        /// <summary>Sans appareil, l'Input System rend une rotation nulle, que Unity ne sait pas utiliser.</summary>
        static bool Existe(Quaternion q) => q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;
    }
}
