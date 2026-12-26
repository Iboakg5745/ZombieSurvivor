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
                var donnees = monde.Contenu.armes[monde.Contenu.armes.Numero(objets[i].arme)];
                var ancre = monde.Map.AncreObjet(i);
                var modele = Object.Instantiate(donnees.prefab, ancre);
                modele.MontrerChargeur(donnees.mecanisme == Mecanisme.ChargeurAmovible);
                modele.MontrerCartouches(default);
                modele.transform.localPosition = -modele.Bornes().center;
            }
        }
    }
}
