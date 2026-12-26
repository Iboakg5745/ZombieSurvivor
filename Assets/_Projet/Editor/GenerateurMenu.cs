using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Interface;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Rendu;

namespace ZombieSurvivor.Editeur
{
    /// <summary>Génère la scène du menu principal, avec un décor provisoire.</summary>
    public static class GenerateurMenu
    {
        public const string CheminScene = "Assets/_Projet/Scenes/Menu.unity";
        const string k_CheminPanneau = "Assets/_Projet/UI/PanneauEcran.asset";
        const string k_CheminPanneauMonde = "Assets/_Projet/UI/PanneauMonde.asset";
        const string k_DossierMateriaux = "Assets/_Projet/Materiaux";

        [MenuItem("Tools/Projet/Générer la scène du menu", priority = 20)]
        static void GenererDepuisMenu()
        {
            // « Ne pas enregistrer » est une réponse valable : les changements ouverts sont alors abandonnés.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (new RegistreGeneration().ModifieALaMain(CheminScene) && !EditorUtility.DisplayDialog(
                    "Scène modifiée à la main",
                    $"{CheminScene} a changé depuis sa dernière génération. La régénérer effacera ces changements.",
                    "Écraser", "Annuler"))
                return;

            Ecrire();
        }

        /// <summary>Génération sans question : refuse de perdre un changement au lieu de demander.</summary>
        /// <param name="ecraser">Autorise l'écrasement d'une scène modifiée à la main.</param>
        public static void Generer(bool ecraser = false)
        {
            if (!ecraser && new RegistreGeneration().ModifieALaMain(CheminScene))
                throw new InvalidOperationException($"{CheminScene} a été modifiée à la main. Génération annulée.");

            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Une scène ouverte n'est pas enregistrée. Génération annulée.");
            }

            Ecrire();
        }

        static void Ecrire()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var jeu = CreerJeu(CreerCamera(), CreerDecor());
            CreerInterface(jeu);

            Directory.CreateDirectory(Path.GetDirectoryName(CheminScene));
            if (!EditorSceneManager.SaveScene(scene, CheminScene))
                throw new IOException($"Impossible d'enregistrer {CheminScene}.");
            new RegistreGeneration().Enregistrer(CheminScene);

            EditorBuildSettings.scenes = MenuEnPremier(EditorBuildSettings.scenes);
            AssetDatabase.SaveAssets();
            Debug.Log($"Scène générée : {CheminScene}");
        }

        /// <summary>Le menu ouvre le jeu. Les autres scènes du build gardent leur ordre et leur état.</summary>
        public static EditorBuildSettingsScene[] MenuEnPremier(IEnumerable<EditorBuildSettingsScene> scenes) =>
            scenes.Where(s => s.path != CheminScene).Prepend(new EditorBuildSettingsScene(CheminScene, true)).ToArray();

        static OrigineJoueur CreerCamera()
        {
            // L'origine est au sol : en VR, la hauteur vient du casque.
            var origine = new GameObject("Origine joueur").transform;
            var objet = new GameObject("Caméra") { tag = "MainCamera" };
            objet.transform.SetParent(origine, false);
            objet.transform.localPosition = new Vector3(0f, 1.7f, 0f);

            var camera = objet.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.05f, 0.065f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            objet.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            objet.AddComponent<AudioListener>();

            var suivi = objet.AddComponent<TrackedPoseDriver>();
            suivi.positionInput = new InputActionProperty(
                new InputAction("Position tête", binding: "<XRHMD>/centerEyePosition"));
            suivi.rotationInput = new InputActionProperty(
                new InputAction("Rotation tête", binding: "<XRHMD>/centerEyeRotation"));
            suivi.trackingStateInput = new InputActionProperty(
                new InputAction("Suivi tête", binding: "<XRHMD>/trackingState"));
            suivi.enabled = false;

            var composant = origine.gameObject.AddComponent<OrigineJoueur>();
            Relier(composant, ("m_Camera", camera), ("m_SuiviTete", suivi));
            return composant;
        }

        static MaitreDuJeu CreerJeu(OrigineJoueur origine, GameObject decor)
        {
            var objet = new GameObject("Jeu");
            var sons = new GameObject("Sons").AddComponent<LecteurSons>();
            sons.transform.SetParent(objet.transform, false);
            var jeu = objet.AddComponent<MaitreDuJeu>();
            Relier(jeu, ("m_Contenu", SessionGeneration.Charger<ContenuJeu>(GenerateurContenu.Chemin)), ("m_Origine", origine),
                ("m_Sons", sons), ("m_DecorMenu", decor));
            objet.AddComponent<EssaiPartie>();
            var image = objet.AddComponent<RegieImage>();
            Relier(image, ("m_Camera", origine.Camera), ("m_Profil", Charger<VolumeProfile>(GenerateurRendu.CheminProfil)),
                ("m_CalculBrume", Charger<ComputeShader>($"{k_DossierMateriaux}/Shaders/BancsDeBrume.compute")));
            Relier(jeu, ("m_Image", image));
            return jeu;
        }

        static GameObject CreerDecor()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.13f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.fogColor = new Color(0.035f, 0.05f, 0.065f);

            var decor = new GameObject("Décor provisoire").transform;
            var terre = Materiau("Terre", new Color(0.16f, 0.13f, 0.10f));
            var sac = Materiau("Sac de sable", new Color(0.38f, 0.32f, 0.22f));
            var bois = Materiau("Bois", new Color(0.20f, 0.13f, 0.08f));

            var sol = Forme(PrimitiveType.Plane, "Sol", decor, terre, Vector3.zero, Vector3.zero, Vector3.one * 10f);
            sol.isStatic = true;

            // Mur de sacs de sable en quinconce, à droite du menu.
            for (var rang = 0; rang < 4; rang++)
            {
                for (var i = 0; i < 6; i++)
                {
                    var decalage = rang % 2 == 0 ? 0f : 0.35f;
                    Forme(PrimitiveType.Capsule, $"Sac {rang}-{i}", decor, sac,
                        new Vector3(0.6f + i * 0.72f + decalage, 0.17f + rang * 0.27f, 5f),
                        new Vector3(0f, 0f, 90f), new Vector3(0.32f, 0.36f, 0.44f));
                }
            }

            for (var i = 0; i < 5; i++)
            {
                Forme(PrimitiveType.Cube, $"Poteau {i}", decor, bois,
                    new Vector3(-6f + i * 3.4f, 1.1f, 9f), new Vector3(0f, i * 17f, i % 2 == 0 ? 5f : -7f),
                    new Vector3(0.16f, 2.6f, 0.16f));
            }

            var lune = new GameObject("Lune").AddComponent<Light>();
            lune.transform.SetParent(decor, false);
            lune.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            lune.type = LightType.Directional;
            lune.color = new Color(0.55f, 0.68f, 0.85f);
            lune.intensity = 0.55f;
            lune.shadows = LightShadows.Soft;

            var lanterne = new GameObject("Lanterne").AddComponent<Light>();
            lanterne.transform.SetParent(decor, false);
            lanterne.transform.position = new Vector3(2.6f, 1.75f, 4f);
            lanterne.type = LightType.Point;
            lanterne.color = new Color(1f, 0.55f, 0.25f);
            lanterne.intensity = 6f;
            lanterne.range = 9f;
            return decor.gameObject;
        }

        static void CreerInterface(MaitreDuJeu jeu)
        {
            var panneau = AssetDatabase.LoadAssetAtPath<PanelSettings>(k_CheminPanneau);
            if (panneau == null)
            {
                panneau = ScriptableObject.CreateInstance<PanelSettings>();
                panneau.themeStyleSheet = Charger<ThemeStyleSheet>("Assets/_Projet/UI/Theme.tss");
                panneau.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panneau.referenceResolution = new Vector2Int(1920, 1080);
                panneau.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panneau.match = 0.5f;
                AssetDatabase.CreateAsset(panneau, k_CheminPanneau);
            }

            var objetMenus = CreerDocument("Menus", panneau, "Menus", 10f);
            var menus = objetMenus.AddComponent<Menus>();
            Relier(menus, ("m_Jeu", jeu));
            objetMenus.AddComponent<TestDemarrage>();
            Relier(CreerDocument("Affichage", panneau, "Affichage", 0f).AddComponent<Affichage>(), ("m_Jeu", jeu));
            CreerInterfaceVr(jeu, menus);
        }

        static void CreerInterfaceVr(MaitreDuJeu jeu, Menus menus)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Panneau des menus VR";
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>()); // aucune balle ni main ne doit le toucher
            var rendu = quad.GetComponent<MeshRenderer>();
            rendu.sharedMaterial = MateriauUni("Interface panneau", Color.white);
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            rendu.enabled = false;
            Relier(new GameObject("Menus VR").AddComponent<PanneauMenuVr>(), ("m_Jeu", jeu), ("m_Menus", menus),
                ("m_Document", menus.GetComponent<UIDocument>()), ("m_Quad", rendu),
                ("m_Trait", Resources.GetBuiltinResource<Mesh>("Cube.fbx")),
                ("m_MateriauRayon", MateriauUni("Interface rayon", new Color(0.88f, 0.71f, 0.38f))));

            var monde = AssetDatabase.LoadAssetAtPath<PanelSettings>(k_CheminPanneauMonde);
            if (monde == null)
            {
                monde = ScriptableObject.CreateInstance<PanelSettings>();
                monde.themeStyleSheet = Charger<ThemeStyleSheet>("Assets/_Projet/UI/Theme.tss");
                monde.renderMode = PanelRenderMode.WorldSpace;
                var champs = new SerializedObject(monde); // Unity 6.7 ne donne pas d'accès public à ces deux réglages
                champs.FindProperty("m_PixelsPerUnit").floatValue = 1000f;
                champs.FindProperty("m_ColliderUpdateMode").enumValueIndex = 1; // aucun collider créé autour des textes
                champs.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(monde, k_CheminPanneauMonde);
            }
            Relier(new GameObject("Affichage VR").AddComponent<AffichageVr>(), ("m_Jeu", jeu), ("m_Panneau", monde),
                ("m_ModeleMontre", Modele("Montre")), ("m_ModeleAide", Modele("AideVr")),
                ("m_ModeleAnnonce", Modele("AnnonceVr")), ("m_ModeleNom", Modele("NomVr")));
        }

        static VisualTreeAsset Modele(string nom) => Charger<VisualTreeAsset>($"Assets/_Projet/UI/{nom}.uxml");

        /// <param name="ordre">Un document d'ordre plus grand passe devant les autres.</param>
        static GameObject CreerDocument(string nom, PanelSettings panneau, string modele, float ordre)
        {
            var objet = new GameObject(nom);
            var document = objet.AddComponent<UIDocument>();
            document.panelSettings = panneau;
            document.visualTreeAsset = Modele(modele);
            document.sortingOrder = ordre;
            return objet;
        }

        static void Relier(UnityEngine.Object composant, params (string Champ, UnityEngine.Object Valeur)[] liens)
        {
            var objet = new SerializedObject(composant);
            foreach (var (champ, valeur) in liens)
                objet.FindProperty(champ).objectReferenceValue = valeur;
            objet.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Forme(PrimitiveType type, string nom, Transform parent, Material materiau,
            Vector3 position, Vector3 rotation, Vector3 echelle)
        {
            var objet = GameObject.CreatePrimitive(type);
            objet.name = nom;
            objet.transform.SetParent(parent, false);
            objet.transform.SetPositionAndRotation(position, Quaternion.Euler(rotation));
            objet.transform.localScale = echelle;
            objet.GetComponent<Renderer>().sharedMaterial = materiau;
            return objet;
        }

        static Material Materiau(string nom, Color couleur)
        {
            var chemin = $"{k_DossierMateriaux}/{nom}.mat";
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null)
                return materiau; // déjà créé, peut-être retouché : on n'y touche pas

            Directory.CreateDirectory(k_DossierMateriaux);
            materiau = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            materiau.SetColor("_BaseColor", couleur);
            materiau.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(materiau, chemin);
            return materiau;
        }

        /// <summary>Couleur ou image telle quelle, sans lumière : pour lire l'interface dans le noir.</summary>
        static Material MateriauUni(string nom, Color couleur)
        {
            var chemin = $"{k_DossierMateriaux}/{nom}.mat";
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null)
                return materiau;
            materiau = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            materiau.SetColor("_BaseColor", couleur);
            AssetDatabase.CreateAsset(materiau, chemin);
            return materiau;
        }

        static T Charger<T>(string chemin) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            return asset != null ? asset : throw new FileNotFoundException($"Asset introuvable : {chemin}");
        }
    }
}
