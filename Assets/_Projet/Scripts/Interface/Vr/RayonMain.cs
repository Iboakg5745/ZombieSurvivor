using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieSurvivor.Interface
{
    /// <summary>Rayon d'une manette vers le menu : la pose de visée donnée par OpenXR, la gâchette et le trait dessiné.</summary>
    public sealed class RayonMain : IDisposable
    {
        const float k_Epaisseur = 0.003f;
        const float k_LongueurLibre = 0.6f;

        readonly InputAction m_Position;
        readonly InputAction m_Rotation;
        readonly InputAction m_Gachette;
        readonly Transform m_Origine;
        readonly GameObject m_Trait;
        readonly GameObject m_Manette;
        bool m_Tirait;

        public bool Gauche { get; }
        public Ray Rayon { get; private set; }
        public float Gachette { get; private set; }

        /// <summary>La gâchette vient d'être enfoncée.</summary>
        public bool DebutTir { get; private set; }

        public RayonMain(bool gauche, Transform origine, Mesh trait, Material materiau)
        {
            Gauche = gauche;
            m_Origine = origine;
            var main = gauche ? "{LeftHand}" : "{RightHand}";
            m_Position = new InputAction("Visée", binding: $"<XRController>{main}/pointerPosition");
            m_Rotation = new InputAction("Direction", binding: $"<XRController>{main}/pointerRotation");
            m_Gachette = new InputAction("Gâchette", binding: $"<XRController>{main}/{{Trigger}}");
            m_Position.Enable();
            m_Rotation.Enable();
            m_Gachette.Enable();
            m_Trait = Forme("Rayon " + main, origine, trait, materiau);
            m_Manette = Forme("Manette " + main, origine, trait, materiau);
        }

        /// <summary>Lit la manette. Faux si elle est éteinte ou jamais vue.</summary>
        public bool Lire()
        {
            var rotation = m_Rotation.ReadValue<Quaternion>();
            var suivie = Quaternion.Dot(rotation, rotation) > 0.5f; // nulle sans manette
            Gachette = suivie ? m_Gachette.ReadValue<float>() : 0f;
            DebutTir = Gachette > 0.6f && !m_Tirait;
            m_Tirait = Gachette > (m_Tirait ? 0.4f : 0.6f);
            if (suivie)
                Rayon = new Ray(m_Origine.TransformPoint(m_Position.ReadValue<Vector3>()), m_Origine.rotation * rotation * Vector3.forward);
            return suivie;
        }

        /// <param name="longueur">Jusqu'au panneau, ou négatif si le rayon ne le touche pas.</param>
        /// <param name="commande">Cette main commande le menu : son trait est entier. Celui de l'autre est court.</param>
        /// <param name="manette">Dessine aussi la manette, quand le jeu ne montre pas de mains.</param>
        public void Dessiner(float longueur, bool commande, bool manette)
        {
            m_Trait.SetActive(true);
            m_Manette.SetActive(manette);
            if (longueur < 0f || !commande)
                longueur = longueur < 0f ? k_LongueurLibre : Mathf.Min(longueur, k_LongueurLibre * 0.5f);
            var sens = Quaternion.LookRotation(Rayon.direction);
            m_Trait.transform.SetPositionAndRotation(Rayon.GetPoint(longueur * 0.5f), sens);
            m_Trait.transform.localScale = new Vector3(k_Epaisseur, k_Epaisseur, longueur);
            m_Manette.transform.SetPositionAndRotation(Rayon.GetPoint(-0.05f), sens);
            m_Manette.transform.localScale = new Vector3(0.03f, 0.03f, 0.1f);
        }

        public void Cacher()
        {
            m_Trait.SetActive(false);
            m_Manette.SetActive(false);
        }

        public void Dispose()
        {
            m_Position.Dispose();
            m_Rotation.Dispose();
            m_Gachette.Dispose();
        }

        static GameObject Forme(string nom, Transform parent, Mesh forme, Material materiau)
        {
            var objet = new GameObject(nom);
            objet.transform.SetParent(parent, false);
            objet.AddComponent<MeshFilter>().sharedMesh = forme;
            var rendu = objet.AddComponent<MeshRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            objet.SetActive(false);
            return objet;
        }
    }
}
