using System;
using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Ce que font les bras d'un zombie quand il se déplace.</summary>
    public enum BrasZombie
    {
        Pendants,
        Tendus,
        UnSeulTendu,
        Crispes
    }

    /// <summary>Apparence et démarche d'un zombie. Le générateur en remplit 32, choisies par le serveur.</summary>
    [Serializable]
    public struct VarianteZombie
    {
        public Mesh maillage;
        [Tooltip("Couleurs, composées par AspectPersonnage.")] public uint aspect;
        [Range(0.85f, 1.15f)] public float taille;

        [Header("Démarche")]
        public Mouvement marche;
        public BrasZombie bras;
        [Tooltip("Raideur d'une jambe, qui traîne au sol.")] [Range(0f, 1f)] public float boiterie;
        public bool jambeGaucheFaible;
        [Tooltip("Dos courbé, en degrés.")] [Range(0f, 45f)] public float voute;
        [Tooltip("Tête penchée sur l'épaule, en degrés.")] [Range(-35f, 35f)] public float teteInclinee;
        [Tooltip("Balancement du buste, en degrés.")] [Range(0f, 15f)] public float roulis;
    }
}
