using System;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Ce que fait un ennemi vivant. Envoyé dans chaque message, sur 3 bits.</summary>
    public enum AllureEnnemi : byte
    {
        /// <summary>Sort de terre ou d'une cachette, avant de poursuivre.</summary>
        Apparition,
        Immobile,
        Marche,
        Course,
        Attaque
    }

    /// <summary>
    /// Corps visible d'un ennemi, réutilisé d'un ennemi à l'autre. Il est placé et orienté de l'extérieur ;
    /// il se charge seulement de l'animation, de la mort et des volumes à toucher.
    /// </summary>
    public abstract class CorpsEnnemi : MonoBehaviour
    {
        [SerializeField] protected VolumeTouche[] m_Volumes = Array.Empty<VolumeTouche>();

        /// <summary>Capsules à toucher, à jour après <see cref="Animer"/>.</summary>
        public VolumeTouche[] Volumes => m_Volumes;

        /// <summary>Vrai quand le cadavre a disparu et que le corps peut resservir.</summary>
        public abstract bool Libre { get; }

        /// <summary>Sort du pool : remet le corps entier et debout.</summary>
        /// <param name="variante">Choisit l'apparence, la même chez tous les joueurs.</param>
        public abstract void Preparer(byte variante);

        /// <summary>Anime une image. La position et l'orientation de l'objet sont déjà à jour.</summary>
        /// <param name="allure">Ce que fait l'ennemi.</param>
        /// <param name="tempsAllure">Secondes écoulées depuis le début de cette allure.</param>
        /// <param name="vitesse">Vitesse réelle au sol, en m/s : les pieds ne doivent pas glisser.</param>
        /// <param name="distance">Distance à la caméra : loin, l'animation peut être simplifiée.</param>
        public abstract void Animer(AllureEnnemi allure, float tempsAllure, float vitesse, float distance, float dt);

        /// <summary>Réaction visible à une balle, sans effet sur le jeu.</summary>
        public abstract void Tressaillir(ZoneCorps zone, Vector3 direction);

        /// <summary>Mort : chute, puis disparition. Le corps passe à <see cref="Libre"/> une fois terminé.</summary>
        public abstract void Mourir(ZoneCorps zone, Vector3 direction);
    }
}
