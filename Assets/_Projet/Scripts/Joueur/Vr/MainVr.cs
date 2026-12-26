using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Ce que fait une main en VR.</summary>
    public enum PriseVr
    {
        Rien,

        /// <summary>Tient l'arme par sa poignée, le doigt sur la détente.</summary>
        Poignee,
        Avant,
        Culasse,

        /// <summary>Porte un chargeur ou une lame-chargeur.</summary>
        Munitions,
        Couteau,

        /// <summary>Relève un allié à terre.</summary>
        Allie,
        Grenade,

        /// <summary>Leurre ou mine.</summary>
        Equipement
    }

    /// <summary>
    /// Une main du joueur : la paume déduite de la manette, sans saut si le suivi se perd, et ses boutons.
    /// </summary>
    public sealed class MainVr
    {
        const float k_Rattrapage = 0.15f;
        const float k_SuiviVitesse = 30f;

        readonly MesuresVr m_Mesures;
        Pose m_Depart;
        float m_Fondu;
        float m_Perdue;
        bool m_DejaVue;
        bool m_GachetteTiree;
        bool m_Principal;
        bool m_Secondaire;
        bool m_Clic;

        public bool Gauche { get; }

        /// <summary>1 à droite, -1 à gauche.</summary>
        public float Cote => Gauche ? -1f : 1f;
        public PriseVr Tient { get; set; }
        public bool Libre => Tient == PriseVr.Rien;

        /// <summary>Paume dans le repère de suivi, puis dans le monde, selon la convention de PoseJoueur.</summary>
        public Pose Locale { get; private set; } = Pose.identity;
        public Pose Monde { get; private set; } = Pose.identity;

        /// <summary>Vitesse du bras dans la pièce, en m/s : marcher au joystick ne compte pas.</summary>
        public Vector3 Vitesse { get; private set; }

        public bool Serree { get; private set; }

        /// <summary>Vrai seulement à l'image où la poignée se serre. Même chose pour les autres « Debut ».</summary>
        public bool DebutSerre { get; private set; }
        public bool DebutTir { get; private set; }
        public bool DebutPrincipal { get; private set; }
        public bool DebutSecondaire { get; private set; }
        public bool DebutClic { get; private set; }

        /// <summary>Joystick enfoncé en ce moment.</summary>
        public bool ClicTenu => m_Clic;
        public float Gachette { get; private set; }
        public float Poignee { get; private set; }
        public Vector2 Joystick { get; private set; }

        public MainVr(bool gauche, MesuresVr mesures)
        {
            Gauche = gauche;
            m_Mesures = mesures;
        }

        /// <param name="tete">Tête dans le repère de suivi.</param>
        /// <param name="lacet">Direction du corps dans ce repère, en degrés : place d'une main perdue.</param>
        /// <param name="angleArme">Réglage du joueur, en degrés.</param>
        /// <param name="dt">Temps réel : les mains suivent aussi pendant une pause.</param>
        public void Avancer(in EtatManette manette, in Pose tete, float lacet, float angleArme, float dt)
        {
            var avant = Locale.position;
            var connue = m_DejaVue && manette.Suivie;
            Situer(manette, tete, lacet, angleArme, dt);
            if (dt > 0f)
                Vitesse = Vector3.Lerp(Vitesse, connue ? (Locale.position - avant) / dt : Vector3.zero, 1f - Mathf.Exp(-k_SuiviVitesse * dt));

            // Manette éteinte ou menu du casque ouvert : tout serait lu comme relâché. La main garde ce qu'elle tient.
            var active = manette.Active;
            Poignee = active ? manette.Poignee : Poignee;
            Gachette = active ? manette.Gachette : 0f;
            Joystick = active ? manette.Joystick : Vector2.zero;

            var serree = Poignee > (Serree ? m_Mesures.poigneeOuverte : m_Mesures.poigneeSerree);
            DebutSerre = serree && !Serree;
            Serree = serree;
            var tiree = Gachette > (m_GachetteTiree ? m_Mesures.gachetteRelachee : m_Mesures.gachetteTiree);
            DebutTir = tiree && !m_GachetteTiree;
            m_GachetteTiree = tiree;
            DebutPrincipal = Debut(active && manette.Principal, ref m_Principal);
            DebutSecondaire = Debut(active && manette.Secondaire, ref m_Secondaire);
            DebutClic = Debut(active && manette.ClicJoystick, ref m_Clic);
        }

        /// <summary>Met la main dans le monde, une fois le repère de suivi à sa place.</summary>
        public void Poser(Transform origine) =>
            Monde = new Pose(origine.TransformPoint(Locale.position), origine.rotation * Locale.rotation);

        void Situer(in EtatManette manette, in Pose tete, float lacet, float angleArme, float dt)
        {
            if (!manette.Suivie)
            {
                m_Perdue += dt;
                if (m_Perdue < m_Mesures.attenteSuivi && m_DejaVue)
                    return;
                var corps = Quaternion.Euler(0f, lacet, 0f);
                var place = m_Mesures.mainAuRepos;
                place.x *= Cote;
                Locale = PosesVr.Melanger(Locale, new Pose(tete.position + corps * place, corps * Quaternion.Euler(20f, 0f, 0f)),
                    m_DejaVue ? 1f - Mathf.Exp(-5f * dt) : 1f);
                return;
            }

            var decalage = m_Mesures.paume;
            decalage.x *= Cote;
            var paume = new Pose(manette.Position + manette.Rotation * decalage,
                manette.Rotation * Quaternion.Euler(m_Mesures.angleManette - angleArme, 0f, 0f));
            if (m_Perdue > 0f && m_DejaVue)
            {
                m_Depart = Locale;
                m_Fondu = 1f;
            }
            m_Perdue = 0f;
            m_DejaVue = true;
            m_Fondu = Mathf.Max(0f, m_Fondu - dt / k_Rattrapage);
            Locale = m_Fondu > 0f ? PosesVr.Melanger(paume, m_Depart, Mathf.SmoothStep(0f, 1f, m_Fondu)) : paume;
        }

        static bool Debut(bool enfonce, ref bool precedent)
        {
            var debut = enfonce && !precedent;
            precedent = enfonce;
            return debut;
        }
    }
}
