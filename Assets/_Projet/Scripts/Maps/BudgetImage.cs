using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>Répartit un long travail sur plusieurs images, pour qu'un casque VR reste fluide pendant le chargement.</summary>
    sealed class BudgetImage
    {
        const double k_Secondes = 0.004d;

        double m_Fin = Time.realtimeSinceStartupAsDouble + k_Secondes;

        /// <summary>Vrai quand il faut rendre la main jusqu'à l'image suivante, puis appeler <see cref="Reprendre"/>.</summary>
        public bool Epuise => Time.realtimeSinceStartupAsDouble >= m_Fin;

        public void Reprendre() => m_Fin = Time.realtimeSinceStartupAsDouble + k_Secondes;
    }
}
