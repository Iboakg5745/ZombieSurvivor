#if UNITY_EDITOR // le catalogue est lu directement dans le projet
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>La map livrée, construite pour de vrai : navigation, porte, vues, limites et nettoyage.</summary>
    public sealed class TestsMapChargee
    {
        const float k_Oeil = 1.65f;
        const float k_Saut = 1f;

        /// <summary>Ce qu'un ennemi peut toucher, comme dans SimulationEnnemis.</summary>
        const float k_HauteurTouchee = 1.7f;
        const float k_PorteeTouchee = 1.5f;

        MapChargee m_Map;
        Scene m_Scene;

        [UnitySetUp]
        public IEnumerator Preparer()
        {
            m_Scene = SceneManager.CreateScene("Essai de map");
            SceneManager.SetActiveScene(m_Scene);
            yield return Charger(true);
        }

        [UnityTearDown]
        public IEnumerator Nettoyer()
        {
            Time.timeScale = 1f;
            if (m_Map != null)
                Object.Destroy(m_Map.gameObject);
            yield return null;
            yield return SceneManager.UnloadSceneAsync(m_Scene);
        }

        IEnumerator Charger(bool serveur)
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<CataloguePieces>("Assets/_Projet/Donnees/Maps/CataloguePieces.asset");
            m_Map = MapChargee.Creer(BibliothequeMaps.Trouver(BibliothequeMaps.MapParDefaut), catalogue, null, serveur);
            Assert.IsFalse(m_Map.Prete);
            yield return m_Map.StartCoroutine(m_Map.Charger());
            Assert.IsNull(m_Map.Erreur);
            Assert.IsTrue(m_Map.Prete);
            Assert.AreEqual(1f, m_Map.Progression);
        }

        MapDefinition Definition => m_Map.Definition;
        int Porte => System.Array.FindIndex(Definition.objets, o => o.type == ObjetMap.Porte);

        IEnumerator OuvrirLesPortes()
        {
            for (var i = 0; i < Definition.objets.Length; i++)
            {
                if (Definition.objets[i].type == ObjetMap.Porte)
                    m_Map.Ouvrir(i);
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DepartsEtApparitionsAuSolDansLeurZone()
        {
            foreach (var point in Definition.departs.Concat(Definition.apparitions))
            {
                Assert.IsTrue(m_Map.AuSol(point.Monde, 0.3f, out var sol), $"{point.Monde} n'est pas praticable.");
                Assert.Less(Vector2.Distance(new Vector2(sol.x, sol.z), new Vector2(point.Monde.x, point.Monde.z)), 0.1f, $"{point.Monde}");
                Assert.AreEqual(point.zone, Definition.zones[m_Map.ZoneA(sol + Vector3.up * 0.1f)].id);
                Assert.IsFalse(Physics.CheckCapsule(sol + Vector3.up * 0.4f, sol + Vector3.up * 1.5f, 0.3f, Couches.MasqueMap),
                    $"{point.Monde} touche le décor.");
            }
            Assert.AreEqual(-1, m_Map.ZoneA(new Vector3(100f, 0f, 0f)));
            yield break;
        }

        [UnityTest]
        public IEnumerator ApparitionsCacheesDePresquePartout()
        {
            yield return OuvrirLesPortes();
            var yeux = new List<Vector3>();
            for (var x = -20f; x <= 24f; x += 1.5f)
            {
                for (var z = -20f; z <= 20f; z += 1.5f)
                {
                    if (m_Map.AuSol(new Vector3(x, 0f, z), 1.2f, out var sol) && Mathf.Abs(sol.x - x) + Mathf.Abs(sol.z - z) < 0.2f)
                        yeux.Add(sol + Vector3.up * k_Oeil);
                }
            }
            Assert.Greater(yeux.Count, 200);
            foreach (var apparition in Definition.apparitions)
            {
                var part = yeux.Count(oeil => m_Map.LigneDeVue(oeil, apparition.Monde + Vector3.up * k_Oeil)) / (float)yeux.Count;
                Assert.Less(part, 0.15f, $"L'apparition {apparition.Monde} se voit de {part:P0} de la map.");
            }
        }

        [UnityTest]
        public IEnumerator ChaquePorteCoupePuisRelieSaZone()
        {
            var depart = Definition.departs[0].Monde;
            var ouvertes = new HashSet<string>(Definition.zones.Where(z => z.ouverte).Select(z => z.id));
            VerifierLesTrajets(depart, ouvertes);
            for (var i = 0; i < Definition.objets.Length; i++)
            {
                var porte = Definition.objets[i];
                if (porte.type != ObjetMap.Porte)
                    continue;
                var milieu = m_Map.PositionObjet(i);
                var travers = Quaternion.Euler(0f, porte.rotation, 0f) * Vector3.forward * 1.5f;
                Assert.IsFalse(m_Map.LigneDeVue(milieu - travers, milieu + travers), porte.id);
                m_Map.Ouvrir(i);
                Assert.IsTrue(m_Map.LigneDeVue(milieu - travers, milieu + travers), $"La collision de {porte.id} part tout de suite.");
                yield return null;
                yield return null;
                ouvertes.UnionWith(porte.ouvre);
                VerifierLesTrajets(depart, ouvertes);
                m_Map.Ouvrir(i); // sans effet
            }
            Assert.AreEqual(Definition.zones.Length, ouvertes.Count, "Toutes les zones s'ouvrent.");
        }

        void VerifierLesTrajets(Vector3 depart, HashSet<string> ouvertes)
        {
            foreach (var apparition in Definition.apparitions)
            {
                var ouverte = ouvertes.Contains(apparition.zone);
                Assert.AreEqual(ouverte, m_Map.Trajet(apparition.Monde, depart, out var longueur), $"{apparition.zone}, {apparition.Monde}");
                if (ouverte)
                    Assert.That(longueur, Is.InRange(3f, 90f), $"{apparition.Monde}");
            }
        }

        [UnityTest]
        public IEnumerator VueBloqueeParUnMurEtArmesAccrochees()
        {
            Assert.IsFalse(m_Map.LigneDeVue(new Vector3(-16f, k_Oeil, -1f), new Vector3(-19f, k_Oeil, -1f)), "à travers la cloison");
            Assert.IsTrue(m_Map.LigneDeVue(new Vector3(-7f, k_Oeil, -3f), new Vector3(2f, k_Oeil, -3f)), "au-dessus du sol libre");

            for (var i = 0; i < Definition.objets.Length; i++)
            {
                if (Definition.objets[i].type != ObjetMap.ArmeMurale)
                    continue;
                var ancre = m_Map.AncreObjet(i);
                Assert.Greater(ancre.up.y, 0.9f);
                Assert.IsTrue(m_Map.AuSol(ancre.position + Vector3.down * 1.3f, 1.5f, out var sol));
                Assert.IsTrue(m_Map.Trajet(sol, Definition.departs[0].Monde, out _));
            }
            Assert.IsNull(m_Map.AncreObjet(Porte));
            yield break;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator FouleTraverseLaPorteEtArrive()
        {
            yield return OuvrirLesPortes();
            var departs = Definition.apparitions.Where(a => a.zone == "camp").ToArray();
            var but = new Vector3(18f, -1f, -13f);
            var marcheurs = new List<IMarcheur>();
            for (var i = 0; i < 24; i++)
            {
                var marcheur = m_Map.CreerMarcheur(0.35f, 1.8f);
                Assert.IsTrue(marcheur.Placer(departs[i % departs.Length].Monde + Vector3.right * (0.05f * (i / departs.Length))));
                marcheurs.Add(marcheur);
            }

            Time.timeScale = 4f;
            var fin = Time.time + 90f;
            var pireEcart = float.PositiveInfinity;
            while (Time.time < fin && marcheurs.Any(m => Vector3.Distance(m.Position, but) > 5f))
            {
                foreach (var marcheur in marcheurs)
                    marcheur.Aller(but, 3.5f);
                yield return null;
            }
            foreach (var marcheur in marcheurs)
            {
                Assert.Less(Vector3.Distance(marcheur.Position, but), 5f, "Un marcheur n'est pas arrivé.");
                Assert.IsFalse(marcheur.CheminCoupe);
                foreach (var autre in marcheurs)
                {
                    if (autre != marcheur)
                        pireEcart = Mathf.Min(pireEcart, Vector3.Distance(marcheur.Position, autre.Position));
                }
            }
            Assert.Greater(pireEcart, 0.15f, "Deux marcheurs sont l'un dans l'autre.");
        }

        [UnityTest]
        public IEnumerator MarcheurSaitQueLaPorteEstFermee()
        {
            var marcheur = m_Map.CreerMarcheur(0.35f, 1.8f);
            Assert.IsFalse(marcheur.Placer(new Vector3(100f, 0f, 100f)));
            Assert.IsTrue(marcheur.Placer(new Vector3(0f, 0f, -8f)));
            for (var i = 0; i < 30 && !marcheur.CheminCoupe; i++)
            {
                marcheur.Aller(new Vector3(18f, -1f, 0f), 3f);
                yield return null;
            }
            Assert.IsTrue(marcheur.CheminCoupe);

            yield return OuvrirLesPortes();
            for (var i = 0; i < 30 && marcheur.CheminCoupe; i++)
            {
                marcheur.Aller(new Vector3(18f, -1f, 0f), 3f);
                yield return null;
            }
            Assert.IsFalse(marcheur.CheminCoupe);
            marcheur.Retirer();
        }

        /// <summary>
        /// Un joueur qui saute de surface en surface, porte ouverte, reste dans les zones et à portée des ennemis.
        /// Le parcours est plus permissif que le vrai saut : ce qu'il ne trouve pas est vraiment impossible.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator NiSortieNiPerchoir()
        {
            yield return OuvrirLesPortes();
            const float pas = 0.5f;
            const int cote = 110; // de -27,5 à 27,5 m
            const int portee = 4;
            var surfaces = new List<float>[cote, cote];
            Vector3 Point(int i, int j, float y) => new((i - cote / 2) * pas + 0.01f, y, (j - cote / 2) * pas + 0.01f);
            for (var i = 0; i < cote; i++)
            {
                for (var j = 0; j < cote; j++)
                {
                    surfaces[i, j] = new List<float>();
                    foreach (var touche in Physics.RaycastAll(Point(i, j, 15f), Vector3.down, 20f, Couches.MasqueMap))
                    {
                        var pied = touche.point + Vector3.up * 0.36f;
                        if (touche.normal.y > 0.3f && !Physics.CheckCapsule(pied, pied + Vector3.up * 0.55f, 0.25f, Couches.MasqueMap))
                            surfaces[i, j].Add(touche.point.y);
                    }
                }
            }

            var vus = new HashSet<(int, int, float)>();
            var file = new Queue<(int I, int J, float Y)>();
            foreach (var depart in Definition.departs)
            {
                var i = Mathf.RoundToInt(depart.Monde.x / pas) + cote / 2;
                var j = Mathf.RoundToInt(depart.Monde.z / pas) + cote / 2;
                foreach (var y in surfaces[i, j])
                    file.Enqueue((i, j, y));
            }

            var problemes = new List<string>();
            while (file.Count > 0)
            {
                var (i, j, y) = file.Dequeue();
                if (!vus.Add((i, j, y)))
                    continue;
                var ici = Point(i, j, y);
                if (m_Map.ZoneA(ici + Vector3.up * 0.1f) < 0)
                    problemes.Add($"sortie en {ici}");
                else if (!Touchable(ici))
                    problemes.Add($"perchoir en {ici}");

                for (var a = Mathf.Max(0, i - portee); a <= Mathf.Min(cote - 1, i + portee); a++)
                {
                    for (var b = Mathf.Max(0, j - portee); b <= Mathf.Min(cote - 1, j + portee); b++)
                    {
                        foreach (var haut in surfaces[a, b])
                        {
                            if (haut > y + k_Saut || vus.Contains((a, b, haut)))
                                continue;
                            var de = Point(i, j, y + k_Saut + 0.31f);
                            var vers = Point(a, b, y + k_Saut + 0.31f) - de;
                            if (!Physics.CapsuleCast(de, de + Vector3.up * 0.6f, 0.25f, vers.normalized, vers.magnitude, Couches.MasqueMap))
                                file.Enqueue((a, b, haut));
                        }
                    }
                }
            }
            Assert.Greater(vus.Count, 3000, "Le parcours n'a pas couvert la map.");
            Assert.IsEmpty(problemes, $"{problemes.Count} : {string.Join(" ; ", problemes.Take(25))}");
        }

        bool Touchable(Vector3 pieds)
        {
            for (var angle = 0; angle < 360; angle += 30)
            {
                for (var distance = 0f; distance <= k_PorteeTouchee - 0.3f; distance += 0.3f)
                {
                    var pres = pieds + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                    for (var bas = 0f; bas < k_HauteurTouchee; bas += 0.4f)
                    {
                        if (m_Map.AuSol(pres + Vector3.down * bas, 0.3f, out var sol) && Mathf.Abs(sol.y - pieds.y) < k_HauteurTouchee
                            && SimulationEnnemis.SansMur(m_Map, sol, pieds))
                            return true;
                    }
                }
            }
            return false;
        }

        [UnityTest]
        public IEnumerator SecondChargementSansReste()
        {
            Object.Destroy(m_Map.gameObject);
            yield return null;
            yield return null;
            var objets = m_Scene.rootCount;
            var brouillard = RenderSettings.fogDensity;
            var ciel = RenderSettings.skybox;
            var chemins = NavMesh.pathfindingIterationsPerFrame;
            Assert.AreEqual(0, objets);
            Assert.IsEmpty(NavMesh.CalculateTriangulation().indices, "Le NavMesh doit partir avec la map.");
            var maillages = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            var donnees = Resources.FindObjectsOfTypeAll<NavMeshData>().Length;
            var textures = Resources.FindObjectsOfTypeAll<Cubemap>().Length;

            for (var i = 0; i < 2; i++)
            {
                yield return Charger(true);
                Assert.IsNotEmpty(NavMesh.CalculateTriangulation().indices);
                Assert.AreNotEqual(brouillard, RenderSettings.fogDensity);
                yield return OuvrirLesPortes();
                Object.Destroy(m_Map.gameObject);
                yield return null;
                yield return null;
            }

            Assert.AreEqual(0, m_Scene.rootCount);
            Assert.IsEmpty(NavMesh.CalculateTriangulation().indices);
            Assert.AreEqual(brouillard, RenderSettings.fogDensity);
            Assert.AreEqual(ciel, RenderSettings.skybox);
            Assert.AreEqual(chemins, NavMesh.pathfindingIterationsPerFrame);
            Assert.AreEqual(maillages, Resources.FindObjectsOfTypeAll<Mesh>().Length, "Maillages restants");
            Assert.AreEqual(donnees, Resources.FindObjectsOfTypeAll<NavMeshData>().Length, "NavMesh restants");
            Assert.AreEqual(textures, Resources.FindObjectsOfTypeAll<Cubemap>().Length, "Reflets restants");
        }

        [UnityTest]
        public IEnumerator DestructionPendantLeChargementEtMapDuClient()
        {
            Object.Destroy(m_Map.gameObject);
            yield return null;
            var catalogue = AssetDatabase.LoadAssetAtPath<CataloguePieces>("Assets/_Projet/Donnees/Maps/CataloguePieces.asset");
            var coupee = MapChargee.Creer(BibliothequeMaps.Trouver(BibliothequeMaps.MapParDefaut), catalogue, null, true);
            coupee.StartCoroutine(coupee.Charger());
            for (var i = 0; i < 4; i++)
                yield return null;
            Object.Destroy(coupee.gameObject);
            yield return null;
            Assert.IsEmpty(NavMesh.CalculateTriangulation().indices);

            yield return Charger(false);
            Assert.IsEmpty(NavMesh.CalculateTriangulation().indices, "Un client n'a pas besoin de NavMesh.");
            Assert.IsFalse(m_Map.AuSol(Vector3.zero, 1f, out _));
            m_Map.Ouvrir(Porte);
            yield return new WaitForSeconds(0.1f);
        }
    }
}
#endif
