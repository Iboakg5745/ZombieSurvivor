using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Interface;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;
using NotConstraint = NUnit.Framework.Constraints.NotConstraint;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Parcours complets dans les vrais menus, avec un clavier et une manette simulés.</summary>
    public sealed class TestsInterface
    {
        const ushort k_Port = 7793;

        MaitreDuJeu m_Jeu;
        Menus m_Menus;
        Keyboard m_Clavier;
        Gamepad m_Manette;
        AmiSimule m_Ami;
        InputSettings.BackgroundBehavior m_ArrierePlan;
        InputSettings.EditorInputBehaviorInPlayMode m_Editeur;
        string m_FichierOptions;
        string m_OptionsAvant;

        [UnitySetUp]
        public IEnumerator OuvrirLeMenu()
        {
            // Les options de la personne qui lance les tests sont remises à la fin.
            m_FichierOptions = Path.Combine(Application.persistentDataPath, "Editeur", "options.json");
            m_OptionsAvant = File.Exists(m_FichierOptions) ? File.ReadAllText(m_FichierOptions) : null;
            File.Delete(m_FichierOptions);

            // L'éditeur de test n'a pas le focus : ses appareils simulés doivent quand même marcher.
            m_ArrierePlan = InputSystem.settings.backgroundBehavior;
            m_Editeur = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            m_Clavier = InputSystem.AddDevice<Keyboard>();
            m_Manette = InputSystem.AddDevice<Gamepad>();

            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            m_Jeu.Automatique = true;
            m_Menus = Object.FindAnyObjectByType<Menus>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Ranger()
        {
            m_Ami?.Partir();
            m_Ami = null;
            m_Jeu.Quitter();
            Object.Destroy(m_Menus.gameObject); // en se fermant, il enregistre les options
            yield return null;
            if (m_OptionsAvant == null)
                File.Delete(m_FichierOptions);
            else
                File.WriteAllText(m_FichierOptions, m_OptionsAvant);
            InputSystem.RemoveDevice(m_Clavier);
            InputSystem.RemoveDevice(m_Manette);
            InputSystem.settings.backgroundBehavior = m_ArrierePlan;
            InputSystem.settings.editorInputBehaviorInPlayMode = m_Editeur;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator LeMenuSUtiliseAuClavierSeul()
        {
            Assert.AreEqual("boutonSeul", NomFocus);
            yield return Appuyer(Key.DownArrow);
            Assert.AreEqual("boutonCreer", NomFocus);
            yield return Appuyer(Key.DownArrow);
            yield return Appuyer(Key.Enter);
            Assert.IsInstanceOf<EcranRejoindre>(m_Menus.Actuel);
            yield return Appuyer(Key.Escape);
            Assert.IsInstanceOf<EcranPrincipal>(m_Menus.Actuel, "Un seul retour par appui.");
            Assert.AreEqual("boutonRejoindre", NomFocus, "On retrouve sa place.");
        }

        [UnityTest]
        public IEnumerator LeMenuSUtiliseALaManetteEtLesIconesSuivent()
        {
            yield return Appuyer(GamepadButton.DpadDown);
            yield return Appuyer(GamepadButton.South);
            Assert.IsInstanceOf<EcranCreer>(m_Menus.Actuel);
            Assert.IsTrue(m_Jeu.Commandes.Manette);

            // Valider un champ ouvre le clavier affiché : on écrit sans vrai clavier.
            yield return Appuyer(GamepadButton.South);
            var clavier = m_Menus.Racine.Q<ClavierPanneau>();
            Assert.IsFalse(clavier.ClassListContains("cache"));
            yield return Attendre(() => m_Menus.Racine.focusController.focusedElement is Button, 2f, "focus sur le clavier affiché");
            yield return Appuyer(GamepadButton.South);
            Assert.AreEqual("1", m_Menus.Racine.Q<TextField>("pseudoCreer").value);
            yield return Appuyer(GamepadButton.East);
            Assert.IsTrue(clavier.ClassListContains("cache"), "B ferme d'abord le clavier.");
            Assert.IsInstanceOf<EcranCreer>(m_Menus.Actuel);
            yield return Appuyer(GamepadButton.East);
            Assert.IsInstanceOf<EcranPrincipal>(m_Menus.Actuel);
            yield return Appuyer(Key.A);
            Assert.IsFalse(m_Jeu.Commandes.Manette);
        }

        [UnityTest]
        public IEnumerator UneAdresseFausseSExpliqueEtUnRefusLaisseReessayer()
        {
            Cliquer("boutonRejoindre");
            yield return null;
            Champ("adresse").value = "pas une adresse !";
            Cliquer("validerRejoindre");
            StringAssert.Contains("Adresse illisible", Texte("messageRejoindre"));

            Champ("pseudoRejoindre").value = "Ali";
            Champ("adresse").value = "127.0.0.1:7794";
            m_Jeu.Liaison.Reseau.DelaiConnexion = 1f;
            LogAssert.Expect(LogType.Error, new Regex("Failed to connect to server"));
            Cliquer("validerRejoindre");
            Assert.AreEqual(EtatJeu.Connexion, m_Jeu.Etat);
            yield return null;
            Assert.IsInstanceOf<EcranAttente>(m_Menus.Actuel);
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.Menu, 15f, "échec de la connexion");
            yield return null;
            Assert.IsInstanceOf<EcranRejoindre>(m_Menus.Actuel);
            Assert.IsNotEmpty(Texte("messageRejoindre"));
            Assert.AreEqual("127.0.0.1:7794", Champ("adresse").value, "L'adresse reste à corriger.");
            Assert.AreEqual("127.0.0.1:7794", m_Jeu.Options.adresses[0]);

            Cliquer("validerRejoindre");
            yield return null;
            Cliquer("annuler");
            yield return null;
            Assert.AreEqual(EtatJeu.Menu, m_Jeu.Etat);
        }

        [UnityTest]
        public IEnumerator UnePartieAPlusieursDuSalonALaPause()
        {
            Cliquer("boutonCreer");
            yield return null;
            Champ("pseudoCreer").value = "Hôte";
            Champ("portCreer").value = "0";
            Cliquer("validerCreer");
            Assert.AreEqual(Textes.PortInvalide, Texte("messageCreer"));
            Champ("portCreer").value = k_Port.ToString();
            Cliquer("validerCreer");
            yield return EntrerEnPartie();
            StringAssert.Contains($"{k_Port} (UDP)", TexteJeu("texteSalon"));

            m_Ami = new AmiSimule(m_Jeu, k_Port, "Mehmet");
            yield return Attendre(() => m_Jeu.Monde.Client.Joueurs.Count == 2, 10f, "arrivée de l'ami");
            yield return null;
            StringAssert.Contains("Mehmet", TexteJeu("joueursSalon"));

            yield return Appuyer(Key.Enter);
            Assert.AreNotEqual(PhaseRound.Salon, m_Jeu.Monde.Client.Round.Phase);
            yield return Appuyer(Key.Escape);
            Assert.IsInstanceOf<EcranPause>(m_Menus.Actuel);
            yield return null;
            Assert.IsTrue(m_Jeu.MenuOuvert);
            Assert.AreEqual(1f, Time.timeScale, "Avec des amis, la partie continue.");
            StringAssert.Contains("continue", Texte("notePause"));
            yield return Appuyer(Key.Escape);
            Assert.IsNull(m_Menus.Actuel);

            yield return Appuyer(Key.Escape);
            Cliquer("quitterPause");
            yield return null;
            StringAssert.Contains("pour tout le monde", Texte("texteConfirmation"));
            Cliquer("oui");
            yield return null;
            Assert.AreEqual(EtatJeu.Menu, m_Jeu.Etat);
            Assert.IsInstanceOf<EcranPrincipal>(m_Menus.Actuel);
        }

        [UnityTest]
        public IEnumerator EnSoloLaPauseArreteLeJeuPuisLaPartieSOuvreAuxAmis()
        {
            Cliquer("boutonSeul");
            yield return EntrerEnPartie();
            yield return Appuyer(Key.Escape);
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);

            Cliquer("ouvrir");
            yield return null;
            Champ("portOuvrir").value = k_Port.ToString();
            Cliquer("validerOuvrir");
            Assert.IsTrue(m_Jeu.Liaison.EstOuverte, Texte("messageOuvrir"));
            StringAssert.Contains($"{k_Port} (UDP)", Texte("aideOuvrir"));
            yield return null;
            yield return null;
            Assert.AreEqual(1f, Time.timeScale);

            yield return Appuyer(Key.Escape);
            Cliquer("recommencer");
            yield return null;
            var premiere = m_Jeu.Monde.Client.Id;
            Cliquer("oui");
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Monde.Client.Id != premiere, 30f, "nouvelle partie");
            yield return null;
            Assert.IsNull(m_Menus.Actuel);
        }

        [UnityTest]
        public IEnumerator LaFinDePartieMontreLeTableauEtRejoue()
        {
            var regles = Object.Instantiate(m_Jeu.Contenu.reglages);
            regles.vie = 1;
            regles.reanimationsSeul = 0;
            regles.attentePremiere = 0f;
            regles.intervalle = 0.1f;
            regles.distanceMinimale = 2f;
            m_Jeu.ReglagesEssai = regles;
            Cliquer("boutonSeul");
            yield return EntrerEnPartie();
            yield return Attendre(() => m_Jeu.Monde.Client.Round.Phase == PhaseRound.Termine, 90f, "mort du joueur");
            yield return Attendre(() => m_Menus.Actuel is EcranFin, 10f, "écran de fin");
            StringAssert.Contains("round 1", Texte("titreFin"));
            var premiere = m_Jeu.Monde.Client.Id;
            Cliquer("rejouer");
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Monde.Client.Id != premiere, 30f, "nouvelle partie");
        }

        [UnityTest]
        public IEnumerator ToutesLesOptionsSontReglablesEtGardees()
        {
            Cliquer("boutonOptions");
            yield return null;
            var ecran = m_Menus.Options;
            var champs = Enumerable.Range(0, ecran.NombreOnglets).SelectMany(i =>
            {
                ecran.Choisir(i);
                return ecran.Champs.ToArray();
            }).ToArray();
            CollectionAssert.AreEquivalent(typeof(OptionsJeu).GetFields().Select(c => c.Name), champs);

            ecran.Choisir(0);
            yield return Appuyer(Key.DownArrow);
            Assert.IsInstanceOf<ReglageNombre>(m_Menus.Racine.focusController.focusedElement);
            yield return Appuyer(Key.RightArrow);
            Assert.AreEqual(66f, m_Jeu.Options.champVision, 0.001f, "Effet immédiat.");
            yield return Appuyer(Key.Escape);
            Assert.IsInstanceOf<EcranPrincipal>(m_Menus.Actuel);
            var relues = JsonUtility.FromJson<OptionsJeu>(File.ReadAllText(m_FichierOptions));
            Assert.AreEqual(66f, relues.champVision, 0.001f);

            Cliquer("boutonOptions");
            yield return null;
            Cliquer("origine");
            Assert.AreEqual(65f, m_Jeu.Options.champVision, 0.001f);
        }

        [UnityTest]
        public IEnumerator UneToucheChangeeServitEtSesDoublesSontSignales()
        {
            Cliquer("boutonOptions");
            yield return null;
            m_Menus.Options.Choisir(1);
            yield return null;

            yield return ChangerTouche(Commandes.NomRecharger, Key.T);
            StringAssert.EndsWith("/t", Ligne(Commandes.NomRecharger).Commande.Action.bindings[0].effectivePath);
            Assert.IsEmpty(Conflit(Commandes.NomRecharger));

            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState(Key.T));
            yield return null;
            Assert.IsTrue(m_Jeu.Commandes.Lire(m_Jeu.Options, 0.01f).Recharger);
            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState());
            yield return null;

            yield return ChangerTouche(Commandes.NomUtiliser, Key.T);
            StringAssert.Contains(Commandes.NomRecharger, Conflit(Commandes.NomUtiliser));
            StringAssert.Contains(Commandes.NomUtiliser, Conflit(Commandes.NomRecharger));

            yield return ChangerTouche(Commandes.NomUtiliser, Key.Escape);
            StringAssert.EndsWith("/t", Ligne(Commandes.NomUtiliser).Commande.Action.bindings[0].effectivePath, "Échap annule.");
            Assert.IsInstanceOf<EcranOptions>(m_Menus.Actuel, "Échap n'a pas fermé les options.");

            m_Menus.Options.Retour();
            using var autres = new Commandes(JsonUtility.FromJson<OptionsJeu>(File.ReadAllText(m_FichierOptions)));
            StringAssert.EndsWith("/t", autres.Trouver(Commandes.NomRecharger).Action.bindings[0].effectivePath);
        }

        [UnityTest]
        public IEnumerator LAffichageNAlloueRienPendantLeJeu()
        {
            Cliquer("boutonSeul");
            yield return EntrerEnPartie();
            for (var i = 0; i < 30; i++)
                yield return null;
            var affichage = Object.FindAnyObjectByType<Affichage>();
            var avancer = (TestDelegate)Delegate.CreateDelegate(typeof(TestDelegate), affichage, "LateUpdate");
            avancer();
            Assert.That(avancer, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }

        string NomFocus => (m_Menus.Racine.focusController.focusedElement as VisualElement)?.name;

        TextField Champ(string nom) => m_Menus.Racine.Q<TextField>(nom);

        string Texte(string nom) => m_Menus.Racine.Q<Label>(nom).text;

        static string TexteJeu(string nom) =>
            Object.FindAnyObjectByType<Affichage>().GetComponent<UIDocument>().rootVisualElement.Q<Label>(nom).text;

        ReglageTouche Ligne(string nom) =>
            m_Menus.Racine.Query<ReglageTouche>().Where(l => l.Commande.Nom == nom && !l.Commande.Manette).First();

        string Conflit(string nom) => Ligne(nom).Q<Label>(className: "conflit").text;

        void Cliquer(string nom)
        {
            var bouton = m_Menus.Racine.Q<Button>(nom);
            Assert.IsTrue(bouton.enabledInHierarchy, nom);
            using var valider = NavigationSubmitEvent.GetPooled();
            valider.target = bouton;
            bouton.SendEvent(valider);
        }

        IEnumerator ChangerTouche(string nom, Key touche)
        {
            using (var valider = NavigationSubmitEvent.GetPooled())
            {
                valider.target = Ligne(nom);
                Ligne(nom).SendEvent(valider);
            }
            Assert.IsTrue(m_Menus.Options.EnCapture);
            yield return null;
            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState(touche));
            yield return Attendre(() => !m_Menus.Options.EnCapture, 3f, "nouvelle touche");
            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>
        /// Un appui : l'appareil simulé pour le jeu, et l'évènement de navigation que Unity en tire pour l'interface.
        /// Unity n'envoie pas lui-même le second à une application sans focus, ce qui est le cas pendant les tests.
        /// </summary>
        IEnumerator Appuyer(Key touche)
        {
            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState(touche));
            yield return null;
            Naviguer(touche switch
            {
                Key.DownArrow => NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down),
                Key.RightArrow => NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Right),
                Key.Enter => NavigationSubmitEvent.GetPooled(),
                Key.Escape => NavigationCancelEvent.GetPooled(),
                _ => null
            });
            yield return null;
            InputSystem.QueueStateEvent(m_Clavier, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.1f);
        }

        IEnumerator Appuyer(GamepadButton bouton)
        {
            InputSystem.QueueStateEvent(m_Manette, new GamepadState(bouton));
            yield return null;
            Naviguer(bouton switch
            {
                GamepadButton.DpadDown => NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down),
                GamepadButton.South => NavigationSubmitEvent.GetPooled(),
                GamepadButton.East => NavigationCancelEvent.GetPooled(),
                _ => null
            });
            yield return null;
            InputSystem.QueueStateEvent(m_Manette, new GamepadState());
            yield return new WaitForSecondsRealtime(0.1f);
        }

        void Naviguer(EventBase evenement)
        {
            using (evenement)
            {
                if (evenement == null || m_Menus.Racine.focusController.focusedElement is not VisualElement cible)
                    return;
                evenement.target = cible;
                cible.SendEvent(evenement);
            }
        }

        IEnumerator EntrerEnPartie()
        {
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie, 40f, "chargement");
            yield return Attendre(() => m_Jeu.Monde.Client.Moi.EnVie, 5f, "apparition");
        }

        IEnumerator Attendre(Func<bool> condition, float secondes, string quoi)
        {
            var limite = Time.realtimeSinceStartup + secondes;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limite, $"Trop long : {quoi}. {m_Jeu.Etat} {m_Jeu.Message}");
                m_Ami?.Avancer();
                yield return null;
            }
        }
    }
}
