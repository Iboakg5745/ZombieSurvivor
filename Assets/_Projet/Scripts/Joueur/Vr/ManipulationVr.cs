using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Rechargement à la main : culasse tirée ou verrou manœuvré, chargeur ou lame-chargeur posé puis poussé.
    /// Tout se déduit à chaque image de l'état de l'arme et de la place des mains : une correction du serveur,
    /// un suivi perdu ou une main qui lâche ne laissent jamais l'arme dans un état dont on ne sort pas.
    /// </summary>
    public sealed class ManipulationVr
    {
        /// <summary>Part de la course d'un verrou où il se relève, avant de reculer. La même que dans ModeleArme.</summary>
        const float k_Levier = 0.25f;

        /// <summary>De la paume au chargeur qu'elle tient, le long de sa sortie.</summary>
        const float k_Paume = 0.045f;

        /// <summary>Tirer ce peu vers l'arrière relève le verrou tout seul : inutile de tourner parfaitement le poignet.</summary>
        const float k_LevierAutomatique = 0.03f;

        readonly MondePartie m_Monde;
        readonly MesuresVr m_Mesures;
        readonly Vibrations m_Vibrations;
        readonly TenueVr m_Tenue;
        readonly ChargeurTombe m_Tombe;

        // Repères de l'arme tenue, dans le repère de sa racine, culasse fermée.
        Vector3 m_Bouton;
        Vector3 m_Axe;
        Vector3 m_Course;
        Pose m_Logement;
        Vector3 m_Sortie;

        Vector3 m_DecalageCulasse;
        float m_Ouverture;
        bool m_Guide;
        float m_Enfonce;
        Pose m_Munitions;

        EtatArme Etat => m_Monde.Client.Arme(m_Tenue.Emplacement);
        ModeleArme Modele => m_Tenue.Vue.Modele;
        DonneesArme Donnees => m_Tenue.Vue.Donnees;
        bool Verrou => Donnees.mecanisme == Mecanisme.VerrouLameChargeur;

        public ManipulationVr(MondePartie monde, MesuresVr mesures, Vibrations vibrations, TenueVr tenue, Transform racine)
        {
            m_Monde = monde;
            m_Mesures = mesures;
            m_Vibrations = vibrations;
            m_Tenue = tenue;
            m_Tombe = new ChargeurTombe(racine);
        }

        /// <summary>Mesure l'arme que l'on vient de prendre.</summary>
        public void Preparer()
        {
            var modele = Modele;
            var ouverture = modele.Ouverture;
            modele.PlacerCulasse(0f);
            var racine = modele.transform;
            m_Bouton = racine.InverseTransformPoint(modele.priseCulasse.position);
            m_Axe = racine.InverseTransformPoint(modele.culasse.position);
            m_Course = racine.InverseTransformVector(modele.culasse.parent.TransformVector(modele.courseCulasse));
            m_Logement = new Pose(racine.InverseTransformPoint(modele.chargeur.position),
                Quaternion.Inverse(racine.rotation) * modele.chargeur.rotation);
            m_Sortie = modele.sortieChargeur.normalized;
            modele.PlacerCulasse(ouverture);
            m_Guide = false;
        }

        /// <summary>Vrai s'il faut encore un geste avant de pouvoir tirer.</summary>
        public bool PasPrete => !Mecanique.PeutTirer(Etat) || !Etat.ChargeurEnPlace;

        /// <summary>Les munitions sont le prochain geste : leurs poches passent avant les étuis voisins.</summary>
        public bool AttendMunitions => Etat.Reserve > 0 && (Verrou
            ? Etat.CulasseOuverte && Etat.Magasin < Donnees.capacite
            : !Etat.ChargeurEnPlace);

        /// <summary>La culasse est le prochain geste : elle se saisit de plus loin.</summary>
        public bool AttendCulasse => Etat.Chambre != Chambre.Cartouche && (Etat.Magasin > 0 || Etat.CulasseOuverte || Verrou);

        /// <summary>Endroit à toucher pour le prochain geste, ou faux si l'arme est prête.</summary>
        /// <param name="poche">Poche la plus pratique pour la main libre.</param>
        public bool ProchainEndroit(Vector3 poche, out Vector3 point)
        {
            point = default;
            if (!PasPrete)
                return false;
            if (m_Tenue.Main(PriseVr.Munitions) != null)
                point = DansLeMonde(m_Logement.position + m_Sortie * 0.03f);
            else
            {
                // Verrou ouvert sur un magasin entamé : on peut refermer tout de suite, garnir n'est pas obligatoire.
                var geste = Verrou && Etat.Magasin > 0
                    ? Etat.CulasseOuverte ? ActionArme.FermerCulasse : ActionArme.OuvrirCulasse
                    : Mecanique.ProchainGeste(Etat, Donnees);
                switch (geste)
                {
                    case ActionArme.OuvrirCulasse or ActionArme.FermerCulasse:
                        point = Modele.priseCulasse.position;
                        break;
                    case ActionArme.EjecterChargeur:
                        point = Modele.chargeur.position;
                        break;
                    case ActionArme.InsererChargeur or ActionArme.GarnirMagasin:
                        point = poche;
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        public void SaisirCulasse(MainVr main)
        {
            main.Tient = PriseVr.Culasse;
            // La main garde son écart avec le bouton : il ne saute pas quand on le saisit.
            m_DecalageCulasse = Vector3.ClampMagnitude(DansLArme(Modele.priseCulasse.position) - DansLArme(main.Monde.position),
                m_Mesures.rayonCulasse);
            m_Ouverture = Modele.Ouverture;
            m_Vibrations.Vibrer(main.Gauche, 0.35f, 0.04f);
        }

        public void SaisirMunitions(MainVr main)
        {
            main.Tient = PriseVr.Munitions;
            m_Guide = false;
            m_Vibrations.Vibrer(main.Gauche, 0.35f, 0.05f);
        }

        /// <summary>Bouton d'éjection : le chargeur tombe.</summary>
        public void Ejecter(Vector3 vitesse)
        {
            if (Verrou)
                return;
            var chargeur = Modele.chargeur;
            if (Faire(ActionArme.EjecterChargeur, Donnees.sonEjection))
                m_Tombe.Lacher(chargeur, vitesse + m_Tenue.Racine.rotation * m_Sortie * 0.8f);
        }

        /// <summary>Arrêtoir : libère une glissière retenue en arrière.</summary>
        public void Liberer()
        {
            if (!Verrou && Etat.CulasseOuverte && PeutFermer)
                Faire(ActionArme.FermerCulasse, Donnees.sonFermeture);
        }

        /// <summary>Une main lâche la culasse ou les munitions.</summary>
        public void Lacher(MainVr main, Vector3 vitesse)
        {
            var prise = main.Tient;
            main.Tient = PriseVr.Rien;
            if (prise == PriseVr.Munitions)
            {
                if (m_Guide && m_Enfonce < 0.04f)
                    Garnir(main);
                m_Tenue.Vue.RangerMunitions();
                return;
            }

            // Une glissière relâchée revient d'elle-même. Un verrou reste où il est, sauf presque refermé.
            if (Etat.CulasseOuverte && PeutFermer && (!Verrou || m_Ouverture < 0.4f || Agile && Etat.Magasin > 0))
                Faire(ActionArme.FermerCulasse, Donnees.sonFermeture);
        }

        /// <summary>Accorde les pièces de l'arme avec son état, puis avec les mains qui les tiennent.</summary>
        public void Avancer(Vector3 vitesse, float dt)
        {
            m_Tenue.Vue.Suivre(Etat, dt);
            var culasse = m_Tenue.Main(PriseVr.Culasse);
            if (culasse != null)
                Manoeuvrer(culasse, vitesse);
            var munitions = m_Tenue.Main(PriseVr.Munitions);
            if (munitions != null)
                Porter(munitions, dt);
        }

        /// <summary>Le chargeur éjecté continue de tomber, même si l'on range l'arme.</summary>
        public void Tomber(float dt) => m_Tombe.Avancer(dt);

        /// <summary>Place dessinée d'une main qui travaille sur l'arme.</summary>
        public Pose PoseDe(MainVr main)
        {
            var arme = m_Tenue.Racine;
            switch (main.Tient)
            {
                case PriseVr.Poignee:
                    return new Pose(Modele.prise.position, Modele.prise.rotation);
                case PriseVr.Avant:
                {
                    var avant = new Pose(Modele.priseAvant.position, Modele.priseAvant.rotation);
                    if (main.Gauche)
                        return avant;
                    // Le repère est fait pour la main gauche : la droite prend sa place en miroir.
                    var locale = PosesVr.Vers(arme, avant);
                    locale.position.x = -locale.position.x;
                    locale.rotation = new Quaternion(locale.rotation.x, -locale.rotation.y, -locale.rotation.z, locale.rotation.w);
                    return PosesVr.Depuis(arme, locale);
                }
                case PriseVr.Culasse:
                    return new Pose(Modele.priseCulasse.position, arme.rotation * (Verrou
                        ? Quaternion.Euler(0f, -15f, main.Cote * 40f)
                        : Quaternion.Euler(0f, -main.Cote * 35f, main.Cote * 80f)));
                case PriseVr.Munitions when m_Guide:
                    return PosesVr.Depuis(arme, Paume(main, Mathf.Clamp(m_Enfonce, 0f, m_Mesures.guidageLong)));
                default:
                    return main.Monde;
            }
        }

        void Manoeuvrer(MainVr main, Vector3 vitesse)
        {
            var cible = DansLArme(main.Monde.position) + m_DecalageCulasse;
            var recul = Vector3.Dot(cible - m_Bouton, m_Course) / m_Course.sqrMagnitude;
            var avant = m_Ouverture;
            m_Ouverture = Verrou ? OuvertureVerrou(cible, recul) : Mathf.Clamp01(recul);
            m_Tenue.Vue.TenirCulasse(m_Ouverture);
            if (Verrou && avant < k_Levier != m_Ouverture < k_Levier)
                m_Vibrations.Vibrer(main.Gauche, 0.2f, 0.02f); // le levier arrive en butée

            var etat = Etat;
            if (!etat.CulasseOuverte && m_Ouverture > 0.88f)
            {
                var douille = etat.Chambre == Chambre.Douille;
                if (Faire(ActionArme.OuvrirCulasse, Donnees.sonOuverture) && douille)
                    m_Monde.Effets.Douille(Modele, vitesse);
            }
            else if (etat.CulasseOuverte && PeutFermer && m_Ouverture < (Verrou ? k_Levier * 0.6f : 0.2f))
                Faire(ActionArme.FermerCulasse, Donnees.sonFermeture);
        }

        /// <summary>Le levier tourne d'abord autour de l'axe du verrou, puis tout recule.</summary>
        float OuvertureVerrou(Vector3 cible, float recul)
        {
            var releve = m_Ouverture >= k_Levier - 0.001f;
            if (releve && recul > 0.02f)
                return k_Levier + (1f - k_Levier) * Mathf.Clamp01(recul);

            var depart = m_Bouton - m_Axe;
            var main = cible - m_Axe;
            var angle = Vector2.SignedAngle(new Vector2(depart.x, depart.y), new Vector2(main.x, main.y));
            var levier = Mathf.Clamp01(angle / Modele.relevageLevier);
            if (!Etat.CulasseOuverte)
                levier = Mathf.Max(levier, Mathf.Clamp01(recul * m_Course.magnitude / k_LevierAutomatique));
            return k_Levier * (levier > 0.85f ? 1f : levier);
        }

        void Porter(MainVr main, float dt)
        {
            // Où serait l'arme si le chargeur, tenu ainsi, était en place : d'où sa position libre dans la main.
            var paume = Paume(main, 0f);
            var rotation = main.Monde.rotation * Quaternion.Inverse(paume.rotation);
            var libre = new Pose(main.Monde.position + rotation * (m_Logement.position - paume.position), rotation * m_Logement.rotation);

            var ecart = DansLArme(libre.position) - m_Logement.position;
            m_Enfonce = Vector3.Dot(ecart, m_Sortie);
            var cote = (ecart - m_Sortie * m_Enfonce).magnitude;
            var marge = m_Guide ? 1.7f : 1f;
            var guide = PeutGarnir && cote < m_Mesures.guidageCote * marge
                && m_Enfonce > -0.05f * marge && m_Enfonce < m_Mesures.guidageLong * marge;
            if (guide && !m_Guide)
                m_Vibrations.Vibrer(main.Gauche, 0.25f, 0.03f);
            m_Guide = guide;

            var place = PosesVr.Depuis(m_Tenue.Racine,
                new Pose(m_Logement.position + m_Sortie * Mathf.Clamp(m_Enfonce, 0f, m_Mesures.guidageLong), m_Logement.rotation));
            m_Munitions = PosesVr.Melanger(m_Munitions, guide ? place : libre, guide ? 1f - Mathf.Exp(-40f * dt) : 1f);
            if (guide && m_Enfonce <= m_Mesures.enclenchement)
            {
                Garnir(main);
                main.Tient = PriseVr.Rien;
                m_Tenue.Vue.RangerMunitions();
            }
            else
                m_Tenue.Vue.MontrerMunitions(m_Munitions.position, m_Munitions.rotation);
        }

        void Garnir(MainVr main)
        {
            m_Guide = false;
            if (!Faire(Verrou ? ActionArme.GarnirMagasin : ActionArme.InsererChargeur, Donnees.sonInsertion))
                return;
            m_Vibrations.Vibrer(main.Gauche, 0.7f, 0.06f);
            if (!Agile)
                return;
            if (!Etat.CulasseOuverte && Etat.Chambre != Chambre.Cartouche)
                Faire(ActionArme.OuvrirCulasse, Donnees.sonOuverture);
            if (Etat.CulasseOuverte && PeutFermer)
                Faire(ActionArme.FermerCulasse, Donnees.sonFermeture);
        }

        /// <summary>Atout « Doigts agiles » : la culasse se manœuvre seule.</summary>
        bool Agile => m_Monde.Client.Moi.A(Atout.DoigtsAgiles);

        /// <summary>Un chargeur vide en place retient la glissière en arrière.</summary>
        bool PeutFermer => Verrou || !Etat.ChargeurEnPlace || Etat.Magasin > 0;

        bool PeutGarnir => AttendMunitions && (!Verrou || Modele.Ouverture > 0.75f);

        /// <summary>Paume qui tient le chargeur par-dessous, ou la lame-chargeur par-dessus, dans le repère de l'arme.</summary>
        Pose Paume(MainVr main, float sortie) => new(m_Logement.position + m_Sortie * (sortie + k_Paume),
            Quaternion.Euler(0f, 0f, Verrou ? main.Cote * 65f : -main.Cote * 90f));

        bool Faire(ActionArme action, AudioClip son)
        {
            if (!m_Monde.Client.Faire(m_Tenue.Emplacement, action))
                return false;
            m_Monde.Sons.Jouer(son, Modele.transform.position, 0.8f, 12f);
            if (m_Tenue.Porteuse is { } porteuse)
                m_Vibrations.Vibrer(porteuse.Gauche, 0.4f, 0.04f);
            if (m_Tenue.Main(PriseVr.Culasse) is { } culasse)
                m_Vibrations.Vibrer(culasse.Gauche, 0.6f, 0.05f);
            return true;
        }

        Vector3 DansLArme(Vector3 monde) => Quaternion.Inverse(m_Tenue.Racine.rotation) * (monde - m_Tenue.Racine.position);

        Vector3 DansLeMonde(Vector3 local) => m_Tenue.Racine.position + m_Tenue.Racine.rotation * local;
    }
}
