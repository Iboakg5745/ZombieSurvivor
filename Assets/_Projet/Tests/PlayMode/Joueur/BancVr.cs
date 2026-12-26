using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>
    /// Une vraie partie autour d'un joueur VR dont le test tient la tête et les mains. Le serveur, les armes, les
    /// collisions et les règles sont ceux du jeu ; seuls les modèles et le casque sont remplacés. L'horloge est
    /// avancée à la main : un essai ne dépend pas de la vitesse du PC.
    /// </summary>
    sealed class BancVr : IEnvoiServeur, IDisposable
    {
        public const float Image = 1f / 90f;
        public const float Yeux = 1.65f;

        sealed class Poste : ILienServeur
        {
            public int Client;
            public ClientPartie Jeu;
            public PoseJoueur? Pose;
            public readonly FileMessages Recus = new();
            public readonly FileMessages Envoyes = new();
            public double Heure;

            public void Envoyer(TamponEcriture message, bool fiable) =>
                Envoyes.Deposer(Client, message.Octets, message.Longueur, fiable, Heure);
        }

        /// <summary>Une manette tenue par le test. La paume est donnée dans la pièce du joueur.</summary>
        public sealed class Manette
        {
            public Vector3 Paume;
            public Quaternion Rotation = Quaternion.identity;
            public EtatManette Etat = new() { Suivie = true, Active = true };
        }

        readonly List<Object> m_Objets = new();
        readonly List<Poste> m_Postes = new();
        readonly TamponLecture m_Lecture = new();
        readonly Transform m_Racine = new GameObject("Banc VR").transform;
        readonly ServeurPartie m_Serveur;

        public readonly MapDeTest Map;
        public readonly ContenuJeu Contenu;
        public readonly DonneesArme Pistolet;
        public readonly DonneesArme Fusil;
        public readonly DonneesEnnemi Zombie;
        public readonly OptionsJeu Options = new() { serrerEnMaintenant = true };
        public readonly Manette Gauche = new();
        public readonly Manette Droite = new();
        public readonly OrigineJoueur Origine;
        public readonly MondePartie Monde;
        public Vector3 Tete = Vector3.up * Yeux;
        public Quaternion RotationTete = Quaternion.identity;
        public bool TeteSuivie = true;
        public JoueurLocal Joueur;
        public JoueurVr Vr => (JoueurVr)Joueur;
        public PoseJoueur Pose;
        public double Heure = 50d;
        public bool Actif = true;
        public bool Pause;

        public ClientPartie Client => m_Postes[0].Jeu;
        public ClientPartie Ami => m_Postes[1].Jeu;

        /// <summary>Position de l'ami, envoyée au serveur.</summary>
        public Vector3 PiedsAmi = new(1f, 0f, -1f);

        public BancVr(int joueurs = 1)
        {
            Map = new MapDeTest(m_Racine);
            Pistolet = Arme("pistolet", FamilleArme.Pistolet, Mecanisme.ChargeurAmovible);
            Fusil = Arme("fusil", FamilleArme.Fusil, Mecanisme.VerrouLameChargeur);
            Zombie = Creer<DonneesEnnemi>();
            Zombie.id = "zombie";
            Zombie.prefab = Prefab<ZombieDeTest>("Zombie");
            Contenu = Creer<ContenuJeu>();
            Contenu.reglages = Creer<ReglagesPartie>();
            Contenu.reglages.attentePremiere = 0.2f;
            Contenu.reglages.pointsDepart = 5000;
            Contenu.joueur = Creer<ReglagesJoueur>();
            Contenu.armes = Creer<CatalogueArmes>();
            Contenu.armes.armes = new[] { Pistolet, Fusil };
            Contenu.armes.armeDepart = Pistolet;
            Contenu.ennemis = Creer<CatalogueEnnemis>();
            Contenu.ennemis.ennemis = new[] { Zombie };
            Contenu.sons = Creer<CatalogueSons>();
            Contenu.corps = Prefab<CorpsDeTest>("Corps");
            Contenu.effets = Prefab<EffetsCombat>("Effets");
            Contenu.couteau = Couteau();
#if UNITY_EDITOR
            Contenu.joueurVr = UnityEditor.AssetDatabase.LoadAssetAtPath<JoueurVr>("Assets/_Projet/Prefabs/Joueur/JoueurVr.prefab");
#endif
            Origine = CreerOrigine();

            m_Serveur = new ServeurPartie(Contenu.reglages, Contenu.armes, Contenu.ennemis, Map, this, false, 7);
            for (var i = 0; i < joueurs; i++)
            {
                var poste = new Poste { Client = i, Heure = Heure };
                m_Postes.Add(poste);
                var refus = m_Serveur.Relier(i, new DemandeConnexion
                {
                    Version = DemandeConnexion.VersionDuJeu(Application.version), Joueur = Guid.NewGuid(), Pseudo = $"Joueur {i + 1}"
                }, i == 0);
                Assert.IsNull(refus);
            }
            Echanger();

            var sons = new GameObject("Sons").AddComponent<LecteurSons>();
            sons.transform.SetParent(m_Racine, false);
            Monde = new MondePartie
            {
                Contenu = Contenu,
                Client = Client,
                Map = Map,
                Sons = sons,
                Options = Options,
                Commandes = new Commandes(Options),
                Effets = Object.Instantiate(Contenu.effets, m_Racine),
                Ennemis = new VueEnnemis(Client, Contenu.ennemis, m_Racine, sons, Contenu.sons)
            };
            Monde.Tirs = new EffetsTir(Monde);
            Client.Placement += (pieds, lacet) => Joueur?.Placer(pieds, lacet);
            Client.Blessure += (degats, direction) => Joueur?.Blesser(degats, direction);
            Reposer();
            Physics.SyncTransforms();
            Entrer(true, Vector3.zero, 0f);
            Client.EnvoyerPret();
            for (var i = 1; i < joueurs; i++)
                m_Postes[i].Jeu.EnvoyerPret();
            Jusqua(() => Client.Moi.EnVie, "apparition");
            Images(5);
        }

        /// <summary>Remplace le joueur, comme le fait le jeu en changeant de mode.</summary>
        public void Entrer(bool vr, Vector3 pieds, float lacet)
        {
            if (Joueur != null)
            {
                Joueur.gameObject.SetActive(false);
                Object.Destroy(Joueur.gameObject);
            }
            Origine.SuivreLeCasque(vr);
            Joueur = vr ? Object.Instantiate(Contenu.joueurVr) : new GameObject("Plat").AddComponent<JoueurPlat>();
            Joueur.transform.SetParent(m_Racine, false);
            Joueur.Entrer(Monde, Origine, pieds, lacet);
            if (vr)
                Vr.Source = Lire;
            else
                ((JoueurPlat)Joueur).Source = () => EntreesJoueur.Aucune;
        }

        /// <summary>Met les deux mains devant soi, vides.</summary>
        public void Reposer()
        {
            Gauche.Paume = Tete + new Vector3(-0.35f, -0.35f, 0.1f);
            Droite.Paume = Tete + new Vector3(0.35f, -0.35f, 0.1f);
            Gauche.Rotation = Droite.Rotation = Quaternion.identity;
        }

        public void Images(int nombre)
        {
            for (var i = 0; i < nombre; i++)
                UneImage();
        }

        public void Attendre(float duree) => Images(Mathf.CeilToInt(duree / Image));

        public void Jusqua(Func<bool> condition, string quoi, float duree = 5f)
        {
            for (var fin = Heure + duree; !condition(); UneImage())
                Assert.Less(Heure, fin, $"Jamais arrivé : {quoi}.");
        }

        public void UneImage()
        {
            var dt = Pause ? 0f : Image;
            Heure += dt;
            if (!Pause)
                Echanger();
            Joueur.Avancer(Heure, dt, Actif);
            Monde.Ennemis.Afficher(Heure, Origine.Camera.transform.position, dt);
            Pose = Joueur.Montrer(Heure, dt);
            Physics.SyncTransforms();
            if (!Pause && Joueur.EnVie)
                Client.EnvoyerPose(Pose, Heure);
        }

        /// <summary>Amène une main à un endroit du monde, d'un mouvement continu.</summary>
        public void Aller(Manette main, Vector3 paume, Quaternion? rotation = null, float duree = 0.25f)
        {
            var depart = main.Paume;
            var rotationDepart = main.Rotation;
            var images = Mathf.Max(1, Mathf.RoundToInt(duree / Image));
            for (var i = 1; i <= images; i++)
            {
                main.Paume = Vector3.Lerp(depart, DansLaPiece(paume), i / (float)images);
                if (rotation is { } vers)
                    main.Rotation = Quaternion.Slerp(rotationDepart, Quaternion.Inverse(Origine.transform.rotation) * vers, i / (float)images);
                UneImage();
            }
        }

        public void Serrer(Manette main, bool serre = true)
        {
            main.Etat.Poignee = serre ? 1f : 0f;
            UneImage();
        }

        /// <summary>Va quelque part puis serre.</summary>
        public void Saisir(Manette main, Vector3 ou, Quaternion? rotation = null)
        {
            Serrer(main, false);
            Aller(main, ou, rotation);
            Serrer(main);
        }

        public void Presser(Manette main, Action<bool> bouton)
        {
            bouton(true);
            UneImage();
            bouton(false);
            UneImage();
        }

        public void Gachette(Manette main)
        {
            main.Etat.Gachette = 1f;
            UneImage();
            main.Etat.Gachette = 0f;
            UneImage();
        }

        public Vector3 DansLaPiece(Vector3 monde) => Origine.transform.InverseTransformPoint(monde);

        /// <summary>Point du corps du joueur, avec les mesures du prefab. X du côté droit.</summary>
        public Vector3 SurSoi(Vector3 mesure) => ReperesVr.Axe(Vr.Tete) + Quaternion.Euler(0f, Vr.Lacet, 0f) * mesure;

        /// <summary>Met un ennemi vivant devant le joueur et attend qu'il soit affiché là.</summary>
        public Vector3 Amener(Vector3 pieds)
        {
            Jusqua(() => Map.Marcheurs.Count > 0, "premier ennemi", 20f);
            foreach (var marcheur in Map.Marcheurs)
                marcheur.Position = marcheur == Map.Marcheurs[0] ? pieds : new Vector3(0f, 0f, 60f);
            Attendre(0.6f);
            return pieds;
        }

        void Echanger()
        {
            foreach (var poste in m_Postes)
            {
                poste.Heure = Heure;
                if (poste != m_Postes[0] && poste.Jeu is { Moi: { EnVie: true } })
                    poste.Jeu.EnvoyerPose(new PoseJoueur
                    {
                        Pieds = PiedsAmi, Tete = Vector3.up * Yeux, RotationTete = Quaternion.identity,
                        RotationGauche = Quaternion.identity, RotationDroite = Quaternion.identity, RotationArme = Quaternion.identity
                    }, Heure);
            }
            Livrer();
            m_Serveur.Avancer(Heure, Image);
            Livrer();
        }

        void Livrer()
        {
            foreach (var poste in m_Postes)
            {
                while (poste.Envoyes.Retirer(Heure, out var client, out var octets, out var longueur))
                    m_Serveur.Recevoir(client, octets, longueur);
                while (poste.Recus.Retirer(Heure, out _, out var octets, out var longueur))
                {
                    if (ClientPartie.EstBienvenue(octets, longueur))
                        poste.Jeu = new ClientPartie(poste, Contenu.armes, octets, longueur, Heure);
                    else
                        poste.Jeu.Recevoir(m_Lecture.Lire(octets, longueur), Heure);
                }
            }
        }

        EntreesVr Lire() => new()
        {
            Duree = Image,
            TeteSuivie = TeteSuivie,
            PositionTete = Tete,
            RotationTete = RotationTete,
            Gauche = Lire(Gauche, -1f),
            Droite = Lire(Droite, 1f)
        };

        /// <summary>Retrouve la place de la manette à partir de celle de la paume voulue.</summary>
        EtatManette Lire(Manette main, float cote)
        {
            var mesures = Contenu.joueurVr is JoueurVr prefab ? prefab.Mesures : new MesuresVr();
            var etat = main.Etat;
            etat.Rotation = main.Rotation * Quaternion.Inverse(Quaternion.Euler(mesures.angleManette, 0f, 0f));
            var decalage = mesures.paume;
            decalage.x *= cote;
            etat.Position = main.Paume - etat.Rotation * decalage;
            return etat;
        }

        OrigineJoueur CreerOrigine()
        {
            var racine = new GameObject("Origine");
            racine.SetActive(false);
            racine.transform.SetParent(m_Racine, false);
            var camera = new GameObject("Caméra").AddComponent<Camera>();
            camera.transform.SetParent(racine.transform, false);
            var suivi = camera.gameObject.AddComponent<TrackedPoseDriver>();
            suivi.enabled = false;
            var origine = racine.AddComponent<OrigineJoueur>();
            Champ("m_Camera", camera);
            Champ("m_SuiviTete", suivi);
            racine.SetActive(true);
            return origine;

            void Champ(string nom, object valeur) =>
                typeof(OrigineJoueur).GetField(nom, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(origine, valeur);
        }

        DonneesArme Arme(string id, FamilleArme famille, Mecanisme mecanisme)
        {
            var arme = Creer<DonneesArme>();
            arme.id = arme.nom = id;
            arme.famille = famille;
            arme.mecanisme = mecanisme;
            arme.cadence = 400f;
            arme.degats = famille == FamilleArme.Fusil ? 500f : 60f;
            arme.capacite = famille == FamilleArme.Fusil ? 5 : 7;
            arme.reserveDepart = 35;
            arme.prix = 400;
            arme.prefab = Modele(id, mecanisme == Mecanisme.VerrouLameChargeur);
            return arme;
        }

        /// <summary>Repères aux mêmes endroits que sur les vrais modèles : Browning M1903 et Mauser M1903.</summary>
        ModeleArme Modele(string nom, bool fusil)
        {
            var modele = Prefab<ModeleArme>(nom);
            var racine = modele.transform;
            modele.prise = Repere(racine, "Prise", Vector3.zero, fusil ? Quaternion.Euler(25f, 0f, 0f) : Quaternion.identity);
            modele.priseAvant = Repere(racine, "Avant", fusil ? new Vector3(-0.006f, 0.014f, 0.388f) : new Vector3(-0.02f, -0.008f, 0.012f));
            modele.bouche = Repere(racine, "Bouche", fusil ? new Vector3(0f, 0.047f, 0.979f) : new Vector3(0f, 0.054f, 0.174f));
            modele.visee = Repere(racine, "Visée", fusil ? new Vector3(0f, 0.0712f, -0.092f) : new Vector3(0f, 0.0687f, -0.405f));
            modele.ejection = Repere(racine, "Éjection", new Vector3(0.01f, 0.056f, 0.1f));
            modele.detente = Repere(racine, "Détente", new Vector3(0f, 0.03f, 0.05f));
            modele.chargeur = Repere(racine, "Chargeur", fusil ? new Vector3(0f, 0.058f, 0.1326f) : new Vector3(0f, -0.0056f, 0.0093f));
            modele.sortieChargeur = fusil ? Vector3.up : new Vector3(0f, -0.9833f, -0.1822f);
            modele.culasse = Repere(racine, "Culasse", fusil ? new Vector3(0f, 0.047f, 0.0945f) : new Vector3(0f, 0.054f, -0.032f));
            modele.courseCulasse = new Vector3(0f, 0f, fusil ? -0.108f : -0.043f);
            modele.relevageLevier = fusil ? 90f : 0f;
            modele.priseCulasse = Repere(modele.culasse, "Prise culasse", fusil ? new Vector3(0.0486f, -0.0376f, 0f) : new Vector3(0f, 0.002f, 0.034f));
            return modele;
        }

        ModeleCouteau Couteau()
        {
            var couteau = Prefab<ModeleCouteau>("Couteau");
            couteau.prise = Repere(couteau.transform, "Prise", Vector3.zero, Quaternion.Euler(65f, 0f, 0f));
            couteau.baseLame = Repere(couteau.transform, "Base", new Vector3(0f, 0f, 0.053f));
            couteau.pointe = Repere(couteau.transform, "Pointe", new Vector3(0f, 0.0045f, 0.24f));
            return couteau;
        }

        static Transform Repere(Transform parent, string nom, Vector3 position, Quaternion? rotation = null)
        {
            var repere = new GameObject(nom).transform;
            repere.SetParent(parent, false);
            repere.SetLocalPositionAndRotation(position, rotation ?? Quaternion.identity);
            return repere;
        }

        /// <summary>Modèle à copier, gardé à l'écart sous un objet éteint.</summary>
        T Prefab<T>(string nom) where T : Component
        {
            var reserve = m_Racine.Find("Prefabs");
            if (reserve == null)
            {
                reserve = new GameObject("Prefabs").transform;
                reserve.SetParent(m_Racine, false);
                reserve.gameObject.SetActive(false);
            }
            var objet = new GameObject(nom);
            objet.transform.SetParent(reserve, false);
            return objet.AddComponent<T>();
        }

        T Creer<T>() where T : ScriptableObject
        {
            var objet = ScriptableObject.CreateInstance<T>();
            m_Objets.Add(objet);
            return objet;
        }

        void IEnvoiServeur.Envoyer(int client, TamponEcriture message, bool fiable) =>
            m_Postes[client].Recus.Deposer(0, message.Octets, message.Longueur, fiable, Heure);

        void IEnvoiServeur.Deconnecter(int client, string raison) => Assert.Fail($"Déconnecté : {raison}");

        public void Dispose()
        {
            Monde?.Commandes.Dispose();
            Object.DestroyImmediate(m_Racine.gameObject);
            foreach (var objet in m_Objets)
                Object.DestroyImmediate(objet);
        }
    }
}
