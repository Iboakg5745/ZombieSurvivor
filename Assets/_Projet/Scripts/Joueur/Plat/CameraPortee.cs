using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Mouvements d'une caméra accrochée à la poitrine : souffle, pas, inclinaison, chocs, et un léger retard quand le
    /// joueur se tourne. Écran plat seulement. L'arme et le viseur, eux, restent sur la vraie direction du tir : ces
    /// mouvements ne faussent jamais une balle.
    /// </summary>
    public sealed class CameraPortee
    {
        const float k_Raideur = 150f;
        const float k_Amorti = 13f;
        const float k_RetardMaximal = 2.4f;

        float m_Temps;
        float m_Pas;
        float m_Marche;
        float m_Essoufflement;
        float m_Inclinaison;
        float m_EnLAir;
        Vector2 m_Retard;
        Vector3 m_Choc;
        Vector3 m_VitesseChoc;

        /// <summary>Tangage vers le bas, lacet et roulis à ajouter à la direction visée, en degrés.</summary>
        public Vector3 Angles { get; private set; }

        /// <summary>Déplacement de l'objectif, dans le repère de la caméra, en mètres.</summary>
        public Vector3 Decalage { get; private set; }

        /// <summary>Coup reçu par la caméra : vitesse de rotation ajoutée, en degrés par seconde.</summary>
        public void Frapper(Vector3 vitesse) => m_VitesseChoc += vitesse;

        /// <param name="regard">Rotation demandée pendant cette image, en degrés.</param>
        /// <param name="vitesse">Vitesse dans le repère du joueur.</param>
        /// <param name="enLAir">Temps passé en l'air. Zéro au sol.</param>
        /// <param name="visee">De 0, arme à la hanche, à 1, œil dans la mire.</param>
        /// <param name="force">Zéro : caméra parfaitement stable.</param>
        public void Avancer(Vector2 regard, Vector3 vitesse, float enLAir, bool court, float visee, float force, float dt)
        {
            if (dt <= 0f)
                return;
            m_Temps += dt;
            vitesse.y = 0f;
            var allure = vitesse.magnitude;
            var auSol = enLAir < 0.1f;
            m_Marche = Mathf.Lerp(m_Marche, auSol ? Mathf.Clamp01(allure / 4.2f) * (court ? 1.75f : 1f) : 0f, 1f - Mathf.Exp(-9f * dt));
            m_Pas = Mathf.Repeat(m_Pas + allure * dt * (court ? 3.0f : 4.1f), Mathf.PI * 2f);
            m_Essoufflement = Mathf.MoveTowards(m_Essoufflement, court ? 1f : 0f, dt * (court ? 0.16f : 0.11f));
            m_Inclinaison = Mathf.Lerp(m_Inclinaison, -vitesse.x * 0.42f - regard.x / dt * 0.0035f, 1f - Mathf.Exp(-6f * dt));

            if (auSol && m_EnLAir > 0.2f)
                Frapper(new Vector3(70f, Random.Range(-14f, 14f), Random.Range(-30f, 30f)) * Mathf.Clamp01(m_EnLAir));
            m_EnLAir = enLAir;

            // Ressort peu amorti : la caméra dépasse un peu, puis revient.
            m_VitesseChoc += (-k_Raideur * m_Choc - k_Amorti * m_VitesseChoc) * dt;
            m_Choc += m_VitesseChoc * dt;

            var retard = Vector2.ClampMagnitude(regard / dt * 0.011f, k_RetardMaximal);
            m_Retard = Vector2.Lerp(m_Retard, retard, 1f - Mathf.Exp(-16f * dt));

            var souffle = Mathf.Sin(m_Temps * Mathf.Lerp(1.5f, 3.4f, m_Essoufflement));
            var tenue = 0.34f + 0.5f * m_Essoufflement;
            var angles = new Vector3(Hasard(0.61f, 0f), Hasard(0.53f, 17f), Hasard(0.37f, 41f) * 1.7f) * tenue;
            angles.x += souffle * (0.16f + 0.55f * m_Essoufflement) + Mathf.Sin(m_Pas * 2f + 0.7f) * 0.42f * m_Marche;
            angles.y += Mathf.Sin(m_Pas) * 0.34f * m_Marche;
            angles.z += Mathf.Sin(m_Pas + 0.3f) * 0.72f * m_Marche + m_Inclinaison;
            angles += m_Choc;
            angles.x += m_Retard.y;
            angles.y -= m_Retard.x;

            var reste = force * Mathf.Lerp(1f, 0.32f, visee);
            Angles = angles * reste;
            Decalage = new Vector3(Mathf.Sin(m_Pas) * 0.021f, -Mathf.Abs(Mathf.Sin(m_Pas + 0.2f)) * 0.026f, 0f) * (m_Marche * reste)
                       + new Vector3(0f, souffle * 0.0035f, 0f) * reste;
        }

        /// <summary>Tremblement lent d'une main ou d'une poitrine, entre -1 et 1.</summary>
        float Hasard(float frequence, float graine) =>
            (Mathf.PerlinNoise(m_Temps * frequence, graine) - 0.5f) * 1.5f + (Mathf.PerlinNoise(m_Temps * frequence * 3.1f, graine + 7f) - 0.5f) * 0.5f;
    }
}
