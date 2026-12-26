using System;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Zombie visible : marche et course humaines déformées selon la variante, puis attaque, tressaillement, sortie de
    /// terre et mort ajoutés par-dessus. Tout est calculé dans <see cref="Animer"/>, sans Animator ni allocation.
    /// </summary>
    public sealed class CorpsZombie : CorpsEnnemi
    {
        const float k_DureeApparition = 1.2f;
        const float k_VitesseChute = 1.75f;
        const float k_ReposAuSol = 2.5f;
        const float k_DureeEnfoncement = 1.4f;
        const float k_OmbreJusque = 38f;

        const int Bassin = (int)OsHumain.Bassin, Colonne = (int)OsHumain.Colonne, Poitrine = (int)OsHumain.Poitrine,
            Cou = (int)OsHumain.Cou, Tete = (int)OsHumain.Tete, EpauleG = (int)OsHumain.EpauleGauche,
            BrasG = (int)OsHumain.BrasGauche, EpauleD = (int)OsHumain.EpauleDroite, BrasD = (int)OsHumain.BrasDroit,
            CuisseG = (int)OsHumain.CuisseGauche, CuisseD = (int)OsHumain.CuisseDroite;

        enum Etat
        {
            Libre,
            Vivant,
            Mort
        }

        [SerializeField] DonneesEnnemi m_Donnees;
        [SerializeField] BanqueAnimations m_Animations;
        [Tooltip("Objet qui porte les os : décalé, tourné et mis à l'échelle sans toucher à la position donnée par le jeu.")]
        [SerializeField] Transform m_Corps;
        [SerializeField] SkinnedMeshRenderer m_Rendu;
        [SerializeField] Transform[] m_Os = Array.Empty<Transform>();
        [SerializeField] VarianteZombie[] m_Variantes = Array.Empty<VarianteZombie>();

        SqueletteHumain m_Squelette;
        IkDeuxOs m_IkGauche;
        IkDeuxOs m_IkDroit;
        float[] m_Rayons;
        readonly PoseHumaine m_Pose = new();
        readonly PoseHumaine m_Pas = new();
        readonly PoseHumaine m_Autre = new();
        readonly PoseHumaine m_Depart = new();

        Etat m_Etat;
        VarianteZombie m_Variante;
        float m_Graine;
        float m_Temps;
        float m_Phase;
        float m_Retard;
        float m_Vitesse;
        float m_Avance;
        float m_Course;
        int m_Coups;
        bool m_Frappe;
        float m_TempsCoup;
        Ressort m_Buste;
        Ressort m_Crane;
        Ressort m_Membres; // x : bras gauche, y : bras droit, z : genoux

        Mouvement m_Chute;
        float m_TempsMort;
        float m_Pivot;
        float m_Elan;
        float m_Profondeur;
        int m_ImageMort;

        public override bool Libre => m_Etat == Etat.Libre;

        /// <summary>Nombre d'apparences différentes.</summary>
        public int NombreVariantes => m_Variantes.Length;

        void Awake() => Initialiser();

        void Initialiser()
        {
            if (m_Squelette != null)
                return;
            m_Squelette = new SqueletteHumain(m_Os);
            var r = m_Squelette.repos;
            var versPli = new Vector3(0f, -0.2f, -1f);
            m_IkGauche = new IkDeuxOs(r[BrasG], r[BrasG + 1], r[BrasG + 2], versPli);
            m_IkDroit = new IkDeuxOs(r[BrasD], r[BrasD + 1], r[BrasD + 2], versPli);
            m_Rayons = new float[m_Volumes.Length];
            for (var i = 0; i < m_Rayons.Length; i++)
                m_Rayons[i] = m_Volumes[i].rayon;
            m_Rendu.enabled = false;
            enabled = false;
        }

        public override void Preparer(byte variante)
        {
            Initialiser();
            m_Variante = m_Variantes[variante % m_Variantes.Length];
            m_Etat = Etat.Vivant;
            m_Graine = variante * 7.31f;
            m_Temps = m_Vitesse = m_Avance = m_Course = m_TempsMort = m_Pivot = m_Elan = m_Profondeur = 0f;
            m_Phase = Mathf.Repeat(variante * 0.377f, 1f);
            m_Retard = 1f; // première pose immédiate
            m_Coups = variante;
            m_Frappe = false;
            m_Buste = m_Crane = m_Membres = default;

            m_Corps.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            m_Corps.localScale = Vector3.one * m_Variante.taille;
            for (var i = 0; i < m_Volumes.Length; i++)
                m_Volumes[i].rayon = m_Rayons[i] * m_Variante.taille;

            m_Rendu.sharedMesh = m_Variante.maillage;
            m_Rendu.SetShaderUserValue(m_Variante.aspect);
            m_Rendu.enabled = false; // montré par le premier Animer, à la bonne place et dans la bonne allure
            enabled = false;
            Poser(AllureEnnemi.Immobile, 0f, 0f, 0f);
        }

        public override void Animer(AllureEnnemi allure, float tempsAllure, float vitesse, float distance, float dt)
        {
            if (m_Etat == Etat.Libre)
                return;
            if (m_Etat == Etat.Mort)
            {
                m_ImageMort = Time.frameCount;
                AvancerMort(dt);
                return;
            }

            // Loin ou hors champ, la pose est refaite moins souvent. La position, elle, suit le jeu à chaque image.
            m_Retard += dt;
            if (m_Retard < Intervalle(distance))
                return;
            dt = Mathf.Min(m_Retard, 0.25f);
            m_Retard = 0f;

            var ombre = distance < k_OmbreJusque ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (m_Rendu.shadowCastingMode != ombre)
                m_Rendu.shadowCastingMode = ombre;
            Poser(allure, Mathf.Max(0f, tempsAllure), Mathf.Clamp(vitesse, 0f, 12f), dt);
            m_Rendu.enabled = true;
        }

        float Intervalle(float distance)
        {
            var intervalle = distance < 18f ? 0f : distance < 32f ? 1f / 46f : 1f / 24f;
            return m_Rendu.isVisible ? intervalle : Mathf.Max(intervalle, 1f / 20f);
        }

        // ----- Pose d'un zombie vivant

        void Poser(AllureEnnemi allure, float temps, float vitesse, float dt)
        {
            m_Temps += dt;
            m_Vitesse = Mathf.Lerp(m_Vitesse, vitesse, 1f - Mathf.Exp(-12f * dt));
            m_Course = Mathf.MoveTowards(m_Course, allure == AllureEnnemi.Course ? 1f : 0f, dt * 4f);
            m_Buste.Avancer(dt);
            m_Crane.Avancer(dt);
            m_Membres.Avancer(dt);

            Marcher(dt);
            var attaque = Attaque(allure, temps);
            var sortie = allure == AllureEnnemi.Apparition ? Mathf.Clamp01(temps / k_DureeApparition) : 1f;
            Courber(attaque, sortie);

            m_Squelette.Propager(m_Pose, Bassin, EpauleG);
            m_Squelette.Propager(m_Pose, EpauleD, EpauleD);
            Bras(true, temps, attaque, sortie);
            Bras(false, temps, attaque, sortie);

            m_Squelette.Propager(m_Pose, CuisseG);
            PoserAuSol();
            m_Profondeur = Profondeur(sortie);
            m_Corps.localPosition = new Vector3(0f, m_Profondeur, 0f);
            m_Squelette.Ecrire(m_Pose);
        }

        /// <summary>Jambes et bassin : mélange d'attente, de marche et de course, au rythme de la distance parcourue.</summary>
        void Marcher(float dt)
        {
            var marche = m_Animations[m_Variante.marche];
            var course = m_Animations[Mouvement.Course];
            var vitesseClip = Mathf.Lerp(marche.vitesse.magnitude, course.vitesse.magnitude, m_Course) * m_Variante.taille;
            var foulee = Mathf.Lerp(marche.vitesse.magnitude * marche.duree, course.vitesse.magnitude * course.duree, m_Course) * m_Variante.taille;

            // Une part de la vitesse vient de la longueur du pas, le reste de la cadence.
            m_Avance = Mathf.Clamp(Mathf.Sqrt(m_Vitesse / vitesseClip), 0f, 1.12f);
            if (m_Avance > 0.02f)
                m_Phase = Mathf.Repeat(m_Phase + m_Vitesse * dt / (foulee * m_Avance), 1f);

            m_Pas.Vider();
            if (m_Course < 1f)
                m_Animations.Ajouter(m_Variante.marche, m_Phase, 1f - m_Course, m_Pas);
            if (m_Course > 0f)
                m_Animations.Ajouter(Mouvement.Course, m_Phase, m_Course, m_Pas);
            m_Pas.Normaliser();

            m_Animations.Lire(Mouvement.Attente, (m_Temps + m_Graine) / m_Animations[Mouvement.Attente].duree, m_Pose);
            m_Pose.Vers(m_Pas, m_Avance);

            var raideur = m_Variante.boiterie * (1f - 0.6f * m_Course) * Mathf.Min(m_Avance, 1f);
            if (raideur > 0.01f)
            {
                var cuisse = m_Variante.jambeGaucheFaible ? CuisseG : CuisseD;
                var cote = m_Variante.jambeGaucheFaible ? -1f : 1f;
                m_Pose.rotations[cuisse] = PoseHumaine.Melanger(m_Pose.rotations[cuisse], Quaternion.Euler(6f, cote * 24f, cote * 4f), raideur * 0.45f);
                m_Pose.rotations[cuisse + 1] = PoseHumaine.Melanger(m_Pose.rotations[cuisse + 1], Quaternion.Euler(9f, 0f, 0f), raideur * 0.8f);
                // Le bassin plonge quand le poids passe sur la mauvaise jambe.
                var appui = Mathf.Sin((m_Phase + (m_Variante.jambeGaucheFaible ? 0.5f : 0f)) * 2f * Mathf.PI);
                m_Pose.rotations[Bassin] = Quaternion.Euler(0f, 0f, cote * -5f * raideur * (0.4f + appui)) * m_Pose.rotations[Bassin];
            }
        }

        /// <summary>Dos voûté, balancement, tête penchée, coup de reins de l'attaque et secousses.</summary>
        void Courber(float attaque, float sortie)
        {
            var va = m_Variante;
            var lent = Onde(0.31f, 0f);
            var balance = Mathf.Sin(m_Phase * 2f * Mathf.PI) * va.roulis * Mathf.Min(m_Avance, 1f) + lent * 4f;
            var penche = va.voute * (1f - 0.35f * m_Course) + 6f * m_Avance + 10f * m_Course + Onde(0.23f, 5f) * 4f;
            var elan = Elan(attaque);
            penche += elan * 30f;
            penche += (1f - Doux(0.35f, 1f, sortie)) * 38f;
            var vrille = m_Frappe ? Vrille(attaque) : 0f;

            var buste = m_Buste.valeur;
            m_Pose.rotations[Bassin] = Quaternion.Euler(penche * 0.18f + buste.x * 0.25f, 0f, 0f) * m_Pose.rotations[Bassin];
            m_Pose.rotations[Colonne] = Quaternion.Euler(penche * 0.42f + buste.x * 0.5f, vrille * 0.45f + buste.y * 0.5f, balance * 0.5f + buste.z * 0.5f) * m_Pose.rotations[Colonne];
            m_Pose.rotations[Poitrine] = Quaternion.Euler(penche * 0.40f + buste.x * 0.5f, vrille * 0.55f + buste.y * 0.5f, balance * 0.5f + buste.z * 0.5f) * m_Pose.rotations[Poitrine];

            // La tête compense la voûte pour garder la proie en vue, avec des à-coups.
            var acoup = Mathf.Max(0f, Onde(0.9f, 11f) - 0.55f) * 40f;
            var redresse = penche * 0.86f - 4f;
            var crane = m_Crane.valeur;
            m_Pose.rotations[Cou] = Quaternion.Euler(-redresse * 0.5f + crane.x * 0.5f, -vrille * 0.5f + crane.y * 0.5f, va.teteInclinee * 0.5f + crane.z * 0.5f) * m_Pose.rotations[Cou];
            m_Pose.rotations[Tete] = Quaternion.Euler(-redresse * 0.5f + crane.x * 0.5f + acoup * 0.3f, -vrille * 0.4f + crane.y * 0.5f + lent * 8f, va.teteInclinee * 0.5f + acoup + crane.z * 0.5f) * m_Pose.rotations[Tete];

            // Jambe touchée ou coup porté : les genoux plient.
            var plie = Mathf.Clamp(m_Membres.valeur.z * 0.014f, 0f, 0.30f) + Mathf.Max(0f, elan) * 0.06f + (1f - Doux(0.6f, 1f, sortie)) * 0.30f;
            if (plie > 0.002f)
                Accroupir(plie);
            m_Pose.bassin.z += elan * 0.13f;
        }

        /// <summary>Descend le bassin en pliant hanches, genoux et chevilles, pieds sur place.</summary>
        void Accroupir(float hauteur)
        {
            var longueur = m_Squelette.repos[CuisseG].y - m_Squelette.repos[CuisseG + 2].y;
            var angle = Mathf.Acos(Mathf.Clamp(1f - hauteur / longueur, 0.2f, 1f)) * Mathf.Rad2Deg;
            var haut = Quaternion.Euler(-angle, 0f, 0f);
            var bas = Quaternion.Euler(2f * angle, 0f, 0f);
            for (var cuisse = CuisseG; cuisse <= CuisseD; cuisse += CuisseD - CuisseG)
            {
                m_Pose.rotations[cuisse] *= haut;
                m_Pose.rotations[cuisse + 1] *= bas;
                m_Pose.rotations[cuisse + 2] *= haut;
            }
            m_Pose.bassin.y -= hauteur;
        }

        /// <summary>Bras de la variante, remplacés par l'attaque ou par la sortie de terre.</summary>
        void Bras(bool gauche, float temps, float attaque, float sortie)
        {
            var cote = gauche ? -1f : 1f;
            var bras = gauche ? BrasG : BrasD;
            var epaule = m_Squelette.positions[bras - 1] + m_Squelette.rotations[bras - 1] * m_Squelette.ecarts[bras];
            var onde = Onde(0.42f, gauche ? 3f : 17f);
            var balance = Mathf.Sin((m_Phase + (gauche ? 0f : 0.5f)) * 2f * Mathf.PI) * Mathf.Min(m_Avance, 1f);

            var tendu = m_Variante.bras == BrasZombie.Tendus || m_Variante.bras == BrasZombie.UnSeulTendu && gauche == m_Variante.jambeGaucheFaible;
            Vector3 main;
            Vector3 coude;
            float poids;
            if (tendu)
            {
                main = new Vector3(cote * (-0.06f + 0.05f * onde), 0.02f + 0.09f * onde + 0.03f * balance, 0.52f + 0.05f * balance);
                coude = new Vector3(cote * 0.7f, -1f, -0.1f);
                poids = 0.94f;
            }
            else if (m_Variante.bras == BrasZombie.Crispes)
            {
                main = new Vector3(cote * (-0.02f + 0.04f * onde), -0.24f + 0.07f * onde, 0.34f + 0.07f * balance);
                coude = new Vector3(cote * 0.9f, -0.7f, -0.5f);
                poids = 0.88f;
            }
            else
            {
                // Les bras pendent devant le corps courbé et suivent le roulis.
                main = new Vector3(cote * (0.03f + 0.03f * onde), -0.53f, 0.12f + 0.09f * balance + 0.03f * onde);
                coude = new Vector3(cote * 0.8f, -0.1f, -1f);
                poids = 0.80f - 0.35f * m_Course;
            }
            var touche = gauche ? m_Membres.valeur.x : m_Membres.valeur.y;
            main += new Vector3(cote * 0.004f, -0.003f, -0.010f) * touche;

            if (sortie < 1f)
            {
                // Les mains sortent d'abord et griffent l'air, puis s'appuient au sol pour hisser le corps.
                var appui = Doux(0.28f, 0.5f, sortie);
                var griffe = Mathf.Sin(temps * 17f + (gauche ? 0f : 2.2f)) * 0.07f;
                var levee = new Vector3(cote * 0.06f, 0.56f + griffe, 0.10f);
                var solY = -m_Corps.localPosition.y / m_Variante.taille + 0.06f - epaule.y;
                var pousse = new Vector3(cote * 0.20f, Mathf.Clamp(solY, -0.58f, 0.5f), 0.20f);
                var sorti = Doux(0.72f, 1f, sortie);
                main = Vector3.Lerp(Vector3.Lerp(levee, pousse, appui), main, sorti);
                coude = Vector3.Lerp(new Vector3(cote, 0.2f, -0.5f), coude, sorti);
                poids = Mathf.Lerp(1f, poids, sorti);
            }
            if (attaque > 0f)
                Frapper(gauche, cote, ref main, ref coude, ref poids);

            var ik = gauche ? m_IkGauche : m_IkDroit;
            ik.Resoudre(epaule, epaule + main, coude, out var haut, out var bas, out _);
            var parent = m_Squelette.rotations[bras - 1];
            var hautLocal = Quaternion.Inverse(parent) * haut;
            var basLocal = Quaternion.Inverse(haut) * bas;
            m_Pose.rotations[bras] = PoseHumaine.Melanger(m_Pose.rotations[bras], hautLocal, poids);
            m_Pose.rotations[bras + 1] = PoseHumaine.Melanger(m_Pose.rotations[bras + 1], basLocal, poids);
            var casse = tendu || m_Variante.bras == BrasZombie.Crispes ? 26f : 12f;
            m_Pose.rotations[bras + 2] = Quaternion.Euler((casse + 14f * onde) * (1f - 0.8f * attaque), 0f, 0f);
        }

        // ----- Attaque

        /// <summary>Présence de l'attaque, de 0 à 1. Choisit aussi le bras à chaque nouveau coup.</summary>
        float Attaque(AllureEnnemi allure, float temps)
        {
            if (allure != AllureEnnemi.Attaque)
            {
                m_Frappe = false;
                return 0f;
            }
            if (!m_Frappe)
            {
                m_Frappe = true;
                m_Coups++;
            }
            m_TempsCoup = temps;
            return Mathf.Min(Doux(0f, 0.12f, temps), 1f - Doux(m_Donnees.dureeAttaque - 0.30f, m_Donnees.dureeAttaque, temps));
        }

        /// <summary>Avancée du coup : 0 au départ, 1 bras armé, 2 à l'impact, 3 à la fin.</summary>
        float Coup()
        {
            var impact = m_Donnees.momentImpact;
            var arme = impact * 0.58f;
            if (m_TempsCoup < arme)
                return Doux(0f, arme, m_TempsCoup);
            if (m_TempsCoup < impact)
            {
                var x = (m_TempsCoup - arme) / (impact - arme);
                return 1f + x * x * (1.6f - 0.6f * x); // accélère jusqu'à l'impact
            }
            return 2f + Doux(impact, m_Donnees.dureeAttaque, m_TempsCoup);
        }

        /// <summary>Coup de reins : un peu en arrière quand le bras s'arme, loin devant à l'impact.</summary>
        float Elan(float attaque)
        {
            if (attaque <= 0f)
                return 0f;
            var c = Coup();
            var elan = c < 1f ? -0.35f * c : c < 2f ? Mathf.Lerp(-0.35f, 1f, c - 1f) : Mathf.Lerp(1f, 0f, c - 2f);
            return elan * attaque;
        }

        float Vrille(float attaque)
        {
            var genre = m_Coups % 3;
            if (genre == 2)
                return 0f;
            var c = Coup();
            var vrille = c < 1f ? -26f * c : c < 2f ? Mathf.Lerp(-26f, 30f, c - 1f) : Mathf.Lerp(30f, 0f, c - 2f);
            return (genre == 0 ? -vrille : vrille) * attaque; // le côté qui frappe part en arrière, puis passe devant
        }

        /// <summary>Mains de l'attaque : griffure à droite, à gauche, ou des deux mains de haut en bas.</summary>
        void Frapper(bool gauche, float cote, ref Vector3 main, ref Vector3 coude, ref float poids)
        {
            var genre = m_Coups % 3;
            var frappe = genre == 2 || genre == 0 != gauche;
            var c = Coup();
            Vector3 cible;
            if (frappe)
            {
                var arme = genre == 2 ? new Vector3(cote * 0.10f, 0.42f, 0.16f) : new Vector3(cote * 0.30f, 0.30f, -0.10f);
                var impact = genre == 2 ? new Vector3(cote * -0.05f, 0.06f, 0.64f) : new Vector3(cote * -0.12f, 0.06f, 0.62f);
                var suite = genre == 2 ? new Vector3(cote * -0.04f, -0.40f, 0.34f) : new Vector3(cote * -0.42f, -0.26f, 0.32f);
                cible = c < 1f ? Vector3.Lerp(main, arme, c) : c < 2f ? Vector3.Lerp(arme, impact, c - 1f) : Vector3.Lerp(impact, suite, Doux(0f, 0.45f, c - 2f));
                if (c >= 1f && c < 2f)
                    cible.y += Mathf.Sin((c - 1f) * Mathf.PI) * 0.10f; // la main passe par-dessus
                coude = Vector3.Lerp(coude, new Vector3(cote, 0.1f, -0.4f), Mathf.Min(c, 1f));
            }
            else
                cible = Vector3.Lerp(main, new Vector3(cote * 0.05f, -0.12f, 0.36f), Mathf.Min(c, 1f));

            var part = Mathf.Min(Doux(0f, 0.12f, m_TempsCoup), 1f - Doux(m_Donnees.dureeAttaque - 0.30f, m_Donnees.dureeAttaque, m_TempsCoup));
            main = Vector3.Lerp(main, cible, part);
            poids = Mathf.Lerp(poids, 1f, part);
        }

        // ----- Sol et sortie de terre

        /// <summary>Remonte le bassin si un pied passe sous le sol, par exemple avec une jambe raide.</summary>
        void PoserAuSol()
        {
            var bas = float.PositiveInfinity;
            for (var cheville = CuisseG + 2; cheville <= CuisseD + 2; cheville += CuisseD - CuisseG)
            {
                bas = Mathf.Min(bas, m_Squelette.positions[cheville].y - m_Squelette.repos[cheville].y);
                bas = Mathf.Min(bas, m_Squelette.positions[cheville + 1].y - m_Squelette.repos[cheville + 1].y);
            }
            // La course décolle vraiment ; à l'arrêt et au pas, un pied touche toujours.
            if (bas < 0f || m_Course < 0.5f && bas < 0.12f)
                m_Pose.bassin.y -= bas;
        }

        static float Profondeur(float sortie)
        {
            if (sortie >= 1f)
                return 0f;
            var montee = sortie < 0.32f ? Mathf.Lerp(-2.30f, -1.45f, Doux(0f, 0.32f, sortie))
                : sortie < 0.72f ? Mathf.Lerp(-1.45f, -0.38f, Doux(0.30f, 0.74f, sortie))
                : Mathf.Lerp(-0.38f, 0f, Doux(0.70f, 1f, sortie));
            return montee;
        }

        // ----- Coups reçus

        public override void Tressaillir(ZoneCorps zone, Vector3 direction)
        {
            if (m_Etat == Etat.Libre)
                return;
            Secouer(zone, direction, 1f);
        }

        void Secouer(ZoneCorps zone, Vector3 direction, float force)
        {
            var d = transform.InverseTransformDirection(direction);
            if (!(d.sqrMagnitude > 1e-6f))
                d = Vector3.back;
            d.Normalize();
            // Poussée vers l'arrière : le haut du corps bascule dans le sens de la balle.
            var bascule = new Vector3(d.z, d.x * 0.6f, -d.x) * force;
            switch (zone)
            {
                case ZoneCorps.Tete:
                    m_Crane.Pousser(bascule * 900f);
                    m_Buste.Pousser(bascule * 170f);
                    break;
                case ZoneCorps.BrasGauche:
                case ZoneCorps.BrasDroit:
                    var gauche = zone == ZoneCorps.BrasGauche;
                    m_Membres.Pousser(gauche ? new Vector3(620f, 0f, 0f) * force : new Vector3(0f, 620f, 0f) * force);
                    m_Buste.Pousser(new Vector3(bascule.x * 120f, (gauche ? -1f : 1f) * 330f * -Mathf.Sign(d.z) * force, bascule.z * 90f));
                    break;
                case ZoneCorps.JambeGauche:
                case ZoneCorps.JambeDroite:
                    m_Membres.Pousser(new Vector3(0f, 0f, 420f * force));
                    m_Buste.Pousser(new Vector3(230f * force, 0f, (zone == ZoneCorps.JambeGauche ? 1f : -1f) * 160f * force));
                    break;
                default:
                    m_Buste.Pousser(bascule * 420f);
                    m_Crane.Pousser(new Vector3(-bascule.x, 0f, -bascule.z) * 260f);
                    break;
            }
        }

        // ----- Mort

        public override void Mourir(ZoneCorps zone, Vector3 direction)
        {
            if (m_Etat != Etat.Vivant)
                return;
            m_Etat = Etat.Mort;
            Secouer(zone, direction, 1.2f);

            var d = transform.InverseTransformDirection(direction);
            d.y = 0f;
            var deFace = d.sqrMagnitude < 1e-6f || d.z <= 0f;
            m_Chute = deFace ? Mouvement.MortArriere : Mouvement.MortAvant;
            // Le corps pivote pour tomber dans le sens de la balle, sans se retourner complètement.
            m_Pivot = d.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp(Vector3.SignedAngle(deFace ? Vector3.back : Vector3.forward, d, Vector3.up), -55f, 55f);
            m_Elan = Mathf.Min(m_Vitesse, 4.5f);
            m_TempsMort = 0f;
            m_Depart.Copier(m_Pose);
            m_ImageMort = Time.frameCount;
            enabled = true; // la chute avance même si le jeu n'appelle plus Animer
        }

        void Update()
        {
            if (m_Etat == Etat.Mort && m_ImageMort != Time.frameCount)
                AvancerMort(Time.deltaTime);
        }

        void AvancerMort(float dt)
        {
            m_TempsMort += dt;
            m_Buste.Avancer(dt);
            m_Crane.Avancer(dt);

            var enterre = m_Profondeur < -0.6f; // tué avant d'être sorti : il retombe dans son trou
            var chute = m_Animations[m_Chute].duree / k_VitesseChute;
            var fin = enterre ? 0.35f : chute + k_ReposAuSol;
            if (m_TempsMort >= fin + k_DureeEnfoncement)
            {
                m_Etat = Etat.Libre;
                m_Rendu.enabled = false;
                enabled = false;
                return;
            }

            if (m_TempsMort < chute + 0.3f)
            {
                if (enterre)
                    m_Pose.Copier(m_Depart);
                else
                {
                    m_Animations.Lire(m_Chute, m_TempsMort / chute, m_Pose);
                    var fondu = 1f - Doux(0f, 0.22f, m_TempsMort);
                    if (fondu > 0f)
                        m_Pose.Vers(m_Depart, fondu);
                }
                var buste = m_Buste.valeur * 0.5f;
                var crane = m_Crane.valeur * 0.5f;
                m_Pose.rotations[Colonne] = Quaternion.Euler(buste) * m_Pose.rotations[Colonne];
                m_Pose.rotations[Poitrine] = Quaternion.Euler(buste) * m_Pose.rotations[Poitrine];
                m_Pose.rotations[Cou] = Quaternion.Euler(crane) * m_Pose.rotations[Cou];
                m_Pose.rotations[Tete] = Quaternion.Euler(crane) * m_Pose.rotations[Tete];
                m_Squelette.Ecrire(m_Pose);
            }

            var part = Doux(0f, 0.4f, m_TempsMort);
            var enfonce = Mathf.Clamp01((m_TempsMort - fin) / k_DureeEnfoncement);
            var glisse = m_Elan * 0.22f * (1f - Mathf.Exp(-m_TempsMort * 4.5f));
            m_Corps.SetLocalPositionAndRotation(
                new Vector3(0f, m_Profondeur - enfonce * enfonce * (enterre ? 1.6f : 0.55f), glisse),
                Quaternion.Euler(0f, enterre ? 0f : m_Pivot * part, 0f));
        }

        // ----- Outils

        float Onde(float frequence, float decalage) => Mathf.PerlinNoise(m_Temps * frequence + m_Graine + decalage, m_Graine) * 2f - 1f;

        static float Doux(float debut, float fin, float x)
        {
            var t = Mathf.Clamp01((x - debut) / (fin - debut));
            return t * t * (3f - 2f * t);
        }
    }
}
