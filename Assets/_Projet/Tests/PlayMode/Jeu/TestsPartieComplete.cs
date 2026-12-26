using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Le vrai jeu, de la scène du menu à la partie : chargement, combat d'un robot, relance, retour au menu.</summary>
    public sealed class TestsPartieComplete
    {
        MaitreDuJeu m_Jeu;

        [UnitySetUp]
        public IEnumerator OuvrirLeMenu()
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            m_Jeu.Automatique = true;
        }

        /// <summary>Quitte la partie : sa map resterait chargée pendant les tests suivants.</summary>
        [UnityTearDown]
        public IEnumerator Ranger()
        {
            m_Jeu.Quitter();
            yield return null;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator UnRobotSurvitAuPremierRound()
        {
            m_Jeu.JouerSeul();
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie, 20f, "chargement");
            Assert.IsFalse(m_Jeu.Liaison.EstOuverte, "Une partie solo n'ouvre aucun port.");
            Assert.AreEqual(Mathf.RoundToInt(m_Jeu.Options.zombiesMaximum), m_Jeu.Liaison.Serveur.PlafondVivants, "Option de l'hôte.");

            var joueur = (JoueurPlat)m_Jeu.Joueur;
            joueur.Source = new Robot(m_Jeu.Monde, joueur, true).Decider;
            var client = m_Jeu.Monde.Client;
            yield return Attendre(() => client.Moi.EnVie, 5f, "apparition");
            yield return Attendre(() => client.Moi.Eliminations >= 3, 60f, "trois zombies tués");
            Assert.Greater(client.Moi.Points, 0);
        }

        [UnityTest]
        public IEnumerator UnePartieRelanceeRepartDeZero()
        {
            m_Jeu.JouerSeul();
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie, 20f, "chargement");
            var premiere = m_Jeu.Monde.Client.Id;
            m_Jeu.Relancer();
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Monde.Client.Id != premiere, 20f, "seconde partie");
            Assert.AreEqual(1, Object.FindObjectsByType<JoueurPlat>().Length, "Rien ne reste de la première partie.");

            m_Jeu.Quitter();
            yield return null;
            Assert.AreEqual(EtatJeu.Menu, m_Jeu.Etat);
            Assert.IsNull(GameObject.Find("Partie"));
            Assert.AreEqual(1, Object.FindObjectsByType<Camera>().Count(c => c.enabled));
        }

        [UnityTest]
        public IEnumerator QuitterPendantLeChargementNeLaisseRien()
        {
            for (var images = 0; images < 6; images++)
            {
                m_Jeu.JouerSeul();
                for (var i = 0; i < images; i++)
                    yield return null;
                m_Jeu.Quitter();
                for (var i = 0; i < 20; i++)
                    yield return null;
                Assert.AreEqual(EtatJeu.Menu, m_Jeu.Etat, $"Quitté après {images} images.");
                Assert.IsNull(GameObject.Find("Partie"), $"Quitté après {images} images.");
            }
        }

        IEnumerator Attendre(Func<bool> condition, float secondes, string quoi)
        {
            var limite = Time.realtimeSinceStartup + secondes;
            while (!condition())
            {
                if (m_Jeu.Etat == EtatJeu.Menu)
                    Assert.Fail($"Retour au menu en attendant : {quoi}. Message : {m_Jeu.Message}");
                Assert.Less(Time.realtimeSinceStartup, limite, $"Trop long : {quoi}. {Situation()}");
                yield return null;
            }
        }

        string Situation()
        {
            if (m_Jeu.Monde == null)
                return $"{m_Jeu.Etat}, {m_Jeu.Message}";
            var client = m_Jeu.Monde.Client;
            return $"{m_Jeu.Etat}, round {client.Round.Numero} {client.Round.Phase}, {client.Restants} restants, "
                   + $"{m_Jeu.Monde.Ennemis.Visibles} visibles, {client.Moi.Situation}, {client.Moi.Eliminations} éliminations, "
                   + $"pieds {m_Jeu.Joueur.Pieds}, arme {client.Arme(0)}";
        }
    }
}
