using UnityEngine;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Bassin, dos, cou et tête d'un joueur. On ne connaît que la tête et les mains : le dos prend une courbure
    /// naturelle, puis le bassin est placé de sorte que la tête tombe exactement où il faut.
    /// </summary>
    sealed class TroncJoueur
    {
        const int Bassin = (int)OsHumain.Bassin, Colonne = (int)OsHumain.Colonne, Poitrine = (int)OsHumain.Poitrine,
            Cou = (int)OsHumain.Cou, Tete = (int)OsHumain.Tete;

        /// <summary>Hauteur du bassin assis par terre.</summary>
        public const float BassinAuSol = 0.145f;

        // Inclinaison du dos selon la descente de la tête : on se penche d'abord, puis on s'accroupit le dos plus droit.
        static readonly float[] s_Descentes = { 0f, 0.12f, 0.32f, 0.60f, 0.90f, 1.20f };
        static readonly float[] s_Inclinaisons = { 1f, 13f, 34f, 30f, 14f, 8f };

        readonly SqueletteHumain m_Squelette;
        readonly float m_LongueurDos;
        float m_Vrille;
        float m_Roulis;
        float m_Penche;

        /// <summary>Descente de la tête sous sa hauteur debout, à la taille du modèle.</summary>
        public float Descente { get; private set; }

        public TroncJoueur(SqueletteHumain squelette)
        {
            m_Squelette = squelette;
            m_LongueurDos = squelette.repos[Tete].y - squelette.repos[Bassin].y;
        }

        public void Oublier() => m_Vrille = m_Roulis = m_Penche = 0f;

        /// <param name="tete">Articulation du crâne voulue, dans le repère du personnage.</param>
        /// <param name="gauche">Centre de la paume gauche voulu.</param>
        /// <param name="course">Vitesse vers l'avant, de 0 (arrêt) à 1 (course).</param>
        /// <param name="aTerre">De 0 (debout) à 1 (assis au sol, dos en arrière).</param>
        public void Resoudre(PoseHumaine pose, in Vector3 tete, in Quaternion rotationTete, in Vector3 gauche, in Vector3 droite,
            float course, float aTerre, float dt)
        {
            var avant = rotationTete * Vector3.forward;
            // Direction du visage à plat : reste stable même en regardant ses pieds ou le ciel.
            var plat = avant - rotationTete * Vector3.up * avant.y;
            var lacet = Mathf.Atan2(plat.x, plat.z) * Mathf.Rad2Deg;
            var baisse = Mathf.Asin(Mathf.Clamp(-avant.y, -1f, 1f)) * Mathf.Rad2Deg;
            Descente = m_Squelette.repos[Tete].y - tete.y;

            var suite = MembreHumain.Suivre(14f, dt);
            m_Vrille = Mathf.Lerp(m_Vrille, Vrille(lacet, plat, tete, gauche, droite), suite);
            var vrille = Mathf.Clamp(m_Vrille, lacet - 62f, lacet + 62f);

            var penche = Courbe(Descente);
            penche += Mathf.Max(0f, baisse - 25f) * 0.4f * MembreHumain.Doux(0.03f, 0.30f, Descente);
            penche += Mathf.Clamp((tete.z - m_Squelette.repos[Tete].z) * 70f, -14f, 45f);
            penche += course * 9f;
            m_Penche = Mathf.Lerp(m_Penche, penche, suite);
            penche = m_Penche;
            m_Roulis = Mathf.Lerp(m_Roulis, Mathf.Clamp(-tete.x * 55f, -28f, 28f), suite);

            // Le bassin ne descend pas sous le sol : la tête très basse, il faut se coucher en avant, ou en arrière à terre.
            var cos = (tete.y - BassinAuSol) / m_LongueurDos;
            var minimum = Mathf.Acos(Mathf.Clamp(cos, 0.10f, 1f)) * Mathf.Rad2Deg;
            penche = Mathf.Max(penche, minimum);
            penche = Mathf.Lerp(penche, -Mathf.Max(8f, minimum), aTerre);

            var tourne = Quaternion.Euler(0f, vrille, 0f);
            var bassin = Quaternion.Euler(penche * Mathf.Lerp(0.45f, 0.85f, aTerre), vrille * 0.18f, m_Roulis * 0.35f);
            var colonne = Quaternion.Euler(0f, vrille * 0.55f, 0f) * Quaternion.Euler(penche * 0.92f, 0f, m_Roulis * 0.8f);
            var poitrine = tourne * Quaternion.Euler(penche * 1.12f, 0f, m_Roulis);
            var cou = Quaternion.Slerp(poitrine, rotationTete, 0.5f);

            var e = m_Squelette.ecarts;
            m_Squelette.rotations[Bassin] = pose.rotations[Bassin] = bassin;
            pose.bassin = tete - (bassin * e[Colonne] + colonne * e[Poitrine] + poitrine * e[Cou] + cou * e[Tete]);
            m_Squelette.positions[Bassin] = pose.bassin;
            m_Squelette.Tourner(pose, Colonne, colonne);
            m_Squelette.Tourner(pose, Poitrine, poitrine);
            m_Squelette.Tourner(pose, Cou, cou);
            m_Squelette.Tourner(pose, Tete, rotationTete);
            m_Squelette.Propager(pose, Bassin, Tete);
        }

        /// <summary>
        /// Orientation de la poitrine : entre le bassin et le visage, puis tournée par les mains. Une main loin devant
        /// amène son épaule ; un fusil épaulé met donc le corps de profil.
        /// </summary>
        static float Vrille(float lacet, Vector3 plat, in Vector3 tete, in Vector3 gauche, in Vector3 droite)
        {
            plat.y = 0f;
            plat = plat.sqrMagnitude > 1e-6f ? plat.normalized : Vector3.forward;
            var ecart = Mathf.Clamp(Vector3.Dot(gauche - droite, plat), -0.9f, 0.9f);
            var parMains = 38f * Tanh(ecart * 95f / 38f);
            var cote = Vector3.Cross(Vector3.up, plat);
            var milieu = (gauche + droite) * 0.5f - tete;
            parMains += 26f * Tanh(Vector3.Dot(milieu, cote) * 1.6f);
            return Mathf.Clamp(lacet * 0.5f + parMains, -75f, 75f);
        }

        static float Tanh(float x) => 1f - 2f / (Mathf.Exp(2f * x) + 1f);

        static float Courbe(float descente)
        {
            for (var i = 1; i < s_Descentes.Length; i++)
                if (descente < s_Descentes[i])
                    return Mathf.Lerp(s_Inclinaisons[i - 1], s_Inclinaisons[i], MembreHumain.Doux(s_Descentes[i - 1], s_Descentes[i], descente));
            return s_Inclinaisons[^1];
        }
    }
}
