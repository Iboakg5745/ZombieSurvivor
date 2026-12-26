using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.XR.Management;
using ZombieSurvivor.Interface;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Le menu réel, avec un faux système VR.</summary>
    public sealed class TestsMenu
    {
        sealed class FauxMoteur : IMoteurXr
        {
            public bool CasquePresent;
            public bool EstInitialise { get; private set; }
            public bool AffichageActif => EstInitialise;

            public IEnumerator Initialiser()
            {
                yield return null;
                EstInitialise = CasquePresent;
            }

            public void DemarrerAffichage() => Assert.IsTrue(CasquePresent, "L'affichage ne doit pas démarrer sans casque.");
            public void Arreter() => EstInitialise = false;
        }

        FauxMoteur m_Moteur;
        MaitreDuJeu m_Jeu;
        Button m_BoutonVr;
        Label m_Etat;

        Focusable Focus => m_BoutonVr.panel.focusController.focusedElement;

        [UnitySetUp]
        public IEnumerator OuvrirLeMenu()
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;

            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            var racine = Object.FindAnyObjectByType<MenuPrincipal>().GetComponent<UIDocument>().rootVisualElement;
            m_BoutonVr = racine.Q<Button>("boutonVr");
            m_Etat = racine.Q<Label>("etat");
            Assert.AreEqual(EtatVr.Arretee, m_Jeu.Session.Etat, "La VR ne doit pas démarrer seule.");
            Assert.IsNull(XRGeneralSettings.Instance.Manager.activeLoader, "OpenXR ne doit pas démarrer seul.");

            m_Moteur = new FauxMoteur();
            m_Jeu.UtiliserSession(new SessionVr(m_Moteur));
            yield return null;
        }

        IEnumerator BasculerVr()
        {
            m_Jeu.BasculerVr();
            while (m_Jeu.Session.Etat == EtatVr.Demarrage)
                yield return null;
        }

        [UnityTest]
        public IEnumerator SansCasqueLeMenuResteSurEcranPlat()
        {
            var racine = m_BoutonVr.panel.visualTree;
            StringAssert.Contains(Application.version, racine.Q<Label>("version").text);
            StringAssert.Contains("Joueur", racine.Q<Label>("identite").text);
            var position = Camera.main.transform.position;

            m_Jeu.BasculerVr();
            yield return null;
            Assert.IsFalse(m_BoutonVr.enabledSelf, "Pas de double démarrage.");
            StringAssert.Contains("Recherche", m_Etat.text);
            while (m_Jeu.Session.Etat == EtatVr.Demarrage)
                yield return null;

            Assert.AreEqual(EtatVr.Echec, m_Jeu.Session.Etat);
            Assert.AreEqual(SessionVr.MessageAucunCasque, m_Etat.text);
            Assert.IsTrue(m_BoutonVr.enabledSelf, "On doit pouvoir réessayer.");
            Assert.AreSame(m_BoutonVr, Focus, "Le clavier et la manette doivent garder un bouton actif.");
            Assert.AreEqual(position, Camera.main.transform.position);
        }

        [UnityTest]
        public IEnumerator LaCameraSuitLaTeteSeulementEnVr([Values] bool fermeeDepuisLeCasque)
        {
            m_Moteur.CasquePresent = true;
            var camera = Camera.main.transform;
            var suivi = camera.GetComponent<TrackedPoseDriver>();
            var position = camera.position;
            var champ = Camera.main.fieldOfView;
            Assert.IsFalse(suivi.enabled);

            yield return BasculerVr();
            Assert.AreEqual(EtatVr.Active, m_Jeu.Session.Etat);
            Assert.IsTrue(suivi.enabled);
            Assert.AreEqual("Revenir sur écran plat", m_BoutonVr.text);

            camera.SetPositionAndRotation(new Vector3(1f, 1.2f, 3f), Quaternion.Euler(20f, 30f, 0f));
            Camera.main.fieldOfView = 109f; // URP le fait à chaque image dessinée pour un casque
            if (fermeeDepuisLeCasque)
                m_Moteur.Arreter();
            else
                m_Jeu.BasculerVr();
            yield return null;

            Assert.IsFalse(suivi.enabled);
            Assert.AreEqual(position, camera.position, "La caméra doit revenir à sa place.");
            Assert.AreEqual(Quaternion.identity, camera.rotation);
            Assert.AreEqual(champ, Camera.main.fieldOfView, "Le champ de vision du casque ne doit pas rester.");
            Assert.AreEqual("Passer en VR", m_BoutonVr.text);
            Assert.AreEqual(fermeeDepuisLeCasque ? SessionVr.MessageCoupure : "Mode écran plat", m_Etat.text);
        }

        [UnityTest]
        public IEnumerator LeMenuSUtiliseSansSouris()
        {
            yield return null;
            Assert.AreSame(m_BoutonVr, Focus);

            Naviguer(NavigationMoveEvent.Direction.Down);
            Assert.AreEqual("boutonQuitter", ((VisualElement)Focus).name);
            Naviguer(NavigationMoveEvent.Direction.Up);
            Assert.AreSame(m_BoutonVr, Focus);

            using (var valider = NavigationSubmitEvent.GetPooled())
            {
                valider.target = m_BoutonVr;
                m_BoutonVr.SendEvent(valider);
            }
            Assert.AreEqual(EtatVr.Demarrage, m_Jeu.Session.Etat);
        }

        void Naviguer(NavigationMoveEvent.Direction direction)
        {
            var depart = (VisualElement)Focus;
            using var deplacement = NavigationMoveEvent.GetPooled(direction);
            deplacement.target = depart;
            depart.SendEvent(deplacement);
        }
    }
}
