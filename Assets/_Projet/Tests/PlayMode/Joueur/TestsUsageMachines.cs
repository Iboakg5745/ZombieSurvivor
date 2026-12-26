using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Chaque machine sert avec les vraies commandes : la touche « utiliser » sur écran plat, et en VR la main libre tendue,
    /// pistolet dans l'autre main.
    /// </summary>
    public sealed class TestsUsageMachines
    {
        const int k_Machine = 2;
        static readonly Vector3 k_Place = new(0f, 1.1f, -10f);

        static readonly string[] k_Types =
        {
            ObjetMap.Interrupteur, ObjetMap.Levier, ObjetMap.Composant, ObjetMap.Atout, ObjetMap.Forge, ObjetMap.Piege, ObjetMap.Barricade,
            ObjetMap.Etabli, ObjetMap.Grenades, ObjetMap.Mortier, ObjetMap.Marchand, ObjetMap.Caisse, ObjetMap.Porte, ObjetMap.ArmeMurale
        };

        BancVr m_Banc;
        EntreesJoueur m_Entrees;
        readonly List<ReponseServeur> m_Reponses = new();

        FicheJoueur Moi => m_Banc.Client.Moi;
        EtatObjet Etat => m_Banc.Client.Monde.Objets[k_Machine];

        [TearDown]
        public void Ranger() => m_Banc.Dispose();

        void Installer(string type, bool vr)
        {
            m_Reponses.Clear();
            m_Banc = new BancVr(1, map =>
            {
                map.Definition.objets = map.Definition.objets.Append(new ObjetMap
                {
                    id = "machine", type = type, arme = "fusil", atout = "the-noir", fabrique = "leurre", prix = type == ObjetMap.Barricade ? 0 : 100
                }).ToArray();
                map.Places[k_Machine] = k_Place;
            });
            m_Banc.Contenu.reglages.prixForge = new[] { 100, 100, 100 };
            m_Banc.Contenu.reglages.prixMarchand = 100;
            m_Banc.Client.Reponse += (reponse, _, _) => m_Reponses.Add(reponse);

            if (type == ObjetMap.Barricade)
                Serveur("ChangerPlanches", k_Machine, 2);
            else if (type == ObjetMap.Marchand)
                Serveur("ChangerObjet", k_Machine, new EtatObjet(EtatObjet.Fait, 0d, ServeurPartie.Personne, (byte)OffreMarchand.Atout, (byte)Atout.Semelles));
            else if (type == ObjetMap.Mortier)
                m_Banc.Amener(new Vector3(0f, 0f, 20f));

            if (vr)
            {
                m_Banc.Saisir(m_Banc.Droite, m_Banc.SurSoi(m_Banc.Vr.Mesures.hanche));
                Assert.AreEqual(0, m_Banc.Vr.Emplacement, "Pistolet en main droite.");
                m_Banc.Aller(m_Banc.Droite, m_Banc.SurSoi(new Vector3(0.3f, -0.4f, 0.2f)));
                m_Banc.Vr.Placer(new Vector3(0f, 0f, -9.4f), 180f);
                m_Banc.Attendre(0.3f);
                m_Banc.Aller(m_Banc.Gauche, k_Place + Vector3.forward * 0.15f);
            }
            else
            {
                m_Banc.Entrer(false, new Vector3(0f, 0f, -8.6f), 180f);
                m_Entrees = EntreesJoueur.Aucune;
                ((JoueurPlat)m_Banc.Joueur).Source = () => m_Entrees;
                m_Entrees.Regard = new Vector2(0f, -21f);
                m_Banc.UneImage();
                m_Entrees.Regard = Vector2.zero;
            }
            m_Banc.Attendre(0.6f);
        }

        void Serveur(string methode, params object[] valeurs) =>
            typeof(ServeurPartie).GetMethod(methode, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m_Banc.Serveur, valeurs);

        void Servir(bool vr, float duree)
        {
            if (vr)
                m_Banc.Serrer(m_Banc.Gauche);
            m_Entrees.DebutUtiliser = m_Entrees.Utiliser = true;
            m_Banc.UneImage();
            m_Entrees.DebutUtiliser = false;
            m_Banc.Attendre(duree);
            m_Entrees.Utiliser = false;
            if (vr)
                m_Banc.Serrer(m_Banc.Gauche, false);
            m_Banc.Attendre(0.3f);
        }

        [Test]
        public void ChaqueMachineServAvecLesVraiesCommandes([ValueSource(nameof(k_Types))] string type, [Values] bool vr)
        {
            Installer(type, vr);
            var offre = m_Banc.Joueur.Interaction.Offre;
            Assert.IsTrue(offre.Possible, $"{offre.Action} {offre.Reponse}");
            Assert.AreEqual(0, Allocations(), "Regarder une machine n'alloue rien.");

            var points = Moi.Points;
            Servir(vr, offre.Maintien > 0f ? offre.Maintien + 0.1f : 0.6f);
            CollectionAssert.AreEqual(new[] { ReponseServeur.Accepte }, m_Reponses, "Servie une fois, pas deux.");
            var gain = type == ObjetMap.Barricade ? m_Banc.Contenu.reglages.pointsPlanche : 0;
            Assert.AreEqual(points - offre.Prix + gain, Moi.Points);

            switch (type)
            {
                case ObjetMap.Interrupteur:
                    Assert.IsTrue(m_Banc.Client.Monde.Courant);
                    break;
                case ObjetMap.Atout:
                    Assert.IsTrue(Moi.A(Atout.TheNoir));
                    break;
                case ObjetMap.Forge:
                    Assert.AreEqual(1, m_Banc.Client.Arme(0).Niveau);
                    break;
                case ObjetMap.Piege or ObjetMap.Mortier:
                    Assert.AreEqual((byte)EtatMachine.Active, Etat.Etat);
                    break;
                case ObjetMap.Barricade:
                    Assert.AreEqual(3, Etat.Etat);
                    break;
                case ObjetMap.Etabli:
                    Assert.AreEqual(GenreEquipement.Leurre, Moi.Equipement);
                    break;
                case ObjetMap.Grenades:
                    Assert.AreEqual(m_Banc.Contenu.reglages.GrenadesMaximum(Moi), Moi.Grenades);
                    break;
                case ObjetMap.Marchand:
                    Assert.IsTrue(Moi.A(Atout.Semelles));
                    break;
                case ObjetMap.Caisse:
                    m_Banc.Jusqua(() => Etat.Etat == (byte)EtatCaisse.Proposee, "arme tirée");
                    m_Banc.Attendre(0.3f);
                    Servir(vr, 0.6f);
                    CollectionAssert.AreEqual(new[] { ReponseServeur.Accepte, ReponseServeur.Accepte }, m_Reponses);
                    Assert.AreEqual((byte)EtatCaisse.Fermee, Etat.Etat);
                    break;
                case ObjetMap.ArmeMurale:
                    Assert.AreEqual(5, m_Banc.Client.Arme(1).Chargees);
                    break;
                default:
                    Assert.AreEqual(EtatObjet.Fait, Etat.Etat);
                    break;
            }
            if (vr && type is not (ObjetMap.ArmeMurale or ObjetMap.Caisse))
                Assert.AreEqual(0, m_Banc.Vr.Emplacement, "La main droite n'a pas lâché son arme.");
        }

        int Allocations()
        {
            var mesure = Recorder.Get("GC.Alloc");
            mesure.FilterToCurrentThread();
            mesure.enabled = false;
            mesure.enabled = true;
            for (var i = 0; i < 20; i++)
            {
                m_Banc.Joueur.Avancer(m_Banc.Heure, BancVr.Image, true);
                m_Banc.Joueur.Montrer(m_Banc.Heure, BancVr.Image);
            }
            mesure.enabled = false;
            return mesure.sampleBlockCount;
        }
    }
}
