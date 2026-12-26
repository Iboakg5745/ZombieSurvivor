using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Pose d'un corps humain : rotation de chaque os par rapport à son parent, et place du bassin.</summary>
    public sealed class PoseHumaine
    {
        public const int NombreOs = 21;

        public readonly Quaternion[] rotations = new Quaternion[NombreOs];

        /// <summary>Position du bassin par rapport au sol sous le personnage, à la taille du modèle.</summary>
        public Vector3 bassin;

        float m_Poids;

        /// <summary>Commence un mélange. Finir par <see cref="Normaliser"/>.</summary>
        public void Vider()
        {
            for (var i = 0; i < NombreOs; i++)
                rotations[i] = default;
            bassin = Vector3.zero;
            m_Poids = 0f;
        }

        public void Ajouter(int os, in Quaternion q, float poids)
        {
            ref var somme = ref rotations[os];
            if (somme.x * q.x + somme.y * q.y + somme.z * q.z + somme.w * q.w < 0f)
                poids = -poids; // q et -q sont la même rotation : prendre la plus proche
            somme.x += q.x * poids;
            somme.y += q.y * poids;
            somme.z += q.z * poids;
            somme.w += q.w * poids;
        }

        public void AjouterBassin(in Vector3 position, float poids)
        {
            bassin += position * poids;
            m_Poids += poids;
        }

        public void Normaliser()
        {
            for (var i = 0; i < NombreOs; i++)
                rotations[i] = Unitaire(rotations[i]);
            if (m_Poids > 1e-5f)
                bassin /= m_Poids;
        }

        public void Copier(PoseHumaine autre)
        {
            System.Array.Copy(autre.rotations, rotations, NombreOs);
            bassin = autre.bassin;
        }

        /// <summary>Rapproche cette pose d'une autre, de 0 (inchangée) à 1.</summary>
        public void Vers(PoseHumaine autre, float part)
        {
            for (var i = 0; i < NombreOs; i++)
                rotations[i] = Melanger(rotations[i], autre.rotations[i], part);
            bassin += (autre.bassin - bassin) * part;
        }

        /// <summary>Mélange de deux rotations par le plus court chemin, moins cher que Slerp et sans appel natif.</summary>
        public static Quaternion Melanger(in Quaternion a, in Quaternion b, float part)
        {
            var pa = 1f - part;
            var pb = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -part : part;
            return Unitaire(new Quaternion(a.x * pa + b.x * pb, a.y * pa + b.y * pb, a.z * pa + b.z * pb, a.w * pa + b.w * pb));
        }

        static Quaternion Unitaire(in Quaternion q)
        {
            var carre = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (carre < 1e-10f)
                return Quaternion.identity;
            var k = 1f / Mathf.Sqrt(carre);
            return new Quaternion(q.x * k, q.y * k, q.z * k, q.w * k);
        }
    }
}
