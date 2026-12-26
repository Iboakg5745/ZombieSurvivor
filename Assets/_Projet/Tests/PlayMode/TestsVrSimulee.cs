using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features.Mock;
using UnityEngine.XR.OpenXR.NativeTypes;
using ZombieSurvivor.Interface;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.VR;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Le vrai démarrage d'OpenXR, avec le casque simulé du package. Ne dit rien du confort ni de l'image dans un vrai casque.
    /// N'utilise pas MockOpenXREnvironment : il remplace les réglages XR du projet sur le disque, ne les remet pas
    /// si le test est coupé, et efface le dossier Assets/Temp.
    /// </summary>
    public sealed class TestsVrSimulee
    {
        public enum Coupure
        {
            SortieDepuisLeCasque,
            SessionPerdue,
            RuntimePerdu
        }

        MaitreDuJeu m_Jeu;

        static bool OpenXrCharge => XRGeneralSettings.Instance.Manager.activeLoader != null;

        [DllImport("UnityOpenXR", EntryPoint = "messagepump_PumpMessageLoop")]
        static extern void LireLesEvenementsDuCasque();

        [UnitySetUp]
        public IEnumerator BrancherUnCasqueSimule()
        {
#if UNITY_EDITOR
            // Un test coupé en route ne passe pas par Debrancher : le vrai casque doit remarcher ensuite.
            UnityEditor.EditorApplication.playModeStateChanged -= DebrancherEnSortant;
            UnityEditor.EditorApplication.playModeStateChanged += DebrancherEnSortant;
#endif
            MockRuntime.ResetDefaults();
            MockRuntime.Instance.enabled = true;

            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
        }

        [TearDown]
        public void Debrancher()
        {
            m_Jeu.Session.Arreter();
            MockRuntime.Instance.enabled = false;
        }

#if UNITY_EDITOR
        static void DebrancherEnSortant(UnityEditor.PlayModeStateChange etape)
        {
            if (etape == UnityEditor.PlayModeStateChange.EnteredEditMode)
                MockRuntime.Instance.enabled = false;
        }
#endif

        IEnumerator AttendreTantQue(Func<bool> condition, string quoi)
        {
            var limite = Time.realtimeSinceStartup + 10f;
            while (condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limite, quoi);
                // OpenXR lit ces évènements pendant le rendu, absent en batchmode.
                if (OpenXrCharge)
                    LireLesEvenementsDuCasque();
                yield return null;
            }
        }

        IEnumerator PasserEnVr()
        {
            m_Jeu.BasculerVr();
            yield return AttendreTantQue(() => m_Jeu.Session.Etat == EtatVr.Demarrage, "Démarrage de la VR trop long.");
            Assert.AreEqual(EtatVr.Active, m_Jeu.Session.Etat, m_Jeu.Session.Message);
        }

        [UnityTest]
        public IEnumerator PasseEnVrEtRevientPlusieursFois()
        {
            for (var i = 0; i < 2; i++)
            {
                yield return PasserEnVr();
                Assert.IsTrue(OpenXrCharge);
                var entrees = new List<XRInputSubsystem>();
                SubsystemManager.GetSubsystems(entrees);
                Assert.AreEqual(1, entrees.Count);
                Assert.AreEqual(TrackingOriginModeFlags.Floor, entrees[0].GetTrackingOriginMode(),
                    "La hauteur du joueur doit se mesurer depuis le sol.");

                m_Jeu.BasculerVr();
                Assert.AreEqual(EtatVr.Arretee, m_Jeu.Session.Etat);
                Assert.IsFalse(OpenXrCharge);
                yield return null;
            }
        }

        /// <summary>Sans notre refus, le package OpenXR fermerait le jeu, donc ce test aussi.</summary>
        [UnityTest]
        public IEnumerator FermerLaVrDepuisLeCasqueGardeLeJeuOuvert([Values] Coupure coupure)
        {
            yield return PasserEnVr();
            yield return AttendreTantQue(() => MockRuntime.sessionState != XrSessionState.Focused, "Session VR jamais au premier plan.");

            switch (coupure)
            {
                case Coupure.SortieDepuisLeCasque:
                    MockRuntime.RequestExitSession();
                    break;
                case Coupure.SessionPerdue:
                    Assert.IsTrue(MockRuntime.TransitionToState(XrSessionState.LossPending, true));
                    break;
                case Coupure.RuntimePerdu:
                    MockRuntime.CauseInstanceLoss();
                    break;
            }
            yield return AttendreTantQue(() => m_Jeu.Session.Etat == EtatVr.Active, "La coupure n'est pas détectée.");

            Assert.AreEqual(EtatVr.Echec, m_Jeu.Session.Etat);
            var etat = Object.FindAnyObjectByType<MenuPrincipal>().GetComponent<UIDocument>().rootVisualElement.Q<Label>("etat");
            Assert.AreEqual(SessionVr.MessageCoupure, etat.text);
            for (var i = 0; i < 10; i++)
                yield return null; // le package décide de fermer le jeu quelques images plus tard

            yield return PasserEnVr();
        }
    }
}
