using System;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Soldat complet déduit d'une <see cref="PoseJoueur"/> : la tête et les mains sont exactes, le reste suit. Le même
    /// calcul sert pour soi et pour les autres, en VR comme sur écran plat. Rien n'est alloué après <see cref="Preparer"/>.
    /// </summary>
    public sealed class CorpsHumain : CorpsJoueur
    {
        [Serializable]
        public struct Tenue
        {
            [Tooltip("Tête, cou et coiffe.")] public Mesh tete;
            [Tooltip("Couleurs, composées par AspectPersonnage.")] public uint aspect;
        }

        const float k_TailleMin = 0.80f;
        const float k_TailleMax = 1.12f;

        /// <summary>Hauteur des yeux assis au sol, à la taille du modèle.</summary>
        const float k_YeuxAuSol = 0.88f;

        /// <summary>Son propre buste descend d'autant sous sa tête, assis au sol, pour dégager la vue.</summary>
        const float k_EnfoncementAuSol = 0.16f;

        [SerializeField] BanqueAnimations m_Animations;
        [SerializeField] Transform m_Corps;
        [SerializeField] SkinnedMeshRenderer m_RenduCorps;
        [SerializeField] SkinnedMeshRenderer m_RenduTete;
        [SerializeField] Transform[] m_Os = Array.Empty<Transform>();
        [Tooltip("Os qui répartissent la torsion des bras sur les manches : haut du bras, milieu et bas de l'avant-bras, à gauche puis à droite.")]
        [SerializeField] Transform[] m_Torsions = Array.Empty<Transform>();
        [SerializeField] MainJoueur m_DoigtsGauche;
        [SerializeField] MainJoueur m_DoigtsDroite;
        [Tooltip("Repère de la paume par rapport à l'os de la main, au repos.")]
        [SerializeField] Pose m_ReposPaumeGauche;
        [SerializeField] Pose m_ReposPaumeDroite;
        [SerializeField] Transform m_PaumeGauche;
        [SerializeField] Transform m_PaumeDroite;
        [SerializeField] Transform m_Sommet;
        [Tooltip("Point entre les deux yeux, au repos.")]
        [SerializeField] Vector3 m_Yeux;
        [SerializeField] Tenue[] m_Tenues = Array.Empty<Tenue>();

        readonly PoseHumaine m_Pose = new();
        SqueletteHumain m_Squelette;
        TroncJoueur m_Tronc;
        BrasJoueur m_BrasGauche;
        BrasJoueur m_BrasDroit;
        JambesJoueur m_Jambes;
        LampeTorse m_Lampe;

        bool m_Soi;
        bool m_Connu;
        Vector3 m_Pieds;
        float m_Lacet;
        bool m_Tourne;
        float m_Debout;
        float m_AuSol;
        float m_Recul;

        public override Transform Sommet => m_Sommet;

        /// <summary>Nombre de tenues différentes.</summary>
        public int NombreTenues => m_Tenues.Length;

        /// <summary>Angles du poignet dessiné : flexion, écart côté pouce, torsion de l'avant-bras.</summary>
        public Vector3 Poignet(bool gauche) => (gauche ? m_BrasGauche : m_BrasDroit).Poignet;

        public override Transform Paume(bool gauche) => gauche ? m_PaumeGauche : m_PaumeDroite;

        void Awake() => Initialiser();

        void Initialiser()
        {
            if (m_Squelette != null)
                return;
            m_Squelette = new SqueletteHumain(m_Os);
            m_Tronc = new TroncJoueur(m_Squelette);
            m_BrasGauche = new BrasJoueur(m_Squelette, true, m_ReposPaumeGauche);
            m_BrasDroit = new BrasJoueur(m_Squelette, false, m_ReposPaumeDroite);
            m_Jambes = new JambesJoueur(m_Squelette, new SqueletteHumain(m_Os), m_Animations);
        }

        public override void Preparer(bool soi, int apparence)
        {
            Initialiser();
            m_Soi = soi;
            var tenue = m_Tenues[(apparence % m_Tenues.Length + m_Tenues.Length) % m_Tenues.Length];
            m_RenduTete.sharedMesh = tenue.tete;
            m_RenduTete.SetShaderUserValue(tenue.aspect);
            m_RenduCorps.SetShaderUserValue(tenue.aspect);
            // Sa propre tête n'est jamais dessinée devant la caméra, mais elle porte toujours son ombre.
            m_RenduTete.shadowCastingMode = soi ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            m_RenduCorps.forceMeshLod = (short)(soi ? 0 : -1); // vu de tout près
            if (m_Lampe == null)
            {
                m_Lampe = new GameObject("Lampe de poitrine").AddComponent<LampeTorse>();
                m_Lampe.transform.SetParent(transform, false);
                m_Lampe.Preparer(soi);
            }
            Oublier();
            m_Debout = 0f;
        }

        void Oublier()
        {
            m_Connu = false;
            m_Tronc.Oublier();
            m_BrasGauche.Oublier();
            m_BrasDroit.Oublier();
            m_Jambes.Oublier();
            m_DoigtsGauche.Oublier();
            m_DoigtsDroite.Oublier();
        }

        public override void Appliquer(in PoseJoueur pose, bool aTerre, float dt)
        {
            Initialiser();
            dt = dt > 0f ? Mathf.Min(dt, 0.1f) : 0f;
            if (m_Lampe != null)
                m_Lampe.Montrer(pose, dt);

            var pieds = MembreHumain.Valide(pose.Pieds, m_Pieds, 1e5f);
            var tete = MembreHumain.Valide(pose.Tete, new Vector3(0f, 1.65f, 0f), 6f);
            var gauche = MembreHumain.Valide(pose.MainGauche, tete + Vector3.down * 0.7f, 8f);
            var droite = MembreHumain.Valide(pose.MainDroite, tete + Vector3.down * 0.7f, 8f);
            var rotationTete = MembreHumain.Valide(pose.RotationTete);
            var rotationGauche = MembreHumain.Valide(pose.RotationGauche);
            var rotationDroite = MembreHumain.Valide(pose.RotationDroite);
            var lacet = pose.Lacet > -1e5f && pose.Lacet < 1e5f ? pose.Lacet : m_Lacet;

            // Téléportation ou réapparition : repartir de zéro au lieu de courir d'un bout à l'autre de la carte.
            if (m_Connu && (pieds - m_Pieds).sqrMagnitude > 4f)
                Oublier();
            var premier = !m_Connu;
            var deplacement = premier || dt <= 0f ? Vector3.zero : (pieds - m_Pieds) / dt;
            if (premier)
            {
                m_Lacet = lacet;
                m_AuSol = aTerre ? 1f : 0f;
                m_Tourne = false;
                m_Recul = 0f;
            }
            m_Connu = true;
            m_Pieds = pieds;

            var taille = Taille(tete.y, aTerre || pose.A(Posture.Accroupi) || pose.A(Posture.EnLAir), dt);
            m_AuSol = Mathf.MoveTowards(m_AuSol, aTerre ? 1f : 0f, dt / 0.45f);
            var auSol = MembreHumain.Doux(0f, 1f, m_AuSol);
            tete.y = Mathf.Max(tete.y, 0.16f);
            if (m_Soi)
                auSol *= MembreHumain.Doux(1.35f, 1.0f, tete.y / taille); // sa vraie tête est restée haute : à genoux, pas assis
            else
            {
                // Les autres le voient assis au sol, même s'il est debout dans la vraie vie : tout descend, mains comprises.
                var descend = Vector3.up * (Mathf.Min(0f, k_YeuxAuSol * taille - tete.y) * auSol);
                tete += descend;
                gauche += descend;
                droite += descend;
            }

            m_Jambes.Mesurer(Vers(deplacement, m_Lacet) / taille, dt);
            Pivoter(lacet, dt);

            // Repère du personnage : au sol sous le joueur, tourné comme son bassin, à la taille du modèle.
            var versCorps = Quaternion.Euler(0f, -m_Lacet, 0f);
            var echelle = 1f / taille;
            var rTete = versCorps * rotationTete;
            var pTete = versCorps * tete * echelle - rTete * (m_Yeux - m_Squelette.repos[(int)OsHumain.Tete]);
            var pGauche = versCorps * gauche * echelle;
            var pDroite = versCorps * droite * echelle;

            var course = Mathf.Clamp(m_Jambes.Vitesse.y / 3f, -0.4f, 1f);
            var recul = Reculer(rTete, auSol, dt);
            m_Tronc.Resoudre(m_Pose, pTete + recul, rTete, pGauche, pDroite, course, auSol, dt);
            m_BrasGauche.Resoudre(m_Pose, pGauche, versCorps * rotationGauche, dt);
            m_BrasDroit.Resoudre(m_Pose, pDroite, versCorps * rotationDroite, dt);
            m_Jambes.Resoudre(m_Pose, pieds, m_Lacet, taille, m_Tronc.Descente, pose.A(Posture.EnLAir) && !aTerre, auSol, dt);

            Ecrire(pieds, taille, pTete, tete);
            m_DoigtsGauche.Fermer(pose.DoigtsGauche, pose.TenuGauche != ObjetTenu.Rien, dt);
            m_DoigtsDroite.Fermer(pose.DoigtsDroite, pose.TenuDroite != ObjetTenu.Rien, dt);
        }

        static Vector2 Vers(in Vector3 monde, float lacet)
        {
            var v = Quaternion.Euler(0f, -lacet, 0f) * monde;
            return Vector2.ClampMagnitude(new Vector2(v.x, v.z), 9f);
        }

        /// <summary>
        /// Taille du corps d'après la plus grande hauteur d'yeux observée debout. Elle monte vite et redescend très
        /// lentement : s'accroupir plie les genoux, au lieu de rapetisser le soldat.
        /// </summary>
        float Taille(float yeux, bool baisse, float dt)
        {
            if (m_Debout <= 0f)
                m_Debout = Mathf.Clamp(yeux, 1.55f, 1.85f);
            else if (!baisse)
                m_Debout = yeux > m_Debout
                    ? Mathf.Lerp(m_Debout, yeux, MembreHumain.Suivre(4f, dt))
                    : Mathf.MoveTowards(m_Debout, yeux, dt * 0.004f);
            var taille = Mathf.Clamp(m_Debout / m_Yeux.y, k_TailleMin, k_TailleMax);
            m_Debout = taille * m_Yeux.y;
            return taille;
        }

        /// <summary>
        /// Le bassin suit la direction du joueur. À l'arrêt, il laisse d'abord tourner la tête et le buste, puis pivote
        /// par petits pas.
        /// </summary>
        void Pivoter(float lacet, float dt)
        {
            var ecart = Mathf.DeltaAngle(m_Lacet, lacet);
            var bouge = m_Jambes.Vitesse.sqrMagnitude > 0.16f;
            if (Mathf.Abs(ecart) > 85f)
                m_Lacet = Mathf.Repeat(lacet - Mathf.Sign(ecart) * 85f, 360f);
            m_Tourne = bouge || Mathf.Abs(ecart) > (m_Tourne ? 3f : 42f);
            if (m_Tourne)
                m_Lacet = Mathf.Repeat(Mathf.LerpAngle(m_Lacet, lacet, MembreHumain.Suivre(bouge ? 14f : 8f, dt)), 360f);
        }

        /// <summary>
        /// Pour soi seulement : le buste recule, davantage quand on baisse les yeux, pour ne pas boucher la vue ni
        /// montrer l'intérieur du col. Assis au sol, il s'enfonce aussi : les mains et l'arme restent devant le ventre.
        /// </summary>
        Vector3 Reculer(in Quaternion rTete, float auSol, float dt)
        {
            if (!m_Soi)
                return Vector3.zero;
            var avant = rTete * Vector3.forward;
            var plat = avant - rTete * Vector3.up * avant.y;
            plat.y = 0f;
            m_Recul = Mathf.Lerp(m_Recul, 0.045f + 0.085f * MembreHumain.Doux(0.15f, 0.95f, -avant.y), MembreHumain.Suivre(12f, dt));
            var recul = Vector3.down * (k_EnfoncementAuSol * auSol);
            return plat.sqrMagnitude > 1e-6f ? recul - plat.normalized * m_Recul : recul;
        }

        void Ecrire(in Vector3 pieds, float taille, in Vector3 pTete, in Vector3 tete)
        {
            var tourne = Quaternion.Euler(0f, m_Lacet, 0f);
            m_Corps.SetPositionAndRotation(pieds, tourne);
            m_Corps.localScale = Vector3.one * taille;
            m_Squelette.Ecrire(m_Pose);

            // Tête exacte même quand le buste est reculé : l'écart passe dans le cou.
            var cou = (int)OsHumain.Cou;
            m_Os[cou + 1].localPosition = Quaternion.Inverse(m_Squelette.rotations[cou]) * (pTete - m_Squelette.positions[cou]);

            for (var i = 0; i < 2; i++)
            {
                var bras = i == 0 ? m_BrasGauche : m_BrasDroit;
                m_Torsions[i * 3].localRotation = Quaternion.AngleAxis(-bras.TorsionBras, bras.AxeBras);
                m_Torsions[i * 3 + 1].localRotation = Quaternion.AngleAxis(bras.Torsion * 0.5f, bras.AxeAvantBras);
                m_Torsions[i * 3 + 2].localRotation = Quaternion.AngleAxis(bras.Torsion * 0.95f, bras.AxeAvantBras);
                var paume = bras.Paume;
                (i == 0 ? m_PaumeGauche : m_PaumeDroite).SetPositionAndRotation(pieds + tourne * (paume.position * taille), tourne * paume.rotation);
            }
            m_Sommet.SetPositionAndRotation(pieds + tete + Vector3.up * (0.34f * taille), tourne);
        }
    }
}
