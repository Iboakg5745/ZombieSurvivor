using UnityEngine;
using ZombieSurvivor.Armes;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// L'arme à feu tenue, à une ou deux mains. Elle s'aligne sur les mains, avec un lissage léger. Le recul la bouge
    /// dans les mains, jamais la vue.
    /// </summary>
    public sealed class TenueVr
    {
        const float k_DureeTransition = 0.12f;

        /// <summary>Une prise avant plus proche que cela ne donne pas de direction : pistolet tenu à deux mains.</summary>
        const float k_EcartUtile = 0.12f;

        readonly MesuresVr m_Mesures;
        readonly MainVr[] m_Mains;

        // Repères de l'arme, dans le repère de sa racine.
        Pose m_Prise;
        Vector3 m_Avant;
        Pose m_AvantDansArme;

        // Pose affichée, dans le repère de suivi : tourner ou marcher au joystick ne la fait pas traîner.
        Pose m_Locale;
        Pose m_Depart;
        float m_Transition;
        float m_Coup;
        float m_VitesseCoup;
        float m_Cote;

        public ArmeVue Vue { get; private set; }

        /// <summary>Emplacement de l'arme tenue, ou -1.</summary>
        public int Emplacement { get; private set; } = -1;
        public bool Existe => Vue != null;

        /// <summary>Main sur la poignée, main sur l'avant, ou null.</summary>
        public MainVr Poignee => Main(PriseVr.Poignee);
        public MainVr Avant => Main(PriseVr.Avant);

        /// <summary>Main qui porte l'arme : celle de la poignée, sinon celle de l'avant.</summary>
        public MainVr Porteuse => Poignee ?? Avant;
        public bool DeuxMains => Poignee != null && Avant != null;

        /// <summary>Longue arme : la main avant donne la direction, et peut la porter seule.</summary>
        public bool Longue => m_Avant.z - m_Prise.position.z > k_EcartUtile;

        /// <summary>Racine de l'arme dans le monde.</summary>
        public Pose Racine { get; private set; } = Pose.identity;

        public TenueVr(MesuresVr mesures, MainVr[] mains)
        {
            m_Mesures = mesures;
            m_Mains = mains;
        }

        /// <summary>Met une arme dans une main. Elle part de l'endroit où elle est dessinée.</summary>
        public void Prendre(int emplacement, ArmeVue vue, MainVr main, Transform origine)
        {
            Ranger();
            Emplacement = emplacement;
            Vue = vue;
            var racine = new Pose(vue.Modele.transform.position, vue.Modele.transform.rotation);
            m_Prise = PosesVr.Vers(racine, new Pose(vue.Modele.prise.position, vue.Modele.prise.rotation));
            m_Avant = PosesVr.Vers(racine, new Pose(vue.Modele.priseAvant.position, Quaternion.identity)).position;
            m_Coup = m_VitesseCoup = 0f;
            main.Tient = PriseVr.Poignee;
            m_Locale = PosesVr.Vers(Repere(origine), racine);
            Racine = racine;
            Transiter();
        }

        /// <summary>Lâche tout. L'arme retourne à son étui.</summary>
        public void Ranger()
        {
            foreach (var main in m_Mains)
            {
                if (main.Tient is PriseVr.Poignee or PriseVr.Avant or PriseVr.Culasse or PriseVr.Munitions)
                    main.Tient = PriseVr.Rien;
            }
            Vue?.RangerMunitions();
            Vue = null;
            Emplacement = -1;
        }

        /// <summary>Pose une main libre sur la poignée ou sur l'avant.</summary>
        public void Saisir(MainVr main, PriseVr prise)
        {
            main.Tient = prise;
            Transiter();
        }

        /// <summary>Une main lâche la poignée ou l'avant. Faux si plus personne ne porte l'arme : il faut la ranger.</summary>
        public bool Lacher(MainVr main)
        {
            var poignee = main.Tient == PriseVr.Poignee;
            main.Tient = PriseVr.Rien;
            var autre = Porteuse;
            if (autre == null)
                return false;
            if (poignee && !Longue)
                autre.Tient = PriseVr.Poignee; // un pistolet passe d'une main à l'autre
            else if (poignee)
                m_AvantDansArme = PosesVr.Vers(autre.Monde, Racine); // l'arme reste comme elle était dans cette main
            Transiter();
            return true;
        }

        /// <summary>Recul d'un tir, en degrés : vertical, horizontal.</summary>
        public void Reculer(Vector2 recul)
        {
            var force = DeuxMains ? m_Mesures.reculDeuxMains : 1f;
            m_VitesseCoup += recul.x * 38f * force;
            m_Cote = Random.Range(-recul.y, recul.y) * force;
        }

        /// <summary>Place l'arme d'après les mains.</summary>
        /// <param name="dt">Temps du jeu, pour le recul.</param>
        /// <param name="reel">Temps réel, pour le lissage : l'arme suit aussi pendant une pause.</param>
        public void Avancer(Transform origine, float dt, float reel)
        {
            var poignee = Poignee;
            var avant = Avant;
            var repere = Repere(origine);
            Pose voulue;
            if (poignee == null)
                voulue = PosesVr.Vers(repere, PosesVr.Depuis(avant.Monde, m_AvantDansArme));
            else
            {
                var rotation = poignee.Monde.rotation * Quaternion.Inverse(m_Prise.rotation);
                if (avant != null && Longue)
                {
                    var vers = avant.Monde.position - poignee.Monde.position;
                    if (vers.sqrMagnitude > 0.01f)
                        rotation = Quaternion.FromToRotation(rotation * (m_Avant - m_Prise.position), vers) * rotation;
                }
                voulue = PosesVr.Vers(repere, new Pose(poignee.Monde.position, rotation));
                voulue.rotation = Lisser(m_Locale.rotation, voulue.rotation, reel);
                voulue.position -= voulue.rotation * m_Prise.position;
            }

            m_Transition = Mathf.Max(0f, m_Transition - reel / k_DureeTransition);
            if (m_Transition > 0f)
                voulue = PosesVr.Melanger(voulue, m_Depart, Mathf.SmoothStep(0f, 1f, m_Transition));
            m_Locale = voulue;

            // Ressort amorti : le recul est sec, le retour souple.
            var pas = Mathf.Min(dt, 0.03f);
            m_VitesseCoup += (-m_Coup * 300f - m_VitesseCoup * 26f) * pas;
            m_Coup += m_VitesseCoup * pas;

            var racine = PosesVr.Depuis(repere, voulue);
            var pivot = racine.position + racine.rotation * m_Prise.position;
            racine.rotation *= Quaternion.Euler(-m_Coup, m_Cote * Mathf.Clamp01(m_Coup), 0f);
            racine.position = pivot - racine.rotation * (m_Prise.position + Vector3.forward * (m_Coup * 0.004f));
            Racine = racine;
            Vue.Placer(racine.position, racine.rotation);
        }

        /// <summary>Un tremblement est amorti, un vrai mouvement suivi presque tout de suite.</summary>
        Quaternion Lisser(Quaternion de, Quaternion vers, float dt)
        {
            var rapidites = DeuxMains ? m_Mesures.suiviDeuxMains : m_Mesures.suiviUneMain;
            var rapidite = Mathf.Lerp(rapidites.x, rapidites.y, Quaternion.Angle(de, vers) / 6f);
            return Quaternion.Slerp(de, vers, 1f - Mathf.Exp(-rapidite * dt));
        }

        void Transiter()
        {
            m_Depart = m_Locale;
            m_Transition = 1f;
        }

        public MainVr Main(PriseVr prise) => m_Mains[0].Tient == prise ? m_Mains[0] : m_Mains[1].Tient == prise ? m_Mains[1] : null;

        static Pose Repere(Transform origine) => new(origine.position, origine.rotation);
    }
}
