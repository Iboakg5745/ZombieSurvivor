using System;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ZombieSurvivor.Rendu
{
    /// <summary>Défauts d'une petite caméra portée sur la poitrine, dessinés par <see cref="CameraCorps"/>.</summary>
    [Serializable, VolumeComponentMenu("Projet/Caméra-corps")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class ReglageCameraCorps : VolumeComponent
    {
        /// <summary>0 : la passe n'est pas dessinée.</summary>
        public ClampedFloatParameter force = new(0f, 0f, 1f);

        /// <summary>Courbure d'un objectif large : les bords du champ s'écrasent.</summary>
        public ClampedFloatParameter courbure = new(0.22f, 0f, 1f);

        /// <summary>Décalage des couleurs près des bords.</summary>
        public ClampedFloatParameter franges = new(0.011f, 0f, 0.05f);
        public ClampedFloatParameter bordsSombres = new(0.75f, 0f, 1f);

        /// <summary>Bruit du capteur. Il monte avec le gain, donc dans le noir.</summary>
        public ClampedFloatParameter grain = new(0.055f, 0f, 0.4f);

        /// <summary>Netteté ajoutée par le traitement de la caméra.</summary>
        public ClampedFloatParameter nettete = new(0.35f, 0f, 1f);

        /// <summary>Glissement des lignes quand la caméra tourne vite.</summary>
        public Vector2Parameter glissement = new(UnityEngine.Vector2.zero);

        /// <summary>Teinte ajoutée par une blessure, de 0 à 1.</summary>
        public ClampedFloatParameter blessure = new(0f, 0f, 1f);
    }
}
