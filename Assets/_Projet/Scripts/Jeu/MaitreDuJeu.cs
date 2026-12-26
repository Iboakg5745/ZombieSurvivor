using System;
using System.Collections;
using System.IO;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Rendu;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Jeu
{
    public enum EtatJeu
    {
        Menu,

        /// <summary>Chez un invité : en attente de la réponse de l'hôte.</summary>
        Connexion,
        Chargement,
        EnPartie
    }

    /// <summary>
    /// Ouvre, rejoint, relance et quitte les parties, puis les fait avancer image par image. Seul objet qui reste
    /// d'une partie à l'autre : tout ce qu'une partie crée est sous une racine unique, détruite avec elle.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MaitreDuJeu : MonoBehaviour
    {
        const string k_HoteParti = "L'hôte a quitté la partie.";

        /// <summary>Zombies prêts avant la première vague : en créer pendant le combat ferait des à-coups.</summary>
        const int k_ZombiesParImage = 2;

        [SerializeField] ContenuJeu m_Contenu;
        [SerializeField] OrigineJoueur m_Origine;
        [SerializeField] LecteurSons m_Sons;
        [SerializeField] GameObject m_DecorMenu;
        [SerializeField] RegieImage m_Image;

        readonly TamponLecture m_Lecture = new();
        Transform m_Racine;
        MapChargee m_Map;
        ReglagesPartie m_Regles;
        ClientPartie m_Client;
        SonsPartie m_SonsPartie;
        VueSol m_Sol;
        VueMap m_Decor;
        VueProjectiles m_Projectiles;
        VueMarques m_Marques;
        Coroutine m_Chargement;
        CameraClearFlags m_FondMenu;
        double m_ProchainePose;
        bool m_Sortie;

        public EtatJeu Etat { get; private set; }

        /// <summary>Phrase pour le joueur : ce que fait le jeu, ou pourquoi la partie s'est arrêtée.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>Avancement du chargement, de 0 à 1.</summary>
        public float Progression => m_Map != null ? m_Map.Progression : 0f;

        public ContenuJeu Contenu => m_Contenu;
        public OrigineJoueur Origine => m_Origine;
        public LecteurSons Sons => m_Sons;
        public RegieImage Image => m_Image;
        public IdentiteJoueur Identite { get; private set; }
        public OptionsJeu Options { get; private set; }
        public Commandes Commandes { get; private set; }
        public SessionVr Session { get; private set; }
        public Liaison Liaison { get; } = new();

        /// <summary>Partie en cours, ou null hors de <see cref="EtatJeu.EnPartie"/>.</summary>
        public MondePartie Monde { get; private set; }

        /// <summary>Joueur de ce PC, ou null hors d'une partie. Change d'objet en passant de l'écran plat à la VR.</summary>
        public JoueurLocal Joueur { get; private set; }

        /// <summary>Les autres joueurs, ou null hors d'une partie.</summary>
        public VueJoueurs Autres { get; private set; }

        public bool EstHote => Liaison.Serveur != null;

        /// <summary>Un menu est ouvert par-dessus la partie : le joueur ne bouge plus. En solo, le jeu s'arrête.</summary>
        public bool MenuOuvert { get; set; }

        /// <summary>Règles différentes de celles du projet, pour les essais. Null en jeu normal.</summary>
        public ReglagesPartie ReglagesEssai { get; set; }

        /// <summary>Essai automatique : plusieurs jeux tournent côte à côte et ne prennent pas la souris.</summary>
        public bool Automatique { get; set; }

        /// <summary>Identifiant de la map de la prochaine partie créée ici.</summary>
        public string MapVoulue { get; set; } = BibliothequeMaps.MapParDefaut;

        public event Action<EtatJeu> EtatChange;

        /// <summary>L'éditeur a sa propre identité : il peut jouer avec un build sur le même PC.</summary>
        static string DossierDonnees => Application.isEditor
            ? Path.Combine(Application.persistentDataPath, "Editeur")
            : Application.persistentDataPath;

        void Awake()
        {
            var arguments = ArgumentsLancement.DuProcessus();
            Identite = IdentiteJoueur.Charger(DossierDonnees, arguments);
            Options = OptionsJeu.Charger(DossierDonnees, Identite);
            if (arguments.TryValeur(ArgumentsLancement.Pseudo, out var pseudo))
                Options.pseudo = pseudo;
            Commandes = new Commandes(Options);
            m_Regles = ReglagesDemandes.Lire(arguments, m_Contenu.reglages);
            m_FondMenu = m_Origine.Camera.clearFlags;
            UtiliserSession(new SessionVr(new MoteurOpenXr()));
            AppliquerImage();
            Liaison.Message += Recevoir;
            Liaison.Coupure += Quitter;
            Application.wantsToQuit += RetenirLaSortie;
        }

        void OnDestroy()
        {
            Application.wantsToQuit -= RetenirLaSortie;
            Session.EtatChange -= SuivreLaVr;
            Session.Arreter();
            Liaison.Fermer(k_HoteParti);
            Commandes.Dispose();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>Remplace la session VR, par exemple par une fausse session dans les tests.</summary>
        public void UtiliserSession(SessionVr session)
        {
            if (Session != null)
            {
                Session.EtatChange -= SuivreLaVr;
                Session.Arreter();
            }
            Session = session;
            Session.EtatChange += SuivreLaVr;
        }

        public void AppliquerImage()
        {
            var vr = m_Origine.EnVr;
            m_Image.Appliquer(Options.Image(vr), vr);
        }

        public void BasculerVr()
        {
            if (Session.Etat == EtatVr.Active)
                Session.Arreter();
            else
                StartCoroutine(Session.Demarrer());
        }

        public void JouerSeul()
        {
            if (Etat == EtatJeu.Menu)
                Heberger(false);
        }

        /// <summary>Ouvre une partie à plusieurs. Le premier round attend <see cref="Lancer"/>.</summary>
        public void CreerPartie(ushort port)
        {
            if (Etat != EtatJeu.Menu)
                return;
            if (Liaison.Ouvrir(port, out var erreur))
                Heberger(true);
            else
                Changer(EtatJeu.Menu, erreur);
        }

        /// <summary>Ouvre aux amis la partie solo en cours. Elle ne s'arrête plus pendant les menus.</summary>
        public bool OuvrirAuxAmis(ushort port, out string erreur)
        {
            erreur = null;
            return EstHote && Liaison.Ouvrir(port, out erreur);
        }

        public void Rejoindre(string adresse, ushort port)
        {
            if (Etat != EtatJeu.Menu)
                return;
            Liaison.Rejoindre(adresse, port, Demande());
            Changer(EtatJeu.Connexion, $"Connexion à {adresse}, port {port}…");
        }

        /// <summary>L'hôte commence le premier round.</summary>
        public void Lancer() => Liaison.Serveur?.Lancer();

        /// <summary>L'hôte recommence une partie neuve, avec les mêmes joueurs.</summary>
        public void Relancer()
        {
            if (EstHote)
                Heberger(false);
        }

        public void Quitter() => Quitter(string.Empty);

        /// <summary>Revient au menu depuis n'importe quel état.</summary>
        /// <param name="message">Raison à montrer dans le menu.</param>
        public void Quitter(string message)
        {
            Liaison.Fermer(k_HoteParti);
            Nettoyer();
            m_DecorMenu.SetActive(true);
            m_Origine.RevenirAuMenu();
            m_Origine.Camera.clearFlags = m_FondMenu;
            MenuOuvert = false;
            Changer(EtatJeu.Menu, message);
        }

        /// <summary>Quitte la partie, prévient les autres joueurs, puis ferme le jeu.</summary>
        public void QuitterLeJeu(int code = 0)
        {
            if (!m_Sortie)
                StartCoroutine(Sortir(code));
        }

        IEnumerator Sortir(int code)
        {
            m_Sortie = true;
            Session.Arreter();
            Quitter(string.Empty);
            yield return null; // le dernier message réseau part à la fin de l'image
            yield return null;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }

        /// <summary>Alt+F4 ou fermeture de la fenêtre : passe par la même sortie que le menu.</summary>
        bool RetenirLaSortie()
        {
            if (m_Sortie || Application.isEditor)
                return true;
            QuitterLeJeu();
            return false;
        }

        void Update()
        {
            Session.Surveiller();
            AudioListener.volume = Options.volume;
            var enPartie = Etat == EtatJeu.EnPartie;
            Time.timeScale = enPartie && MenuOuvert && EstHote && !Liaison.EstOuverte ? 0f : 1f;
            var souris = enPartie && !MenuOuvert && !m_Origine.EnVr && !Automatique;
            Cursor.lockState = souris ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !souris;

            if (EstHote && ReglagesEssai == null)
                Liaison.Serveur.PlafondVivants = Mathf.RoundToInt(Options.zombiesMaximum);
            Liaison.Avancer(Time.timeAsDouble, Time.deltaTime);
            if (Etat == EtatJeu.EnPartie) // un message a pu arrêter la partie
                Joueur.Avancer(Time.timeAsDouble, Time.deltaTime, !MenuOuvert);
        }

        void LateUpdate()
        {
            if (Etat != EtatJeu.EnPartie)
                return;

            var heure = Time.timeAsDouble;
            var dt = Time.deltaTime;
            Monde.Ennemis.Afficher(heure, m_Origine.Camera.transform.position, dt);
            Autres.Afficher(heure, dt);
            m_Sol.Afficher(heure, dt);
            m_Decor.Afficher(heure, dt);
            m_Projectiles.Afficher(heure);
            m_SonsPartie.Avancer(m_Origine.Camera.transform.position, heure, dt);
            var pose = Joueur.Montrer(heure, dt);
            m_Marques.Afficher(heure, m_Origine.Camera.transform.position, dt);
            Monde.Effets.SuivreLesCanons();
            if (heure < m_ProchainePose || !Joueur.EnVie)
                return;
            m_ProchainePose = Math.Max(m_ProchainePose + ServeurPartie.PeriodePoses, heure);
            m_Client.EnvoyerPose(pose, heure);
        }

        void Heberger(bool salon)
        {
            Liaison.Interrompre();
            Nettoyer();
            Changer(EtatJeu.Chargement, "Chargement de la map…");
            m_Chargement = StartCoroutine(PreparerServeur(salon));
        }

        IEnumerator PreparerServeur(bool salon)
        {
            var fichier = Trouver(MapVoulue, out var erreur);
            if (fichier != null)
            {
                yield return ChargerMap(fichier, true);
                erreur = m_Map.Erreur;
            }
            if (erreur != null)
            {
                Quitter(erreur);
                yield break;
            }

            var reglages = ReglagesEssai != null ? ReglagesEssai : m_Regles;
            Liaison.Commencer(new ServeurPartie(reglages, m_Contenu.armes, m_Contenu.ennemis, m_Map, Liaison, salon,
                Environment.TickCount), Demande());
        }

        void Recevoir(byte[] octets, int longueur)
        {
            try
            {
                if (ClientPartie.EstBienvenue(octets, longueur))
                    Entrer(new ClientPartie(Liaison, m_Contenu.armes, octets, longueur, Time.timeAsDouble));
                else
                    m_Client?.Recevoir(m_Lecture.Lire(octets, longueur), Time.timeAsDouble);
            }
            catch (InvalidDataException erreur)
            {
                Debug.LogWarning($"Message du serveur illisible, ignoré : {erreur.Message}");
            }
        }

        /// <summary>Le serveur nous accueille dans une partie, nouvelle ou relancée.</summary>
        void Entrer(ClientPartie client)
        {
            if (!EstHote)
                Nettoyer();
            m_Client = client;
            Changer(EtatJeu.Chargement, $"Chargement de « {client.MapNom} »…");
            m_Chargement = StartCoroutine(Installer(client));
        }

        IEnumerator Installer(ClientPartie client)
        {
            if (!EstHote)
            {
                var fichier = Trouver(client.MapId, out var erreur);
                if (fichier != null && fichier.Empreinte != client.MapEmpreinte)
                    erreur = $"Ta map « {client.MapNom} » est différente de celle de l'hôte (version {client.MapVersion}). {DemanderLeFichier(client.MapId)}";
                if (erreur == null)
                {
                    yield return ChargerMap(fichier, Automatique);
                    erreur = m_Map.Erreur;
                }
                if (erreur != null)
                {
                    Quitter(erreur);
                    yield break;
                }
            }

            var monde = new MondePartie
            {
                Contenu = m_Contenu,
                Client = client,
                Map = m_Map,
                Offres = new Offres(m_Map.Definition, m_Contenu.reglages, m_Contenu.armes, client.Monde),
                Sons = m_Sons,
                Options = Options,
                Commandes = Commandes,
                Effets = Instantiate(m_Contenu.effets, m_Racine),
                Ennemis = new VueEnnemis(client, m_Contenu.ennemis, m_Racine, m_Sons, m_Contenu.sons)
            };
            monde.Tirs = new EffetsTir(monde);
            ArmesMurales.Poser(monde);
            for (var i = 0; i < m_Contenu.reglages.vivantsPlafond; i += k_ZombiesParImage)
            {
                monde.Ennemis.Preparer(0, k_ZombiesParImage);
                yield return null;
            }

            client.Placement += (pieds, lacet) => Joueur.Placer(pieds, lacet);
            client.Blessure += (degats, direction) => Joueur.Blesser(degats, direction);

            Monde = monde;
            Autres = new VueJoueurs(monde, m_Racine);
            m_Sol = new VueSol(monde, m_Racine);
            m_Decor = new VueMap(monde, m_Map);
            m_Projectiles = new VueProjectiles(monde, m_Racine);
            m_Projectiles.Explosion += centre => Joueur.Ebranler(centre);
            m_Marques = new VueMarques(monde, m_Racine);
            m_SonsPartie = new SonsPartie(monde, m_Racine);
            m_DecorMenu.SetActive(false);
            m_Origine.Camera.clearFlags = CameraClearFlags.Skybox; // le ciel de la map
            var depart = m_Map.Definition.departs[client.Numero % m_Map.Definition.departs.Length];
            CreerJoueur(depart.Monde, depart.rotation);
            m_ProchainePose = 0d;
            client.EnvoyerPret();
            m_Chargement = null;
            Changer(EtatJeu.EnPartie);
        }

        IEnumerator ChargerMap(FichierMap fichier, bool serveur)
        {
            m_Racine = new GameObject("Partie").transform;
            m_Map = MapChargee.Creer(fichier, m_Contenu.pieces, m_Racine, serveur, m_Contenu.NomsConnus());
            return m_Map.Charger();
        }

        /// <summary>Cherche une map sur ce PC. Null si elle manque ou si son fichier est abîmé, avec la raison.</summary>
        FichierMap Trouver(string id, out string erreur)
        {
            erreur = null;
            try
            {
                var fichier = BibliothequeMaps.Trouver(id);
                if (fichier == null)
                {
                    erreur = m_Client == null
                        ? $"La map « {id} » est introuvable. Réinstalle le jeu."
                        : $"Il te manque la map « {m_Client.MapNom} » (version {m_Client.MapVersion}). {DemanderLeFichier(id)}";
                    return null;
                }
                return fichier;
            }
            catch (InvalidDataException abime)
            {
                erreur = abime.Message;
                return null;
            }
        }

        static string DemanderLeFichier(string id) =>
            $"Demande à l'hôte le fichier « {id}{BibliothequeMaps.Extension} » et mets-le dans {BibliothequeMaps.DossierDuJoueur}.";

        DemandeConnexion Demande() => new()
        {
            Version = DemandeConnexion.VersionDuJeu(Application.version),
            Joueur = Identite.Id,
            Pseudo = DemandeConnexion.Nettoyer(Options.pseudo)
        };

        void CreerJoueur(Vector3 pieds, float lacet)
        {
            var arme = Joueur != null ? Joueur.DerniereArme : -1;
            if (Joueur != null)
            {
                Joueur.gameObject.SetActive(false); // il ne disparaît qu'à la fin de l'image
                Destroy(Joueur.gameObject);
            }
            Joueur = m_Origine.EnVr
                ? Instantiate(m_Contenu.joueurVr, m_Racine)
                : new GameObject("Joueur").AddComponent<JoueurPlat>();
            Joueur.transform.SetParent(m_Racine, false);
            Joueur.Entrer(Monde, m_Origine, pieds, lacet, arme);
        }

        void SuivreLaVr(EtatVr etat)
        {
            var actif = etat == EtatVr.Active;
            if (actif == m_Origine.EnVr)
                return;
            m_Origine.SuivreLeCasque(actif);
            AppliquerImage();
            if (Etat == EtatJeu.EnPartie)
                CreerJoueur(Joueur.Pieds, Joueur.Lacet);
        }

        /// <summary>Détruit tout ce qui appartient à la partie en cours.</summary>
        void Nettoyer()
        {
            if (m_Chargement != null)
                StopCoroutine(m_Chargement);
            m_Chargement = null;
            m_Client = null;
            Monde = null;
            Joueur = null;
            Autres = null;
            m_Sol = null;
            m_Decor = null;
            m_Projectiles = null;
            m_Marques = null;
            m_SonsPartie?.Arreter();
            m_SonsPartie = null;
            m_Map = null;
            if (m_Racine != null)
                Destroy(m_Racine.gameObject);
            m_Racine = null;
        }

        void Changer(EtatJeu etat, string message = "")
        {
            Etat = etat;
            Message = message;
            EtatChange?.Invoke(etat);
        }
    }
}
