using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>Valeurs réduites pour le réseau. Lecture et écriture doivent rester symétriques.</summary>
    public static class Compression
    {
        /// <summary>Une map tient dans un cube de ce demi-côté, en mètres, centré sur l'origine.</summary>
        public const float DemiCarte = 256f;

        /// <summary>Écart maximal d'une main ou de la tête par rapport aux pieds du joueur.</summary>
        public const float DemiPortee = 4f;

        const float k_Racine = 0.70710678f;

        /// <summary>16 bits, soit environ 8 mm sur une map.</summary>
        public static ushort Reduire(float valeur, float demiEtendue) =>
            (ushort)Mathf.RoundToInt(Mathf.Clamp01(valeur / (2f * demiEtendue) + 0.5f) * ushort.MaxValue);

        public static float Etendre(ushort valeur, float demiEtendue) =>
            (valeur / (float)ushort.MaxValue - 0.5f) * 2f * demiEtendue;

        /// <summary>Un angle en degrés sur 8 bits, soit 1,4° près : assez pour un zombie.</summary>
        public static byte Angle(float degres) => (byte)Mathf.RoundToInt(Mathf.Repeat(degres, 360f) / 360f * 256f);

        public static float Angle(byte valeur) => valeur * 360f / 256f;

        /// <summary>
        /// Rotation sur 32 bits : les trois plus petites composantes, la quatrième se recalcule. Précis à 0,2° près.
        /// </summary>
        public static uint Rotation(Quaternion rotation)
        {
            var q = rotation.normalized;
            var plusGrande = 0;
            for (var i = 1; i < 4; i++)
            {
                if (Mathf.Abs(q[i]) > Mathf.Abs(q[plusGrande]))
                    plusGrande = i;
            }

            var signe = q[plusGrande] < 0f ? -1f : 1f; // q et -q sont la même rotation
            var bits = (uint)plusGrande;
            for (var i = 0; i < 4; i++)
            {
                if (i != plusGrande)
                    bits = bits << 10 | (uint)Mathf.RoundToInt((q[i] * signe / k_Racine + 1f) * 0.5f * 1023f);
            }
            return bits;
        }

        public static Quaternion Rotation(uint bits)
        {
            var plusGrande = (int)(bits >> 30);
            var q = new Quaternion();
            var somme = 0f;
            for (var i = 3; i >= 0; i--)
            {
                if (i == plusGrande)
                    continue;
                q[i] = ((bits & 1023u) / 1023f * 2f - 1f) * k_Racine;
                somme += q[i] * q[i];
                bits >>= 10;
            }
            q[plusGrande] = Mathf.Sqrt(Mathf.Max(0f, 1f - somme));
            return q.normalized;
        }
    }
}
