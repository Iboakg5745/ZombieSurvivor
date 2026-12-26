using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// En VR, montre les mêmes menus sur un panneau posé devant le joueur, et les fait commander par les manettes.
    /// Le panneau ne suit pas la tête : il se place à son ouverture, puis reste fixe dans l'espace du joueur.
    /// </summary>
    public sealed class PanneauMenuVr : MonoBehaviour
    {
        const float k_Distance = 1.7f;
        const float k_DistanceMinimale = 0.6f;
        const float k_Largeur = 1.92f;
        const float k_Hauteur = 1.08f;

        /// <summary>Le milieu du panneau est un peu sous les yeux : la nuque reste au repos.</summary>
        const float k_SousLesYeux = 0.12f;

        /// <summary>Directions essayées quand le décor gêne, en degrés autour du regard.</summary>
        static readonly float[] s_Ecarts = { 0f, -25f, 25f, -50f, 50f };

        static readonly int s_Image = Shader.PropertyToID("_BaseMap");

        [SerializeField] MaitreDuJeu m_Jeu;
        [SerializeField] Menus m_Menus;
        [SerializeField] UIDocument m_Document;
        [SerializeField] MeshRenderer m_Quad;
        [SerializeField] Mesh m_Trait;
        [SerializeField] Material m_MateriauRayon;

        readonly InputAction m_Suivi = new("Suivi tête", binding: "<XRHMD>/centerEyeRotation");
        PanelSettings m_Reglages;
        RenderTexture m_Texture;
        PointeurPanneau m_Pointeur;
        RayonMain[] m_Mains;
        RayonMain m_Commande;
        EtatJeu m_Etat;
        InputSettings.BackgroundBehavior m_ArrierePlan;
        bool m_APlacer;

        /// <summary>Le panneau est visible dans le monde.</summary>
        public bool Visible => m_Quad.enabled;

        void Awake()
        {
            // Une copie : l'asset n'est jamais modifié en jouant, et l'affichage du jeu garde ses propres réglages.
            m_Reglages = Instantiate(m_Document.panelSettings);
            m_Reglages.sortingOrder = 1f;
            m_Document.panelSettings = m_Reglages;
            m_Quad.enabled = false;
            // Après le voile rouge des blessures, qui rendrait les menus illisibles. Sur l'asset, URP annulerait ce réglage.
            m_Quad.material.renderQueue = (int)RenderQueue.Overlay + 100;
        }

        void Update()
        {
            var vr = m_Jeu.Origine.EnVr;
            if (vr != (m_Texture != null))
                Basculer(vr);
            if (!vr)
                return;

            var montrer = m_Menus.Actuel != null;
            if (montrer && !m_Quad.enabled || m_Etat != m_Jeu.Etat || m_Jeu.Commandes.Pause.WasPressedThisFrame())
                m_APlacer = true; // la touche du menu ramène aussi le panneau devant soi
            m_Etat = m_Jeu.Etat;
            var rotation = m_Suivi.ReadValue<Quaternion>();
            if (montrer && m_APlacer && Quaternion.Dot(rotation, rotation) > 0.5f)
                Placer();
            m_Quad.enabled = montrer;
            Pointer(montrer);
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                Basculer(false);
            m_Suivi.Dispose();
            Destroy(m_Reglages);
            if (m_Quad != null)
                Destroy(m_Quad.material);
        }

        void Basculer(bool vr)
        {
            if (vr)
            {
                m_Texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Menus VR", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8
                };
                m_Reglages.clearColor = true;
                m_Reglages.colorClearValue = new Color(0.05f, 0.065f, 0.08f, 1f).linear; // la texture attend une couleur linéaire
                m_Reglages.targetTexture = m_Texture;
                m_Reglages.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN)); // la souris du PC ne vise plus rien
                m_Quad.material.SetTexture(s_Image, m_Texture);
                m_Pointeur = new PointeurPanneau(m_Menus.Racine, m_Quad.transform);
                m_Mains = new[]
                {
                    new RayonMain(false, m_Jeu.Origine.transform, m_Trait, m_MateriauRayon),
                    new RayonMain(true, m_Jeu.Origine.transform, m_Trait, m_MateriauRayon)
                };
                m_Commande = m_Mains[0];
                m_Quad.transform.SetParent(m_Jeu.Origine.transform, false);
                m_Suivi.Enable();
                m_APlacer = true;
                // Avec Link, la fenêtre du PC n'a pas toujours le focus : les manettes doivent marcher quand même.
                m_ArrierePlan = InputSystem.settings.backgroundBehavior;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                return;
            }

            InputSystem.settings.backgroundBehavior = m_ArrierePlan;
            m_Suivi.Disable();
            m_Pointeur.Quitter();
            m_Pointeur = null;
            foreach (var main in m_Mains)
            {
                main.Cacher();
                main.Dispose();
            }
            m_Quad.enabled = false;
            m_Reglages.SetScreenToPanelSpaceFunction3D(null); // rend la souris ; la version sans « 3D » refuse null
            m_Reglages.targetTexture = null;
            m_Reglages.clearColor = false;
            m_Texture.Release();
            Destroy(m_Texture);
            m_Texture = null;
        }

        void Placer()
        {
            m_APlacer = false;
            var tete = m_Jeu.Origine.Camera.transform;
            var devant = Vector3.ProjectOnPlane(tete.forward, Vector3.up).normalized;
            if (devant == Vector3.zero)
                devant = Vector3.ProjectOnPlane(tete.up, Vector3.up).normalized; // il regarde ses pieds

            // Près d'un mur, le panneau s'approche ou se décale. Il rétrécit d'autant : il paraît toujours de la même taille.
            for (var distance = k_Distance; distance > k_DistanceMinimale; distance -= 0.1f)
            {
                foreach (var ecart in s_Ecarts)
                {
                    if (Essayer(tete.position, Quaternion.Euler(0f, ecart, 0f) * devant, distance))
                        return;
                }
            }
            Essayer(tete.position, devant, k_DistanceMinimale);
        }

        /// <summary>Pose le panneau. Faux si le décor le traverse ou le cache.</summary>
        bool Essayer(Vector3 yeux, Vector3 devant, float distance)
        {
            var taille = distance / k_Distance;
            var place = yeux + devant * distance + Vector3.down * (k_SousLesYeux * taille);
            var sens = Quaternion.LookRotation(devant);
            m_Quad.transform.SetPositionAndRotation(place, sens);
            m_Quad.transform.localScale = new Vector3(k_Largeur * taille, k_Hauteur * taille, 1f);
            return !Physics.CheckBox(place, new Vector3(k_Largeur, k_Hauteur, 0.05f) * (taille * 0.5f), sens, Couches.MasqueMap, QueryTriggerInteraction.Ignore)
                   && !Physics.Linecast(yeux, place, Couches.MasqueMap, QueryTriggerInteraction.Ignore);
        }

        void Pointer(bool montrer)
        {
            foreach (var main in m_Mains)
            {
                if (!main.Lire() || !montrer)
                {
                    main.Cacher();
                    if (main == m_Commande)
                        m_Pointeur.Quitter();
                    continue;
                }
                if (main.DebutTir && main != m_Commande)
                {
                    // Tirer avec l'autre main lui donne la commande, et ce premier appui compte.
                    m_Pointeur.Quitter();
                    m_Commande = main;
                }
                var touche = m_Pointeur.Toucher(main.Rayon, out var distance, out _);
                main.Dessiner(touche ? distance : -1f, main == m_Commande, m_Jeu.Joueur == null);
                if (main == m_Commande)
                    m_Pointeur.Viser(main.Rayon, main.Gachette);
            }
        }
    }
}
