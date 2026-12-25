using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Tout ce qui définit un type d'ennemi : ce que le serveur simule et le corps montré aux joueurs.</summary>
    [CreateAssetMenu(menuName = "Projet/Ennemi", fileName = "Ennemi")]
    public sealed class DonneesEnnemi : ScriptableObject
    {
        [Tooltip("Identifiant stable. Ne jamais le changer ni le réutiliser.")]
        public string id;
        public string nom;

        [Header("Corps")]
        [Min(0.1f)] public float rayon = 0.35f;
        [Min(0.5f)] public float hauteur = 1.8f;
        [Tooltip("Multiplie la vie du round.")]
        [Min(0.01f)] public float vie = 1f;

        [Header("Déplacement, en m/s")]
        public Vector2 vitesseMarche = new(0.9f, 1.5f);
        public Vector2 vitesseCourse = new(3.2f, 4.2f);

        [Header("Attaque")]
        [Min(0f)] public float degats = 34f;
        [Tooltip("Distance au joueur, bord à bord, pour commencer à frapper.")]
        [Min(0.1f)] public float porteeAttaque = 0.9f;
        [Tooltip("Durée totale d'un coup, en secondes.")]
        [Min(0.1f)] public float dureeAttaque = 1.1f;
        [Tooltip("Moment du coup où le joueur est touché, s'il est encore à portée.")]
        [Min(0f)] public float momentImpact = 0.45f;

        [Header("Présentation")]
        public CorpsEnnemi prefab;
    }
}
