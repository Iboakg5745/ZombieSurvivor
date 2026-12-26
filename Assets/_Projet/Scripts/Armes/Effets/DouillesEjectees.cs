using UnityEngine;
using ZombieSurvivor.Coeur;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Armes
{
    /// <summary>
    /// Douilles qui sautent, rebondissent et restent un moment au sol. Un calcul simple suffit : un vrai corps physique
    /// par douille coûterait cher et pourrait pousser autre chose. Quand toutes servent, la plus ancienne repart.
    /// </summary>
    public sealed class DouillesEjectees : MonoBehaviour
    {
        const float k_DureeDisparition = 0.4f;

        [SerializeField, Range(4, 64)] int m_Nombre = 32;
        [Tooltip("Secondes avant de disparaître.")]
        [SerializeField, Min(1f)] float m_Duree = 9f;
        [SerializeField, Range(0f, 0.9f)] float m_Rebond = 0.36f;

        struct Douille
        {
            public Transform Objet;
            public MeshFilter Forme;
            public MeshRenderer Rendu;
            public Vector3 Centre; // milieu de l'étui, dans son propre repère
            public Vector3 Position;
            public Vector3 Vitesse;
            public Quaternion Rotation;
            public Quaternion Couchee;
            public Vector3 Axe;
            public float Tours; // degrés par seconde
            public float Rayon;
            public float Reste;
            public bool AuSol;
        }

        Douille[] m_Douilles;
        int m_Prochaine;

        /// <summary>Douilles visibles en ce moment.</summary>
        public int Visibles
        {
            get
            {
                var nombre = 0;
                for (var i = 0; m_Douilles != null && i < m_Douilles.Length; i++)
                    if (m_Douilles[i].Reste > 0f)
                        nombre++;
                return nombre;
            }
        }

        void Awake()
        {
            m_Douilles = new Douille[m_Nombre];
            for (var i = 0; i < m_Nombre; i++)
            {
                var objet = new GameObject("Douille");
                objet.transform.SetParent(transform, false);
                m_Douilles[i].Objet = objet.transform;
                m_Douilles[i].Forme = objet.AddComponent<MeshFilter>();
                m_Douilles[i].Rendu = objet.AddComponent<MeshRenderer>();
                m_Douilles[i].Rendu.enabled = false;
            }
        }

        void Update()
        {
            var temps = Time.deltaTime;
            for (var i = 0; i < m_Douilles.Length; i++)
                if (m_Douilles[i].Reste > 0f)
                    Avancer(ref m_Douilles[i], temps);
        }

        /// <summary>Lance une copie de l'étui du modèle, depuis sa fenêtre d'éjection.</summary>
        public void Ejecter(ModeleArme modele, Vector3 vitesseDuTireur)
        {
            if (modele == null || modele.douille == null || modele.ejection == null
                || !modele.douille.TryGetComponent(out MeshFilter source))
                return;

            ref var d = ref m_Douilles[m_Prochaine];
            m_Prochaine = (m_Prochaine + 1) % m_Douilles.Length;

            var limites = source.sharedMesh.bounds;
            d.Forme.sharedMesh = source.sharedMesh;
            d.Rendu.sharedMaterial = modele.douille.sharedMaterial;
            d.Centre = limites.center;
            d.Rayon = limites.extents.x;
            d.Position = modele.ejection.position;
            d.Rotation = modele.douille.transform.rotation;
            d.Vitesse = vitesseDuTireur + modele.ejection.right * Random.Range(1.9f, 2.8f) + Random.insideUnitSphere * 0.35f;
            d.Axe = Random.onUnitSphere;
            d.Tours = Random.Range(700f, 1500f);
            d.Reste = m_Duree;
            d.AuSol = false;
            d.Objet.localScale = Vector3.one;
            d.Rendu.enabled = true;
            Placer(ref d);
        }

        public void Effacer()
        {
            for (var i = 0; i < m_Douilles.Length; i++)
            {
                m_Douilles[i].Reste = 0f;
                m_Douilles[i].Rendu.enabled = false;
            }
        }

        void Avancer(ref Douille d, float temps)
        {
            d.Reste -= temps;
            if (d.Reste <= 0f)
            {
                d.Rendu.enabled = false;
                return;
            }
            if (d.Reste < k_DureeDisparition)
                d.Objet.localScale = Vector3.one * (d.Reste / k_DureeDisparition);

            if (d.AuSol)
            {
                if (Quaternion.Angle(d.Rotation, d.Couchee) > 0.5f)
                    d.Rotation = Quaternion.Slerp(d.Rotation, d.Couchee, 1f - Mathf.Exp(-22f * temps));
            }
            else
            {
                Voler(ref d, temps);
            }
            Placer(ref d);
        }

        void Voler(ref Douille d, float temps)
        {
            d.Vitesse += Physics.gravity * temps;
            d.Rotation = Quaternion.AngleAxis(d.Tours * temps, d.Axe) * d.Rotation;
            var trajet = d.Vitesse * temps;
            var longueur = trajet.magnitude;
            if (longueur < 1e-5f || !Physics.Raycast(d.Position, trajet, out var choc, longueur + d.Rayon, Couches.MasqueMap,
                    QueryTriggerInteraction.Ignore))
            {
                d.Position += trajet;
                return;
            }

            d.Position = choc.point + choc.normal * d.Rayon;
            var normale = Vector3.Project(d.Vitesse, choc.normal);
            d.Vitesse = (d.Vitesse - normale) * 0.6f - normale * m_Rebond;
            d.Tours *= 0.55f;
            d.Axe = Random.onUnitSphere;
            if (choc.normal.y < 0.6f || d.Vitesse.sqrMagnitude > 0.2f)
                return;

            d.AuSol = true;
            var axe = Vector3.ProjectOnPlane(d.Rotation * Vector3.forward, choc.normal);
            d.Couchee = Quaternion.LookRotation(axe.sqrMagnitude > 1e-4f ? axe : Vector3.ProjectOnPlane(Vector3.forward, choc.normal), choc.normal);
        }

        static void Placer(ref Douille d) =>
            d.Objet.SetPositionAndRotation(d.Position - d.Rotation * d.Centre * d.Objet.localScale.x, d.Rotation);
    }
}
