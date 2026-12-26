using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Les machines de la map livrée, dans le vrai jeu : chaque état s'affiche, sans erreur ni travail inutile.</summary>
    public sealed class TestsMachines
    {
        const float k_Oeil = 1.65f;

        /// <summary>De l'œil jusqu'à une arme que la main touche, bras tendu.</summary>
        const float k_Bras = 1.1f;

        MaitreDuJeu m_Jeu;
        ServeurPartie m_Serveur;
        MethodInfo m_Changer;

        ClientPartie Client => m_Jeu.Monde.Client;
        ObjetMap[] Objets => m_Jeu.Monde.Map.Definition.objets;

        /// <summary>Sans cela, la map et son NavMesh resteraient chargés pendant les tests suivants.</summary>
        [UnityTearDown]
        public IEnumerator Ranger()
        {
            m_Jeu.Quitter();
            yield return null;
        }

        IEnumerator Entrer(Action<ReglagesPartie> regler = null)
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            m_Jeu = Object.FindAnyObjectByType<MaitreDuJeu>();
            m_Jeu.Automatique = true;
            var regles = Object.Instantiate(m_Jeu.Contenu.reglages);
            regles.attentePremiere = 0.2f;
            regles.pointsDepart = 50000;
            regles.vie = 30000;
            regler?.Invoke(regles);
            m_Jeu.ReglagesEssai = regles;
            m_Jeu.JouerSeul();
            for (var fin = Time.realtimeSinceStartup + 20f; m_Jeu.Etat != EtatJeu.EnPartie || !Client.Moi.EnVie;)
            {
                Assert.Less(Time.realtimeSinceStartup, fin, "chargement");
                yield return null;
            }
            ((JoueurPlat)m_Jeu.Joueur).Source = () => EntreesJoueur.Aucune;
            m_Serveur = m_Jeu.Liaison.Serveur;
            m_Changer = typeof(ServeurPartie).GetMethod("ChangerObjet", BindingFlags.Instance | BindingFlags.NonPublic);
            yield return null;
        }

        void Mettre(int objet, byte etat, float duree = 0f, byte valeur = 0, byte detail = 0) => m_Changer.Invoke(m_Serveur, new object[]
            { objet, new EtatObjet(etat, duree > 0f ? Client.HeureServeur(Time.timeAsDouble) + duree : 0d, 0, valeur, detail) });

        static IEnumerable<(byte Etat, byte Valeur, byte Detail)> Etats(ObjetMap objet)
        {
            switch (objet.type)
            {
                case ObjetMap.Caisse:
                    foreach (EtatCaisse etat in Enum.GetValues(typeof(EtatCaisse)))
                        yield return ((byte)etat, 1, 2);
                    break;
                case ObjetMap.Barricade:
                    for (byte planches = 0; planches <= 5; planches++)
                        yield return (planches, 0, 0);
                    break;
                case ObjetMap.Marchand:
                    yield return (1, (byte)OffreMarchand.Arme, 0);
                    yield return (1, (byte)OffreMarchand.Atout, 3);
                    yield return (1, (byte)OffreMarchand.Equipement, 1);
                    yield return (0, 0, 0);
                    break;
                case ObjetMap.Piege or ObjetMap.Mortier:
                    yield return ((byte)EtatMachine.Active, 0, 0);
                    yield return ((byte)EtatMachine.Recharge, 0, 0);
                    yield return ((byte)EtatMachine.Prete, 0, 0);
                    break;
                case ObjetMap.Levier or ObjetMap.Composant or ObjetMap.Etabli or ObjetMap.Interrupteur:
                    yield return (EtatObjet.Fait, 0, 0);
                    yield return (0, 0, 0);
                    break;
            }
        }

        /// <summary>Une erreur ou une exception dans la console fait échouer le test.</summary>
        [UnityTest]
        public IEnumerator ChaqueEtatDeChaqueMachineSAffiche()
        {
            yield return Entrer();
            var parType = new Dictionary<string, int>();
            for (var i = 0; i < Objets.Length; i++)
            {
                foreach (var (etat, valeur, detail) in Etats(Objets[i]))
                {
                    Mettre(i, etat, 0.1f, valeur, detail);
                    parType[Objets[i].type] = parType.GetValueOrDefault(Objets[i].type) + 1;
                    yield return null;
                    yield return null;
                }
            }
            CollectionAssert.IsSubsetOf(new[]
            {
                ObjetMap.Caisse, ObjetMap.Barricade, ObjetMap.Marchand, ObjetMap.Piege, ObjetMap.Mortier, ObjetMap.Levier, ObjetMap.Composant,
                ObjetMap.Etabli, ObjetMap.Interrupteur
            }, parType.Keys, "La map de test montre chaque machine.");
        }

        /// <summary>
        /// Un joueur venu à pied du départ peut se placer devant chaque objet, le voir et s'en servir. Une arme se prend là où elle
        /// est : en VR, la main doit aussi pouvoir la toucher.
        /// </summary>
        [UnityTest]
        public IEnumerator ChaqueMachineSAtteintAPied()
        {
            yield return Entrer(r => { r.vivantsBase = 0; r.premierRoundDefi = 99; });
            for (var i = 0; i < Objets.Length; i++)
            {
                if (Objets[i].type == ObjetMap.Caisse)
                    Mettre(i, (byte)EtatCaisse.Proposee, 60f);
                else if (Objets[i].type == ObjetMap.Marchand)
                    Mettre(i, EtatObjet.Fait, 60f, (byte)OffreMarchand.Arme);
                else if (Objets[i].type == ObjetMap.Barricade)
                    Mettre(i, 2); // une barricade entière ne propose rien
            }
            yield return null;

            var problemes = new List<string>();
            for (var i = 0; i < Objets.Length; i++) // chaque porte se voit fermée, puis s'ouvre
            {
                if (Objets[i].type != ObjetMap.Porte)
                    continue;
                Controler(i, problemes);
                Mettre(i, EtatObjet.Fait);
                yield return null;
                yield return null;
                yield return null;
            }
            for (var i = 0; i < Objets.Length; i++)
            {
                if (Objets[i].type != ObjetMap.Porte)
                    Controler(i, problemes);
            }
            Assert.IsEmpty(problemes, string.Join("\n", problemes));
        }

        void Controler(int objet, List<string> problemes)
        {
            var (places, distance) = Places(objet);
            var nom = $"{Objets[objet].id} ({Objets[objet].type})";
            TestContext.WriteLine($"{nom} : {places} places, œil à {distance:0.00} m");
            if (places < 4)
                problemes.Add($"{nom} : {places} places pour s'en servir.");
            if (Objets[objet].type is ObjetMap.Caisse or ObjetMap.ArmeMurale && distance > k_Bras)
                problemes.Add($"{nom} : la main n'atteint pas l'arme, à {distance:0.00} m de l'œil.");
        }

        /// <summary>Places au sol d'où l'objet se propose à un joueur qui le regarde, et la plus courte distance de l'œil à l'objet.</summary>
        (int Nombre, float Distance) Places(int objet)
        {
            var map = m_Jeu.Monde.Map;
            var cible = map.PositionObjet(objet);
            var (nombre, plusPres) = (0, float.MaxValue);
            for (var rayon = 0.4f; rayon < 2.45f; rayon += 0.2f)
            {
                for (var angle = 0f; angle < 360f; angle += 15f)
                {
                    var point = cible + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * rayon + Vector3.down;
                    if (!map.AuSol(point, 1.2f, out var sol) || new Vector2(sol.x - point.x, sol.z - point.z).magnitude > 0.1f
                        || Physics.CheckCapsule(sol + Vector3.up * 0.4f, sol + Vector3.up * 1.5f, 0.28f, Couches.MasqueMap))
                        continue;
                    var yeux = sol + Vector3.up * k_Oeil;
                    var trouvee = m_Jeu.Joueur.Actions.Chercher(sol, yeux, (cible - yeux).normalized, 0, Time.timeAsDouble);
                    if (trouvee.Type != TypeInteraction.Objet || trouvee.Numero != objet || !map.Trajet(sol, map.Definition.departs[0].Monde, out _))
                        continue;
                    nombre++;
                    plusPres = Mathf.Min(plusPres, Vector3.Distance(yeux, cible));
                }
            }
            return (nombre, plusPres);
        }

        [UnityTest]
        public IEnumerator LeCourantAllumeLesLampesEtOuvreLaForge()
        {
            yield return Entrer();
            yield return new WaitForSeconds(0.3f);
            int Allumees() => m_Jeu.GetComponentsInChildren<Light>().Concat(GameObject.Find("Partie").GetComponentsInChildren<Light>()).Count(l => l.isActiveAndEnabled);
            var avant = Allumees();
            var forge = Array.FindIndex(Objets, o => o.type == ObjetMap.Forge);
            Assert.AreEqual(ReponseServeur.SansCourant, m_Jeu.Monde.Offres.Lire(forge, Client.Moi, 0, 1).Reponse);
            typeof(ServeurPartie).GetMethod("RetablirCourant", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m_Serveur, null);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Client.Monde.Courant);
            Assert.Greater(Allumees(), avant);
            Assert.IsTrue(m_Jeu.Monde.Offres.Lire(forge, Client.Moi, 0, 1).Possible);
        }

        /// <summary>
        /// Tout en marche à la fois, sans ennemi ni nouvelle : le serveur, le joueur et toutes les vues travaillent sans rien allouer.
        /// </summary>
        [UnityTest]
        public IEnumerator ToutEnMarcheNAllouePasDeMemoire()
        {
            yield return Entrer(r => { r.vivantsBase = 0; r.premierRoundDefi = 99; });
            for (var i = 0; i < Objets.Length; i++)
            {
                if (Objets[i].type is ObjetMap.Piege)
                    Mettre(i, (byte)EtatMachine.Active, 60f);
                else if (Objets[i].type == ObjetMap.Marchand)
                    Mettre(i, 1, 60f, (byte)OffreMarchand.Arme, 1);
                else if (Objets[i].type == ObjetMap.Caisse && Client.Monde.Objets[i].Etat != 0)
                    Mettre(i, (byte)EtatCaisse.Proposee, 60f, 1);
            }
            Client.Marquer(GenreMarque.Lieu, m_Jeu.Joueur.Pieds + Vector3.forward * 3f);
            Client.Lancer(GenreProjectile.Grenade, m_Jeu.Joueur.Pieds + Vector3.up, Vector3.up * 2f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, Client.Projectiles.Count);

            foreach (var nom in new[] { "Update", "LateUpdate" })
            {
                var image = (Action)Delegate.CreateDelegate(typeof(Action), m_Jeu,
                    typeof(MaitreDuJeu).GetMethod(nom, BindingFlags.Instance | BindingFlags.NonPublic));
                image();
                var mesure = Recorder.Get("GC.Alloc");
                mesure.FilterToCurrentThread();
                mesure.enabled = false;
                mesure.enabled = true;
                for (var i = 0; i < 60; i++)
                    image();
                mesure.enabled = false;
                Assert.AreEqual(0, mesure.sampleBlockCount, nom);
            }
        }
    }
}
