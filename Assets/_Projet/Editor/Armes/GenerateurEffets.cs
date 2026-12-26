using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieSurvivor.Armes;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Monte le prefab des effets de combat. Les textures viennent de Outils/Effets/textures.py. Deux matériaux suffisent :
    /// ce qui éclaire s'ajoute à l'image, ce qui est éclairé reçoit la lune et les éclairs.
    /// </summary>
    public static class GenerateurEffets
    {
        public const string CheminPrefab = "Assets/_Projet/Prefabs/Effets/EffetsCombat.prefab";
        const string k_Lueurs = "Assets/_Projet/Materiaux/EffetLueurs";
        const string k_Matieres = "Assets/_Projet/Materiaux/EffetMatieres";
        const int k_Cote = 4; // vignettes par côté de planche

        internal static void Generer(SessionGeneration session)
        {
            ReglagesImport.Couleur(session, $"{k_Lueurs}.png", 1024);
            ReglagesImport.Couleur(session, $"{k_Matieres}.png", 1024);
            var lueurs = Materiau(session, k_Lueurs, "Universal Render Pipeline/Particles/Unlit", BlendMode.One, 2f);
            var matieres = Materiau(session, k_Matieres, "Universal Render Pipeline/Particles/Simple Lit",
                BlendMode.OneMinusSrcAlpha, 0f);

            var racine = new GameObject("EffetsCombat");
            var effets = racine.AddComponent<EffetsCombat>();
            var champs = new SerializedObject(effets);
            void Relier(string champ, Object valeur) => champs.FindProperty(champ).objectReferenceValue = valeur;

            Relier("m_Eclairs", Systeme(racine, "Éclairs", 24, lueurs, s =>
            {
                Vignettes(s, 0, 8);
                Grandir(s, 1f, 1.3f);
                Teinter(s, Color.white, (0f, 1f), (0.4f, 1f), (1f, 0f));
            }));
            Relier("m_Flammes", Systeme(racine, "Flammes", 24, lueurs, s =>
            {
                Vignettes(s, 8, 4);
                Etirer(s, -3.2f, 0f); // négatif : la flamme part devant la bouche
                Teinter(s, Color.white, (0f, 1f), (0.4f, 0.9f), (1f, 0f));
            }));
            Relier("m_Trainees", Systeme(racine, "Traînées", 48, lueurs, s =>
            {
                Vignettes(s, 12, 1);
                Etirer(s, 1f, EffetsCombat.EtirementTrainee);
                Teinter(s, new Color(1f, 0.86f, 0.62f), (0f, 0.55f), (0.7f, 0.45f), (1f, 0f));
            }));
            Relier("m_Fumee", Systeme(racine, "Fumée", 160, matieres, s =>
            {
                Vignettes(s, 0, 4);
                Grandir(s, 1f, 5.5f);
                Teinter(s, new Color(0.80f, 0.80f, 0.82f), (0f, 0f), (0.08f, 0.26f), (0.4f, 0.13f), (1f, 0f));
                Freiner(s, 3.2f, -0.018f);
                Tourner(s, 25f);
            }));

            Relier("m_Etincelles", Systeme(racine, "Étincelles", 96, lueurs, s =>
            {
                Vignettes(s, 13, 1);
                Etirer(s, 1f, 0.022f);
                Teinter(s, new Color(1f, 0.72f, 0.38f), (0f, 1f), (0.6f, 0.7f), (1f, 0f));
                Freiner(s, 1.5f, 1f);
            }));
            Relier("m_Poussiere", Systeme(racine, "Poussière", 128, matieres, s =>
            {
                Vignettes(s, 4, 4);
                Grandir(s, 1f, 5f);
                Teinter(s, new Color(0.68f, 0.61f, 0.50f), (0f, 0.62f), (0.25f, 0.36f), (1f, 0f));
                Freiner(s, 4.5f, 0.03f);
                Tourner(s, 40f);
            }));
            Relier("m_Eclats", Systeme(racine, "Éclats", 160, matieres, s =>
            {
                Vignettes(s, 14, 1);
                Teinter(s, new Color(0.56f, 0.50f, 0.42f), (0f, 1f), (0.85f, 1f), (1f, 0f));
                Freiner(s, 0.4f, 1f);
                Tourner(s, 540f);
            }));
            Relier("m_Marques", Systeme(racine, "Trous de balle", 128, matieres, s =>
            {
                Vignettes(s, 12, 2);
                var principal = s.main;
                principal.startLifetime = 1f;
                principal.startRotation3D = true;
                principal.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced; // les plus anciens laissent la place
                var rendu = s.GetComponent<ParticleSystemRenderer>();
                rendu.renderMode = ParticleSystemRenderMode.Mesh;
                rendu.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                rendu.alignment = ParticleSystemRenderSpace.World;
                rendu.sortingFudge = 50f; // derrière la fumée et la poussière
            }));
            Relier("m_BrumeSang", Systeme(racine, "Sang en suspension", 96, matieres, s =>
            {
                Vignettes(s, 8, 4);
                Grandir(s, 1f, 2.8f);
                Teinter(s, new Color(0.40f, 0.022f, 0.018f), (0f, 0.85f), (0.35f, 0.55f), (1f, 0f));
                Freiner(s, 5f, 0.12f);
                Tourner(s, 60f);
            }));
            Relier("m_GouttesSang", Systeme(racine, "Gouttes de sang", 320, matieres, s =>
            {
                Vignettes(s, 15, 1);
                Etirer(s, 1.1f, 0.016f);
                Teinter(s, new Color(0.34f, 0.016f, 0.013f), (0f, 1f), (0.8f, 1f), (1f, 0f));
                Freiner(s, 0.5f, 1f);
            }));

            var lumieres = champs.FindProperty("m_Lumieres");
            lumieres.arraySize = 6;
            for (var i = 0; i < lumieres.arraySize; i++)
                lumieres.GetArrayElementAtIndex(i).objectReferenceValue = Lumiere(racine, i);

            var douilles = new GameObject("Douilles");
            douilles.transform.SetParent(racine.transform, false);
            Relier("m_Douilles", douilles.AddComponent<DouillesEjectees>());

            champs.ApplyModifiedPropertiesWithoutUndo();
            session.Prefab(racine, CheminPrefab);
        }

        /// <param name="blend">Mode de mélange tel que l'inspecteur d'URP l'écrit : 0 transparent, 2 additif.</param>
        static Material Materiau(SessionGeneration session, string chemin, string shader, BlendMode destination, float blend) =>
            session.Materiau($"{chemin}.mat", Color.white, 0f, m =>
            {
                m.SetTexture("_BaseMap", SessionGeneration.Charger<Texture2D>($"{chemin}.png"));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", blend);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)destination);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)destination);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.SetFloat("_SpecularHighlights", 0f);
                if (m.HasColor("_SpecColor"))
                    m.SetColor("_SpecColor", Color.black); // blanc par défaut : le sang prendrait la couleur de la lune
                m.SetFloat("_ReceiveShadows", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            }, shader);

        /// <summary>Système qui n'émet jamais seul : EffetsCombat y ajoute ses particules, dans le repère du monde.</summary>
        static ParticleSystem Systeme(GameObject racine, string nom, int maximum, Material materiau, Action<ParticleSystem> regler)
        {
            var objet = new GameObject(nom);
            objet.transform.SetParent(racine.transform, false);
            var systeme = objet.AddComponent<ParticleSystem>();
            systeme.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var principal = systeme.main;
            principal.maxParticles = maximum;
            principal.startSpeed = 0f;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;
            principal.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = systeme.emission;
            emission.enabled = false;
            var forme = systeme.shape;
            forme.enabled = false;

            var rendu = objet.GetComponent<ParticleSystemRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.alignment = ParticleSystemRenderSpace.Facing; // face à l'œil : ne tourne pas quand on penche la tête en VR
            rendu.maxParticleSize = 4f;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            rendu.lightProbeUsage = LightProbeUsage.Off;
            rendu.reflectionProbeUsage = ReflectionProbeUsage.Off;
            regler(systeme);
            return systeme;
        }

        /// <summary>Choisit au hasard une vignette parmi celles qui se suivent, puis la garde.</summary>
        static void Vignettes(ParticleSystem systeme, int premiere, int nombre)
        {
            const float total = k_Cote * k_Cote;
            var planche = systeme.textureSheetAnimation;
            planche.enabled = true;
            planche.numTilesX = k_Cote;
            planche.numTilesY = k_Cote;
            planche.animation = ParticleSystemAnimationType.WholeSheet;
            planche.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            planche.startFrame = nombre == 1
                ? new ParticleSystem.MinMaxCurve((premiere + 0.5f) / total)
                : new ParticleSystem.MinMaxCurve((premiere + 0.02f) / total, (premiere + nombre - 0.02f) / total);
        }

        static void Grandir(ParticleSystem systeme, float debut, float fin)
        {
            var taille = systeme.sizeOverLifetime;
            taille.enabled = true;
            // Part vite puis ralentit, comme un gaz qui se détend.
            taille.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, debut, 0f, 2.6f * (fin - debut)), new Keyframe(1f, fin, 0f, 0f)));
        }

        static void Teinter(ParticleSystem systeme, Color couleur, params (float Temps, float Opacite)[] opacites)
        {
            var degrade = new Gradient();
            degrade.SetKeys(new[] { new GradientColorKey(couleur, 0f), new GradientColorKey(couleur, 1f) },
                Array.ConvertAll(opacites, o => new GradientAlphaKey(o.Opacite, o.Temps)));
            var teinte = systeme.colorOverLifetime;
            teinte.enabled = true;
            teinte.color = new ParticleSystem.MinMaxGradient(degrade);
        }

        static void Etirer(ParticleSystem systeme, float longueur, float parVitesse)
        {
            var rendu = systeme.GetComponent<ParticleSystemRenderer>();
            rendu.renderMode = ParticleSystemRenderMode.Stretch;
            rendu.lengthScale = longueur;
            rendu.velocityScale = parVitesse;
            rendu.cameraVelocityScale = 0f;
        }

        static void Freiner(ParticleSystem systeme, float frein, float gravite)
        {
            var limite = systeme.limitVelocityOverLifetime;
            limite.enabled = true;
            limite.limit = 1000f;
            limite.dampen = 0f;
            limite.drag = frein;
            limite.multiplyDragByParticleSize = false;
            limite.multiplyDragByParticleVelocity = false;
            var principal = systeme.main;
            principal.gravityModifier = gravite;
        }

        static void Tourner(ParticleSystem systeme, float degresParSeconde)
        {
            var rotation = systeme.rotationOverLifetime;
            rotation.enabled = true;
            var radians = degresParSeconde * Mathf.Deg2Rad;
            rotation.z = new ParticleSystem.MinMaxCurve(-radians, radians);
        }

        static Light Lumiere(GameObject racine, int rang)
        {
            var objet = new GameObject($"Lumière de tir {rang + 1}");
            objet.transform.SetParent(racine.transform, false);
            var lumiere = objet.AddComponent<Light>();
            lumiere.type = LightType.Point;
            lumiere.color = new Color(1f, 0.72f, 0.42f);
            lumiere.range = 9f;
            lumiere.shadows = LightShadows.None;
            lumiere.renderMode = LightRenderMode.ForcePixel;
            lumiere.enabled = false;
            objet.AddComponent<UniversalAdditionalLightData>(); // sinon URP l'ajoute pendant le premier tir
            return lumiere;
        }
    }
}
