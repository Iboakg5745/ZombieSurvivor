using UnityEngine;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Jambes d'un joueur, déduites du déplacement de ses pieds. En marche, les pieds suivent les animations, au
    /// rythme de la distance réelle, et restent cloués au sol tant qu'ils portent. À l'arrêt, ils ne bougent que si
    /// le corps s'éloigne ou tourne, un pas après l'autre.
    /// </summary>
    sealed class JambesJoueur
    {
        const float k_DureePas = 0.30f;
        const float k_VitesseArret = 0.22f;

        struct Pied
        {
            /// <summary>Écart au sol, dans le monde, entre le pied et sa place idéale : l'effet de l'ancrage.</summary>
            public Vector3 ecart;
            public Vector3 depart;
            public float lacet;
            public float departLacet;
            public Vector3 dernier;
            public float dernierLacet;
            /// <summary>Avancée d'un pas sur place, de 0 (posé) à 1.</summary>
            public float pas;
        }

        readonly SqueletteHumain m_Squelette;
        readonly SqueletteHumain m_Clip;
        readonly BanqueAnimations m_Animations;
        readonly IkDeuxOs m_IkGauche;
        readonly IkDeuxOs m_IkDroit;
        readonly PoseHumaine m_Pas = new();
        readonly PoseHumaine m_Saut = new();
        readonly PoseHumaine m_Assis = new();
        readonly Pied[] m_Pieds = new Pied[2];
        float m_Phase;
        float m_Avance;
        float m_Air;
        bool m_Connu;
        int m_DernierPas;

        /// <summary>Vitesse lissée au sol, dans le repère du personnage, en m/s à la taille du modèle.</summary>
        public Vector2 Vitesse { get; private set; }

        public JambesJoueur(SqueletteHumain squelette, SqueletteHumain clip, BanqueAnimations animations)
        {
            m_Squelette = squelette;
            m_Clip = clip;
            m_Animations = animations;
            var r = squelette.repos;
            const int g = (int)OsHumain.CuisseGauche, d = (int)OsHumain.CuisseDroite;
            m_IkGauche = new IkDeuxOs(r[g], r[g + 1], r[g + 2], Vector3.forward);
            m_IkDroit = new IkDeuxOs(r[d], r[d + 1], r[d + 2], Vector3.forward);
            animations.Lire(Mouvement.Saut, 0f, m_Saut);
            animations.Lire(Mouvement.AssisAuSol, 0f, m_Assis);
        }

        public void Oublier()
        {
            m_Connu = false;
            m_Avance = m_Air = 0f;
            Vitesse = Vector2.zero;
        }

        /// <summary>Lisse la vitesse. À appeler avant de placer le tronc, qui se penche en courant.</summary>
        public void Mesurer(Vector2 vitesse, float dt) => Vitesse = Vector2.Lerp(Vitesse, vitesse, MembreHumain.Suivre(13f, dt));

        /// <summary>Le bassin doit être déjà placé.</summary>
        /// <param name="racine">Sol sous le joueur, dans le monde.</param>
        /// <param name="lacet">Direction du bassin, en degrés.</param>
        /// <param name="descente">Descente de la tête, à la taille du modèle.</param>
        /// <param name="aTerre">De 0 (debout) à 1 (assis au sol).</param>
        public void Resoudre(PoseHumaine pose, in Vector3 racine, float lacet, float taille, float descente, bool enLAir,
            float aTerre, float dt)
        {
            m_Air = Mathf.MoveTowards(m_Air, enLAir ? 1f : 0f, dt * 7f);
            var bas = MembreHumain.Doux(0.12f, 0.34f, descente);
            Marcher(bas, dt);

            var tourne = Quaternion.Euler(0f, lacet, 0f);
            var bassin = pose.bassin;
            // Le point d'appui reste sous le poids du corps, entre la tête et le bassin.
            var centre = new Vector3(bassin.x, 0f, bassin.z) * 0.65f;
            for (var i = 0; i < 2; i++)
                Placer(pose, i, racine, tourne, lacet, taille, centre, bas, descente, aTerre, dt);
            m_Connu = true;
        }

        /// <summary>Pose des jambes d'après les animations, au pas de la vitesse réelle.</summary>
        void Marcher(float bas, float dt)
        {
            var v = Vitesse;
            var allure = v.magnitude;
            m_Pas.Vider();
            if (allure < 0.02f)
                v = new Vector2(0f, 0.02f);
            var total = Mathf.Abs(v.x) + Mathf.Abs(v.y);
            var face = Mathf.Abs(v.y) / total;
            var profil = Mathf.Abs(v.x) / total;
            var course = MembreHumain.Doux(1.7f, 2.9f, allure) * (1f - bas);

            var foulee = 0f;
            var vitesse = 0f;
            Ajouter(v.y >= 0f ? Mouvement.Marche : Mouvement.MarcheArriere, face * (1f - course) * (1f - bas), ref foulee, ref vitesse);
            Ajouter(v.x >= 0f ? Mouvement.PasDroite : Mouvement.PasGauche, profil * (1f - course) * (1f - bas), ref foulee, ref vitesse);
            Ajouter(v.y >= 0f ? Mouvement.Course : Mouvement.CourseArriere, face * course, ref foulee, ref vitesse);
            Ajouter(v.x >= 0f ? Mouvement.CourseDroite : Mouvement.CourseGauche, profil * course, ref foulee, ref vitesse);
            Ajouter(v.y >= 0f ? Mouvement.AccroupiAvant : Mouvement.AccroupiArriere, face * bas, ref foulee, ref vitesse);
            Ajouter(v.x >= 0f ? Mouvement.AccroupiDroite : Mouvement.AccroupiGauche, profil * bas, ref foulee, ref vitesse);
            m_Pas.Normaliser();

            // Plus vite que l'animation : le pas s'allonge un peu, la cadence fait le reste.
            var amplitude = Mathf.Clamp(Mathf.Sqrt(allure / Mathf.Max(vitesse, 0.1f)), 0f, 1.22f);
            m_Avance = Mathf.Lerp(m_Avance, allure < k_VitesseArret ? 0f : amplitude, MembreHumain.Suivre(16f, dt));
            if (m_Avance > 0.05f)
                m_Phase = Mathf.Repeat(m_Phase + allure * dt / (foulee * Mathf.Max(m_Avance, 0.25f)), 1f);
            else
                m_Phase = 0.25f; // repart d'un double appui

            m_Clip.Propager(m_Pas, (int)OsHumain.Bassin, (int)OsHumain.Bassin);
            m_Clip.Propager(m_Pas, (int)OsHumain.CuisseGauche);
        }

        void Ajouter(Mouvement mouvement, float poids, ref float foulee, ref float vitesse)
        {
            if (poids < 0.001f)
                return;
            m_Animations.Ajouter(mouvement, m_Phase, poids, m_Pas);
            var clip = m_Animations[mouvement];
            foulee += clip.vitesse.magnitude * clip.duree * poids;
            vitesse += clip.vitesse.magnitude * poids;
        }

        void Placer(PoseHumaine pose, int i, in Vector3 racine, in Quaternion tourne, float lacet, float taille, in Vector3 centre,
            float bas, float descente, float aTerre, float dt)
        {
            var gauche = i == 0;
            var cote = gauche ? -1f : 1f;
            var cuisse = (int)(gauche ? OsHumain.CuisseGauche : OsHumain.CuisseDroite);
            var cheville = cuisse + 2;
            var repos = m_Squelette.repos[cheville];
            ref var pied = ref m_Pieds[i];

            // À l'arrêt : pieds un peu écartés, le gauche devant ; accroupi, un genou va vers le sol.
            var genou = MembreHumain.Doux(0.42f, 0.75f, descente);
            var avance = Mathf.Lerp(0.03f, 0.17f, bas) + (gauche ? 0.10f : 0.06f) * genou;
            var arret = new Vector3(repos.x + cote * Mathf.Lerp(-0.015f, 0.03f, bas), repos.y, repos.z + (gauche ? avance : -avance));
            var rotationArret = Quaternion.Euler(0f, cote * 9f, 0f);
            if (!gauche && bas > 0f)
            {
                var leve = Mathf.Lerp(18f, 52f, genou) * bas;
                rotationArret *= Quaternion.Euler(leve, 0f, 0f);
                arret.y += LeveCheville(cheville, leve);
            }

            var enMarche = Mathf.Clamp01(m_Avance * 1.6f);
            var clip = m_Clip.positions[cheville];
            clip.x = repos.x + (clip.x - repos.x) * m_Avance;
            clip.z = repos.z + (clip.z - repos.z) * m_Avance;
            clip.y = repos.y + (clip.y - repos.y) * Mathf.Min(m_Avance, 1f);
            var ideal = Vector3.Lerp(arret, clip, enMarche) + centre;
            var rotation = Quaternion.Slerp(rotationArret, m_Clip.rotations[cheville], enMarche);

            var monde = racine + tourne * (ideal * taille);
            Ancrer(ref pied, i, monde, lacet, enMarche, dt);
            monde += pied.ecart;
            var souleve = pied.pas > 0f ? Mathf.Sin(pied.pas * Mathf.PI) * 0.075f : 0f;
            pied.dernier = monde;
            pied.dernierLacet = lacet + pied.lacet;

            var cible = Quaternion.Inverse(tourne) * (monde - racine) / taille;
            cible.y += souleve;
            rotation = Quaternion.Euler(0f, pied.lacet, 0f) * rotation * Quaternion.Euler(souleve * 160f, 0f, 0f);

            var hanche = m_Squelette.positions[0] + m_Squelette.rotations[0] * m_Squelette.ecarts[cuisse];
            if (m_Air > 0f)
            {
                var suspendu = SuiteDuBassin(m_Saut, cuisse, pose, out var rotationSaut);
                suspendu.y = Mathf.Max(suspendu.y, cible.y + 0.03f);
                cible = Vector3.Lerp(cible, suspendu, m_Air);
                rotation = Quaternion.Slerp(rotation, rotationSaut, m_Air);
            }
            if (aTerre > 0f)
            {
                var pose2 = SuiteDuBassin(m_Assis, cuisse, pose, out var rotationAssis);
                pose2.y = Mathf.Max(pose2.y, 0.09f);
                cible = Vector3.Lerp(cible, pose2, aTerre);
                rotation = Quaternion.Slerp(rotation, rotationAssis, aTerre);
            }
            else if (m_Air < 0.5f)
                LeverTalon(hanche, cheville, gauche, ref cible, ref rotation);

            var pointe = rotation * Vector3.forward;
            pointe.y = 0f;
            var ouvre = Mathf.Lerp(0.10f, 0.42f, bas) + 0.35f * MembreHumain.Doux(0.7f, 1.1f, descente);
            var versPli = pointe.normalized + new Vector3(cote * ouvre, aTerre * 0.9f, 0f);
            var ik = gauche ? m_IkGauche : m_IkDroit;
            ik.Resoudre(hanche, cible, versPli, out var haut, out var jambe, out _);
            m_Squelette.Tourner(pose, cuisse, haut);
            m_Squelette.Tourner(pose, cuisse + 1, jambe);
            m_Squelette.Tourner(pose, cheville, Cheville(jambe, rotation));
            pose.rotations[cheville + 1] = Quaternion.Slerp(Orteils(rotation, cible.y - repos.y), m_Pas.rotations[cheville + 1], enMarche * (1f - m_Air));
            m_Squelette.Propager(pose, cuisse, cheville + 1);
        }

        /// <summary>Garde le pied posé où il est dans le monde, et décide des pas sur place.</summary>
        void Ancrer(ref Pied pied, int i, in Vector3 monde, float lacet, float enMarche, float dt)
        {
            if (!m_Connu)
            {
                pied = default;
                pied.dernier = monde;
                pied.dernierLacet = lacet;
                return;
            }

            var ecart = pied.dernier - monde;
            ecart.y = 0f;
            var tourne = Mathf.DeltaAngle(lacet, pied.dernierLacet);
            if (enMarche > 0.35f)
            {
                pied.pas = 0f;
                var appuis = AppuiDuPied(i);
                // Le pied qui porte reste où il est ; celui qui vole rejoint sa place.
                var garde = appuis * MembreHumain.Doux(0.42f, 0.22f, ecart.magnitude);
                var retour = Mathf.Exp(-13f * dt);
                pied.ecart = ecart * Mathf.Lerp(retour * retour, 1f, garde);
                pied.lacet = tourne * Mathf.Lerp(retour, 1f, garde * MembreHumain.Doux(50f, 25f, Mathf.Abs(tourne)));
                return;
            }

            if (pied.pas > 0f)
            {
                pied.pas += dt / k_DureePas;
                if (pied.pas < 1f)
                {
                    var part = 1f - MembreHumain.Doux(0f, 1f, pied.pas);
                    pied.ecart = pied.depart * part;
                    pied.lacet = pied.departLacet * part;
                    return;
                }
                pied.pas = 0f;
                pied.ecart = Vector3.zero;
                pied.lacet = 0f;
                return;
            }

            pied.ecart = ecart;
            pied.lacet = tourne;
            // Un pas si le pied est mal placé, chacun son tour ; aussitôt s'il est vraiment trop loin.
            var gene = ecart.magnitude / 0.15f + Mathf.Abs(tourne) / 38f;
            var autre = m_Pieds[1 - i].pas > 0f;
            if (gene > 1f && !autre && (m_DernierPas != i || gene > 1.6f) || gene > 3.2f)
            {
                m_DernierPas = i;
                pied.pas = 0.001f;
                pied.depart = ecart;
                pied.departLacet = tourne;
            }
        }

        /// <summary>Appui du pied dans le mélange en cours : bas et immobile, donc porteur.</summary>
        float AppuiDuPied(int i)
        {
            var allure = Vitesse.magnitude > 2.3f ? Mouvement.Course : Mouvement.Marche;
            var appuis = m_Animations.Appuis(allure, m_Phase);
            return i == 0 ? appuis.x : appuis.y;
        }

        /// <summary>Cheville d'une pose donnée, portée par le bassin actuel.</summary>
        Vector3 SuiteDuBassin(PoseHumaine source, int cuisse, PoseHumaine pose, out Quaternion rotation)
        {
            // Seul le lacet du bassin compte : son inclinaison actuelle n'est pas celle de la pose d'origine.
            var bassin = source.rotations[0];
            var r = bassin * source.rotations[cuisse];
            var p = pose.bassin + bassin * m_Squelette.ecarts[cuisse] + r * m_Squelette.ecarts[cuisse + 1];
            r *= source.rotations[cuisse + 1];
            p += r * m_Squelette.ecarts[cuisse + 2];
            rotation = r * source.rotations[cuisse + 2];
            return p;
        }

        /// <summary>Hauteur gagnée par la cheville quand le pied bascule sur ses orteils.</summary>
        float LeveCheville(int cheville, float degres)
        {
            var orteils = m_Squelette.ecarts[cheville + 1];
            return (Quaternion.Euler(degres, 0f, 0f) * -orteils).y + orteils.y;
        }

        /// <summary>Jambe trop courte pour garder le pied à plat : le talon se lève avant que le pied ne quitte le sol.</summary>
        void LeverTalon(in Vector3 hanche, int cheville, bool gauche, ref Vector3 cible, ref Quaternion rotation)
        {
            var portee = (gauche ? m_IkGauche : m_IkDroit).Portee * 0.992f;
            var manque = Vector3.Distance(hanche, cible) - portee;
            if (manque <= 0f)
                return;
            var orteils = m_Squelette.ecarts[cheville + 1];
            var appui = cible + rotation * orteils;
            var degres = Mathf.Min(manque / orteils.magnitude * Mathf.Rad2Deg * 1.15f, 55f);
            rotation *= Quaternion.Euler(degres, 0f, 0f);
            cible = appui - rotation * orteils;
            manque = Vector3.Distance(hanche, cible) - portee;
            if (manque > 0f)
                cible += (hanche - cible).normalized * manque;
        }

        /// <summary>Cheville ramenée dans son amplitude : le pied ne se retourne pas sous une jambe très pliée.</summary>
        static Quaternion Cheville(in Quaternion jambe, in Quaternion pied) => Quaternion.RotateTowards(jambe, pied, 62f);

        /// <summary>Orteils à plat sur le sol quand le talon est levé.</summary>
        static Quaternion Orteils(in Quaternion pied, float hauteur)
        {
            var avant = pied * Vector3.forward;
            var plonge = Mathf.Asin(Mathf.Clamp(-avant.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Quaternion.Euler(-Mathf.Clamp(plonge, 0f, 48f) * MembreHumain.Doux(0.30f, 0.12f, hauteur), 0f, 0f);
        }
    }
}
