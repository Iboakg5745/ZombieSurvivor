using System;
using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Tous les types d'ennemis. Le réseau envoie leur numéro dans cette liste, 16 au plus.</summary>
    [CreateAssetMenu(menuName = "Projet/Catalogue des ennemis", fileName = "CatalogueEnnemis")]
    public sealed class CatalogueEnnemis : ScriptableObject
    {
        public const int Maximum = 16;

        public DonneesEnnemi[] ennemis = Array.Empty<DonneesEnnemi>();

        public DonneesEnnemi this[int numero] => numero >= 0 && numero < ennemis.Length ? ennemis[numero] : null;
    }
}
