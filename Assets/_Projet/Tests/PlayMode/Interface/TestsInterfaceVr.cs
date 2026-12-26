using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using ZombieSurvivor.Interface;
using ZombieSurvivor.Jeu;
using NotConstraint = NUnit.Framework.Constraints.NotConstraint;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Les menus sur le panneau VR, commandés par des manettes simulées, puis l'affichage au poignet.</summary>
    public sealed class TestsInterfaceVr
    {
        static readonly Vector3 s_Yeux = new(0f, 1.65f, 0f);
        static readonly Vector3 s_MainDroite = new(0.25f, 1.2f, 0.3f);
        static readonly Vector3 s_MainGauche = new(-0.25f, 1.2f, 0.3f);

        MaitreDuJeu m_Jeu;
        Menus m_Menus;
        PanneauMenuVr m_Panneau;
        CasqueSimule m_Casque;
        string m_FichierOptions;
        string m_OptionsAvant;

        [UnitySetUp]
        public IEnumerator MettreLeCasque()
        {
            m_FichierOptions = Path.Combine(Application.persistentDataPath, "Editeur", "options.json");
            m_OptionsAvant = File.Exists(m_FichierOptions) ? File.ReadAllText(m_FichierOptions) : null;
            File.Delete(m_FichierOptions);
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            m_Jeu.Automatique = true;
            m_Menus = Object.FindAnyObjectByType<Menus>();
            m_Panneau = Object.FindAnyObjectByType<PanneauMenuVr>();
            m_Casque = new CasqueSimule();
            yield return m_Casque.Mettre(m_Jeu);
            m_Casque.PlacerTete(s_Yeux, Quaternion.identity);
            CasqueSimule.Placer(m_Casque.Droite, s_MainDroite, Quaternion.identity);
            CasqueSimule.Placer(m_Casque.Gauche, s_MainGauche, Quaternion.identity);
            for (var i = 0; i < 5; i++)
                yield return null; // le panneau se place, puis les menus se mettent à sa taille
        }

        [UnityTearDown]
        public IEnumerator RetirerLeCasque()
        {
            m_Jeu.Quitter();
            m_Jeu.Session.Arreter();
            Object.Destroy(m_Menus.gameObject);
            yield return null;
            m_Casque.Dispose();
            if (m_OptionsAvant == null)
                File.Delete(m_FichierOptions);
            else
                File.WriteAllText(m_FichierOptions, m_OptionsAvant);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator LesDeuxManettesCommandentLesMenusEtLeClavier()
        {
            Assert.IsTrue(m_Panneau.Visible);
            var place = Quad.position;
            Assert.AreEqual(1.7f, Vector3.Distance(new Vector3(place.x, s_Yeux.y, place.z), s_Yeux), 0.02f);
            m_Casque.PlacerTete(s_Yeux + Vector3.right * 0.2f, Quaternion.Euler(0f, 40f, 0f));
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(place, Quad.position), 0.001f, "Le panneau ne suit pas la tête.");

            yield return Cliquer(m_Casque.Droite, Bouton("boutonRejoindre"));
            Assert.IsInstanceOf<EcranRejoindre>(m_Menus.Actuel);

            // Le clavier affiché, tapé d'une main puis de l'autre.
            var adresse = m_Menus.Racine.Q<TextField>("adresse");
            adresse.value = string.Empty;
            yield return Cliquer(m_Casque.Droite, adresse);
            Assert.IsFalse(m_Menus.Racine.Q<ClavierPanneau>().ClassListContains("cache"));
            var main = m_Casque.Gauche;
            foreach (var caractere in "10.0.0.7:7778")
            {
                yield return Cliquer(main, m_Menus.Racine.Query<Button>(className: "clavier__touche")
                    .Where(b => b.text == caractere.ToString()).First());
                main = main == m_Casque.Gauche ? m_Casque.Droite : m_Casque.Gauche;
            }
            Assert.AreEqual("10.0.0.7:7778", adresse.value);

            // Retour sur écran plat : même écran, même texte, et la souris revient.
            m_Jeu.BasculerVr();
            yield return null;
            yield return null;
            Assert.IsFalse(m_Panneau.Visible);
            Assert.IsInstanceOf<EcranRejoindre>(m_Menus.Actuel);
            Assert.AreEqual("10.0.0.7:7778", adresse.value);
            Assert.IsNull(m_Menus.GetComponent<UIDocument>().panelSettings.targetTexture);
        }

        [UnityTest]
        public IEnumerator EnPartieLePanneauSeFermeEtLaMontreEtLesAnnoncesSAffichent()
        {
            yield return Cliquer(m_Casque.Droite, Bouton("boutonSeul"));
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Monde.Client.Moi.EnVie, 40f, "partie");
            yield return null;
            yield return null;
            Assert.IsFalse(m_Panneau.Visible);
            Assert.IsNotNull(m_Jeu.Joueur.Poignet);
            Assert.IsFalse(Visible("Montre"), "Le dos de la main regarde ailleurs : la montre serait à l'envers.");
            CasqueSimule.Placer(m_Casque.Gauche, s_MainGauche, Quaternion.Euler(0f, 0f, -90f)); // paume vers le sol
            yield return null;
            yield return null;
            Assert.IsTrue(Visible("Montre"));
            Assert.AreEqual("500", Panneau("Montre").Q<Label>("points").text);
            yield return Attendre(() => Visible("Annonce"), 5f, "annonce du round");

            var affichage = Object.FindAnyObjectByType<AffichageVr>();
            var avancer = (TestDelegate)Delegate.CreateDelegate(typeof(TestDelegate), affichage, "LateUpdate");
            avancer();
            Assert.That(avancer, new NotConstraint(new AllocatingGCMemoryConstraint()));

            m_Menus.OuvrirPause();
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(m_Panneau.Visible);
            Assert.AreEqual(0f, Time.timeScale, "En solo, la pause arrête le jeu.");
            Assert.IsFalse(Visible("Annonce"));
            yield return Cliquer(m_Casque.Gauche, Bouton("reprendre")); // le jeu est arrêté : le pointeur marche quand même
            Assert.IsNull(m_Menus.Actuel);
        }

        Transform Quad => GameObject.Find("Panneau des menus VR").transform;

        Button Bouton(string nom) => m_Menus.Racine.Q<Button>(nom);

        static VisualElement Panneau(string nom)
        {
            var parent = Object.FindAnyObjectByType<AffichageVr>().transform;
            return parent.Find(nom).GetComponent<UIDocument>().rootVisualElement;
        }

        static bool Visible(string nom) => !Panneau(nom).ClassListContains("cache");

        /// <summary>Vise le milieu de l'élément depuis la main, tire, puis relâche.</summary>
        IEnumerator Cliquer(InputDevice manette, VisualElement element)
        {
            yield return null; // laisse la mise en page se finir
            var taille = element.panel.visualTree.layout.size;
            var milieu = element.worldBound.center;
            var cible = Quad.TransformPoint(milieu.x / taille.x - 0.5f, 0.5f - milieu.y / taille.y, 0f);
            var origine = m_Jeu.Origine.transform;
            var main = manette == m_Casque.Droite ? s_MainDroite : s_MainGauche;
            var sens = origine.InverseTransformPoint(cible) - main;
            CasqueSimule.Placer(manette, main, Quaternion.LookRotation(sens));
            yield return null;
            yield return null;
            Debug.Log($"DBG rot {((InputControl<Quaternion>)manette["pointerRotation"]).ReadValue()} voulu {Quaternion.LookRotation(sens)} rond2 {m_Menus.Racine.Q(className:"pointeur").style.translate} cible {cible} {element.name} {milieu} {taille} quad {Quad.position} rond {m_Menus.Racine.Q(className:"pointeur").resolvedStyle.translate} cache {m_Menus.Racine.Q(className:"pointeur").ClassListContains("cache")} pick {(element.panel.Pick(milieu) as VisualElement)?.name} lu {((InputControl<Vector3>)manette["pointerPosition"]).ReadValue()} {string.Join(",",manette.usages)}");
            CasqueSimule.Tirer(manette, true);
            yield return null;
            yield return null;
            CasqueSimule.Tirer(manette, false);
            yield return null;
            yield return null;
        }

        IEnumerator Attendre(Func<bool> condition, float secondes, string quoi)
        {
            var limite = Time.realtimeSinceStartup + secondes;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limite, $"Trop long : {quoi}. {m_Jeu.Etat} {m_Jeu.Message}");
                yield return null;
            }
        }
    }
}
