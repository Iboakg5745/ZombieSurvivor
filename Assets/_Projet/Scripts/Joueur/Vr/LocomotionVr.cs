using System;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Déplacements en VR. La caméra ne bouge que par la tête du joueur, son joystick, la rotation demandée ou un
    /// placement par le serveur. Le corps, lui, suit la tête et reste arrêté par les murs.
    /// </summary>
    public sealed class LocomotionVr
    {
        /// <summary>Commandes d'une image, déjà rangées par rôle.</summary>
        public struct Commandes
        {
            /// <summary>X vers la droite, Y vers l'avant. Longueur 1 au maximum.</summary>
            public Vector2 Deplacement;

            /// <summary>Direction de « l'avant », en degrés : tête ou main.</summary>
            public float Direction;

            /// <summary>Rotation demandée pour cette image, en degrés.</summary>
            public float Rotation;
            public bool Courir;
            public bool Sauter;
            public bool Accroupir;
        }

        const float k_FondDuMonde = -40f;

        /// <summary>Un déplacement plus grand en une image vient du casque (recentrage), pas du joueur.</summary>
        const float k_Recentrage = 0.7f;
        const float k_TailleMinimale = 0.7f;
        const float k_AuDessusDesYeux = 0.12f;

        readonly MondePartie m_Monde;
        readonly ReglagesJoueur m_Reglages;
        readonly CharacterController m_Controleur;
        readonly Transform m_Corps;
        readonly Transform m_Origine;

        Pose m_TeteLocale = Pose.identity;
        Vector3 m_DernierSol;
        float m_VitesseVerticale;
        float m_Marche;
        float m_Baisse;
        bool m_BaisseVoulue;
        bool m_Place;

        public Vector3 Pieds => m_Corps.position;

        /// <summary>Tête dans le monde.</summary>
        public Pose Tete { get; private set; } = Pose.identity;

        /// <summary>Vitesse demandée au joystick, telle que les murs l'ont laissée.</summary>
        public Vector3 Vitesse { get; private set; }
        public bool Court { get; private set; }
        public float EnLAir { get; private set; }
        public bool Accroupi { get; private set; }

        /// <summary>Mouvement artificiel de la vue, de 0 à 1, pour la vignette.</summary>
        public float Effort { get; private set; }

        /// <summary>Degrés tournés pendant cette image, à appliquer aussi au buste.</summary>
        public float Tourne { get; private set; }

        /// <summary>La vue vient de sauter d'un endroit à un autre : l'image doit revenir du noir.</summary>
        public event Action Deplace;

        public LocomotionVr(MondePartie monde, CharacterController controleur, Transform origine)
        {
            m_Monde = monde;
            m_Reglages = monde.Contenu.joueur;
            m_Controleur = controleur;
            m_Corps = controleur.transform;
            m_Origine = origine;
            controleur.radius = m_Reglages.rayon;
            controleur.stepOffset = m_Reglages.marche;
            controleur.slopeLimit = 50f;
            controleur.skinWidth = 0.03f;
            controleur.minMoveDistance = 0f;
            Dimensionner(m_Reglages.hauteur);
        }

        /// <summary>Met les pieds du joueur ici, le regard dans cette direction, où qu'il soit dans sa pièce.</summary>
        public void Placer(Vector3 pieds, float lacet)
        {
            m_VitesseVerticale = 0f;
            Vitesse = Vector3.zero;
            m_Marche = 0f;
            Teleporter(pieds);
            m_Origine.rotation = Quaternion.Euler(0f, lacet - PosesVr.Lacet(m_TeteLocale.rotation), 0f);
            RamenerLaTete();
        }

        /// <param name="tete">Tête dans le repère de suivi. Inconnue, la dernière est gardée.</param>
        /// <param name="noir">Vrai si le joueur ne voit rien, la tête dans un mur.</param>
        public void Avancer(in Pose tete, bool suivie, in Commandes commandes, SituationJoueur situation, bool noir, float dt)
        {
            if (suivie)
                SuivreLaTete(tete);
            Tourne = 0f;
            if (commandes.Rotation != 0f)
                Tourner(commandes.Rotation);

            var enVie = situation is SituationJoueur.Debout or SituationJoueur.ATerre;
            Baisser(commandes.Accroupir, enVie, dt);
            Situer();
            var taille = Mathf.Clamp(Tete.position.y - Pieds.y + k_AuDessusDesYeux, k_TailleMinimale, m_Reglages.hauteur + 0.15f);
            if (taille < m_Controleur.height || PeutSeRelever(taille - k_AuDessusDesYeux))
                Dimensionner(taille);

            // Le corps rejoint la tête. Un mur l'arrête ; la vue, elle, n'est jamais repoussée.
            var ecart = ReperesVr.Axe(Tete) - Pieds;
            ecart.y = 0f;
            if (noir && commandes.Deplacement != Vector2.zero && ecart.magnitude > m_Reglages.rayon)
                RamenerLaTete(); // de l'autre côté d'un mur, le joystick ramène au corps
            else if (ecart.sqrMagnitude > 1e-6f)
                m_Controleur.Move(ecart);

            Marcher(commandes, situation, dt);
            Situer();
        }

        /// <summary>Assombrissement voulu quand la tête touche ou traverse le décor, de 0 à 1.</summary>
        public float DansUnMur(Vector2 distances)
        {
            var tete = Tete.position;
            var corps = new Vector3(Pieds.x, Mathf.Min(tete.y, Pieds.y + m_Controleur.height - 0.1f), Pieds.z);
            if (Physics.Linecast(corps, tete, Couches.MasqueMap, QueryTriggerInteraction.Ignore)
                || Physics.CheckSphere(tete, distances.y, Couches.MasqueMap, QueryTriggerInteraction.Ignore))
                return 1f;
            if (!Physics.CheckSphere(tete, distances.x, Couches.MasqueMap, QueryTriggerInteraction.Ignore))
                return 0f;
            return Physics.CheckSphere(tete, (distances.x + distances.y) * 0.5f, Couches.MasqueMap, QueryTriggerInteraction.Ignore) ? 0.7f : 0.35f;
        }

        void SuivreLaTete(in Pose tete)
        {
            var saut = tete.position - m_TeteLocale.position;
            saut.y = 0f;
            var ancienne = m_TeteLocale;
            m_TeteLocale = tete;
            if (m_Place && saut.magnitude < k_Recentrage)
                return;

            // Première position connue, ou casque recentré : le joueur reste où il était dans la map.
            m_Place = true;
            m_Origine.rotation *= Quaternion.Euler(0f, PosesVr.Lacet(ancienne.rotation) - PosesVr.Lacet(tete.rotation), 0f);
            RamenerLaTete();
        }

        void Tourner(float degres)
        {
            Tourne = degres;
            m_Origine.RotateAround(m_Origine.TransformPoint(m_TeteLocale.position), Vector3.up, degres);
        }

        void Baisser(bool bascule, bool enVie, float dt)
        {
            if (bascule)
                m_BaisseVoulue = !m_BaisseVoulue;
            if (!enVie)
                m_BaisseVoulue = false;
            var debout = m_TeteLocale.position.y + m_Monde.Options.hauteurAjoutee;
            var voulue = m_BaisseVoulue || m_Baisse > 0.05f && enVie && !PeutSeRelever(debout)
                ? Mathf.Clamp(debout - 0.6f, 0f, m_Reglages.yeux - m_Reglages.yeuxAccroupi)
                : 0f;
            m_Baisse = Mathf.Lerp(m_Baisse, voulue, 1f - Mathf.Exp(-11f * dt));
            Accroupi = enVie && (m_BaisseVoulue || m_Baisse > 0.3f || debout - m_Baisse < m_Reglages.yeux * 0.75f);
        }

        void Marcher(in Commandes commandes, SituationJoueur situation, float dt)
        {
            if (dt <= 0f)
            {
                Effort = 0f;
                return;
            }

            var auSol = m_Controleur.isGrounded || m_VitesseVerticale <= 0f && EnLAir == 0f && SolProche();
            EnLAir = auSol ? 0f : EnLAir + dt;
            Court = situation == SituationJoueur.Debout && !Accroupi && commandes.Deplacement.y > 0.3f && (Court || commandes.Courir);
            var enVie = situation is SituationJoueur.Debout or SituationJoueur.ATerre;
            var vitesse = !enVie ? m_Reglages.vitesseSpectateur
                : situation == SituationJoueur.ATerre ? m_Reglages.vitesseATerre
                : Accroupi ? m_Reglages.vitesseAccroupi
                : Court ? m_Reglages.vitesseCourse * (m_Monde.Client.Moi.A(Atout.Semelles) ? m_Monde.Contenu.reglages.courseSemelles : 1f)
                : m_Reglages.vitesseMarche;
            var voulue = Quaternion.Euler(0f, commandes.Direction, 0f)
                * new Vector3(commandes.Deplacement.x, 0f, commandes.Deplacement.y) * vitesse;
            Vitesse = Vector3.Lerp(Vitesse, voulue, 1f - Mathf.Exp(-m_Reglages.acceleration * (auSol ? 1f : 0.25f) * dt));
            if (voulue == Vector3.zero && Vitesse.sqrMagnitude < 0.0025f)
                Vitesse = Vector3.zero;

            if (auSol && m_VitesseVerticale < 0f)
                m_VitesseVerticale = -2f; // colle aux pentes et aux marches
            if (EnLAir < 0.1f && commandes.Sauter && situation == SituationJoueur.Debout && !Accroupi && m_VitesseVerticale <= 0f)
            {
                m_VitesseVerticale = Mathf.Sqrt(2f * m_Reglages.gravite * m_Reglages.hauteurSaut);
                EnLAir = 1f;
            }
            m_VitesseVerticale -= m_Reglages.gravite * dt;

            var pas = Vitesse * dt;
            if (enVie)
                pas = Contourner(pas);
            var avant = Pieds;
            var contacts = m_Controleur.Move(pas + Vector3.up * (m_VitesseVerticale * dt));
            if ((contacts & CollisionFlags.Above) != 0 && m_VitesseVerticale > 0f)
                m_VitesseVerticale = 0f;

            var fait = Pieds - avant;
            m_Origine.position += new Vector3(fait.x, 0f, fait.z);
            // Une marche d'escalier se monte en douceur. Un saut ou une chute se voit tel quel.
            if (auSol && m_Controleur.isGrounded)
                m_Marche = Mathf.Clamp(m_Marche - fait.y, -m_Reglages.marche, m_Reglages.marche);
            m_Marche *= Mathf.Exp(-12f * dt);

            var reelle = new Vector2(fait.x, fait.z).magnitude / dt;
            Effort = Mathf.Max(Mathf.Clamp01(reelle / m_Reglages.vitesseCourse * 1.3f), Mathf.Clamp01(Mathf.Abs(Tourne) / dt / 120f));
            if (m_Controleur.isGrounded)
                m_DernierSol = Pieds;
            else if (Pieds.y < k_FondDuMonde)
            {
                m_VitesseVerticale = 0f;
                Teleporter(m_DernierSol + Vector3.up * 0.1f);
                RamenerLaTete();
            }
        }

        /// <summary>
        /// Les zombies bloquent un pas au joystick ou le font glisser sur le côté. Ils ne poussent jamais un joueur
        /// immobile : sa vue bougerait sans qu'il l'ait voulu.
        /// </summary>
        Vector3 Contourner(Vector3 pas)
        {
            var longueur = pas.magnitude;
            if (longueur < 1e-5f)
                return pas;
            var corrige = pas + m_Monde.Ennemis.Repousser(Pieds + pas, m_Reglages.rayon);
            corrige.y = 0f;
            return Vector3.Dot(corrige, pas) <= 0f ? Vector3.zero : Vector3.ClampMagnitude(corrige, longueur);
        }

        /// <summary>Place le repère de suivi : à la hauteur du sol, avec les réglages du joueur.</summary>
        void Situer()
        {
            var position = m_Origine.position;
            position.y = Pieds.y + m_Marche + m_Monde.Options.hauteurAjoutee - m_Baisse;
            m_Origine.position = position;
            Tete = new Pose(m_Origine.TransformPoint(m_TeteLocale.position), m_Origine.rotation * m_TeteLocale.rotation);
        }

        void RamenerLaTete()
        {
            Situer();
            var ecart = Pieds - ReperesVr.Axe(Tete);
            m_Origine.position += new Vector3(ecart.x, 0f, ecart.z);
            Situer();
            Deplace?.Invoke();
        }

        bool SolProche() => Physics.CheckSphere(Pieds + Vector3.up * (m_Reglages.rayon - 0.08f), m_Reglages.rayon,
            Couches.MasqueMap, QueryTriggerInteraction.Ignore);

        bool PeutSeRelever(float yeux) => !Physics.CheckCapsule(Pieds + Vector3.up * (m_Reglages.hauteurAccroupi - m_Reglages.rayon),
            Pieds + Vector3.up * Mathf.Max(yeux + k_AuDessusDesYeux - m_Reglages.rayon, m_Reglages.hauteurAccroupi - m_Reglages.rayon),
            m_Reglages.rayon * 0.9f, Couches.MasqueMap, QueryTriggerInteraction.Ignore);

        void Dimensionner(float hauteur)
        {
            if (Mathf.Abs(m_Controleur.height - hauteur) < 0.02f)
                return;
            m_Controleur.height = hauteur;
            m_Controleur.center = Vector3.up * (hauteur * 0.5f + m_Controleur.skinWidth);
        }

        void Teleporter(Vector3 pieds)
        {
            m_Controleur.enabled = false; // sinon il ramène l'objet à son ancienne place
            m_Corps.position = m_DernierSol = pieds;
            m_Controleur.enabled = true;
        }
    }
}
