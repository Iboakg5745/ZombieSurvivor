using UnityEngine;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Occlusion ambiante d'une pièce sur elle-même, rangée dans l'alpha des sommets : sous une planche, entre deux sacs,
    /// au pied d'un mur, la lumière du ciel arrive mal. Calculée ici, elle ne coûte rien en jeu.
    /// </summary>
    static class OmbrePropre
    {
        const int k_Rayons = 28;
        const float k_Portee = 0.7f;
        const float k_Decollage = 0.006f;

        public static void Peindre(Mesh maillage, bool pose)
        {
            var objet = new GameObject("Ombre propre") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var collision = objet.AddComponent<MeshCollider>();
                collision.sharedMesh = maillage;
                var positions = maillage.vertices;
                var normales = maillage.normals;
                var couleurs = maillage.colors;
                for (var i = 0; i < positions.Length; i++)
                    couleurs[i].a = 1f - Cacher(collision, positions[i], normales[i], pose) * 0.85f;
                maillage.colors = couleurs;
            }
            finally
            {
                Object.DestroyImmediate(objet);
            }
        }

        static float Cacher(MeshCollider collision, Vector3 position, Vector3 normale, bool pose)
        {
            var depart = position + normale * k_Decollage;
            var repere = Quaternion.FromToRotation(Vector3.up, normale);
            var cache = 0f;
            for (var i = 0; i < k_Rayons; i++)
            {
                // Répartis selon le cosinus : les rayons rasants comptent moins.
                var r = Mathf.Sqrt((i + 0.5f) / k_Rayons);
                var angle = i * 2.3999632f;
                var direction = repere * new Vector3(r * Mathf.Cos(angle), Mathf.Sqrt(1f - r * r), r * Mathf.Sin(angle));
                var distance = collision.Raycast(new Ray(depart, direction), out var impact, k_Portee) ? impact.distance : k_Portee;
                if (pose && direction.y < 0f)
                    distance = Mathf.Min(distance, Mathf.Max(0f, depart.y / -direction.y));
                cache += 1f - distance / k_Portee;
            }
            return cache / k_Rayons;
        }
    }
}
