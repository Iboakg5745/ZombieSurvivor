using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using ZombieSurvivor.Editeur;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsProjet
    {
        [Test]
        public void OpenXrEstInstalleMaisNeDemarrePasSeul()
        {
            var reglages = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);

            Assert.IsNotNull(reglages, "Lance Tools/Projet/Configurer le projet.");
            Assert.IsFalse(reglages.InitManagerOnStart);
            Assert.AreEqual(1, reglages.Manager.activeLoaders.Count(c => c is OpenXRLoader));
        }

        [Test]
        public void LaVrUtiliseLeRenduSinglePassInstanced()
        {
            Assert.AreEqual(OpenXRSettings.RenderMode.SinglePassInstanced,
                OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone).renderMode);
        }

        [Test]
        public void LeJeuTourneEnArrierePlan() => Assert.IsTrue(PlayerSettings.runInBackground);

        [Test]
        public void LeMenuEstLaPremiereSceneDuBuild() =>
            Assert.AreEqual(GenerateurMenu.CheminScene, EditorBuildSettings.scenes.First(s => s.enabled).path);

        [Test]
        public void LeRegistreDetecteUneModificationManuelle()
        {
            var dossier = Path.Combine(Application.temporaryCachePath, "TestsRegistre-" + Guid.NewGuid());
            Directory.CreateDirectory(dossier);
            try
            {
                var fichier = Path.Combine(dossier, "scene.unity");
                var cheminRegistre = Path.Combine(dossier, "registre.json");
                var registre = new RegistreGeneration(cheminRegistre);
                Assert.IsFalse(registre.ModifieALaMain(fichier), "Fichier absent");

                File.WriteAllText(fichier, "a\nb\n");
                Assert.IsTrue(registre.ModifieALaMain(fichier), "Fichier inconnu du registre");

                registre.Enregistrer(fichier);
                registre = new RegistreGeneration(cheminRegistre);
                Assert.IsFalse(registre.ModifieALaMain(fichier), "Fichier tel que généré");

                File.WriteAllText(fichier, "a\r\nb\r\n");
                Assert.IsFalse(registre.ModifieALaMain(fichier), "Seules les fins de ligne changent");

                File.WriteAllText(fichier, "a\nc\n");
                Assert.IsTrue(registre.ModifieALaMain(fichier), "Contenu modifié");
            }
            finally
            {
                Directory.Delete(dossier, true);
            }
        }
    }
}
