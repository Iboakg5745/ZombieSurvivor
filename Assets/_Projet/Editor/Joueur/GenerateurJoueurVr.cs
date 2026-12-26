using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Editeur
{
    /// <summary>Crée le prefab du joueur VR, son voile et son halo d'aide. À lancer avant le contenu du jeu.</summary>
    public static class GenerateurJoueurVr
    {
        public const string Chemin = "Assets/_Projet/Prefabs/Joueur/JoueurVr.prefab";
        const string k_Voile = "Assets/_Projet/Materiaux/VrVoile.mat";
        const string k_Repere = "Assets/_Projet/Materiaux/VrRepere.mat";
        const float k_TailleRepere = 0.05f;

        [MenuItem("Tools/Projet/Générer le joueur VR", priority = 14)]
        static void GenererDepuisMenu()
        {
            var session = SessionGeneration.DepuisMenu(new[] { Chemin, k_Voile, k_Repere });
            if (session != null)
                Generer(session);
        }

        /// <summary>Pour la ligne de commande : garde les fichiers retouchés à la main.</summary>
        public static void Generer() => Generer(new SessionGeneration());

        static void Generer(SessionGeneration session)
        {
            var voile = Materiau(session, k_Voile, "Projet/Vr/Voile", Color.white);
            var repere = Materiau(session, k_Repere, "Projet/Vr/Repere", new Color(1f, 0.72f, 0.3f, 0.75f));

            var racine = new GameObject("JoueurVr");
            var joueur = racine.AddComponent<JoueurVr>();
            var rideau = Forme(racine.transform, "Voile", PrimitiveType.Quad, voile);
            var halo = Forme(racine.transform, "Halo", PrimitiveType.Sphere, repere);
            halo.transform.localScale = Vector3.one * k_TailleRepere;
            halo.enabled = false;

            var champs = new SerializedObject(joueur);
            champs.FindProperty("m_Voile").objectReferenceValue = rideau.gameObject.AddComponent<VoileVr>();
            champs.FindProperty("m_Repere").objectReferenceValue = halo;
            champs.ApplyModifiedPropertiesWithoutUndo();
            session.Prefab(racine, Chemin);
        }

        static Material Materiau(SessionGeneration session, string chemin, string shader, Color couleur) =>
            session.Materiau(chemin, couleur, 0f, null, shader);

        static MeshRenderer Forme(Transform parent, string nom, PrimitiveType type, Material materiau)
        {
            var objet = GameObject.CreatePrimitive(type);
            objet.name = nom;
            objet.transform.SetParent(parent, false);
            Object.DestroyImmediate(objet.GetComponent<Collider>());
            var rendu = objet.GetComponent<MeshRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            rendu.lightProbeUsage = LightProbeUsage.Off;
            rendu.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return rendu;
        }
    }
}
