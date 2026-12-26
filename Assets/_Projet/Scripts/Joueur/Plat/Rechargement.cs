using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Rechargement et verrou sur écran plat. Enchaîne les mêmes gestes qu'un joueur en VR, un par un : chacun agit
    /// au moment où la main dessinée le fait. Interrompu, il reprend plus tard là où l'arme en était.
    /// </summary>
    public sealed class Rechargement
    {
        const float k_DureeRetour = 0.16f;
        const float k_Sortie = 0.13f;

        readonly MondePartie m_Monde;
        ArmeVue m_Vue;
        int m_Emplacement;
        ActionArme? m_Action;
        float m_Part;
        bool m_Fait;
        bool m_CulasseSeule;
        float m_OuvertureDepart;

        /// <summary>Main qui travaille, dans le repère de l'arme : la main avance d'où elle est, sans sauter.</summary>
        Pose m_Main;
        Pose m_Depart;
        float m_Retour;
        bool m_MainGauche;
        bool m_Munitions;

        public bool EnCours => m_Action != null;

        /// <summary>Part du rechargement dans la position de l'arme, de 0 à 1.</summary>
        public float Poids { get; private set; }

        public Rechargement(MondePartie monde) => m_Monde = monde;

        /// <summary>Commence, ou reprend, un rechargement. Faux si l'arme est prête et pleine, ou sans munitions.</summary>
        /// <param name="culasseSeule">Vrai : seulement ouvrir et refermer le verrou, après un tir.</param>
        public bool Commencer(int emplacement, ArmeVue vue, bool culasseSeule)
        {
            if (EnCours)
            {
                m_CulasseSeule &= culasseSeule; // recharger pendant le verrou : la lame-chargeur suit l'ouverture
                return true;
            }
            m_Vue = vue;
            m_Emplacement = emplacement;
            m_CulasseSeule = culasseSeule;
            // Pistolet : la main gauche fait tout. Verrou : la main droite lâche la poignée.
            m_MainGauche = vue.Donnees.mecanisme == Mecanisme.ChargeurAmovible;
            m_Main = m_Depart = VersArme(PoseDe(Repos));
            return Continuer();
        }

        /// <summary>
        /// Referme le verrou dès que possible au lieu de finir de remplir : le joueur veut tirer. Un pistolet, lui,
        /// finit son rechargement, déjà court.
        /// </summary>
        public void Abreger() => m_CulasseSeule |= m_Vue.Donnees.mecanisme == Mecanisme.VerrouLameChargeur;

        public void Interrompre()
        {
            if (!EnCours)
                return;
            m_Action = null;
            m_Retour = 1f;
            m_Vue.RangerMunitions();
        }

        /// <summary>Avance les gestes. À appeler même sans rechargement : la main finit de revenir.</summary>
        public void Avancer(float dt, Vector3 vitesse)
        {
            Poids = Mathf.MoveTowards(Poids, EnCours && !m_CulasseSeule ? 1f : 0f, dt / 0.22f);
            m_Retour = Mathf.Max(0f, m_Retour - dt / k_DureeRetour);
            if (m_Action is not { } action)
                return;

            var arme = m_Vue.Donnees;
            var verrou = arme.mecanisme == Mecanisme.VerrouLameChargeur && action is ActionArme.OuvrirCulasse or ActionArme.FermerCulasse;
            m_Part += dt / (verrou ? arme.dureeVerrou * 0.5f : arme.dureeGeste);
            if (!m_Fait && m_Part >= Moment(action))
            {
                m_Fait = true;
                var douille = m_Monde.Client.Arme(m_Emplacement).Chambre == Chambre.Douille;
                if (!m_Monde.Client.Faire(m_Emplacement, action))
                {
                    Interrompre();
                    return;
                }
                if (douille && action == ActionArme.OuvrirCulasse)
                    m_Monde.Effets.Douille(m_Vue.Modele, vitesse);
                m_Monde.Sons.Jouer(Son(arme, action), m_Vue.Modele.transform.position, 0.8f, 12f);
            }
            if (m_Part >= 1f && !Continuer())
                Interrompre();
        }

        /// <summary>Remplace la place de la main qui travaille, et montre ce qu'elle tient.</summary>
        /// <param name="ceintureGauche">Où prendre les munitions, dans le monde.</param>
        public void PlacerMains(ref Pose gauche, ref Pose droite, Pose ceintureGauche, Pose ceintureDroite)
        {
            m_Munitions = false;
            ref var main = ref m_MainGauche ? ref gauche : ref droite;
            if (m_Action is { } action)
            {
                m_Main = VersArme(Trajet(action, VersMonde(m_Depart), m_MainGauche ? ceintureGauche : ceintureDroite, main));
                main = VersMonde(m_Main);
            }
            else if (m_Retour > 0f)
                main = Melanger(main, VersMonde(m_Main), Mathf.SmoothStep(0f, 1f, m_Retour));
        }

        /// <summary>Ce que chaque main tient, d'après le dernier <see cref="PlacerMains"/>, pour les autres joueurs.</summary>
        /// <param name="arme">L'arme, tenue par la main droite sauf quand celle-ci va chercher une lame-chargeur.</param>
        public (ObjetTenu Gauche, ObjetTenu Droite) Tenir(ObjetTenu arme) =>
            !m_Munitions ? (ObjetTenu.AvantMain, arme)
            : m_MainGauche ? (ObjetTenu.Munitions, arme)
            : (arme, ObjetTenu.Munitions);

        bool Continuer()
        {
            var etat = m_Monde.Client.Arme(m_Emplacement);
            var prochaine = m_CulasseSeule && m_Vue.Donnees.mecanisme == Mecanisme.VerrouLameChargeur
                ? etat.CulasseOuverte ? ActionArme.FermerCulasse : etat.Chambre != Chambre.Cartouche ? ActionArme.OuvrirCulasse : null
                : Mecanique.ProchainGeste(etat, m_Vue.Donnees);
            // Sans cartouche à faire monter, manœuvrer encore le verrou ne sert à rien.
            if (prochaine == null || m_CulasseSeule && prochaine == m_Action)
                return false;
            m_Action = prochaine;
            m_Part = 0f;
            m_Fait = false;
            m_Depart = m_Main;
            m_OuvertureDepart = m_Vue.Modele.Ouverture;
            return true;
        }

        /// <summary>Part du geste où il agit vraiment.</summary>
        static float Moment(ActionArme action) => action switch
        {
            ActionArme.EjecterChargeur => 0.36f,
            ActionArme.InsererChargeur => 0.74f,
            ActionArme.GarnirMagasin => 0.82f,
            _ => 0.8f
        };

        Pose Trajet(ActionArme action, Pose depart, Pose ceinture, Pose repos)
        {
            var modele = m_Vue.Modele;
            switch (action)
            {
                case ActionArme.EjecterChargeur:
                {
                    var tenue = PriseChargeur(0f);
                    if (m_Part < 0.36f)
                        return Melanger(depart, tenue, Doux(0f, 0.34f));
                    var main = m_Part < 0.6f ? PriseChargeur(k_Sortie * Doux(0.36f, 0.6f)) : Melanger(PriseChargeur(k_Sortie), ceinture, Doux(0.6f, 1f));
                    MontrerMunitions(main, tenue);
                    return main;
                }
                case ActionArme.InsererChargeur:
                {
                    if (m_Part >= 0.74f)
                    {
                        m_Vue.RangerMunitions();
                        return Melanger(PriseChargeur(0f), repos, Doux(0.78f, 1f));
                    }
                    var main = m_Part < 0.5f
                        ? Melanger(depart, PriseChargeur(k_Sortie), Doux(0f, 0.5f))
                        : PriseChargeur(k_Sortie * (1f - Doux(0.5f, 0.74f)));
                    MontrerMunitions(main, PriseChargeur(0f));
                    return main;
                }
                case ActionArme.GarnirMagasin:
                {
                    if (m_Part < 0.3f)
                        return Melanger(depart, ceinture, Doux(0f, 0.3f));
                    var enfonce = m_Part < 0.6f ? 0.05f : 0.05f * (1f - Doux(0.6f, 0.82f));
                    var main = Melanger(ceinture, PriseChargeur(-enfonce), Doux(0.3f, 0.58f));
                    if (m_Part < 0.86f)
                        MontrerMunitions(main, PriseChargeur(0f));
                    else
                        m_Vue.RangerMunitions();
                    return main;
                }
                case ActionArme.OuvrirCulasse:
                    m_Vue.TenirCulasse(Mathf.Max(m_OuvertureDepart, Doux(0.32f, 0.8f)));
                    return Melanger(depart, PriseCulasse(), Doux(0f, 0.32f));
                default:
                    m_Vue.TenirCulasse(m_OuvertureDepart * (1f - Doux(0.3f, 0.8f)));
                    return m_Part < 0.8f
                        ? Melanger(depart, PriseCulasse(), Doux(0f, 0.3f))
                        : Melanger(PriseCulasse(), repos, Doux(0.8f, 1f));
            }

            float Doux(float de, float a) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(de, a, m_Part));

            // Main qui tient le chargeur par-dessous, ou la lame-chargeur par-dessus, décalée le long de sa sortie.
            Pose PriseChargeur(float sortie)
            {
                var rotation = modele.transform.rotation;
                var direction = rotation * modele.sortieChargeur.normalized;
                return new Pose(modele.chargeur.position + direction * (sortie + 0.045f),
                    rotation * Quaternion.Euler(0f, 0f, m_MainGauche ? 90f : 65f));
            }

            Pose PriseCulasse() => new(modele.priseCulasse.position,
                modele.transform.rotation * (m_MainGauche ? Quaternion.Euler(0f, 35f, -80f) : Quaternion.Euler(0f, -15f, 40f)));
        }

        /// <summary>Le chargeur reste dans la main comme il y était en place dans l'arme.</summary>
        void MontrerMunitions(Pose main, Pose enPlace)
        {
            m_Munitions = true;
            var chargeur = m_Vue.Modele.chargeur;
            var tourne = main.rotation * Quaternion.Inverse(enPlace.rotation);
            m_Vue.MontrerMunitions(main.position + tourne * (chargeur.position - enPlace.position), tourne * chargeur.rotation);
        }

        Transform Repos => m_MainGauche ? m_Vue.Modele.priseAvant : m_Vue.Modele.prise;

        static Pose PoseDe(Transform repere) => new(repere.position, repere.rotation);

        Pose VersArme(Pose monde)
        {
            var arme = m_Vue.Modele.transform;
            return new Pose(arme.InverseTransformPoint(monde.position), Quaternion.Inverse(arme.rotation) * monde.rotation);
        }

        Pose VersMonde(Pose locale)
        {
            var arme = m_Vue.Modele.transform;
            return new Pose(arme.TransformPoint(locale.position), arme.rotation * locale.rotation);
        }

        static Pose Melanger(Pose a, Pose b, float part) =>
            new(Vector3.LerpUnclamped(a.position, b.position, part), Quaternion.SlerpUnclamped(a.rotation, b.rotation, part));

        static AudioClip Son(DonneesArme arme, ActionArme action) => action switch
        {
            ActionArme.EjecterChargeur => arme.sonEjection,
            ActionArme.OuvrirCulasse => arme.sonOuverture,
            ActionArme.FermerCulasse => arme.sonFermeture,
            _ => arme.sonInsertion
        };
    }
}
