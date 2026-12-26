using UnityEngine;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Un bras de joueur : la paume va exactement sur sa cible si le bras est assez long. Le coude est libre de
    /// tourner autour de l'axe épaule-poignet : on retient la place la plus naturelle, celle qui ne casse pas le poignet.
    /// </summary>
    sealed class BrasJoueur
    {
        // Limites humaines du poignet et de l'avant-bras, en degrés.
        public const float FlexionMax = 72f;
        public const float ExtensionMax = 64f;
        public const float RadialMax = 24f;
        public const float CubitalMax = 36f;
        public const float SupinationMax = 92f;
        public const float PronationMax = 88f;

        const int k_Essais = 17;
        const float k_Balayage = 200f;

        readonly SqueletteHumain m_Squelette;
        readonly IkDeuxOs m_Ik;
        readonly int m_Epaule;
        readonly float m_Cote;
        readonly Vector3 m_Paume;
        readonly Quaternion m_VersPaume;
        readonly Quaternion m_DepuisPaume;
        readonly Vector3 m_AxeBras;
        readonly Vector3 m_AxeAvantBras;
        float m_Coude;
        bool m_Connu;

        /// <summary>Place et orientation de la paume réellement dessinée, dans le repère du personnage.</summary>
        public Pose Paume { get; private set; }

        /// <summary>Angles du poignet : flexion, écart côté pouce, et torsion de l'avant-bras, positive paume vers le bas.</summary>
        public Vector3 Poignet { get; private set; }

        /// <summary>Torsion de la main autour de l'avant-bras, à répartir sur la manche, en degrés.</summary>
        public float Torsion { get; private set; }

        /// <summary>Torsion du bras autour de lui-même, que le haut de la manche ne doit pas suivre.</summary>
        public float TorsionBras { get; private set; }

        public Vector3 AxeBras => m_AxeBras;
        public Vector3 AxeAvantBras => m_AxeAvantBras;

        /// <param name="paume">Repère de la paume par rapport à l'os de la main, au repos.</param>
        public BrasJoueur(SqueletteHumain squelette, bool gauche, Pose paume)
        {
            m_Squelette = squelette;
            m_Cote = gauche ? -1f : 1f;
            m_Epaule = (int)(gauche ? OsHumain.EpauleGauche : OsHumain.EpauleDroite);
            m_Paume = paume.position;
            m_VersPaume = paume.rotation;
            m_DepuisPaume = Quaternion.Inverse(paume.rotation);
            var r = squelette.repos;
            m_Ik = new IkDeuxOs(r[m_Epaule + 1], r[m_Epaule + 2], r[m_Epaule + 3], new Vector3(0f, -0.2f, -1f));
            m_AxeBras = squelette.ecarts[m_Epaule + 2].normalized;
            m_AxeAvantBras = squelette.ecarts[m_Epaule + 3].normalized;
        }

        public void Oublier() => m_Connu = false;

        public float Portee => m_Ik.Portee;

        /// <summary>Le tronc doit être déjà placé.</summary>
        /// <param name="cible">Centre de la paume voulu, dans le repère du personnage.</param>
        public void Resoudre(PoseHumaine pose, in Vector3 cible, in Quaternion rotation, float dt)
        {
            var poitrine = m_Squelette.rotations[(int)OsHumain.Poitrine];
            var main = rotation * m_DepuisPaume;
            var poignet = cible - main * m_Paume;

            var epaule = Epaule(pose, poignet, poitrine);
            var versEpaule = Quaternion.Inverse(poitrine) * (poignet - epaule);
            var naturel = poitrine * CoudeNaturel(versEpaule);

            var axe = (poignet - epaule).normalized;
            if (axe.sqrMagnitude < 0.5f)
                axe = poitrine * Vector3.forward;
            var u = Vector3.ProjectOnPlane(naturel, axe);
            u = u.sqrMagnitude > 1e-6f ? u.normalized : Vector3.ProjectOnPlane(poitrine * new Vector3(m_Cote, -1f, -0.3f), axe).normalized;
            var v = Vector3.Cross(axe, u);

            var voulu = Chercher(epaule, poignet, u, v, rotation, poitrine);
            // Le coude glisse vers sa nouvelle place au lieu d'y sauter.
            m_Coude = m_Connu ? Mathf.Lerp(m_Coude, voulu, MembreHumain.Suivre(16f, dt)) : voulu;
            m_Connu = true;

            Quaternion haut = default, bas = default;
            Vector3 bout = default;
            for (var tour = 0; tour < 4; tour++)
            {
                var pli = Pli(u, v, m_Coude);
                var coude = m_Ik.Resoudre(epaule, poignet, pli, out haut, out bas, out bout);
                // Poignet trop plié : la main dessinée tourne autour de la paume, qui reste sur sa cible.
                var limite = Limiter(rotation, bout - coude, epaule - coude);
                main = limite * m_DepuisPaume;
                poignet = cible - main * m_Paume;
            }
            m_Ik.Resoudre(epaule, poignet, Pli(u, v, m_Coude), out haut, out bas, out bout);

            m_Squelette.Tourner(pose, m_Epaule + 1, haut);
            m_Squelette.Tourner(pose, m_Epaule + 2, bas);
            m_Squelette.Tourner(pose, m_Epaule + 3, main);
            m_Squelette.Propager(pose, m_Epaule + 1, m_Epaule + 3);

            Paume = new Pose(bout + main * m_Paume, main * m_VersPaume);
            Torsion = MembreHumain.Torsion(Quaternion.Inverse(bas) * main, m_AxeAvantBras);
            TorsionBras = MembreHumain.Torsion(pose.rotations[m_Epaule + 1], m_AxeBras);
        }

        /// <summary>La clavicule monte et avance quand la main va haut ou loin.</summary>
        Vector3 Epaule(PoseHumaine pose, in Vector3 poignet, in Quaternion poitrine)
        {
            var origine = m_Squelette.positions[(int)OsHumain.Poitrine] + poitrine * m_Squelette.ecarts[m_Epaule];
            var clavicule = poitrine * m_Squelette.ecarts[m_Epaule + 1];
            var vers = poignet - (origine + clavicule);
            var distance = vers.magnitude;
            var haut = Vector3.Dot(vers, poitrine * Vector3.up) / Mathf.Max(distance, 0.05f);
            var angle = 15f * MembreHumain.Doux(0.80f, 1.03f, distance / Portee) + 24f * MembreHumain.Doux(0.05f, 0.9f, haut);
            var tourne = distance > 1e-3f
                ? Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(clavicule, vers), angle)
                : Quaternion.identity;
            m_Squelette.Tourner(pose, m_Epaule, tourne * poitrine);
            m_Squelette.positions[m_Epaule] = origine;
            return origine + tourne * clavicule;
        }

        /// <summary>Côté où pend le coude quand rien ne le contraint, dans le repère de la poitrine.</summary>
        Vector3 CoudeNaturel(Vector3 vers)
        {
            var h = vers.y / Mathf.Max(vers.magnitude, 0.05f);
            var pli = Vector3.Lerp(new Vector3(m_Cote * 0.50f, -1f, -0.45f), new Vector3(m_Cote, -0.45f, 0.35f), MembreHumain.Doux(0.25f, 0.95f, h));
            return Vector3.Lerp(pli, new Vector3(m_Cote * 0.42f, -0.1f, -1f), MembreHumain.Doux(-0.45f, -0.95f, h));
        }

        static Vector3 Pli(in Vector3 u, in Vector3 v, float degres)
        {
            var a = degres * Mathf.Deg2Rad;
            return u * Mathf.Cos(a) + v * Mathf.Sin(a);
        }

        /// <summary>Essaie des places du coude autour de sa place naturelle et garde la moins pénible.</summary>
        float Chercher(in Vector3 epaule, in Vector3 poignet, in Vector3 u, in Vector3 v, in Quaternion paume, in Quaternion poitrine)
        {
            var versPaume = Quaternion.Inverse(paume);
            var versPoitrine = Quaternion.Inverse(poitrine);
            var centre = m_Squelette.positions[(int)OsHumain.Poitrine];
            const float pas = k_Balayage / (k_Essais - 1);
            var meilleur = 0f;
            var moindre = float.PositiveInfinity;
            for (var i = 0; i < k_Essais; i++)
            {
                var angle = -k_Balayage * 0.5f + i * pas;
                var peine = Peine(angle, epaule, poignet, u, v, versPaume, versPoitrine, centre);
                if (peine < moindre)
                {
                    moindre = peine;
                    meilleur = angle;
                }
            }
            for (var demi = pas * 0.5f; demi > 1.5f; demi *= 0.5f)
            {
                var avant = Peine(meilleur - demi, epaule, poignet, u, v, versPaume, versPoitrine, centre);
                var apres = Peine(meilleur + demi, epaule, poignet, u, v, versPaume, versPoitrine, centre);
                if (avant < moindre && avant <= apres)
                {
                    moindre = avant;
                    meilleur -= demi;
                }
                else if (apres < moindre)
                {
                    moindre = apres;
                    meilleur += demi;
                }
            }
            return meilleur;
        }

        float Peine(float angle, in Vector3 epaule, in Vector3 poignet, in Vector3 u, in Vector3 v, in Quaternion versPaume,
            in Quaternion versPoitrine, in Vector3 centre)
        {
            var coude = Coude(epaule, poignet, Pli(u, v, angle));
            var a = Angles(versPaume, poignet - coude, epaule - coude);
            var peine = Carre(angle / 95f) + (m_Connu ? Carre((angle - m_Coude) / 160f) : 0f);
            peine += Exces(a.x, FlexionMax, ExtensionMax) * 5f;
            peine += Exces(a.y, RadialMax, CubitalMax) * 5f;
            peine += Exces(a.z, PronationMax, SupinationMax) * 6f;

            // Le coude évite le torse et ne monte pas au-dessus de l'épaule sans raison.
            var c = versPoitrine * (coude - centre);
            var dedans = 0.215f - c.x * m_Cote;
            if (dedans > 0f && c.z < 0.14f)
                peine += Carre(dedans / 0.07f);
            var haut = (coude - epaule).y;
            if (haut > 0f)
                peine += Carre(haut / 0.16f);
            return peine;
        }

        Vector3 Coude(in Vector3 epaule, in Vector3 poignet, in Vector3 pli)
        {
            var vers = poignet - epaule;
            var l1 = m_Ik.longueurHaut;
            var l2 = m_Ik.longueurBas;
            var d = Mathf.Clamp(vers.magnitude, Mathf.Abs(l1 - l2) + 0.01f, m_Ik.Portee * 0.999f);
            var axe = vers.normalized;
            var cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            return epaule + axe * (cos * l1) + pli * (Mathf.Sqrt(1f - cos * cos) * l1);
        }

        /// <summary>Flexion, écart côté pouce et torsion pour un avant-bras donné.</summary>
        /// <param name="avantBras">Du coude au poignet.</param>
        /// <param name="bras">Du coude à l'épaule : le pouce pointe de ce côté quand l'avant-bras est au neutre.</param>
        Vector3 Angles(in Quaternion versPaume, in Vector3 avantBras, in Vector3 bras)
        {
            var f = versPaume * avantBras;
            var b = versPaume * bras;
            var longueur = Mathf.Max(f.magnitude, 1e-5f);
            f /= longueur;
            // L'intérieur de la paume est vers +X à gauche, vers -X à droite.
            var flexion = Mathf.Atan2(f.x * m_Cote, f.z) * Mathf.Rad2Deg;
            var radial = -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            b -= f * Vector3.Dot(b, f);
            var torsion = b.sqrMagnitude > 1e-6f ? Mathf.Atan2(b.x * m_Cote, b.y) * Mathf.Rad2Deg : 0f;
            return new Vector3(flexion, radial, torsion);
        }

        /// <summary>Orientation de la paume ramenée dans les limites du poignet.</summary>
        Quaternion Limiter(in Quaternion paume, in Vector3 avantBras, in Vector3 bras)
        {
            var a = Angles(Quaternion.Inverse(paume), avantBras, bras);
            var flexion = Mathf.Clamp(a.x, -ExtensionMax, FlexionMax);
            var radial = Mathf.Clamp(a.y, -CubitalMax, RadialMax);
            Poignet = new Vector3(flexion, radial, a.z);
            if (Mathf.Abs(flexion - a.x) < 0.01f && Mathf.Abs(radial - a.y) < 0.01f)
                return paume;

            // Tourne la main du strict nécessaire : l'avant-bras vu depuis la paume va au bord de la zone permise.
            var actuel = Quaternion.Inverse(paume) * avantBras.normalized;
            var fr = flexion * Mathf.Deg2Rad;
            var rr = -radial * Mathf.Deg2Rad;
            var permis = new Vector3(Mathf.Sin(fr) * Mathf.Cos(rr) * m_Cote, Mathf.Sin(rr), Mathf.Cos(fr) * Mathf.Cos(rr));
            return paume * Quaternion.Inverse(Quaternion.FromToRotation(actuel, permis));
        }

        static float Exces(float x, float haut, float bas)
        {
            // Gêne douce à partir de la moitié de l'amplitude, forte au-delà de la limite.
            var part = x >= 0f ? x / haut : -x / bas;
            var gene = Mathf.Max(0f, part - 0.5f);
            var depasse = Mathf.Max(0f, part - 1f);
            return gene * gene * 0.6f + depasse * depasse * 12f + depasse * 2f;
        }

        static float Carre(float x) => x * x;
    }
}
