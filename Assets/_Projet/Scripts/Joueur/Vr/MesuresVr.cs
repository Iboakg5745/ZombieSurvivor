using System;
using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Toutes les valeurs du joueur VR qui dépendent de vraies mains et d'un vrai casque, réunies ici pour les régler
    /// dans l'inspecteur du prefab. Distances en mètres. X est du côté de la main d'arme, Y part des yeux, Z va vers l'avant.
    /// </summary>
    [Serializable]
    public sealed class MesuresVr
    {
        [Header("De la manette à la paume")]
        [Tooltip("Angle entre le manche d'une manette Quest et un canon tenu droit, en degrés.")]
        public float angleManette = 60f;
        [Tooltip("Centre de la paume dans le repère de la manette droite, avant l'angle. La gauche est son miroir.")]
        public Vector3 paume = new(0.005f, 0f, -0.01f);

        [Header("Seuils des boutons analogiques")]
        [Range(0f, 1f)] public float poigneeSerree = 0.6f;
        [Range(0f, 1f)] public float poigneeOuverte = 0.35f;
        [Range(0f, 1f)] public float gachetteTiree = 0.55f;
        [Range(0f, 1f)] public float gachetteRelachee = 0.35f;

        [Header("Étuis : place, puis rayon de la zone de saisie")]
        public Vector3 hanche = new(0.24f, -0.68f, 0f);
        public float rayonHanche = 0.2f;
        public Vector3 dos = new(0.17f, -0.13f, -0.17f);
        public float rayonDos = 0.27f;
        [Tooltip("Une poche de chaque côté de la ceinture.")]
        public Vector3 poche = new(0.13f, -0.62f, 0.14f);
        public float rayonPoche = 0.17f;
        [Tooltip("Sur la poitrine, du côté de la main libre.")]
        public Vector3 couteau = new(-0.13f, -0.36f, 0.13f);
        public float rayonCouteau = 0.15f;
        [Tooltip("Sur la poitrine, du côté de la main d'arme.")]
        public Vector3 grenade = new(0.13f, -0.36f, 0.13f);
        public float rayonGrenade = 0.14f;
        [Tooltip("À la ceinture, derrière la hanche de la main libre.")]
        public Vector3 equipement = new(-0.21f, -0.6f, -0.12f);
        public float rayonEquipement = 0.17f;
        [Tooltip("Assis, la ceinture est plus haute et plus en avant : elle passe au-dessus des accoudoirs.")]
        public Vector3 decalageAssis = new(0f, 0.08f, 0.06f);

        [Header("Zones de saisie sur l'arme tenue")]
        public float rayonPoignee = 0.14f;
        public float rayonAvant = 0.17f;
        [Tooltip("La main peut se poser jusqu'à cette distance de part et d'autre de la prise avant d'un fusil.")]
        public float longueurAvant = 0.14f;
        public float rayonCulasse = 0.13f;

        [Header("Rechargement")]
        [Tooltip("Écart de côté sous lequel le chargeur se guide tout seul dans son logement.")]
        public float guidageCote = 0.075f;
        [Tooltip("Distance au logement, le long de la sortie, où le guidage commence.")]
        public float guidageLong = 0.11f;
        [Tooltip("Distance restante où le chargeur s'enclenche.")]
        public float enclenchement = 0.015f;

        [Header("Objets de la map")]
        [Tooltip("Distance entre la main et l'arme murale.")]
        public float rayonArmeMurale = 0.45f;
        [Tooltip("Écart horizontal entre la main et la tête à partir duquel la main est tendue.")]
        public float mainTendue = 0.28f;
        [Tooltip("Distance horizontale entre la main et l'allié à terre.")]
        public float rayonAllie = 1f;
        [Tooltip("Hauteur maximale de la main au-dessus de l'allié à terre.")]
        public float hauteurAllie = 1.25f;

        [Header("Armes au sol")]
        [Tooltip("Distance horizontale entre la main et l'arme au sol.")]
        public float rayonAuSol = 0.5f;
        [Tooltip("Hauteur maximale de la main au-dessus de l'arme : un bras baissé suffit, sans toucher le sol.")]
        public float hauteurAuSol = 0.95f;
        [Tooltip("Sous cette hauteur, la main cherche au sol même si elle n'est pas tendue : le joueur se penche.")]
        public float mainBasse = 0.5f;
        [Tooltip("Vitesse de la main, en m/s, à partir de laquelle lâcher une arme la jette au lieu de la ranger.")]
        public float vitesseJet = 2f;

        [Header("Grenade")]
        [Tooltip("Vitesse de la main, en m/s, à partir de laquelle ouvrir la main lance la grenade. En dessous, elle retourne à sa place.")]
        public float vitesseLancer = 1.2f;

        [Header("Couteau")]
        [Tooltip("Vitesse minimale de la lame, en m/s, mesurée dans la pièce : marcher au joystick ne compte pas.")]
        public float vitesseLame = 2f;
        [Tooltip("Trajet minimal de la lame, dans une même direction, avant de pouvoir blesser.")]
        public float elanLame = 0.24f;
        [Tooltip("Recul de la main obligatoire entre deux coups.")]
        public float reculLame = 0.2f;
        [Tooltip("Largeur ajoutée à la lame.")]
        public float margeLame = 0.05f;

        [Header("Tenue de l'arme")]
        [Tooltip("Rapidité de l'arme à suivre un tremblement, puis un vrai mouvement.")]
        public Vector2 suiviUneMain = new(32f, 90f);
        public Vector2 suiviDeuxMains = new(18f, 80f);
        [Tooltip("Recul d'une arme tenue à deux mains, par rapport à une seule.")]
        [Range(0f, 1f)] public float reculDeuxMains = 0.45f;

        [Header("Suivi perdu")]
        [Tooltip("Une main perdue reste en place pendant ce temps, puis rejoint une position de repos.")]
        public float attenteSuivi = 0.35f;
        public Vector3 mainAuRepos = new(0.24f, -0.55f, 0.22f);

        [Header("Tête dans un mur")]
        [Tooltip("Distance au mur où l'image commence à s'assombrir, puis où elle est noire.")]
        public Vector2 distanceMur = new(0.2f, 0.1f);
    }
}
