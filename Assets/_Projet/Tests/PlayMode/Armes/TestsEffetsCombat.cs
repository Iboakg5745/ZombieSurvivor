#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ZombieSurvivor.Tests.PlayMode.Armes
{
    public sealed class TestsEffetsCombat
    {
        EffetsCombat m_Effets;
        DouillesEjectees m_Douilles;
        ModeleArme m_Modele;
        DonneesArme m_Arme;
        GameObject m_Sol;

        [UnitySetUp]
        public IEnumerator Preparer()
        {
            m_Effets = Object.Instantiate(Charger<EffetsCombat>("Prefabs/Effets/EffetsCombat.prefab"));
            m_Douilles = m_Effets.GetComponentInChildren<DouillesEjectees>();
            m_Arme = Charger<DonneesArme>("Donnees/Armes/BrowningM1903.asset");
            m_Modele = Object.Instantiate(m_Arme.prefab, new Vector3(0f, 1f, 0f), Quaternion.identity);
            m_Sol = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_Sol.layer = Couches.Map;
            m_Sol.transform.localScale = new Vector3(20f, 1f, 20f);
            m_Sol.transform.position = new Vector3(0f, -0.5f, 0f);
            yield return null;
        }

        [TearDown]
        public void Nettoyer()
        {
            Object.Destroy(m_Effets.gameObject);
            Object.Destroy(m_Modele.gameObject);
            Object.Destroy(m_Sol);
        }

        static T Charger<T>(string chemin) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Projet/" + chemin);

        void ToutJouer()
        {
            m_Effets.Tir(m_Arme, m_Modele.bouche.position, m_Modele.bouche.forward, 20f);
            m_Effets.ImpactDecor(new Vector3(1f, 0f, 3f), Vector3.up);
            m_Effets.ImpactChair(new Vector3(0f, 1.6f, 4f), Vector3.forward, true);
            m_Effets.Douille(m_Modele, Vector3.zero);
        }

        int Particules()
        {
            var total = 0;
            foreach (var systeme in m_Effets.GetComponentsInChildren<ParticleSystem>())
                total += systeme.particleCount;
            return total;
        }

        [UnityTest]
        public IEnumerator RienNEstAllouePendantLeCombat()
        {
            ToutJouer(); // premier passage : Unity prépare ses tampons
            yield return null;
            var bouche = m_Modele.bouche.position;
            Assert.That(() => m_Effets.Tir(m_Arme, bouche, Vector3.forward, 20f), Is.Not.AllocatingGCMemory(), "tir");
            Assert.That(() => m_Effets.ImpactDecor(Vector3.forward, Vector3.up), Is.Not.AllocatingGCMemory(), "décor");
            Assert.That(() => m_Effets.ImpactChair(Vector3.up, Vector3.forward, true), Is.Not.AllocatingGCMemory(), "chair");
            Assert.That(() => m_Effets.Douille(m_Modele, Vector3.zero), Is.Not.AllocatingGCMemory(), "douille");
            Assert.That(() => m_Effets.Effacer(), Is.Not.AllocatingGCMemory(), "effacer");
        }

        [UnityTest]
        public IEnumerator LesReservesNeGrandissentPas()
        {
            var objets = m_Effets.GetComponentsInChildren<Transform>(true).Length;
            for (var image = 0; image < 40; image++)
            {
                for (var i = 0; i < 10; i++)
                    ToutJouer();
                yield return null;
            }
            Assert.AreEqual(objets, m_Effets.GetComponentsInChildren<Transform>(true).Length);
            foreach (var systeme in m_Effets.GetComponentsInChildren<ParticleSystem>())
                Assert.LessOrEqual(systeme.particleCount, systeme.main.maxParticles, systeme.name);
            Assert.AreEqual(32, m_Douilles.Visibles);
        }

        [UnityTest]
        public IEnumerator EffacerRetireTout()
        {
            ToutJouer();
            Assert.Greater(Particules(), 0);
            Assert.AreEqual(1, m_Douilles.Visibles);
            m_Effets.Effacer();
            Assert.AreEqual(0, Particules());
            Assert.AreEqual(0, m_Douilles.Visibles);
            foreach (var lumiere in m_Effets.GetComponentsInChildren<Light>(true))
                Assert.IsFalse(lumiere.enabled);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LaDouilleSortAdroiteEtSePoseSurLeSol()
        {
            m_Effets.Douille(m_Modele, Vector3.zero);
            yield return new WaitForSeconds(1.8f);
            Transform douille = null;
            foreach (var rendu in m_Douilles.GetComponentsInChildren<MeshRenderer>())
                if (rendu.enabled)
                    douille = rendu.transform;
            Assert.IsNotNull(douille);
            var centre = douille.GetComponent<MeshRenderer>().bounds.center;
            Assert.That(centre.y, Is.InRange(0f, 0.03f), "la douille repose sur le sol");
            Assert.Greater(centre.x, 0.3f, "éjectée vers la droite");
        }

        [UnityTest]
        public IEnumerator LaLumiereDuTirSEteint()
        {
            m_Effets.Tir(m_Arme, Vector3.up, Vector3.forward, 10f);
            var lumiere = m_Effets.GetComponentInChildren<Light>();
            Assert.IsTrue(lumiere.enabled);
            yield return new WaitForSeconds(0.25f);
            foreach (var l in m_Effets.GetComponentsInChildren<Light>(true))
                Assert.IsFalse(l.enabled);
        }
    }
}
#endif
