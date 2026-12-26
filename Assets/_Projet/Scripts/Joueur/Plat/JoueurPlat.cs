using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Joueur sur écran plat : clavier et souris, ou manette.</summary>
    public sealed class JoueurPlat : JoueurLocal
    {
        const float k_TangageMaximal = 85f;
        const float k_MemoireTir = 0.15f;
        const float k_PorteeCouteau = 1.7f;
        const float k_LargeurCouteau = 0.22f;
        const float k_FondDuMonde = -40f;
        const float k_ElanJet = 4f;

        /// <summary>Temps entre la touche et le départ de la grenade : le bras se lève.</summary>
        const double k_GesteLancer = 0.18d;
        const double k_EntreDeuxLancers = 0.6d;
        const float k_DureeGeste = 0.4f;
        const float k_VitesseCable = 11f;

        CharacterController m_Controleur;
        TenueArme m_Tenue;
        ExplosifTenu m_Explosif;
        BruitsDePas m_Pas;
        ArmeVue[] m_Vues;
        ArmeVue m_Vue;
        float m_Lacet;
        float m_Tangage;
        Vector3 m_Vitesse;
        float m_VitesseVerticale;
        float m_Yeux;
        float m_EnLAir;
        Vector3 m_DernierSol;
        bool m_Accroupi;
        bool m_Court;
        Vector2 m_Regard;
        Vector2 m_ReculVise;
        Vector2 m_Recul;
        Vector2 m_Secousse;
        readonly CameraPortee m_Portee = new();
        Transform m_Repere;
        float m_TirVoulu;
        bool m_CoupDonne = true;
        GenreProjectile? m_ALancer;
        double m_HeureLancer = double.NegativeInfinity;
        Vector3 m_DepartCable;
        Vector3 m_ArriveeCable;

        /// <summary>Avancement sur une tyrolienne, de 0 à 1. Au-delà : le joueur n'y est pas.</summary>
        float m_Cable = 1f;

        /// <summary>Remplace le clavier et la manette, pour un robot d'essai.</summary>
        public Func<EntreesJoueur> Source { get; set; }

        public override Vector3 Pieds => transform.position;
        public override float Lacet => m_Lacet;

        /// <summary>Hauteur de la vue, en degrés vers le haut.</summary>
        public float Tangage => m_Tangage;
        public Vector3 Yeux => Pieds + Vector3.up * m_Yeux;

        /// <summary>Du milieu de l'image au point visé, en part de l'image.</summary>
        public Vector2 EcartViseur { get; private set; }
        public Vector3 Direction => Quaternion.Euler(-m_Tangage - m_Recul.y, m_Lacet + m_Recul.x, 0f) * Vector3.forward;

        /// <summary>Visée, de 0 à 1 : la croix disparaît quand on regarde dans la mire.</summary>
        public float Visee => m_Tenue.Visee;

        /// <summary>Dispersion actuelle, en degrés, pour la taille de la croix.</summary>
        public float Dispersion { get; private set; }

        protected override void Installer()
        {
            gameObject.layer = Couches.Joueur;
            m_Controleur = gameObject.AddComponent<CharacterController>();
            m_Controleur.radius = Reglages.rayon;
            m_Controleur.stepOffset = Reglages.marche;
            m_Controleur.slopeLimit = 50f;
            m_Controleur.skinWidth = 0.03f;
            m_Controleur.minMoveDistance = 0f;
            m_Yeux = Reglages.yeux;
            Dimensionner(Reglages.hauteur);

            m_Tenue = new TenueArme(Monde, transform);
            m_Explosif = new ExplosifTenu(Monde, transform);
            m_Pas = new BruitsDePas(Monde.Sons, Monde.Contenu.sons);
            m_Vues = new ArmeVue[Monde.Contenu.armes.armes.Length];
            for (var i = 0; i < m_Vues.Length; i++)
                m_Vues[i] = new ArmeVue(Monde.Contenu.armes[i], transform);
        }

        public override void Placer(Vector3 pieds, float lacet)
        {
            m_Lacet = lacet;
            m_Tangage = 0f;
            m_Cable = 1f;
            m_Vitesse = Vector3.zero;
            m_VitesseVerticale = 0f;
            Teleporter(pieds);
        }

        public override void Blesser(int degats, Vector3 direction)
        {
            base.Blesser(degats, direction);
            var cote = Vector3.Dot(direction, Quaternion.Euler(0f, m_Lacet, 0f) * Vector3.right);
            m_Secousse += new Vector2(cote * 5f, -2.5f);
        }

        protected override void Trembler(float force) =>
            m_Secousse += new Vector2(Random.Range(-1f, 1f), Random.Range(0.5f, 1f)) * (7f * force * force);

        public override void Avancer(double heure, float dt, bool actif)
        {
            var entrees = !actif ? EntreesJoueur.Aucune : Source != null ? Source() : Monde.Commandes.Lire(Monde.Options, dt);
            Regarder(entrees, dt);
            if (m_Cable < 1f && EnVie)
                Descendre(dt);
            else
                SeDeplacer(entrees, dt);
            var combat = EnVie && Monde.Client.Round.Phase != PhaseRound.Termine;
            if (combat && entrees.Jeter && m_Vue != null && !m_Tenue.CouteauEnCours)
                Monde.Client.Jeter(Emplacement, m_Vue.Modele.prise.position, Direction * k_ElanJet + Vector3.up * 1.5f + m_Vitesse);
            ChoisirArme(entrees);

            var origine = Yeux;
            Interaction = m_Cable < 1f ? default : Actions.Chercher(Pieds, origine, Direction, Emplacement, heure);
            // Sur manette, « utiliser » et « recharger » sont le même bouton : ce qui est devant soi passe avant.
            if (Interaction.Existe && entrees.DebutUtiliser)
                entrees.Recharger = false;
            Actions.Utiliser(Interaction, entrees.DebutUtiliser, entrees.Utiliser, Emplacement, heure);
            if (entrees.Lampe)
                BasculerLampe();
            if (entrees.Marquer && EnVie)
                Actions.Marquer(origine, Direction);
            var reanime = Interaction.Type == TypeInteraction.Reanimer && entrees.Utiliser ? Interaction.Numero : -1;
            Actions.Reanimer(reanime, heure);

            var viser = combat && entrees.Viser && !m_Court && m_Vue != null;
            m_Tenue.Avancer(m_Vue?.Donnees, viser, m_Court, m_Regard, m_Vitesse.magnitude, m_EnLAir < 0.1f, Monde.Options.balancement, dt);
            m_Tenue.Rechargement.Avancer(dt * (Monde.Client.Moi.A(Atout.DoigtsAgiles) ? Monde.Contenu.reglages.gestesAgiles : 1f), m_Vitesse);
            if (combat && reanime < 0)
                Combattre(entrees, heure, dt);
            Lancer(entrees, combat && Debout, heure);
        }

        public override PoseJoueur Montrer(double heure, float dt)
        {
            var corps = Quaternion.Euler(0f, m_Lacet, 0f);
            var camera = Origine.Camera;
            Origine.transform.SetPositionAndRotation(Pieds, corps);
            var force = Monde.Options.Image(false).cameraCorps * Mathf.Lerp(0.4f, 1f, Monde.Options.balancement);
            m_Portee.Avancer(m_Regard, Quaternion.Inverse(corps) * m_Vitesse, m_EnLAir, m_Court, m_Tenue.Visee, force, dt);
            var angles = m_Portee.Angles;
            camera.transform.localPosition = Vector3.up * (m_Yeux + m_Tenue.BalancementVue) + m_Portee.Decalage;
            camera.transform.rotation = Quaternion.Euler(-m_Tangage - m_Recul.y - m_Secousse.y + angles.x, m_Lacet + m_Recul.x + angles.y, -m_Secousse.x + angles.z);
            Zoomer(camera);

            // L'arme suit la vraie visée, pas la caméra : elle la devance quand le joueur se tourne.
            if (m_Repere == null)
            {
                m_Repere = new GameObject("Repère de visée").transform;
                m_Repere.SetParent(transform, false);
            }
            m_Repere.SetPositionAndRotation(camera.transform.position,
                Quaternion.Euler(-m_Tangage - m_Recul.y - m_Secousse.y, m_Lacet + m_Recul.x, -m_Secousse.x + angles.z * 0.5f));
            var visee = camera.WorldToViewportPoint(camera.transform.position + Direction * 40f);
            EcartViseur = new Vector2(visee.x - 0.5f, visee.y - 0.5f);

            var pose = new PoseJoueur
            {
                Pieds = Pieds,
                Lacet = m_Lacet,
                Tete = camera.transform.position - Pieds,
                RotationTete = camera.transform.rotation,
                MainGauche = Vector3.up * (m_Yeux * 0.55f) + corps * new Vector3(-0.28f, 0f, 0.05f),
                RotationGauche = corps * Quaternion.Euler(70f, 0f, 0f),
                MainDroite = Vector3.up * (m_Yeux * 0.55f) + corps * new Vector3(0.28f, 0f, 0.05f),
                RotationDroite = corps * Quaternion.Euler(70f, 0f, 0f),
                RotationArme = corps,
                Posture = (Lampe ? Posture.Lampe : 0) | (m_Accroupi ? Posture.Accroupi : 0) | (m_Court ? Posture.Course : 0)
                    | (m_EnLAir > 0.12f ? Posture.EnLAir : 0) | (m_Tenue.Visee > 0.5f ? Posture.Vise : 0)
            };

            for (var i = 0; i < m_Vues.Length; i++)
                m_Vues[i].Montrer(m_Vues[i] == m_Vue);
            if (m_Vue != null)
            {
                m_Vue.Suivre(Monde.Client.Arme(Emplacement), dt);
                m_Tenue.Placer(m_Repere, m_Vue, ObjetsTenus.DeLArme(Emplacement), corps, ref pose);
            }
            else
                m_Tenue.Cacher();
            LeverLeBras(camera.transform, (float)(heure - m_HeureLancer) / k_DureeGeste, ref pose);

            if (Corps.gameObject.activeSelf != EnVie)
                Corps.gameObject.SetActive(EnVie);
            if (EnVie)
            {
                Corps.Appliquer(pose, ATerre, dt);
                m_Pas.Avancer(Pieds, pose.Posture, 0.35f);
            }
            var paume = Corps.Paume(true);
            m_Explosif.Montrer(EnVie ? pose.TenuGauche : ObjetTenu.Rien, paume.position, paume.rotation);
            return pose;
        }

        /// <summary>Bras gauche qui arme son geste puis lance.</summary>
        void LeverLeBras(Transform vue, float part, ref PoseJoueur pose)
        {
            if (part >= 1f)
                return;
            var depart = (float)(k_GesteLancer / k_DureeGeste);
            var place = part < depart
                ? Vector3.Lerp(new Vector3(-0.3f, -0.45f, 0.15f), new Vector3(-0.24f, 0.02f, 0.2f), Mathf.SmoothStep(0f, 1f, part / depart))
                : Vector3.Lerp(new Vector3(-0.2f, -0.02f, 0.55f), new Vector3(-0.28f, -0.5f, 0.3f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(depart, 1f, part)));
            pose.MainGauche = vue.TransformPoint(place) - Pieds;
            pose.RotationGauche = vue.rotation * Quaternion.Euler(-60f, 20f, 0f);
            pose.TenuGauche = m_ALancer is { } genre ? ObjetsTenus.DuProjectile((int)genre) : ObjetTenu.Rien;
        }

        protected override void Prendre(int emplacement)
        {
            if (emplacement == Emplacement && m_Vue != null && m_Vue.Donnees == Monde.Client.DonneesArme(emplacement))
                return; // des munitions pour l'arme déjà en main
            Emplacement = emplacement;
            var numero = emplacement >= 0 ? Monde.Client.Arme(emplacement).Arme : (byte)0;
            m_Vue = emplacement >= 0 ? m_Vues[numero] : null;
            m_Tenue.Sortir();
        }

        void Regarder(in EntreesJoueur entrees, float dt)
        {
            // En visant, la vue est plus serrée : tourner d'autant moins garde la même sensation.
            var facteur = Mathf.Lerp(1f, m_Vue != null ? m_Vue.Donnees.zoomVisee : 1f, m_Tenue.Visee);
            m_Regard = entrees.Regard * facteur;
            m_Lacet = Mathf.Repeat(m_Lacet + m_Regard.x, 360f);
            m_Tangage = Mathf.Clamp(m_Tangage + m_Regard.y, -k_TangageMaximal, k_TangageMaximal);

            m_ReculVise = Vector2.Lerp(m_ReculVise, Vector2.zero, 1f - Mathf.Exp(-7f * dt));
            m_Recul = Vector2.Lerp(m_Recul, m_ReculVise, 1f - Mathf.Exp(-30f * dt));
            m_Secousse = Vector2.Lerp(m_Secousse, Vector2.zero, 1f - Mathf.Exp(-9f * dt));
        }

        void SeDeplacer(in EntreesJoueur entrees, float dt)
        {
            var spectateur = !EnVie;
            var auSol = m_Controleur.isGrounded;
            m_EnLAir = auSol ? 0f : m_EnLAir + dt;
            m_Accroupi = !spectateur && (ATerre || entrees.Accroupi || m_Accroupi && !PeutSeRelever());
            m_Court = Debout && !m_Accroupi && entrees.Courir && entrees.Deplacement.y > 0.3f
                      && !(m_Tenue.Rechargement.EnCours && m_Tenue.Rechargement.Poids > 0f) && !m_Tenue.CouteauEnCours;
            Dimensionner(m_Accroupi ? Reglages.hauteurAccroupi : Reglages.hauteur);
            m_Yeux = Mathf.Lerp(m_Yeux, ATerre ? Reglages.yeuxATerre : m_Accroupi ? Reglages.yeuxAccroupi : Reglages.yeux,
                1f - Mathf.Exp(-11f * dt));

            var vitesse = spectateur ? Reglages.vitesseSpectateur
                : ATerre ? Reglages.vitesseATerre
                : m_Accroupi ? Reglages.vitesseAccroupi
                : m_Court ? Reglages.vitesseCourse * (Monde.Client.Moi.A(Atout.Semelles) ? Monde.Contenu.reglages.courseSemelles : 1f)
                : m_Tenue.Visee > 0.5f ? Reglages.vitesseVisee
                : Reglages.vitesseMarche;
            var voulue = Quaternion.Euler(0f, m_Lacet, 0f) * new Vector3(entrees.Deplacement.x, 0f, entrees.Deplacement.y) * vitesse;
            m_Vitesse = Vector3.Lerp(m_Vitesse, voulue, 1f - Mathf.Exp(-Reglages.acceleration * (auSol ? 1f : 0.25f) * dt));

            if (auSol && m_VitesseVerticale < 0f)
                m_VitesseVerticale = -2f; // colle aux pentes et aux marches
            if (m_EnLAir < 0.1f && entrees.Sauter && !m_Accroupi && m_VitesseVerticale <= 0f)
            {
                m_VitesseVerticale = Mathf.Sqrt(2f * Reglages.gravite * Reglages.hauteurSaut);
                m_EnLAir = 1f;
            }
            m_VitesseVerticale -= Reglages.gravite * dt;

            var deplacement = (m_Vitesse + Vector3.up * m_VitesseVerticale) * dt;
            if (!spectateur)
                deplacement += Monde.Ennemis.Repousser(Pieds + deplacement, Reglages.rayon);
            var contacts = m_Controleur.Move(deplacement);
            if ((contacts & CollisionFlags.Above) != 0 && m_VitesseVerticale > 0f)
                m_VitesseVerticale = 0f;

            if (m_Controleur.isGrounded)
                m_DernierSol = Pieds;
            else if (Pieds.y < k_FondDuMonde)
                Teleporter(m_DernierSol + Vector3.up * 0.1f);
        }

        protected override void Glisser(Vector3 arrivee, float lacet)
        {
            m_DepartCable = Pieds;
            m_ArriveeCable = arrivee;
            m_Cable = 0f;
        }

        /// <summary>Glisse le long d'un câble. Le joueur regarde et tire où il veut.</summary>
        void Descendre(float dt)
        {
            var longueur = Mathf.Max(1f, Vector3.Distance(m_DepartCable, m_ArriveeCable));
            m_Cable = Mathf.Min(1f, m_Cable + dt * k_VitesseCable / longueur);
            m_Vitesse = (m_ArriveeCable - m_DepartCable) / longueur * (m_Cable < 1f ? k_VitesseCable : 2f);
            m_VitesseVerticale = 0f;
            m_Court = false;
            Teleporter(Cable.Pieds(m_DepartCable, m_ArriveeCable, Mathf.SmoothStep(0f, 1f, m_Cable)) + Vector3.up * 0.02f);
        }

        void Lancer(in EntreesJoueur entrees, bool possible, double heure)
        {
            var voulu = entrees.Grenade ? GenreProjectile.Grenade : entrees.Equipement ? EquipementPorte : null;
            if (possible && voulu is { } genre && m_ALancer == null && heure > m_HeureLancer + k_EntreDeuxLancers && Monde.Client.Reste(genre))
            {
                m_ALancer = genre;
                m_HeureLancer = heure;
                m_Tenue.Sortir(); // l'arme s'efface pendant que le bras se lève
            }
            if (m_ALancer is not { } lance || heure < m_HeureLancer + k_GesteLancer)
                return;
            m_ALancer = null;
            if (possible)
                Monde.Client.Lancer(lance, Yeux + Direction * 0.35f + Vector3.down * 0.1f,
                    Direction * VitesseLancer(lance) + Vector3.up * 2f + m_Vitesse);
        }

        bool PeutSeRelever() => !Physics.CheckCapsule(Pieds + Vector3.up * (Reglages.hauteurAccroupi - Reglages.rayon),
            Pieds + Vector3.up * (Reglages.hauteur - Reglages.rayon), Reglages.rayon * 0.9f, Couches.MasqueMap, QueryTriggerInteraction.Ignore);

        void Dimensionner(float hauteur)
        {
            if (Mathf.Approximately(m_Controleur.height, hauteur))
                return;
            m_Controleur.height = hauteur;
            m_Controleur.center = Vector3.up * (hauteur * 0.5f + m_Controleur.skinWidth);
        }

        void Teleporter(Vector3 pieds)
        {
            m_Controleur.enabled = false; // sinon il ramène l'objet à son ancienne place
            transform.position = m_DernierSol = pieds;
            m_Controleur.enabled = true;
        }

        void ChoisirArme(in EntreesJoueur entrees)
        {
            var client = Monde.Client;
            var voulu = entrees.Arme >= 0 && client.Utilisable(entrees.Arme) ? entrees.Arme : Emplacement;
            if (entrees.ChangerArme != 0)
                voulu = Suivante(Emplacement, entrees.ChangerArme);
            if (voulu < 0 || !client.Utilisable(voulu))
                voulu = Suivante(voulu, 1); // rien en main, ou l'arme n'est plus permise : la première possible
            if (voulu != Emplacement || voulu >= 0 && m_Vue?.Donnees != client.DonneesArme(voulu))
                Prendre(voulu);
        }

        /// <summary>Prochain emplacement avec une arme utilisable, ou -1.</summary>
        int Suivante(int depuis, int sens)
        {
            const int nombre = FicheJoueur.Emplacements;
            for (var i = 1; i <= nombre; i++)
            {
                var candidat = ((Mathf.Max(depuis, 0) + sens * i) % nombre + nombre) % nombre;
                if (Monde.Client.Utilisable(candidat))
                    return candidat;
            }
            return -1;
        }

        void Combattre(in EntreesJoueur entrees, double heure, float dt)
        {
            if (entrees.Couteau && !m_Tenue.CouteauEnCours && Actions.PeutPoignarder(heure))
            {
                m_Tenue.Poignarder();
                m_CoupDonne = false;
                Monde.Sons.Jouer(Monde.Contenu.sons.couteauVide, Yeux, 0.6f, 10f);
            }
            if (!m_CoupDonne && m_Tenue.TempsCouteau >= TenueArme.ImpactCouteau)
                m_CoupDonne = Actions.Poignarder(Yeux, Direction, k_PorteeCouteau, k_LargeurCouteau, heure)
                    || m_Tenue.TempsCouteau >= TenueArme.ImpactCouteau + 0.12f;

            m_TirVoulu = entrees.DebutTir ? k_MemoireTir : Mathf.Max(0f, m_TirVoulu - dt);
            if (m_Vue == null || m_Tenue.CouteauEnCours)
                return;

            var donnees = m_Vue.Donnees;
            var mouvement = Mathf.Clamp01(m_Vitesse.magnitude / Reglages.vitesseCourse) + (m_EnLAir > 0.1f ? 1f : 0f);
            Dispersion = Mathf.Lerp(donnees.dispersionHanche * (1f + mouvement * 0.8f) * (m_Accroupi ? 0.7f : 1f),
                donnees.dispersionVisee, m_Tenue.Visee);

            var rechargement = m_Tenue.Rechargement;
            if (entrees.Recharger)
                rechargement.Commencer(Emplacement, m_Vue, false);
            if (m_TirVoulu <= 0f || m_Tenue.Sortie < 1f)
                return;
            if (Monde.Client.PeutTirer(Emplacement, heure))
                Tirer(donnees, heure);
            else if (rechargement.EnCours)
                rechargement.Abreger();
            else if (!Mecanique.PeutTirer(Monde.Client.Arme(Emplacement)))
            {
                m_TirVoulu = 0f;
                Monde.Sons.Jouer(donnees.sonVide, m_Vue.Modele.transform.position, 0.7f, 8f);
                rechargement.Commencer(Emplacement, m_Vue, false);
            }
        }

        void Tirer(DonneesArme donnees, double heure)
        {
            m_Tenue.Rechargement.Interrompre();
            var ecart = Random.insideUnitCircle * Mathf.Tan(Dispersion * Mathf.Deg2Rad);
            var vue = Quaternion.LookRotation(Direction);
            var direction = (vue * new Vector3(ecart.x, ecart.y, 1f)).normalized;
            if (!Actions.Tirer(Emplacement, Yeux, Yeux, direction, m_Vue, m_Vitesse, heure))
                return;

            m_TirVoulu = 0f;
            m_ReculVise += new Vector2(Random.Range(-donnees.recul.y, donnees.recul.y), donnees.recul.x) * Mathf.Lerp(1f, 0.75f, m_Tenue.Visee);
            m_Tenue.Reculer(donnees.recul.x * 9f);
            m_Portee.Frapper(new Vector3(-26f, Random.Range(-9f, 9f), Random.Range(-34f, 34f)));
            if (donnees.mecanisme == Mecanisme.VerrouLameChargeur)
                m_Tenue.Rechargement.Commencer(Emplacement, m_Vue, true);
        }

        void Zoomer(Camera camera)
        {
            var zoom = m_Vue != null ? Mathf.Lerp(1f, m_Vue.Donnees.zoomVisee, Mathf.SmoothStep(0f, 1f, m_Tenue.Visee)) : 1f;
            camera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(Monde.Options.champVision * 0.5f * Mathf.Deg2Rad) * zoom) * Mathf.Rad2Deg;
        }
    }
}
