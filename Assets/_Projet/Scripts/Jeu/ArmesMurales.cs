using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Accroche aux murs les armes à vendre. La map ne connaît que leur identifiant.</summary>
    static class ArmesMurales
    {
        public static void Poser(MondePartie monde)
        {
            var objets = monde.Map.Definition.objets;
            for (var i = 0; i < objets.Length; i++)
            {
                if (objets[i].type != ObjetMap.ArmeMurale)
                    continue;
                Exposer(monde.Contenu.armes[monde.Contenu.armes.Numero(objets[i].arme)], monde.Map.AncreObjet(i), Quaternion.identity);
            }
        }

        /// <summary>Crée le modèle d'une arme vide, son milieu sur <paramref name="parent"/>.</summary>
        public static GameObject Exposer(DonneesArme donnees, Transform parent, Quaternion rotation)
        {
            var modele = Object.Instantiate(donnees.prefab, parent);
            modele.MontrerChargeur(donnees.mecanisme == Mecanisme.ChargeurAmovible);
            modele.MontrerCartouches(default);
            modele.transform.SetLocalPositionAndRotation(rotation * -modele.Bornes().center, rotation);
            return modele.gameObject;
        }
    }
}
