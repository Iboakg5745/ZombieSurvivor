using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Joueur en VR. Réunit les mains, les déplacements, les étuis, l'arme tenue et ses gestes, dans cet ordre à
    /// chaque image : lire le casque, bouger, placer l'arme, puis agir.
    /// </summary>
    public sealed partial class JoueurVr : JoueurLocal
    {
        const float k_MemoireTir = 0.1f;

        [SerializeField] MesuresVr m_Mesures = new();
        [SerializeField] VoileVr m_Voile;
        [Tooltip("Halo posé sur la pièce à toucher.")]
        [SerializeField] MeshRenderer m_Repere;

        readonly MainVr[] m_Mains = new MainVr[2];
        readonly PoignetVr m_Montre = new();
        LecteurManettes m_Lecteur;
        LocomotionVr m_Locomotion;
        ReperesVr m_Buste;
        TenueVr m_Tenue;
        ManipulationVr m_Manipulation;
        EtuisVr m_Etuis;
        CouteauVr m_Couteau;
        BruitsDePas m_Pas;
        ArmeVue[] m_Vues;
        Pose m_TeteLocale = Pose.identity;
        SituationJoueur m_Situation;
        bool m_PretATourner = true;
        float m_ImpulsionRotation;
        float m_TirVoulu;
        float m_Duree;

        /// <summary>Remplace le casque et les manettes, pour un essai automatique.</summary>
        public Func<EntreesVr> Source { get; set; }

        public MesuresVr Mesures => m_Mesures;
        public Vibrations Vibrations { get; private set; }

        public override Transform Poignet => m_Montre.Repere;
        public override int DerniereArme => m_Tenue.Existe ? m_Tenue.Emplacement : m_DerniereArme;
        public override Vector3 Pieds => transform.position;
        public override float Lacet => m_Buste.Lacet;

        /// <summary>Tête dans le monde.</summary>
        public Pose Tete => m_Locomotion.Tete;

        /// <summary>Noir devant les yeux, de 0 à 1.</summary>
        public float Noir => m_Voile.Noir;
        public float Vignette => m_Voile.Vignette;

        /// <summary>Ce que tient une main.</summary>
        public PriseVr Tient(bool gauche) => Main(gauche).Tient;

        /// <summary>Paume d'une main, dans le monde.</summary>
        public Pose Paume(bool gauche) => Main(gauche).Monde;

        /// <summary>Modèle de l'arme tenue, ou null.</summary>
        public ModeleArme ArmeTenue => m_Tenue.Vue?.Modele;

        MainVr Main(bool gauche) => m_Mains[gauche ? 0 : 1];
        MainVr MainArme => Main(Monde.Options.gaucher);
        MainVr MainLibre => Main(!Monde.Options.gaucher);
        MainVr Autre(MainVr main) => m_Mains[main.Gauche ? 1 : 0];

        protected override void Installer()
        {
            gameObject.layer = Couches.Joueur;
            m_DerniereArme = Mathf.Max(Emplacement, 0);
            m_Mains[0] = new MainVr(true, m_Mesures);
            m_Mains[1] = new MainVr(false, m_Mesures);
            m_Lecteur = new LecteurManettes();
            Vibrations = new Vibrations(Monde.Options);
            m_Locomotion = new LocomotionVr(Monde, gameObject.AddComponent<CharacterController>(), Origine.transform);
            m_Locomotion.Deplace += m_Voile.Fondre;
            m_Buste = new ReperesVr();
            m_Tenue = new TenueVr(m_Mesures, m_Mains);
            m_Manipulation = new ManipulationVr(Monde, m_Mesures, Vibrations, m_Tenue, transform);
            m_Etuis = new EtuisVr(Monde, m_Mesures, m_Buste);
            PreparerExplosifs();
            m_Couteau = new CouteauVr(Instantiate(Monde.Contenu.couteau, transform), m_Mesures);
            m_Pas = new BruitsDePas(Monde.Sons, Monde.Contenu.sons);
            m_Montre.Creer(transform);
            m_Vues = new ArmeVue[Monde.Contenu.armes.armes.Length];
            for (var i = 0; i < m_Vues.Length; i++)
                m_Vues[i] = new ArmeVue(Monde.Contenu.armes[i], transform);
            m_Situation = Monde.Client.Moi.Situation;
            Actions.Touche += Sentir;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            m_Lecteur?.Dispose();
            Vibrations?.Dispose();
        }

        public override void Placer(Vector3 pieds, float lacet)
        {
            m_Locomotion.Placer(pieds, lacet);
            m_Buste.Orienter(lacet);
        }

        public override void Blesser(int degats, Vector3 direction)
        {
            base.Blesser(degats, direction);
            m_Voile.Blesser(direction, degats / 30f * Monde.Options.forceSecousses);
            Vibrations.Vibrer(true, 0.8f, 0.12f);
            Vibrations.Vibrer(false, 0.8f, 0.12f);
        }

        /// <summary>Dans les mains seulement : en VR, rien ne bouge la vue à la place de la tête.</summary>
        protected override void Trembler(float force)
        {
            Vibrations.Vibrer(true, force, 0.25f);
            Vibrations.Vibrer(false, force, 0.25f);
        }

        public override void Avancer(double heure, float dt, bool actif)
        {
            // Le jeu peut être en pause (dt nul) : la tête et les mains, elles, suivent toujours le joueur.
            var entrees = Source != null ? Source() : m_Lecteur.Lire();
            var reel = m_Duree = entrees.Duree;
            if (entrees.TeteSuivie)
                m_TeteLocale = new Pose(entrees.PositionTete, entrees.RotationTete);
            var lacetLocal = m_Buste.Lacet - Origine.transform.eulerAngles.y;
            m_Mains[0].Avancer(entrees.Gauche, m_TeteLocale, lacetLocal, Monde.Options.angleArme, reel);
            m_Mains[1].Avancer(entrees.Droite, m_TeteLocale, lacetLocal, Monde.Options.angleArme, reel);

            var commandes = actif ? Commander(dt) : default;
            m_Locomotion.Avancer(m_TeteLocale, entrees.TeteSuivie, commandes, Monde.Client.Moi.Situation, m_Voile.Aveugle, dt);
            m_Buste.Tourner(m_Locomotion.Tourne);
            m_Buste.Avancer(Tete, Pieds, m_Locomotion.Vitesse.sqrMagnitude > 0.1f, reel);
            m_Mains[0].Poser(Origine.transform);
            m_Mains[1].Poser(Origine.transform);

            Verifier();
            if (m_Tenue.Existe)
            {
                m_Tenue.Avancer(Origine.transform, dt, reel);
                m_Manipulation.Avancer(m_Locomotion.Vitesse, reel);
            }
            m_Manipulation.Tomber(dt);

            var combat = actif && dt > 0f && EnVie && Monde.Client.Round.Phase != PhaseRound.Termine;
            if (EnVie)
                Observer(heure);
            else
                Interaction = default;
            if (combat)
            {
                foreach (var main in m_Mains)
                    Saisir(main, heure, dt);
                Maintenir(heure, dt);
                Manier(heure, dt);
                Cliquer(dt);
            }
            else
            {
                m_MainMaintien = null;
                Actions.Utiliser(default, false, false, -1, heure);
            }
            Actions.Reanimer(combat ? m_Allie : -1, heure);
            Emplacement = m_Tenue.Emplacement;
        }

        public override PoseJoueur Montrer(double heure, float dt)
        {
            if (Source != null)
                Origine.Camera.transform.SetLocalPositionAndRotation(m_TeteLocale.position, m_TeteLocale.rotation);

            Voiler(m_Duree);
            RangerSurSoi();
            Aider();
            var pose = Poser();
            if (Corps.gameObject.activeSelf != EnVie)
                Corps.gameObject.SetActive(EnVie);
            if (EnVie)
            {
                Corps.Appliquer(pose, ATerre, dt);
                m_Pas.Avancer(Pieds, pose.Posture, 0.35f);
            }
            return pose;
        }

        /// <summary>Joysticks et boutons, selon la main qui tient une arme et le choix gaucher.</summary>
        LocomotionVr.Commandes Commander(float dt)
        {
            var libre = MainLibre;
            var deplacement = Vector2.ClampMagnitude(libre.Joystick, 1f);
            if (deplacement.magnitude < 0.15f)
                deplacement = Vector2.zero;
            // Le bouton d'une main qui tient une arme sert à l'arme. L'autre main saute et s'accroupit.
            var saute = m_Tenue.Poignee == libre ? MainArme : libre;
            return new LocomotionVr.Commandes
            {
                Deplacement = deplacement,
                Direction = PosesVr.Lacet(Origine.transform.rotation * (Monde.Options.directionMain ? libre.Locale.rotation : m_TeteLocale.rotation)),
                Rotation = Rotation(MainArme.Joystick, dt),
                Courir = libre.DebutClic,
                Sauter = saute.DebutSecondaire,
                Accroupir = saute.DebutPrincipal
            };
        }

        float Rotation(Vector2 joystick, float dt)
        {
            if (dt <= 0f)
                return 0f;
            var x = Mathf.Abs(joystick.x) > Mathf.Abs(joystick.y) ? joystick.x : 0f;
            if (!Monde.Options.rotationParCrans)
                return Mathf.Abs(x) < 0.2f ? 0f : x * Monde.Options.vitesseRotation * dt;

            if (Mathf.Abs(x) < 0.35f)
                m_PretATourner = true;
            if (!m_PretATourner || Mathf.Abs(x) < 0.7f)
                return 0f;
            m_PretATourner = false;
            m_ImpulsionRotation = 0.15f;
            return Mathf.Sign(x) * Monde.Options.angleCran;
        }

        /// <summary>Accorde les mains avec ce que le serveur dit du joueur : chute, mort, arme remplacée ou retirée.</summary>
        void Verifier()
        {
            var client = Monde.Client;
            m_Etuis.Attribuer();
            var situation = client.Moi.Situation;
            var tombe = situation == SituationJoueur.ATerre && m_Situation == SituationJoueur.Debout;
            m_Situation = situation;

            if (!EnVie)
            {
                ToutLacher();
                return;
            }
            if (ATerre)
            {
                foreach (var main in m_Mains)
                {
                    if (main.Tient is PriseVr.Couteau or PriseVr.Allie or PriseVr.Grenade or PriseVr.Equipement)
                        main.Tient = PriseVr.Rien;
                }
                m_Allie = -1;
            }

            var porteuse = m_Tenue.Porteuse;
            if (m_Tenue.Existe && (!client.Utilisable(m_Tenue.Emplacement) || client.DonneesArme(m_Tenue.Emplacement) != m_Tenue.Vue.Donnees))
                m_Tenue.Ranger();
            if (!tombe || m_Tenue.Existe)
                return;

            // On tombe avec un fusil, ou les mains vides : le pistolet vient tout de suite dans la main.
            for (var i = 0; i < FicheJoueur.Emplacements; i++)
            {
                if (!client.Utilisable(i))
                    continue;
                PrendreArme(i, porteuse ?? MainArme);
                m_Sursis = k_Sursis;
                break;
            }
        }

        void ToutLacher()
        {
            m_Tenue.Ranger();
            m_Mains[0].Tient = m_Mains[1].Tient = PriseVr.Rien;
            m_Allie = -1;
        }

        /// <summary>Tir, boutons de l'arme et couteau.</summary>
        void Manier(double heure, float dt)
        {
            foreach (var main in m_Mains)
            {
                if (main.Tient == PriseVr.Couteau)
                    Frapper(main, heure, dt);
            }

            if (m_Tenue.Poignee is not { } tenante)
                return;
            if (tenante.DebutPrincipal)
                m_Manipulation.Ejecter(m_Locomotion.Vitesse);
            if (tenante.DebutSecondaire)
                m_Manipulation.Liberer();

            m_TirVoulu = tenante.DebutTir ? k_MemoireTir : Mathf.Max(0f, m_TirVoulu - dt);
            if (m_TirVoulu <= 0f || m_Voile.Aveugle || m_Tenue.Main(PriseVr.Culasse) != null)
                return;
            if (Monde.Client.PeutTirer(m_Tenue.Emplacement, heure))
                Tirer(tenante, heure);
            else if (!Mecanique.PeutTirer(Monde.Client.Arme(m_Tenue.Emplacement)))
            {
                m_TirVoulu = 0f;
                Monde.Sons.Jouer(m_Tenue.Vue.Donnees.sonVide, m_Tenue.Racine.position, 0.7f, 8f);
                Vibrations.Vibrer(tenante.Gauche, 0.15f, 0.02f);
            }
        }

        void Tirer(MainVr tenante, double heure)
        {
            var vue = m_Tenue.Vue;
            var donnees = vue.Donnees;
            var bouche = vue.Modele.bouche;
            var ecart = Random.insideUnitCircle * Mathf.Tan(donnees.dispersionVisee * (m_Tenue.DeuxMains ? 1f : 2f) * Mathf.Deg2Rad);
            var direction = (bouche.rotation * new Vector3(ecart.x, ecart.y, 1f)).normalized;
            if (!Actions.Tirer(m_Tenue.Emplacement, Tete.position, Canon(bouche.position), direction, vue, m_Locomotion.Vitesse, heure))
                return;

            m_TirVoulu = 0f;
            m_Tenue.Reculer(donnees.recul * Monde.Options.forceSecousses);
            var force = Mathf.Clamp01(0.55f + donnees.recul.x * 0.06f);
            Vibrations.Vibrer(tenante.Gauche, force, 0.09f);
            if (m_Tenue.Avant is { } avant)
                Vibrations.Vibrer(avant.Gauche, force * 0.7f, 0.07f);
        }

        /// <summary>Départ de la balle : le canon ou, s'il dépasse derrière un mur, le côté du mur où est le joueur.</summary>
        Vector3 Canon(Vector3 bouche) =>
            Physics.Linecast(Tete.position, bouche, out var mur, Couches.MasqueMap, QueryTriggerInteraction.Ignore)
                ? mur.point + (Tete.position - bouche).normalized * 0.05f
                : bouche;

        void Frapper(MainVr main, double heure, float dt)
        {
            TenueArme.Accrocher(m_Couteau.Modele, main.Monde);
            var blesse = m_Couteau.Avancer(Origine.transform, dt, out var pointe, out var milieu, out var siffle);
            if (siffle)
                Monde.Sons.Jouer(Monde.Contenu.sons.couteauVide, main.Monde.position, 0.6f, 10f);
            var modele = m_Couteau.Modele;
            var garde = modele.baseLame.position;
            if (!blesse || m_Voile.Aveugle || !Actions.PeutPoignarder(heure) || !Monde.Map.LigneDeVue(Tete.position, garde))
                return;
            // Le trajet de la pointe et du milieu, puis la lame elle-même : un coup rapide saute plusieurs centimètres par image.
            var centre = (garde + modele.pointe.position) * 0.5f;
            if (Couper(pointe, modele.pointe.position, heure) || Couper(milieu, centre, heure) || Couper(garde, modele.pointe.position, heure))
            {
                m_Couteau.Porter();
                Vibrations.Vibrer(main.Gauche, 0.9f, 0.09f);
            }
        }

        bool Couper(Vector3 de, Vector3 vers, double heure)
        {
            var trajet = vers - de;
            var longueur = trajet.magnitude;
            return longueur > 0.001f && Actions.Poignarder(de, trajet / longueur, longueur, m_Mesures.margeLame, heure);
        }

        void Sentir(ZoneCorps zone)
        {
            if (m_Tenue.Poignee is { } tenante)
                Vibrations.Vibrer(tenante.Gauche, zone == ZoneCorps.Tete ? 0.5f : 0.3f, 0.03f);
        }

        void Voiler(float dt)
        {
            m_ImpulsionRotation = Mathf.Max(0f, m_ImpulsionRotation - dt);
            var effort = Mathf.Max(m_Locomotion.Effort, m_ImpulsionRotation > 0f ? 0.8f : 0f);
            var moi = Monde.Client.Moi;
            var vie = moi.Vie / (float)Mathf.Max((int)moi.VieMaximale, 1);
            var rouge = ATerre ? 0.85f : EnVie ? Mathf.InverseLerp(0.5f, 0.1f, vie) * 0.55f : 0f;
            m_Voile.Montrer(PosesVr.Lacet(Tete.rotation), effort * Monde.Options.vignette,
                m_Locomotion.DansUnMur(m_Mesures.distanceMur), rouge, dt);
        }

        /// <summary>Dessine les armes au repos sur le joueur, et le couteau dans son étui ou dans la main.</summary>
        void RangerSurSoi()
        {
            var client = Monde.Client;
            for (var i = 0; i < m_Vues.Length; i++)
            {
                var emplacement = EnVie ? client.Moi.EmplacementDe(i) : -1;
                m_Vues[i].Montrer(emplacement >= 0);
                if (emplacement < 0 || m_Vues[i] == m_Tenue.Vue)
                    continue;
                m_Etuis.Ranger(emplacement, m_Vues[i]);
                m_Vues[i].Suivre(client.Arme(emplacement), m_Duree);
            }

            var couteau = m_Couteau.Modele;
            if (couteau.gameObject.activeSelf != EnVie)
                couteau.gameObject.SetActive(EnVie);
            var main = m_Mains[0].Tient == PriseVr.Couteau ? m_Mains[0] : m_Mains[1].Tient == PriseVr.Couteau ? m_Mains[1] : null;
            if (main != null)
                TenueArme.Accrocher(couteau, main.Monde);
            else
                m_Etuis.Ranger(couteau);
            RangerExplosifs();
        }

        /// <summary>Halo sur le prochain geste du rechargement, seulement quand l'arme n'est pas prête.</summary>
        void Aider()
        {
            var visible = Monde.Options.aideRechargement && EnVie && m_Tenue.Existe && m_Tenue.Main(PriseVr.Culasse) == null;
            if (visible)
            {
                var travaille = m_Tenue.Porteuse == null ? MainLibre : Autre(m_Tenue.Porteuse);
                visible = m_Manipulation.ProchainEndroit(m_Etuis.Poche(travaille.Monde.position), out var point);
                m_Repere.transform.position = point;
            }
            m_Repere.enabled = visible;
        }

        PoseJoueur Poser()
        {
            var pieds = Pieds;
            var gauche = PoseDessinee(m_Mains[0]);
            var droite = PoseDessinee(m_Mains[1]);
            var tete = Tete;
            var porteuse = m_Tenue.Porteuse;
            m_Montre.Placer(MainLibre, PoseDessinee(MainLibre));
            return new PoseJoueur
            {
                Pieds = pieds,
                Lacet = Mathf.Repeat(Lacet, 360f),
                Tete = tete.position - pieds,
                RotationTete = tete.rotation,
                MainGauche = gauche.position - pieds,
                RotationGauche = gauche.rotation,
                MainDroite = droite.position - pieds,
                RotationDroite = droite.rotation,
                Arme = m_Tenue.Existe ? m_Tenue.Racine.position - pieds : Vector3.zero,
                RotationArme = m_Tenue.Existe ? m_Tenue.Racine.rotation : Quaternion.identity,
                Posture = Posture.EnVr | (Lampe ? Posture.Lampe : 0) | (m_Locomotion.Accroupi ? Posture.Accroupi : 0) | (m_Locomotion.Court ? Posture.Course : 0)
                    | (m_Locomotion.EnLAir > 0.12f ? Posture.EnLAir : 0) | (Vise() ? Posture.Vise : 0)
                    | ((porteuse ?? MainArme).Gauche ? Posture.Gaucher : 0),
                TenuGauche = Objet(m_Mains[0], porteuse),
                TenuDroite = Objet(m_Mains[1], porteuse),
                DoigtsGauche = Doigts(m_Mains[0]),
                DoigtsDroite = Doigts(m_Mains[1])
            };
        }

        Pose PoseDessinee(MainVr main) => m_Tenue.Existe ? m_Manipulation.PoseDe(main) : main.Monde;

        ObjetTenu Objet(MainVr main, MainVr porteuse) => main.Tient switch
        {
            PriseVr.Couteau => ObjetTenu.Couteau,
            PriseVr.Munitions => ObjetTenu.Munitions,
            PriseVr.Rien or PriseVr.Allie => ObjetTenu.Rien,
            PriseVr.Grenade or PriseVr.Equipement => Explosif(main.Tient),
            _ => main == porteuse ? ObjetsTenus.DeLArme(m_Tenue.Emplacement) : ObjetTenu.AvantMain
        };

        static Vector2 Doigts(MainVr main) => main.Tient switch
        {
            PriseVr.Rien or PriseVr.Allie => new Vector2(main.Gachette, main.Poignee),
            PriseVr.Poignee => new Vector2(0.35f + 0.65f * main.Gachette, 1f),
            _ => new Vector2(0.9f, 0.9f)
        };

        /// <summary>L'œil est derrière la mire.</summary>
        bool Vise()
        {
            if (m_Tenue.Poignee == null)
                return false;
            var mire = m_Tenue.Vue.Modele.visee;
            var vers = Tete.position - mire.position;
            var cote = vers - mire.forward * Vector3.Dot(vers, mire.forward);
            return cote.sqrMagnitude < 0.1f * 0.1f && Vector3.Dot(mire.forward, Tete.rotation * Vector3.forward) > 0.9f;
        }
    }
}
