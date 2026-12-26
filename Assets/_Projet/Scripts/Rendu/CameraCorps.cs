using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ZombieSurvivor.Rendu
{
    /// <summary>
    /// Deux passes sur l'image finie : mesurer sa lumière, que <see cref="RegieImage"/> transforme en exposition, puis
    /// lui donner les défauts d'une petite caméra portée. Aucune des deux ne change ce qui se passe dans le jeu.
    /// </summary>
    [DisallowMultipleRendererFeature("Caméra-corps")]
    public sealed class CameraCorps : ScriptableRendererFeature
    {
        [SerializeField] Shader m_Shader;

        Material m_Materiau;
        PasseMesure m_Mesure;
        PasseObjectif m_Objectif;

        /// <summary>Faux : aucune mesure n'est demandée à la carte graphique.</summary>
        public bool Mesurer { get; set; }

        /// <summary>Lumière moyenne de la dernière image mesurée, en puissances de deux. Avec deux ou trois images de retard.</summary>
        public float Lumiere => m_Mesure?.Lumiere ?? 0f;

        /// <summary>Nombre de mesures reçues.</summary>
        public int Mesures => m_Mesure?.Nombre ?? 0;

        public override void Create()
        {
            m_Mesure = new PasseMesure { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            m_Objectif = new PasseObjectif
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing,
                requiresIntermediateTexture = true
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData donnees)
        {
            ref var camera = ref donnees.cameraData;
            if (m_Shader == null || camera.cameraType != CameraType.Game || camera.renderType != CameraRenderType.Base
                || camera.targetTexture != null && !camera.postProcessEnabled)
                return;
            if (m_Materiau == null)
                m_Materiau = CoreUtils.CreateEngineMaterial(m_Shader);

            if (Mesurer)
            {
                m_Mesure.Materiau = m_Materiau;
                m_Mesure.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(m_Mesure);
            }
            var reglage = VolumeManager.instance.stack.GetComponent<ReglageCameraCorps>();
            if (reglage == null || reglage.force.value <= 0f || !camera.postProcessEnabled || camera.xr.enabled)
                return;
            m_Objectif.Regler(m_Materiau, reglage);
            renderer.EnqueuePass(m_Objectif);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Materiau);
            m_Materiau = null;
        }

        /// <summary>Réduit l'image à quelques cases, puis en demande la lecture sans attendre la carte graphique.</summary>
        sealed class PasseMesure : ScriptableRenderPass
        {
            const int k_Largeur = 16;
            const int k_Hauteur = 9;

            sealed class Donnees
            {
                public TextureHandle Cases;
                public Action<AsyncGPUReadbackRequest> Retour;
            }

            readonly Action<AsyncGPUReadbackRequest> m_Retour;
            bool m_EnAttente;

            public Material Materiau;
            public float Lumiere { get; private set; }
            public int Nombre { get; private set; }

            public PasseMesure() => m_Retour = Recevoir;

            public override void RecordRenderGraph(RenderGraph graphe, ContextContainer image)
            {
                if (m_EnAttente || !SystemInfo.supportsAsyncGPUReadback)
                    return;
                var ressources = image.Get<UniversalResourceData>();
                if (!ressources.cameraColor.IsValid())
                    return;

                var cases = graphe.CreateTexture(new TextureDesc(k_Largeur, k_Hauteur)
                {
                    name = "Lumière mesurée", format = GraphicsFormat.R32G32_SFloat, filterMode = FilterMode.Point, clearBuffer = false
                });
                graphe.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(ressources.cameraColor, cases, Materiau, 0), "Mesure de la lumière");

                using var passe = graphe.AddUnsafePass<Donnees>("Lecture de la lumière", out var donnees);
                donnees.Cases = cases;
                donnees.Retour = m_Retour;
                passe.UseTexture(cases);
                passe.AllowPassCulling(false);
                passe.SetRenderFunc(static (Donnees d, UnsafeGraphContext contexte) => contexte.cmd.RequestAsyncReadback(d.Cases, d.Retour));
                m_EnAttente = true;
            }

            void Recevoir(AsyncGPUReadbackRequest requete)
            {
                m_EnAttente = false;
                if (requete.hasError)
                    return;
                var cases = requete.GetData<Vector2>();
                Lumiere = Moyenne(cases);
                Nombre++;
            }

            /// <summary>Le centre compte plus que les bords. Chaque case donne sa lumière et la part qui n'est pas du ciel.</summary>
            static float Moyenne(NativeArray<Vector2> cases)
            {
                var somme = 0f;
                var poids = 0f;
                for (var i = 0; i < cases.Length; i++)
                {
                    var x = (i % k_Largeur + 0.5f) / k_Largeur * 2f - 1f;
                    var y = (i / k_Largeur + 0.5f) / k_Hauteur * 2f - 1f;
                    var p = 1.15f - 0.75f * Mathf.Min(1f, x * x + y * y);
                    var valeur = cases[i];
                    if (float.IsNaN(valeur.x) || float.IsInfinity(valeur.x))
                        continue;
                    somme += valeur.x * p;
                    poids += valeur.y * p;
                }
                return poids > 0f ? somme / poids : 0f;
            }
        }

        sealed class PasseObjectif : ScriptableRenderPass
        {
            static readonly int k_Objectif = Shader.PropertyToID("_Objectif");
            static readonly int k_Capteur = Shader.PropertyToID("_Capteur");
            static readonly int k_Glissement = Shader.PropertyToID("_Glissement");

            Material m_Materiau;

            public void Regler(Material materiau, ReglageCameraCorps r)
            {
                m_Materiau = materiau;
                var force = r.force.value;
                materiau.SetVector(k_Objectif, new Vector4(r.courbure.value * force, r.franges.value * force, r.bordsSombres.value * force, r.nettete.value * force));
                materiau.SetVector(k_Capteur, new Vector4(r.grain.value * force, UnityEngine.Random.value, UnityEngine.Random.value, r.blessure.value));
                materiau.SetVector(k_Glissement, r.glissement.value * force);
            }

            public override void RecordRenderGraph(RenderGraph graphe, ContextContainer image)
            {
                var ressources = image.Get<UniversalResourceData>();
                if (ressources.isActiveTargetBackBuffer || !ressources.cameraColor.IsValid())
                    return;
                var source = ressources.cameraColor;
                var forme = graphe.GetTextureDesc(source);
                forme.name = "Image de la caméra-corps";
                forme.clearBuffer = false;
                forme.depthBufferBits = DepthBits.None;
                var cible = graphe.CreateTexture(forme);
                graphe.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, cible, m_Materiau, 1), "Caméra-corps");
                ressources.cameraColor = cible;
            }
        }
    }
}
