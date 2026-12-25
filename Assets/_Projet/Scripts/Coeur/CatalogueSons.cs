using System;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Sons qui n'appartiennent pas à une arme. Un son dans l'espace est en mono. Plusieurs variantes évitent
    /// l'effet « mitraillette » : <see cref="LecteurSons"/> en choisit une au hasard.
    /// </summary>
    [CreateAssetMenu(menuName = "Projet/Catalogue des sons", fileName = "CatalogueSons")]
    public sealed class CatalogueSons : ScriptableObject
    {
        [Header("Zombies")]
        public AudioClip[] zombieRales = Array.Empty<AudioClip>();
        public AudioClip[] zombieAttaques = Array.Empty<AudioClip>();
        public AudioClip[] zombieMorts = Array.Empty<AudioClip>();

        [Header("Joueur")]
        public AudioClip[] pas = Array.Empty<AudioClip>();
        public AudioClip[] blessures = Array.Empty<AudioClip>();
        public AudioClip aTerre;
        public AudioClip releve;

        [Header("Couteau et impacts")]
        public AudioClip[] couteauVide = Array.Empty<AudioClip>();
        public AudioClip[] couteauTouche = Array.Empty<AudioClip>();
        public AudioClip[] impactsDecor = Array.Empty<AudioClip>();
        public AudioClip[] impactsChair = Array.Empty<AudioClip>();

        [Header("Interface, en stéréo")]
        public AudioClip survol;
        public AudioClip clic;
        public AudioClip achat;
        public AudioClip refus;

        [Header("Rounds, en stéréo")]
        public AudioClip debutRound;
        public AudioClip finRound;
        public AudioClip finPartie;

        [Header("Map")]
        public AudioClip porte;

        [Tooltip("Boucle de fond, en stéréo.")]
        public AudioClip ambiance;
    }
}
