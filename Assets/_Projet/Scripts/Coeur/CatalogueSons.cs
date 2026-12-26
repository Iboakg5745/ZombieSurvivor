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

        [Header("Explosifs")]
        public AudioClip[] explosions = Array.Empty<AudioClip>();
        public AudioClip[] rebonds = Array.Empty<AudioClip>();
        public AudioClip obusChute;
        public AudioClip mortier;

        [Header("Machines")]
        public AudioClip levier;
        public AudioClip caisseOuverture;
        public AudioClip caisseTirage;
        public AudioClip caisseArme;
        public AudioClip caisseDepart;

        [Tooltip("Une à deux secondes, rejouées tant que le piège est sous tension.")]
        public AudioClip[] pieges = Array.Empty<AudioClip>();
        public AudioClip[] planches = Array.Empty<AudioClip>();
        public AudioClip[] planchesArrachees = Array.Empty<AudioClip>();
        public AudioClip ramasser;
        public AudioClip fabriquer;

        [Header("Équipe, en stéréo")]
        public AudioClip courant;
        public AudioClip forge;
        public AudioClip cable;
        public AudioClip atout;
        public AudioClip bonus;
        public AudioClip defiReussi;
        public AudioClip defiManque;
        public AudioClip marchand;
        public AudioClip repere;
        public AudioClip brume;
        public AudioClip alerte;

        [Header("Map")]
        public AudioClip porte;

        [Tooltip("Boucle de fond, en stéréo.")]
        public AudioClip ambiance;

        [Tooltip("Boucles de la map, là où il y a du feu ou de la pluie.")]
        public AudioClip feu;
        public AudioClip pluie;

        [Tooltip("Artillerie très lointaine.")]
        public AudioClip[] canons = Array.Empty<AudioClip>();

        [Header("Musique, en couches jouées ensemble")]
        public AudioClip musiqueNappe;
        public AudioClip musiqueTension;
        public AudioClip musiqueTraque;
    }
}
