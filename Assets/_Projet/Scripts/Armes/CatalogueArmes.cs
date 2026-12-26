using System;
using UnityEngine;

namespace ZombieSurvivor.Armes
{
    /// <summary>
    /// Toutes les armes à feu du jeu. Le réseau envoie leur numéro dans cette liste : la vérification de version
    /// à la connexion garantit que tout le monde a la même.
    /// </summary>
    [CreateAssetMenu(menuName = "Projet/Catalogue des armes", fileName = "CatalogueArmes")]
    public sealed class CatalogueArmes : ScriptableObject
    {
        public DonneesArme[] armes = Array.Empty<DonneesArme>();

        [Tooltip("Pistolet de départ, aussi rendu après une mort.")]
        public DonneesArme armeDepart;

        /// <summary>Arme de ce numéro, ou null si le numéro n'existe pas.</summary>
        public DonneesArme this[int numero] => numero >= 0 && numero < armes.Length ? armes[numero] : null;

        /// <summary>Numéro d'une arme d'après son identifiant, ou -1.</summary>
        public int Numero(string id)
        {
            for (var i = 0; i < armes.Length; i++) // lu à chaque image devant une arme murale : FindIndex allouerait
            {
                if (armes[i] != null && armes[i].id == id)
                    return i;
            }
            return -1;
        }

        public int Numero(DonneesArme arme) => Array.IndexOf(armes, arme);
    }
}
