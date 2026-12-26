using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Calculs sur des poses, communs aux classes du joueur VR.</summary>
    static class PosesVr
    {
        public static Pose Melanger(in Pose a, in Pose b, float part) =>
            new(Vector3.Lerp(a.position, b.position, part), Quaternion.Slerp(a.rotation, b.rotation, part));

        /// <summary>Exprime une pose du monde dans un repère.</summary>
        public static Pose Vers(in Pose repere, in Pose monde)
        {
            var inverse = Quaternion.Inverse(repere.rotation);
            return new Pose(inverse * (monde.position - repere.position), inverse * monde.rotation);
        }

        /// <summary>Exprime dans le monde une pose d'un repère.</summary>
        public static Pose Depuis(in Pose repere, in Pose locale) =>
            new(repere.position + repere.rotation * locale.position, repere.rotation * locale.rotation);

        /// <summary>Direction horizontale d'une tête, en degrés, juste même si elle regarde ses pieds ou le ciel.</summary>
        public static float Lacet(Quaternion rotation)
        {
            var avant = rotation * Vector3.forward;
            var haut = rotation * Vector3.up;
            return Mathf.Atan2(avant.x - haut.x * avant.y, avant.z - haut.z * avant.y) * Mathf.Rad2Deg;
        }
    }
}
