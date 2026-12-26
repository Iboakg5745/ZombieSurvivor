using System;
using System.Collections;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features.Mock;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;
using ZombieSurvivor.VR;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Le joueur VR dans le vrai jeu : vraie scène, vraie map, vrais zombies. Seuls le casque et les manettes sont tenus par le test.
    /// </summary>
    public sealed class TestsPartieVr
    {
        /// <summary>Un casque qui marche toujours, sans OpenXR.</summary>
        sealed class CasqueFactice : IMoteurXr
        {
            public bool EstInitialise { get; private set; }
            public bool AffichageActif => EstInitialise;

            public IEnumerator Initialiser()
            {
                EstInitialise = true;
                yield break;
            }

            public void DemarrerAffichage() { }
            public void Arreter() => EstInitialise = false;
        }

        [DllImport("UnityOpenXR", EntryPoint = "messagepump_PumpMessageLoop")]
        static extern void LireLesEvenementsDuCasque();

        MaitreDuJeu m_Jeu;
        EntreesVr m_Entrees;

        JoueurVr Vr => (JoueurVr)m_Jeu.Joueur;

        [UnitySetUp]
        public IEnumerator OuvrirLeMenu()
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            m_Jeu.Automatique = true;
            m_Jeu.Options.gaucher = false;
            m_Jeu.Options.serrerEnMaintenant = true;
            m_Jeu.Options.hauteurAjoutee = m_Jeu.Options.angleArme = 0f;
            m_Jeu.UtiliserSession(new SessionVr(new CasqueFactice()));
        }

        /// <summary>Quitte aussi la partie : sa map resterait chargée pendant les tests suivants.</summary>
        [UnityTearDown]
        public IEnumerator Debrancher()
        {
            m_Jeu.Session.Arreter();
            MockRuntime.Instance.enabled = false;
            m_Jeu.Quitter();
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnTueUnZombieEnVrPuisOnPasseSurEcranPlatEtOnRevient()
        {
            m_Jeu.BasculerVr();
            yield return Attendre(() => m_Jeu.Session.Etat == EtatVr.Active, 5f, "VR");
            m_Jeu.JouerSeul();
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie, 30f, "chargement");
            Tenir();
            var client = m_Jeu.Monde.Client;
            yield return Attendre(() => client.Moi.EnVie, 5f, "apparition");

            // Le pistolet, pris à la hanche.
            var hanche = ReperesVr.Axe(Vr.Tete) + Quaternion.Euler(0f, Vr.Lacet, 0f) * Vr.Mesures.hanche;
            Paume(hanche, Quaternion.identity);
            yield return null;
            m_Entrees.Droite.Poignee = 1f;
            yield return null;
            yield return null;
            Assert.AreEqual(0, Vr.Emplacement);

            yield return Attendre(() =>
            {
                Viser();
                return client.Moi.Eliminations >= 1;
            }, 60f, "un zombie tué");
            Assert.AreEqual(1.65f, Vr.Tete.position.y - Vr.Pieds.y, 0.1f);

            var pieds = Vr.Pieds;
            m_Jeu.BasculerVr();
            yield return null;
            Assert.IsInstanceOf<JoueurPlat>(m_Jeu.Joueur);
            Assert.Less(Vector3.Distance(pieds, m_Jeu.Joueur.Pieds), 0.2f);
            yield return null;
            Assert.AreEqual(0, m_Jeu.Joueur.Emplacement);

            m_Jeu.BasculerVr();
            yield return Attendre(() => m_Jeu.Session.Etat == EtatVr.Active, 5f, "VR à nouveau");
            Tenir();
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(pieds, Vr.Pieds), 0.3f);
            Assert.AreEqual(1, Object.FindObjectsByType<JoueurLocal>().Length);
        }

        /// <summary>Vrai OpenXR et vraie lecture des manettes, avec le casque simulé du package : rien ne doit planter.</summary>
        [UnityTest]
        public IEnumerator UnePartieTourneAvecLeCasqueSimuleDOpenXr()
        {
            MockRuntime.ResetDefaults();
            MockRuntime.Instance.enabled = true;
            m_Jeu.UtiliserSession(new SessionVr(new MoteurOpenXr()));
            m_Jeu.BasculerVr();
            yield return Attendre(() => m_Jeu.Session.Etat == EtatVr.Active, 20f, "OpenXR simulé");
            m_Jeu.JouerSeul();
            yield return Attendre(() => m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Monde.Client.Moi.EnVie, 30f, "chargement");
            Vr.Vibrations.Vibrer(true, 1f, 0.05f);
            Vr.Vibrations.Vibrer(false, 1f, 0.05f);
            for (var i = 0; i < 60; i++)
                yield return null;
            Assert.AreEqual(EtatVr.Active, m_Jeu.Session.Etat, m_Jeu.Session.Message);

            m_Jeu.BasculerVr();
            yield return null;
            Assert.IsInstanceOf<JoueurPlat>(m_Jeu.Joueur);
        }

        /// <summary>Met la tête à hauteur d'homme et les mains devant le torse.</summary>
        void Tenir()
        {
            m_Entrees = new EntreesVr { TeteSuivie = true, PositionTete = Vector3.up * 1.65f, RotationTete = Quaternion.identity };
            m_Entrees.Gauche = m_Entrees.Droite = new EtatManette { Suivie = true, Active = true, Rotation = Quaternion.identity };
            m_Entrees.Gauche.Position = new Vector3(-0.3f, 1.2f, 0.3f);
            m_Entrees.Droite.Position = new Vector3(0.3f, 1.2f, 0.3f);
            Vr.Source = () =>
            {
                m_Entrees.Duree = Time.unscaledDeltaTime;
                return m_Entrees;
            };
        }

        /// <summary>Vise le zombie visible le plus proche et tire dès que l'arme est prête. Recharge avec la glissière et une main.</summary>
        void Viser()
        {
            var monde = m_Jeu.Monde;
            var proche = float.PositiveInfinity;
            var cible = Vector3.zero;
            for (var id = 0; id < ZombieSurvivor.Ennemis.SimulationEnnemis.Places; id++)
            {
                if (!monde.Ennemis.Centre(id, ZoneCorps.Torse, out var centre) || !monde.Map.LigneDeVue(Vr.Tete.position, centre))
                    continue;
                var distance = Vector3.Distance(centre, Vr.Pieds);
                if (distance < proche)
                    (proche, cible) = (distance, centre);
            }
            m_Entrees.Droite.Gachette = 0f;
            if (float.IsInfinity(proche))
                return;
            var main = Vr.Tete.position + (cible - Vr.Tete.position).normalized * 0.45f + Vector3.down * 0.15f;
            var bouche = Vr.ArmeTenue.bouche.position;
            Paume(main, Quaternion.LookRotation(cible - bouche));
            if (Time.frameCount % 12 < 4 && proche < 14f)
                m_Entrees.Droite.Gachette = 1f;
        }

        void Paume(Vector3 position, Quaternion rotation)
        {
            var origine = m_Jeu.Origine.transform;
            var manette = Quaternion.Inverse(origine.rotation) * rotation * Quaternion.Inverse(Quaternion.Euler(Vr.Mesures.angleManette, 0f, 0f));
            m_Entrees.Droite.Rotation = manette;
            m_Entrees.Droite.Position = origine.InverseTransformPoint(position) - manette * Vr.Mesures.paume;
        }

        IEnumerator Attendre(Func<bool> condition, float secondes, string quoi)
        {
            var limite = Time.realtimeSinceStartup + secondes;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limite, $"Trop long : {quoi}. {m_Jeu.Etat} {m_Jeu.Message} {m_Jeu.Monde?.Client.Moi.Situation} {m_Jeu.Monde?.Client.Arme(0)}");
                // OpenXR lit ces évènements pendant le rendu, absent quand l'éditeur n'est pas affiché.
                if (XRGeneralSettings.Instance.Manager.activeLoader != null)
                    LireLesEvenementsDuCasque();
                yield return null;
            }
        }
    }
}
