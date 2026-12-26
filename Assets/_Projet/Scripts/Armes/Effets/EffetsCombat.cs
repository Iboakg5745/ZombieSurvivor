using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Armes
{
    /// <summary>
    /// Tout ce qui se voit d'un combat : éclairs, fumée, balles, impacts, sang et douilles. Un seul exemplaire suffit
    /// pour toute la partie. Le nombre d'objets est fixé au départ : rien n'est créé ni détruit pendant le jeu.
    /// Purement visuel, aucune règle n'en dépend. Le prefab vient de Tools/Projet/Générer les armes/Effets.
    /// </summary>
    public sealed class EffetsCombat : MonoBehaviour
    {
        /// <summary>Dure un peu plus longtemps que l'éclair lui-même.</summary>
        const float k_DureeLumiere = 0.06f;

        /// <summary>Un éclair plus loin que ça d'un canon vient d'une autre arme.</summary>
        const float k_AuBoutDuCanon = 0.15f;

        /// <summary>Longueur du trait d'une balle pour une vitesse donnée. Doit rester égal au réglage des particules.</summary>
        public const float EtirementTrainee = 0.018f;

        [Header("Tir")]
        [SerializeField] ParticleSystem m_Eclairs;
        [SerializeField] ParticleSystem m_Flammes;
        [SerializeField] ParticleSystem m_Trainees;
        [SerializeField] ParticleSystem m_Fumee;

        [Header("Impacts")]
        [SerializeField] ParticleSystem m_Etincelles;
        [SerializeField] ParticleSystem m_Poussiere;
        [SerializeField] ParticleSystem m_Eclats;
        [SerializeField] ParticleSystem m_Marques;
        [SerializeField] ParticleSystem m_BrumeSang;
        [SerializeField] ParticleSystem m_GouttesSang;

        [Header("Lumière des tirs")]
        [SerializeField] Light[] m_Lumieres = System.Array.Empty<Light>();
        [SerializeField, Min(0f)] float m_IntensitePistolet = 5f;
        [SerializeField, Min(0f)] float m_IntensiteFusil = 9f;

        [Header("Douilles")]
        [SerializeField] DouillesEjectees m_Douilles;

        Transform[] m_PlacesLumiere; // gardées d'avance : la première lecture de « transform » alloue
        float[] m_ResteLumiere;
        float[] m_ForceLumiere;
        Transform[] m_Canons;
        Pose[] m_PosesCanons;
        ParticleSystem.Particle[] m_Particules;
        int m_ProchaineLumiere;

        void Awake()
        {
            m_ResteLumiere = new float[m_Lumieres.Length];
            m_ForceLumiere = new float[m_Lumieres.Length];
            m_PlacesLumiere = new Transform[m_Lumieres.Length];
            m_Canons = new Transform[m_Lumieres.Length];
            m_PosesCanons = new Pose[m_Lumieres.Length];
            m_Particules = new ParticleSystem.Particle[Mathf.Max(m_Eclairs.main.maxParticles, m_Flammes.main.maxParticles)];
            for (var i = 0; i < m_Lumieres.Length; i++)
            {
                m_PlacesLumiere[i] = m_Lumieres[i].transform;
                m_Lumieres[i].enabled = false;
            }
        }

        void Update()
        {
            for (var i = 0; i < m_Lumieres.Length; i++)
            {
                if (m_ResteLumiere[i] <= 0f)
                    continue;
                m_ResteLumiere[i] -= Time.deltaTime;
                var part = Mathf.Max(0f, m_ResteLumiere[i] / k_DureeLumiere);
                m_Lumieres[i].intensity = m_ForceLumiere[i] * part * part;
                m_Lumieres[i].enabled = part > 0f;
            }
        }

        /// <summary>
        /// Garde les éclairs au bout des canons pendant leurs quelques images, même si l'arme tourne vite.
        /// À appeler une fois par image, quand toutes les armes sont en place.
        /// </summary>
        public void SuivreLesCanons()
        {
            for (var i = 0; i < m_Canons.Length; i++)
            {
                if (m_ResteLumiere[i] <= 0f || m_Canons[i] == null)
                    continue;
                var avant = m_PosesCanons[i];
                var apres = m_PosesCanons[i] = new Pose(m_Canons[i].position, m_Canons[i].rotation);
                m_PlacesLumiere[i].position = Suivre(m_PlacesLumiere[i].position, avant, apres);
                Suivre(m_Eclairs, avant, apres);
                Suivre(m_Flammes, avant, apres);
            }
        }

        void Suivre(ParticleSystem systeme, in Pose avant, in Pose apres)
        {
            var nombre = systeme.GetParticles(m_Particules);
            for (var i = 0; i < nombre; i++)
            {
                var place = m_Particules[i].position;
                if ((place - avant.position).sqrMagnitude > k_AuBoutDuCanon * k_AuBoutDuCanon)
                    continue;
                m_Particules[i].position = Suivre(place, avant, apres);
                m_Particules[i].velocity = apres.rotation * (Quaternion.Inverse(avant.rotation) * m_Particules[i].velocity);
            }
            systeme.SetParticles(m_Particules, nombre);
        }

        static Vector3 Suivre(Vector3 place, in Pose avant, in Pose apres) =>
            apres.position + apres.rotation * (Quaternion.Inverse(avant.rotation) * (place - avant.position));

        /// <summary>Éclair, fumée et trait de la balle.</summary>
        /// <param name="canon">Sortie du canon.</param>
        /// <param name="direction">Direction du tir, de longueur 1.</param>
        /// <param name="distance">Trajet de la balle jusqu'à l'impact, ou jusqu'à la portée de l'arme.</param>
        public void Tir(DonneesArme arme, Transform canon, Vector3 direction, float distance)
        {
            var bouche = canon.position;
            var fusil = arme != null && arme.famille == FamilleArme.Fusil;
            var taille = fusil ? 1.55f : 1f;

            Emettre(m_Eclairs, bouche + direction * (0.03f * taille), Vector3.zero, Random.Range(0.17f, 0.25f) * taille,
                Random.Range(0.030f, 0.050f), Random.Range(0f, 360f));
            // Le sens de la vitesse donne celui de la flamme ; elle est trop brève pour vraiment avancer.
            Emettre(m_Flammes, bouche + direction * (0.015f * taille), direction, Random.Range(0.085f, 0.12f) * taille,
                Random.Range(0.030f, 0.045f), 0f);

            for (var i = fusil ? 3 : 2; i > 0; i--)
                Emettre(m_Fumee, bouche + direction * (0.06f * i), direction * Random.Range(0.5f, 1.7f) * taille + Hasard(0.22f),
                    Random.Range(0.07f, 0.13f) * taille, Random.Range(0.8f, 1.5f), Random.Range(0f, 360f));

            Trainee(bouche, direction, distance);
            Eclairer(canon, bouche + direction * 0.12f, fusil ? m_IntensiteFusil : m_IntensitePistolet);
        }

        /// <summary>Balle dans un mur ou dans le sol : poussière, fragments et trou.</summary>
        public void ImpactDecor(Vector3 point, Vector3 normale)
        {
            for (var i = 0; i < 3; i++)
                Emettre(m_Poussiere, point + normale * 0.03f, normale * Random.Range(0.5f, 1.8f) + Hasard(0.35f),
                    Random.Range(0.06f, 0.12f), Random.Range(0.5f, 1.1f), Random.Range(0f, 360f));
            for (var i = 0; i < 5; i++)
                Emettre(m_Eclats, point + normale * 0.02f, normale * Random.Range(1f, 3.4f) + Hasard(1.3f),
                    Random.Range(0.008f, 0.022f), Random.Range(0.35f, 0.7f), Random.Range(0f, 360f));
            for (var i = 0; i < 2; i++)
                Emettre(m_Etincelles, point + normale * 0.01f, normale * Random.Range(2f, 5f) + Hasard(2f),
                    Random.Range(0.007f, 0.012f), Random.Range(0.08f, 0.2f), 0f);

            var pose = Quaternion.AngleAxis(Random.Range(0f, 360f), normale) * Quaternion.LookRotation(-normale);
            var marque = new ParticleSystem.EmitParams
            {
                position = point + normale * 0.004f, // juste au-dessus de la surface, pour ne pas scintiller avec elle
                velocity = Vector3.zero,
                rotation3D = pose.eulerAngles,
                startSize = Random.Range(0.075f, 0.11f)
            };
            m_Marques.Emit(marque, 1);
        }

        /// <summary>Balle ou lame dans un corps : un peu de sang, davantage pour la tête.</summary>
        /// <param name="direction">Direction du coup, de longueur 1.</param>
        public void ImpactChair(Vector3 point, Vector3 direction, bool tete)
        {
            var force = tete ? 1.6f : 1f;
            for (var i = tete ? 4 : 2; i > 0; i--)
                Emettre(m_BrumeSang, point - direction * 0.02f, direction * Random.Range(-0.3f, 1.4f) + Hasard(0.45f * force),
                    Random.Range(0.08f, 0.13f) * force, Random.Range(0.25f, 0.45f), Random.Range(0f, 360f));
            for (var i = tete ? 14 : 6; i > 0; i--)
            {
                // Un tiers des gouttes revient vers le tireur, le reste suit la balle.
                var sens = i % 3 == 0 ? Random.Range(-1.4f, -0.4f) : Random.Range(0.8f, 3f) * force;
                Emettre(m_GouttesSang, point, direction * sens + Vector3.up * Random.Range(0.1f, 1.3f) + Hasard(0.9f * force),
                    Random.Range(0.008f, 0.020f), Random.Range(0.45f, 0.8f), 0f);
            }
        }

        /// <summary>Jette l'étui tiré hors de l'arme. Sans effet si le modèle n'en a pas.</summary>
        public void Douille(ModeleArme modele, Vector3 vitesseDuTireur) => m_Douilles.Ejecter(modele, vitesseDuTireur);

        /// <summary>Retire tout d'un coup, pour une nouvelle partie.</summary>
        public void Effacer()
        {
            Vider(m_Eclairs);
            Vider(m_Flammes);
            Vider(m_Trainees);
            Vider(m_Fumee);
            Vider(m_Etincelles);
            Vider(m_Poussiere);
            Vider(m_Eclats);
            Vider(m_Marques);
            Vider(m_BrumeSang);
            Vider(m_GouttesSang);
            for (var i = 0; i < m_Lumieres.Length; i++)
            {
                m_ResteLumiere[i] = 0f;
                m_Lumieres[i].enabled = false;
            }
            m_Douilles.Effacer();
        }

        /// <summary>Trait rapide de la bouche à l'impact, qui ne dépasse jamais derrière le canon.</summary>
        void Trainee(Vector3 bouche, Vector3 direction, float distance)
        {
            if (distance < 2f)
                return;
            var longueur = Mathf.Min(4f, distance * 0.45f);
            var vitesse = longueur / EtirementTrainee;
            Emettre(m_Trainees, bouche + direction * longueur, direction * vitesse, 0.022f, (distance - longueur) / vitesse, 0f);
        }

        void Eclairer(Transform canon, Vector3 position, float force)
        {
            if (m_Lumieres.Length == 0)
                return;
            var i = m_ProchaineLumiere;
            m_ProchaineLumiere = (i + 1) % m_Lumieres.Length;
            m_ResteLumiere[i] = k_DureeLumiere;
            m_ForceLumiere[i] = force;
            m_Canons[i] = canon;
            m_PosesCanons[i] = new Pose(canon.position, canon.rotation);
            m_PlacesLumiere[i].position = position;
            m_Lumieres[i].intensity = force;
            m_Lumieres[i].enabled = true;
        }

        static void Emettre(ParticleSystem systeme, Vector3 position, Vector3 vitesse, float taille, float duree, float rotation) =>
            systeme.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = vitesse,
                startSize = taille,
                startLifetime = duree,
                rotation = rotation
            }, 1);

        static void Vider(ParticleSystem systeme) => systeme.Clear(false);

        static Vector3 Hasard(float force) => Random.insideUnitSphere * force;
    }
}
