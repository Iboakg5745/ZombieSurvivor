using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Lecture des manettes par l'Input System, avec les descriptions que les profils OpenXR donnent aux manettes Quest.</summary>
    public sealed class TestsManettesVr
    {
        InputDevice m_Casque;
        InputDevice m_Gauche;
        InputDevice m_Droite;
        LecteurManettes m_Lecteur;

        void Brancher(string manette)
        {
            m_Casque = InputSystem.AddDevice("XRHMD");
            m_Gauche = InputSystem.AddDevice(manette);
            InputSystem.SetDeviceUsage(m_Gauche, CommonUsages.LeftHand);
            m_Droite = InputSystem.AddDevice(manette);
            InputSystem.SetDeviceUsage(m_Droite, CommonUsages.RightHand);
            m_Lecteur = new LecteurManettes();
        }

        [TearDown]
        public void Debrancher()
        {
            m_Lecteur?.Dispose();
            m_Lecteur = null;
            foreach (var appareil in new[] { m_Casque, m_Gauche, m_Droite })
            {
                if (appareil is { added: true })
                    InputSystem.RemoveDevice(appareil);
            }
        }

        [Test]
        public void SansAppareilRienNEstSuivi()
        {
            m_Lecteur = new LecteurManettes();
            var entrees = m_Lecteur.Lire();
            Assert.IsFalse(entrees.TeteSuivie);
            Assert.IsFalse(entrees.Gauche.Active || entrees.Gauche.Suivie || entrees.Droite.Suivie);
        }

        [UnityTest]
        public IEnumerator ChaqueCommandeArriveDansLaBonneMain([Values("QuestTouchPlusController", "OculusTouchController")] string modele)
        {
            Brancher(modele);
            var tournee = Quaternion.Euler(20f, 45f, 0f);
            Envoyer(m_Casque, e =>
            {
                Ecrire(m_Casque, "trackingState", 3, e);
                Ecrire(m_Casque, "centerEyePosition", new Vector3(0.1f, 1.6f, 0.2f), e);
                Ecrire(m_Casque, "centerEyeRotation", tournee, e);
            });
            Envoyer(m_Gauche, e =>
            {
                Ecrire(m_Gauche, "trackingState", 3, e);
                Ecrire(m_Gauche, "devicePosition", new Vector3(-0.3f, 1.2f, 0.4f), e);
                Ecrire(m_Gauche, "deviceRotation", tournee, e);
                Ecrire(m_Gauche, "thumbstick", new Vector2(0f, 1f), e);
                Ecrire(m_Gauche, "thumbstickClicked", 1f, e);
                Ecrire(m_Gauche, "primaryButton", 1f, e);
            });
            Envoyer(m_Droite, e =>
            {
                Ecrire(m_Droite, "trackingState", 2, e); // hors de vue du casque : la rotation seule
                Ecrire(m_Droite, "deviceRotation", tournee, e);
                Ecrire(m_Droite, "grip", 0.8f, e);
                Ecrire(m_Droite, "trigger", 0.6f, e);
                Ecrire(m_Droite, "secondaryButton", 1f, e);
            });
            yield return null;
            yield return null;

            var entrees = m_Lecteur.Lire();
            Assert.IsTrue(entrees.TeteSuivie);
            Assert.AreEqual(1.6f, entrees.PositionTete.y, 0.001f);
            Assert.Less(Quaternion.Angle(tournee, entrees.RotationTete), 0.1f);
            Assert.IsTrue(entrees.Gauche.Suivie && entrees.Gauche.Active);
            Assert.AreEqual(-0.3f, entrees.Gauche.Position.x, 0.001f);
            Assert.Greater(entrees.Gauche.Joystick.y, 0.9f);
            Assert.IsTrue(entrees.Gauche.ClicJoystick && entrees.Gauche.Principal);
            Assert.IsFalse(entrees.Gauche.Secondaire);
            Assert.IsFalse(entrees.Droite.Suivie);
            Assert.IsTrue(entrees.Droite.Active && entrees.Droite.Secondaire);
            Assert.AreEqual(0.8f, entrees.Droite.Poignee, 0.01f);
            Assert.AreEqual(0.6f, entrees.Droite.Gachette, 0.01f);
            Assert.IsFalse(entrees.Droite.Principal);
        }

        [Test]
        public void VibrerSansCasqueNeCasseRien()
        {
            Brancher("QuestTouchPlusController");
            using var vibrations = new Vibrations(new OptionsJeu());
            vibrations.Vibrer(true, 1f, 0.1f);
            vibrations.Vibrer(false, 1f, 0.1f);
        }

        static void Envoyer(InputDevice appareil, Action<InputEventPtr> remplir)
        {
            using (StateEvent.From(appareil, out var evenement))
            {
                remplir(evenement);
                InputSystem.QueueEvent(evenement);
            }
        }

        static void Ecrire<T>(InputDevice appareil, string commande, T valeur, InputEventPtr evenement) where T : struct =>
            appareil.GetChildControl<InputControl<T>>(commande).WriteValueIntoEvent(valeur, evenement);
    }
}
