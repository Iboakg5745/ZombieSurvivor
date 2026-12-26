using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Os d'un personnage : passe des rotations locales d'une <see cref="PoseHumaine"/> aux positions, dans le repère
    /// du personnage, puis écrit le résultat dans les Transform.
    /// </summary>
    public sealed class SqueletteHumain
    {
        static readonly int[] s_Parents =
        {
            -1, 0, 1, 2, 3,
            2, 5, 6, 7,
            2, 9, 10, 11,
            0, 13, 14, 15,
            0, 17, 18, 19
        };

        /// <summary>Place de chaque os par rapport à son parent.</summary>
        public readonly Vector3[] ecarts = new Vector3[PoseHumaine.NombreOs];

        /// <summary>Place de chaque os au repos, dans le repère du personnage.</summary>
        public readonly Vector3[] repos = new Vector3[PoseHumaine.NombreOs];

        /// <summary>Rotation de chaque os dans le repère du personnage, après <see cref="Propager"/>.</summary>
        public readonly Quaternion[] rotations = new Quaternion[PoseHumaine.NombreOs];

        /// <summary>Position de chaque os dans le repère du personnage, après <see cref="Propager"/>.</summary>
        public readonly Vector3[] positions = new Vector3[PoseHumaine.NombreOs];

        readonly Transform[] m_Os;

        /// <param name="os">Os dans l'ordre de <see cref="OsHumain"/>, en pose de repos.</param>
        public SqueletteHumain(Transform[] os)
        {
            m_Os = os;
            for (var i = 0; i < PoseHumaine.NombreOs; i++)
            {
                var parent = s_Parents[i];
                ecarts[i] = os[i].localPosition;
                repos[i] = parent < 0 ? ecarts[i] : repos[parent] + ecarts[i];
                rotations[i] = Quaternion.identity;
                positions[i] = repos[i];
            }
        }

        public static int Parent(int os) => s_Parents[os];

        /// <summary>Calcule rotations et positions des os de <paramref name="debut"/> à <paramref name="fin"/> compris.</summary>
        public void Propager(PoseHumaine pose, int debut = 0, int fin = PoseHumaine.NombreOs - 1)
        {
            for (var i = debut; i <= fin; i++)
            {
                var parent = s_Parents[i];
                if (parent < 0)
                {
                    rotations[i] = pose.rotations[i];
                    positions[i] = pose.bassin;
                    continue;
                }
                rotations[i] = rotations[parent] * pose.rotations[i];
                positions[i] = positions[parent] + rotations[parent] * ecarts[i];
            }
        }

        /// <summary>Note une rotation voulue dans le repère du personnage comme rotation locale de la pose.</summary>
        public void Tourner(PoseHumaine pose, int os, in Quaternion rotation)
        {
            rotations[os] = rotation;
            pose.rotations[os] = Quaternion.Inverse(rotations[s_Parents[os]]) * rotation;
        }

        /// <summary>Écrit la pose dans les Transform : le bassin est placé, les autres os tournent seulement.</summary>
        public void Ecrire(PoseHumaine pose)
        {
            m_Os[0].SetLocalPositionAndRotation(pose.bassin, pose.rotations[0]);
            for (var i = 1; i < PoseHumaine.NombreOs; i++)
                m_Os[i].localRotation = pose.rotations[i];
        }
    }
}
