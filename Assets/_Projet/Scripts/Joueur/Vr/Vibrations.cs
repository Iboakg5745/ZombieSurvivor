using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Vibrations des manettes VR, réglées par <see cref="OptionsJeu.vibrations"/>. Sans manette, ne fait rien.</summary>
    public sealed class Vibrations : IDisposable
    {
        readonly OptionsJeu m_Options;
        readonly InputAction m_Gauche = Action("LeftHand");
        readonly InputAction m_Droite = Action("RightHand");

        public Vibrations(OptionsJeu options)
        {
            m_Options = options;
            m_Gauche.Enable();
            m_Droite.Enable();
        }

        /// <param name="force">De 0 à 1.</param>
        /// <param name="duree">En secondes.</param>
        public void Vibrer(bool gauche, float force, float duree)
        {
            force *= m_Options.vibrations;
            if (force > 0.01f)
                OpenXRInput.SendHapticImpulse(gauche ? m_Gauche : m_Droite, Mathf.Clamp01(force), duree);
        }

        public void Dispose()
        {
            m_Gauche.Dispose();
            m_Droite.Dispose();
        }

        static InputAction Action(string main) =>
            new("Vibration " + main, InputActionType.PassThrough, $"<XRController>{{{main}}}/{{Haptic}}");
    }
}
