using System;
using System.Collections;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features.Mock;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Casque simulé d'OpenXR, avec une tête et deux manettes dont on choisit la pose. Vérifie la
    /// logique, pas l'image ni le confort dans un vrai casque.
    /// </summary>
    public sealed class CasqueSimule : IDisposable
    {
        XRHMD m_Tete;

        public InputDevice Gauche { get; private set; }
        public InputDevice Droite { get; private set; }

        [DllImport("UnityOpenXR", EntryPoint = "messagepump_PumpMessageLoop")]
        static extern void LireLesEvenementsDuCasque();

        public CasqueSimule()
        {
            MockRuntime.ResetDefaults();
            MockRuntime.Instance.enabled = true;
        }

        /// <summary>Démarre la VR du jeu et attend qu'elle soit active.</summary>
        public IEnumerator Mettre(MaitreDuJeu jeu)
        {
            jeu.BasculerVr();
            var limite = Time.realtimeSinceStartup + 15f;
            while (jeu.Session.Etat == EtatVr.Demarrage)
            {
                Assert.Less(Time.realtimeSinceStartup, limite, "Démarrage de la VR trop long.");
                if (XRGeneralSettings.Instance.Manager.activeLoader != null)
                    LireLesEvenementsDuCasque(); // OpenXR les lit pendant le rendu, absent en batchmode
                yield return null;
            }
            Assert.AreEqual(EtatVr.Active, jeu.Session.Etat, jeu.Session.Message);

            // OpenXR met à jour ses propres appareils à chaque image : on les remplace par des copies qu'on commande.
            m_Tete = Remplacer(InputSystem.GetDevice<XRHMD>());
            Gauche = Remplacer(XRController.leftHand);
            Droite = Remplacer(XRController.rightHand);
        }

        static T Remplacer<T>(T appareil) where T : InputDevice
        {
            var copie = (T)InputSystem.AddDevice(appareil.layout);
            foreach (var usage in appareil.usages)
                InputSystem.AddDeviceUsage(copie, usage);
            InputSystem.RemoveDevice(appareil);
            return copie;
        }

        public void PlacerTete(Vector3 position, Quaternion rotation)
        {
            InputSystem.QueueDeltaStateEvent(m_Tete.centerEyePosition, position);
            InputSystem.QueueDeltaStateEvent(m_Tete.centerEyeRotation, rotation);
            InputSystem.QueueDeltaStateEvent(m_Tete.trackingState, 3);
        }

        /// <summary>Place une manette et sa visée, dans le repère du joueur.</summary>
        public static void Placer(InputDevice manette, Vector3 position, Quaternion rotation)
        {
            foreach (var pose in new[] { "device", "pointer" })
            {
                InputSystem.QueueDeltaStateEvent(manette.GetChildControl<InputControl<Vector3>>(pose + "Position"), position);
                InputSystem.QueueDeltaStateEvent(manette.GetChildControl<InputControl<Quaternion>>(pose + "Rotation"), rotation);
            }
            InputSystem.QueueDeltaStateEvent(manette.GetChildControl<InputControl<int>>("trackingState"), 3);
        }

        public static void Tirer(InputDevice manette, bool tire) =>
            InputSystem.QueueDeltaStateEvent(manette.GetChildControl<InputControl<float>>("trigger"), tire ? 1f : 0f);

        public void Dispose()
        {
            foreach (var appareil in new[] { m_Tete, Gauche, Droite })
            {
                if (appareil is { added: true })
                    InputSystem.RemoveDevice(appareil);
            }
            MockRuntime.Instance.enabled = false;
        }
    }
}
