using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZombieSurvivor.Interface;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Tests.PlayMode
{
    public sealed class TestsMenu
    {
        sealed class MoteurSansCasque : IMoteurXr
        {
            public bool EstInitialise => false;
            public bool AffichageActif => false;
            public IEnumerator Initialiser() { yield return null; }
            public void DemarrerAffichage() => Assert.Fail("L'affichage ne doit pas démarrer sans runtime.");
            public void Arreter() { }
        }

        [UnityTest]
        public IEnumerator LeMenuSAfficheEtResteSurEcranPlatSansCasque()
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;

            var menu = Object.FindAnyObjectByType<MenuPrincipal>();
            var racine = menu.GetComponent<UIDocument>().rootVisualElement;
            var boutonVr = racine.Q<Button>("boutonVr");
            var etat = racine.Q<Label>("etat");

            Assert.IsNotNull(racine.Q<Button>("boutonQuitter"));
            Assert.AreEqual(EtatVr.Arretee, menu.Session.Etat, "La VR ne doit pas démarrer seule.");
            StringAssert.Contains(Application.version, racine.Q<Label>("version").text);

            menu.UtiliserSession(new SessionVr(new MoteurSansCasque()));
            var position = Camera.main.transform.position;
            menu.BasculerVr();
            Assert.IsFalse(boutonVr.enabledSelf, "Pas de double démarrage.");
            yield return null;
            yield return null;

            Assert.AreEqual(EtatVr.Echec, menu.Session.Etat);
            Assert.AreEqual(SessionVr.MessageAucunCasque, etat.text);
            Assert.IsTrue(boutonVr.enabledSelf, "On doit pouvoir réessayer.");
            Assert.AreSame(boutonVr, racine.panel.focusController.focusedElement, "Le clavier et la manette doivent garder un bouton actif.");
            Assert.AreEqual(position, Camera.main.transform.position);
        }
    }
}
