using System.Collections;

namespace ZombieSurvivor.VR
{
    /// <summary>Accès au système XR. Séparé de <see cref="SessionVr"/> pour pouvoir la tester sans casque.</summary>
    public interface IMoteurXr
    {
        /// <summary>Vrai si un runtime XR a accepté l'initialisation.</summary>
        bool EstInitialise { get; }

        /// <summary>Vrai si le casque affiche réellement des images.</summary>
        bool AffichageActif { get; }

        IEnumerator Initialiser();
        void DemarrerAffichage();
        void Arreter();
    }
}
