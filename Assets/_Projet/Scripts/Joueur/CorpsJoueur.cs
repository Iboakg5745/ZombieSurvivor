using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Corps visible d'un joueur, le sien comme celui des autres, déduit de la position de la tête et des mains.
    /// Il ne décide de rien : on lui donne une pose à chaque image.
    /// </summary>
    public abstract class CorpsJoueur : MonoBehaviour
    {
        /// <param name="soi">Vrai pour son propre corps : la tête ne gêne pas la vue, mais garde son ombre.</param>
        /// <param name="apparence">Choisit la tenue, la même chez tous les joueurs.</param>
        public abstract void Preparer(bool soi, int apparence);

        /// <summary>Place tout le corps. La pose est dans le monde : la position de l'objet n'a pas d'importance.</summary>
        /// <param name="aTerre">Joueur blessé au sol, en attente de secours.</param>
        public abstract void Appliquer(in PoseJoueur pose, bool aTerre, float dt);

        /// <summary>
        /// Repère de la paume, dans la convention de <see cref="PoseJoueur"/> : un objet tenu s'y accroche
        /// et suit la main réellement dessinée.
        /// </summary>
        public abstract Transform Paume(bool gauche);

        /// <summary>Point au-dessus de la tête, pour le nom.</summary>
        public abstract Transform Sommet { get; }
    }
}
