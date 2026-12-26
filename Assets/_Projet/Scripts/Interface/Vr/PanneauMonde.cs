using UnityEngine;
using UnityEngine.UIElements;

namespace ZombieSurvivor.Interface
{
    /// <summary>Petit panneau de texte posé dans le monde. Un pixel vaut un millimètre à l'échelle 1.</summary>
    public sealed class PanneauMonde
    {
        readonly Transform m_Place;

        public VisualElement Racine { get; }

        public PanneauMonde(string nom, Transform parent, PanelSettings reglages, VisualTreeAsset modele, Vector2 pixels)
        {
            var objet = new GameObject(nom);
            objet.SetActive(false); // tout est réglé avant la première activation
            m_Place = objet.transform;
            m_Place.SetParent(parent, false);
            var document = objet.AddComponent<UIDocument>();
            document.panelSettings = reglages;
            document.visualTreeAsset = modele;
            document.worldSpaceSizeMode = WorldSpaceSizeMode.Fixed;
            document.worldSpaceSize = pixels;
            document.pivot = Pivot.Center;
            objet.SetActive(true);
            Racine = document.rootVisualElement;
            Racine.pickingMode = PickingMode.Ignore;
            Montrer(false);
        }

        public void Montrer(bool visible) => Racine.EnableInClassList("cache", !visible);

        public void Placer(Vector3 position, Quaternion rotation, float echelle)
        {
            m_Place.SetPositionAndRotation(position, rotation);
            m_Place.localScale = Vector3.one * echelle;
        }

        /// <summary>Tourné vers la tête, sans se pencher.</summary>
        public void Regarder(Vector3 position, Vector3 tete, float echelle)
        {
            var sens = position - tete;
            sens.y *= 0.5f;
            Placer(position, sens.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(sens) : Quaternion.identity, echelle);
        }
    }
}
