using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Place l'arme et les mains devant la caméra, sur écran plat : visée, recul, balancement, course, mur proche,
    /// rechargement et coup de couteau. Le corps du joueur suit ces mains, chez lui comme chez les autres.
    /// </summary>
    public sealed class TenueArme
    {
        /// <summary>Durée d'un coup de couteau, et moment où la lame arrive.</summary>
        public const float DureeCouteau = 0.42f;
        public const float ImpactCouteau = 0.13f;

        static readonly Vector3 k_PoigneePistolet = new(0.13f, -0.19f, 0.42f);
        static readonly Vector3 k_PoigneeFusil = new(0.13f, -0.19f, 0.2f);

        /// <summary>Sur un fusil, la main tourne autour de la poignée : vue de près, elle cacherait la mire.</summary>
        static readonly Quaternion k_MainFusil = Quaternion.Inverse(Quaternion.Euler(25f, 0f, 0f)) * Quaternion.Euler(10f, -45f, -20f);

        /// <summary>Recul de l'œil derrière la mire d'un fusil. Plus près, la main couvre la moitié de l'image.</summary>
        const float k_ReculOeilFusil = 0.2f;

        readonly ModeleCouteau m_Couteau;
        readonly Transform m_Bouche;
        Vector2 m_Inertie;
        float m_Course;
        float m_Retrait;
        float m_Coup;
        float m_VitesseCoup;
        float m_Pas;
        float m_Marche;
        float m_Duree;

        /// <summary>Gestes de rechargement en cours sur l'arme tenue.</summary>
        public Rechargement Rechargement { get; }

        /// <summary>Visée, de 0 (à la hanche) à 1 (œil derrière la mire).</summary>
        public float Visee { get; private set; }

        /// <summary>Sortie de l'arme, de 0 à 1. Elle ne tire qu'à 1.</summary>
        public float Sortie { get; private set; }

        /// <summary>Secondes depuis le début du coup de couteau, ou infini.</summary>
        public float TempsCouteau { get; private set; } = float.PositiveInfinity;
        public bool CouteauEnCours => TempsCouteau < DureeCouteau;

        /// <summary>Balancement vertical de la vue pendant la marche, en mètres.</summary>
        public float BalancementVue => Mathf.Sin(m_Pas * 2f) * 0.022f * m_Marche * (1f - Visee * 0.8f);

        public TenueArme(MondePartie monde, Transform parent)
        {
            Rechargement = new Rechargement(monde);
            m_Couteau = Object.Instantiate(monde.Contenu.couteau, parent);
            m_Couteau.gameObject.SetActive(false);
        }

        public void Sortir()
        {
            Rechargement.Interrompre();
            Sortie = 0f;
        }

        public void Poignarder()
        {
            Rechargement.Interrompre();
            TempsCouteau = 0f;
        }

        /// <summary>L'arme part vers l'arrière et se relève.</summary>
        public void Reculer(float recul) => m_VitesseCoup += recul;

        /// <param name="regard">Rotation de la vue pendant cette image, en degrés : l'arme suit avec un peu d'inertie.</param>
        /// <param name="vitesse">Vitesse au sol, en m/s.</param>
        public void Avancer(DonneesArme arme, bool viser, bool courir, Vector2 regard, float vitesse, bool auSol, float balancement, float dt)
        {
            m_Duree = dt;
            TempsCouteau += dt;
            Sortie = arme == null ? 0f : Mathf.MoveTowards(Sortie, 1f, dt / Mathf.Max(arme.dureeSortie, 0.01f));
            Visee = Mathf.MoveTowards(Visee, viser && !Rechargement.EnCours && !CouteauEnCours ? 1f : 0f, dt / 0.18f);
            m_Course = Mathf.MoveTowards(m_Course, courir ? 1f : 0f, dt / 0.22f);
            m_Inertie = Vector2.Lerp(m_Inertie, Vector2.ClampMagnitude(regard / Mathf.Max(dt, 0.001f) * 0.012f, 4f), 1f - Mathf.Exp(-14f * dt));

            // Ressort amorti : le recul est sec, le retour souple.
            m_VitesseCoup += (-m_Coup * 260f - m_VitesseCoup * 24f) * Mathf.Min(dt, 0.03f);
            m_Coup += m_VitesseCoup * Mathf.Min(dt, 0.03f);

            m_Marche = Mathf.MoveTowards(m_Marche, auSol ? Mathf.Clamp01(vitesse / 5f) * balancement : 0f, dt * 5f);
            m_Pas += Mathf.Min(vitesse, 6f) * dt * 2.1f;
        }

        /// <summary>Place l'arme et remplit les mains de la pose. La caméra est déjà à sa place.</summary>
        public void Placer(Transform camera, ArmeVue vue, ObjetTenu objet, Quaternion corps, ref PoseJoueur pose)
        {
            var modele = vue.Modele;
            var racine = modele.transform;
            var poignee = racine.InverseTransformPoint(modele.prise.position);
            var pistolet = vue.Donnees.famille == FamilleArme.Pistolet;

            // À la hanche, puis l'œil exactement derrière la mire.
            var hanche = pistolet ? k_PoigneePistolet : k_PoigneeFusil;
            var rotationHanche = Quaternion.Euler(0f, pistolet ? -2.5f : -4f, 0f);
            var rotationVisee = Quaternion.Inverse(Quaternion.Inverse(racine.rotation) * modele.visee.rotation);
            var positionVisee = Vector3.forward * (pistolet ? 0f : k_ReculOeilFusil)
                                - rotationVisee * racine.InverseTransformPoint(modele.visee.position);
            var visee = Mathf.SmoothStep(0f, 1f, Visee);
            var rotation = Quaternion.Slerp(rotationHanche, rotationVisee, visee);
            var main = Vector3.Lerp(hanche, positionVisee + rotationVisee * poignee, visee);

            // Tout le reste tourne et déplace l'arme autour de la poignée.
            var libre = 1f - visee * 0.85f;
            var recharge = Mathf.SmoothStep(0f, 1f, Rechargement.Poids);
            var course = Mathf.SmoothStep(0f, 1f, m_Course) * (1f - recharge);
            var basse = Mathf.SmoothStep(0f, 1f, 1f - Sortie) + (CouteauEnCours ? Mathf.Sin(TempsCouteau / DureeCouteau * Mathf.PI) * 0.7f : 0f);
            m_Retrait = Mathf.Lerp(m_Retrait, Retrait(camera, main.z + Longueur(modele, racine, poignee)), 1f - Mathf.Exp(-17f * m_Duree));

            rotation = Quaternion.Euler(
                m_Inertie.y * libre + course * (pistolet ? 25f : 18f) + basse * 45f - m_Coup * 4.5f - m_Retrait * 55f - recharge * (pistolet ? 14f : -6f),
                -m_Inertie.x * libre - course * (pistolet ? 12f : 48f),
                m_Inertie.x * libre * 0.5f - recharge * (pistolet ? 24f : -28f)) * rotation;
            main += new Vector3(
                Mathf.Sin(m_Pas) * 0.012f * m_Marche * libre - recharge * (pistolet ? 0.07f : 0.03f) - course * 0.03f,
                Mathf.Abs(Mathf.Cos(m_Pas)) * -0.012f * m_Marche * libre - basse * 0.28f - course * 0.05f + recharge * (pistolet ? 0.05f : 0.02f) - m_Retrait * 0.03f,
                -m_Coup * 0.035f - m_Retrait * (pistolet ? 0.14f : 0.06f));

            vue.Placer(camera.TransformPoint(main - rotation * poignee), camera.rotation * rotation);

            var droite = new Pose(modele.prise.position, modele.prise.rotation * (pistolet ? Quaternion.identity : k_MainFusil));
            var gauche = new Pose(modele.priseAvant.position, modele.priseAvant.rotation);
            Rechargement.PlacerMains(ref gauche, ref droite, Ceinture(pose.Pieds, camera, corps, -1f), Ceinture(pose.Pieds, camera, corps, 1f));
            (pose.TenuGauche, pose.TenuDroite) = Rechargement.Tenir(objet);
            pose.DoigtsDroite = new Vector2(m_Coup > 0.1f ? 1f : 0.35f, 1f);
            pose.DoigtsGauche = new Vector2(0.9f, 0.9f);

            m_Couteau.gameObject.SetActive(CouteauEnCours);
            if (CouteauEnCours)
            {
                gauche = Frappe(camera);
                Accrocher(m_Couteau, gauche);
                pose.TenuGauche = ObjetTenu.Couteau;
                pose.DoigtsGauche = Vector2.one;
            }

            pose.Arme = racine.position - pose.Pieds;
            pose.RotationArme = racine.rotation;
            (pose.MainGauche, pose.RotationGauche) = (gauche.position - pose.Pieds, gauche.rotation);
            (pose.MainDroite, pose.RotationDroite) = (droite.position - pose.Pieds, droite.rotation);
        }

        public void Cacher() => m_Couteau.gameObject.SetActive(false);

        /// <summary>Met la poignée d'un couteau dans une paume.</summary>
        public static void Accrocher(ModeleCouteau couteau, Pose paume)
        {
            var racine = couteau.transform;
            var rotation = paume.rotation * Quaternion.Inverse(Quaternion.Inverse(racine.rotation) * couteau.prise.rotation);
            racine.SetPositionAndRotation(paume.position - rotation * racine.InverseTransformPoint(couteau.prise.position), rotation);
        }

        /// <summary>Coup de taille de la main gauche, de l'extérieur vers le centre de la vue.</summary>
        Pose Frappe(Transform camera)
        {
            var part = TempsCouteau / DureeCouteau;
            var aller = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, part));
            var retour = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, part));
            var position = Vector3.Lerp(new Vector3(-0.38f, -0.14f, 0.3f), new Vector3(0.05f, -0.07f, 0.52f), aller);
            position = Vector3.Lerp(position, new Vector3(-0.22f, -0.5f, 0.25f), retour);
            var rotation = Quaternion.Slerp(Quaternion.Euler(-20f, -55f, 50f), Quaternion.Euler(5f, 55f, 70f), aller);
            return new Pose(camera.TransformPoint(position), camera.rotation * rotation);
        }

        /// <summary>Poche à munitions, sur la hanche.</summary>
        static Pose Ceinture(Vector3 pieds, Transform camera, Quaternion corps, float cote)
        {
            var hauteur = (camera.position.y - pieds.y) * 0.58f;
            return new Pose(pieds + Vector3.up * hauteur + corps * new Vector3(cote * 0.2f, 0f, 0.16f),
                corps * Quaternion.Euler(50f, 0f, -cote * 60f));
        }

        static float Longueur(ModeleArme modele, Transform racine, Vector3 poignee) =>
            racine.InverseTransformPoint(modele.bouche.position).z - poignee.z;

        /// <summary>Contre un mur, l'arme se relève au lieu de le traverser.</summary>
        static float Retrait(Transform camera, float longueur) =>
            Physics.Raycast(camera.position, camera.forward, out var mur, longueur, Couches.MasqueMap, QueryTriggerInteraction.Ignore)
                ? Mathf.Clamp01((longueur - mur.distance) / 0.45f)
                : 0f;
    }
}
