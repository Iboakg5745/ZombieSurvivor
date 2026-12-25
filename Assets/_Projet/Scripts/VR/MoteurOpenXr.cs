using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace ZombieSurvivor.VR
{
    /// <summary>Démarre et arrête OpenXR à la demande, via XR Plug-in Management.</summary>
    public sealed class MoteurOpenXr : IMoteurXr
    {
        readonly List<XRDisplaySubsystem> m_Affichages = new();

        static XRManagerSettings Gestionnaire =>
            XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;

        public bool EstInitialise => Gestionnaire != null && Gestionnaire.activeLoader != null;

        public bool AffichageActif
        {
            get
            {
                SubsystemManager.GetSubsystems(m_Affichages);
                foreach (var affichage in m_Affichages)
                {
                    if (affichage.running)
                        return true;
                }
                return false;
            }
        }

        public IEnumerator Initialiser()
        {
            if (Gestionnaire == null)
            {
                Debug.LogWarning("Réglages XR absents du build. Relance Tools/Projet/Configurer le projet.");
                yield break;
            }

            RefuserLesDecisionsDuPackage();
            var etapes = Gestionnaire.InitializeLoader();
            while (etapes.MoveNext())
                yield return etapes.Current;
        }

        /// <summary>
        /// Quand le casque ferme la VR, le package OpenXR quitte le jeu ou relance la VR tout seul.
        /// Un hôte couperait alors la partie de tout le monde. On refuse les deux :
        /// <see cref="SessionVr.Surveiller"/> ramène le joueur sur écran plat.
        /// </summary>
        static void RefuserLesDecisionsDuPackage()
        {
            // Évènements statiques : « -= » évite les doublons, car ils survivent d'une partie à l'autre dans l'éditeur.
            OpenXRRuntime.wantsToQuit -= Refuser;
            OpenXRRuntime.wantsToQuit += Refuser;
            OpenXRRuntime.wantsToRestart -= Refuser;
            OpenXRRuntime.wantsToRestart += Refuser;
        }

        static bool Refuser() => false;

        public void DemarrerAffichage() => Gestionnaire.StartSubsystems();

        public void Arreter()
        {
            if (Gestionnaire != null && Gestionnaire.isInitializationComplete)
                Gestionnaire.DeinitializeLoader();
        }
    }
}
