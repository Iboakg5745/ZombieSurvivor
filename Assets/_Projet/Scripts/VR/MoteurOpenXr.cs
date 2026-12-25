using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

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

            var etapes = Gestionnaire.InitializeLoader();
            while (etapes.MoveNext())
                yield return etapes.Current;
        }

        public void DemarrerAffichage() => Gestionnaire.StartSubsystems();

        public void Arreter()
        {
            if (Gestionnaire != null && Gestionnaire.isInitializationComplete)
                Gestionnaire.DeinitializeLoader();
        }
    }
}
