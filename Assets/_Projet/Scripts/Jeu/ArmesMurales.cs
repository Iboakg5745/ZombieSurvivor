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
                modele.transform.localPosition = -Centre(modele, ancre);
            }
        }

        /// <summary>Milieu du modèle dans le repère de l'ancre : la poignée d'une arme n'est jamais au milieu.</summary>
        static Vector3 Centre(ModeleArme modele, Transform ancre)
        {
            var bornes = new Bounds();
            var vide = true;
            foreach (var filtre in modele.GetComponentsInChildren<MeshFilter>())
            {
                var maillage = filtre.sharedMesh.bounds;
                for (var coin = 0; coin < 8; coin++)
                {
                    var signe = new Vector3((coin & 1) * 2 - 1, (coin & 2) - 1, (coin >> 2) * 2 - 1);
                    var point = ancre.InverseTransformPoint(
                        filtre.transform.TransformPoint(maillage.center + Vector3.Scale(maillage.extents, signe)));
                    if (vide)
                        bornes = new Bounds(point, Vector3.zero);
                    vide = false;
                    bornes.Encapsulate(point);
                }
            }
            return bornes.center;
        }
    }
}
