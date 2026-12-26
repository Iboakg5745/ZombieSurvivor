using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Gabarit et déplacements d'un joueur, les mêmes en VR et sur écran plat.</summary>
    [CreateAssetMenu(menuName = "Projet/Réglages du joueur", fileName = "ReglagesJoueur")]
    public sealed class ReglagesJoueur : ScriptableObject
    {
        [Header("Corps, en mètres")]
        [Min(0.1f)] public float rayon = 0.3f;
        [Min(1f)] public float hauteur = 1.8f;
        [Min(0.5f)] public float yeux = 1.65f;
        [Min(0.5f)] public float hauteurAccroupi = 1.2f;
        [Min(0.3f)] public float yeuxAccroupi = 1.05f;
        [Tooltip("Hauteur des yeux d'un joueur à terre.")]
        [Min(0.2f)] public float yeuxATerre = 0.55f;
        [Min(0f)] public float marche = 0.35f;

        [Header("Vitesses, en m/s")]
        [Min(0f)] public float vitesseMarche = 3.4f;
        [Min(0f)] public float vitesseCourse = 5.4f;
        [Min(0f)] public float vitesseAccroupi = 1.7f;
        [Tooltip("En visant, sur écran plat.")]
        [Min(0f)] public float vitesseVisee = 2f;
        [Min(0f)] public float vitesseATerre = 0.6f;
        [Tooltip("Spectateur, en attendant le prochain round.")]
        [Min(0f)] public float vitesseSpectateur = 6f;
        [Tooltip("Rapidité pour atteindre la vitesse voulue.")]
        [Min(1f)] public float acceleration = 12f;

        [Header("Saut")]
        [Min(0f)] public float hauteurSaut = 0.95f;
        [Min(1f)] public float gravite = 18f;
    }
}
