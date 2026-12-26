using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Bras ou jambe : place deux os pour que leur bout atteigne une cible, le coude ou le genou tourné du côté voulu.
    /// Au-delà de la portée, le membre se tend vers la cible.
    /// </summary>
    public readonly struct IkDeuxOs
    {
        public readonly float longueurHaut;
        public readonly float longueurBas;
        readonly Quaternion m_ReposHaut;
        readonly Quaternion m_ReposBas;

        /// <param name="racine">Épaule ou hanche, au repos.</param>
        /// <param name="milieu">Coude ou genou, au repos.</param>
        /// <param name="bout">Poignet ou cheville, au repos.</param>
        /// <param name="versPli">Côté où pointe le coude ou le genou au repos.</param>
        public IkDeuxOs(Vector3 racine, Vector3 milieu, Vector3 bout, Vector3 versPli)
        {
            var haut = milieu - racine;
            var bas = bout - milieu;
            longueurHaut = haut.magnitude;
            longueurBas = bas.magnitude;
            var charniere = Vector3.Cross(bout - racine, versPli);
            m_ReposHaut = Quaternion.Inverse(Quaternion.LookRotation(haut, charniere));
            m_ReposBas = Quaternion.Inverse(Quaternion.LookRotation(bas, charniere));
        }

        public float Portee => longueurHaut + longueurBas;

        /// <summary>Renvoie la place du coude ou du genou, et les rotations des deux os depuis leur repos.</summary>
        public Vector3 Resoudre(in Vector3 racine, in Vector3 cible, in Vector3 versPli, out Quaternion haut, out Quaternion bas,
            out Vector3 bout)
        {
            var vers = cible - racine;
            var distance = vers.magnitude;
            var axe = distance > 1e-5f ? vers / distance : Vector3.down;
            // Un rien avant l'extension complète : le côté du pli reste défini.
            distance = Mathf.Clamp(distance, Mathf.Abs(longueurHaut - longueurBas) * 1.02f + 0.001f, Portee * 0.9995f);

            var pli = versPli - axe * Vector3.Dot(versPli, axe);
            var norme = pli.magnitude;
            pli = norme > 1e-4f ? pli / norme : Perpendiculaire(axe);

            var cos = Mathf.Clamp((longueurHaut * longueurHaut + distance * distance - longueurBas * longueurBas) /
                                  (2f * longueurHaut * distance), -1f, 1f);
            var milieu = racine + axe * (cos * longueurHaut) + pli * (Mathf.Sqrt(1f - cos * cos) * longueurHaut);
            bout = racine + axe * distance;
            var charniere = Vector3.Cross(axe, pli);
            haut = Quaternion.LookRotation(milieu - racine, charniere) * m_ReposHaut;
            bas = Quaternion.LookRotation(bout - milieu, charniere) * m_ReposBas;
            return milieu;
        }

        static Vector3 Perpendiculaire(in Vector3 axe)
        {
            var autre = Mathf.Abs(axe.y) < 0.9f ? Vector3.up : Vector3.forward;
            return Vector3.Normalize(autre - axe * Vector3.Dot(autre, axe));
        }
    }
}
