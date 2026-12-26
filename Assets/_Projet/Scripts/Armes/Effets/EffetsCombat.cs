using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Armes
{
    /// <summary>
    /// Tout ce qui se voit d'un combat : éclairs, fumée, balles, impacts, explosions, sang et douilles. Un seul exemplaire
    /// suffit pour toute la partie. Le nombre d'objets est fixé au départ : rien n'est créé ni détruit pendant le jeu.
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
        float[] m_DureeLumiere;
        float[] m_ForceLumiere;
        float m_PorteeTir;
        Transform[] m_Canons;
        Pose[] m_PosesCanons;
        ParticleSystem.Particle[] m_Particules;
        int m_ProchaineLumiere;

        void Awake()
        {
            m_ResteLumiere = new float[m_Lumieres.Length];
            m_DureeLumiere = new float[m_Lumieres.Length];
            m_ForceLumiere = new float[m_Lumieres.Length];
            m_PorteeTir = m_Lumieres.Length > 0 ? m_Lumieres[0].range : 0f;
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
                var part = Mathf.Max(0f, m_ResteLumiere[i] / m_DureeLumiere[i]);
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
            Eclairer(canon, bouche + direction * 0.12f, fusil ? m_IntensiteFusil : m_IntensitePistolet, m_PorteeTir, k_DureeLumiere);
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

        /// <summary>Éclair, gerbe de terre, éclats et fumée.</summary>
        /// <param name="taille">1 pour une grenade.</param>
        public void Exploser(Vector3 centre, float taille)
        {
            var haut = centre + Vector3.up * (0.35f * taille);
            Emettre(m_Eclairs, haut, Vector3.zero, 3.4f * taille, 0.07f, Random.Range(0f, 360f));
            for (var i = 0; i < 5; i++)
                Emettre(m_Eclairs, haut + Hasard(0.5f * taille), Vector3.up * Random.Range(1f, 4f) + Hasard(2f),
                    Random.Range(0.9f, 1.7f) * taille, Random.Range(0.10f, 0.22f), Random.Range(0f, 360f));
            for (var i = 0; i < 9; i++)
                Emettre(m_Fumee, haut + Hasard(0.6f * taille), (Vector3.up * Random.Range(1.5f, 5f) + Hasard(3.2f)) * taille,
                    Random.Range(0.35f, 0.6f) * taille, Random.Range(1.4f, 2.8f), Random.Range(0f, 360f));
            for (var i = 0; i < 14; i++)
            {
                // Une couronne de poussière part au ras du sol.
                var angle = i * Mathf.PI / 7f + Random.Range(-0.2f, 0.2f);
                var sens = new Vector3(Mathf.Cos(angle), Random.Range(0.1f, 0.9f), Mathf.Sin(angle));
                Emettre(m_Poussiere, centre + sens * 0.4f, sens * (Random.Range(3f, 8f) * taille), Random.Range(0.25f, 0.45f) * taille,
                    Random.Range(0.9f, 1.8f), Random.Range(0f, 360f));
            }
            for (var i = 0; i < 26; i++)
                Emettre(m_Eclats, haut, Vector3.up * Random.Range(2.5f, 8f) + Hasard(4.5f), Random.Range(0.03f, 0.09f),
                    Random.Range(0.8f, 1.5f), Random.Range(0f, 360f));
            for (var i = 0; i < 18; i++)
                Emettre(m_Etincelles, haut, Vector3.up * Random.Range(1f, 5f) + Hasard(9f), Random.Range(0.015f, 0.03f), Random.Range(0.25f, 0.6f), 0f);
            Eclairer(null, haut + Vector3.up * 0.5f, 26f * taille, 16f * taille, 0.22f);
        }

        /// <summary>Coup qui part d'un tube fixe : mortier, fusil d'un leurre.</summary>
        /// <param name="taille">1 pour un canon.</param>
        public void Souffle(Vector3 bouche, Vector3 direction, float taille)
        {
            Emettre(m_Eclairs, bouche + direction * (0.1f * taille), Vector3.zero, Random.Range(0.9f, 1.2f) * taille, Random.Range(0.04f, 0.06f), Random.Range(0f, 360f));
            Emettre(m_Flammes, bouche, direction, Random.Range(0.4f, 0.5f) * taille, Random.Range(0.04f, 0.06f), 0f);
            for (var i = 1; i <= 4; i++)
                Emettre(m_Fumee, bouche + direction * (0.15f * i * taille), direction * (Random.Range(1f, 3.5f) * taille) + Hasard(0.5f * taille),
                    Random.Range(0.2f, 0.35f) * taille, Random.Range(1f, 1.8f), Random.Range(0f, 360f));
            Eclairer(null, bouche + direction * 0.3f, 16f * taille, m_PorteeTir, k_DureeLumiere);
        }

        /// <summary>Une bouffée qui s'élève : mèche, fusée.</summary>
        public void Fumer(Vector3 position, float taille) => Emettre(m_Fumee, position, Vector3.up * 0.3f + Hasard(0.15f), taille,
            Random.Range(0.6f, 1.1f), Random.Range(0f, 360f));

        /// <summary>Quelque chose apparaît ou disparaît ici.</summary>
        public void Nuage(Vector3 position, float taille)
        {
            for (var i = 0; i < 8; i++)
                Emettre(m_Fumee, position + Hasard(0.4f * taille), Vector3.up * 0.6f + Hasard(1.2f * taille), Random.Range(0.2f, 0.35f) * taille,
                    Random.Range(1f, 1.8f), Random.Range(0f, 360f));
        }

        /// <summary>Planche arrachée : éclats de bois et poussière.</summary>
        public void Briser(Vector3 position)
        {
            for (var i = 0; i < 10; i++)
                Emettre(m_Eclats, position + Hasard(0.35f), Vector3.up * Random.Range(0.2f, 1.6f) + Hasard(2.2f), Random.Range(0.02f, 0.06f),
                    Random.Range(0.5f, 0.9f), Random.Range(0f, 360f));
            for (var i = 0; i < 3; i++)
                Emettre(m_Poussiere, position + Hasard(0.3f), Hasard(0.7f), Random.Range(0.08f, 0.15f), Random.Range(0.5f, 1f), Random.Range(0f, 360f));
        }

        /// <summary>Étincelles d'un arc électrique ou d'un coup de marteau, avec leur lueur.</summary>
        public void Etinceler(Vector3 position, int nombre)
        {
            for (var i = 0; i < nombre; i++)
                Emettre(m_Etincelles, position, Vector3.up * Random.Range(0.3f, 2f) + Hasard(2.6f), Random.Range(0.008f, 0.016f), Random.Range(0.15f, 0.4f), 0f);
            Eclairer(null, position, 2.5f, 5f, 0.05f);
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

        /// <param name="canon">Canon que la lumière suit, ou null si elle reste en place.</param>
        void Eclairer(Transform canon, Vector3 position, float force, float portee, float duree)
        {
            if (m_Lumieres.Length == 0)
                return;
            var i = m_ProchaineLumiere;
            m_ProchaineLumiere = (i + 1) % m_Lumieres.Length;
            m_ResteLumiere[i] = m_DureeLumiere[i] = duree;
            m_ForceLumiere[i] = force;
            m_Canons[i] = canon;
            if (canon != null)
                m_PosesCanons[i] = new Pose(canon.position, canon.rotation);
            m_PlacesLumiere[i].position = position;
            m_Lumieres[i].range = portee;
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
