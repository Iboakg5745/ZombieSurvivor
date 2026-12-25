using System;
using System.Text;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>Message réseau en cours d'écriture. Se réutilise : rien n'est alloué une fois la bonne taille atteinte.</summary>
    public sealed class TamponEcriture
    {
        byte[] m_Octets = new byte[1024];

        public byte[] Octets => m_Octets;
        public int Longueur { get; private set; }

        public TamponEcriture Vider()
        {
            Longueur = 0;
            return this;
        }

        public TamponEcriture Octet(byte valeur)
        {
            Reserver(1);
            m_Octets[Longueur++] = valeur;
            return this;
        }

        public TamponEcriture Booleen(bool valeur) => Octet(valeur ? (byte)1 : (byte)0);

        public TamponEcriture Court(ushort valeur) => Octet((byte)valeur).Octet((byte)(valeur >> 8));

        public TamponEcriture Entier(int valeur) => Naturel(unchecked((uint)valeur));

        public TamponEcriture Naturel(uint valeur) => Court((ushort)valeur).Court((ushort)(valeur >> 16));

        public TamponEcriture Reel(float valeur) => Entier(BitConverter.SingleToInt32Bits(valeur));

        public TamponEcriture Temps(double valeur)
        {
            var bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(valeur));
            return Naturel((uint)bits).Naturel((uint)(bits >> 32));
        }

        public TamponEcriture Identifiant(Guid valeur)
        {
            Reserver(16);
            valeur.TryWriteBytes(new Span<byte>(m_Octets, Longueur, 16));
            Longueur += 16;
            return this;
        }

        public TamponEcriture Texte(string valeur)
        {
            valeur ??= string.Empty;
            var taille = Encoding.UTF8.GetByteCount(valeur);
            Court(checked((ushort)taille));
            Reserver(taille);
            Encoding.UTF8.GetBytes(valeur, 0, valeur.Length, m_Octets, Longueur);
            Longueur += taille;
            return this;
        }

        /// <summary>Position sur la map, à 8 mm près.</summary>
        public TamponEcriture Position(Vector3 p) => Vecteur(p, Compression.DemiCarte);

        /// <summary>Écart par rapport aux pieds d'un joueur, à 0,1 mm près.</summary>
        public TamponEcriture Ecart(Vector3 p) => Vecteur(p, Compression.DemiPortee);

        public TamponEcriture Rotation(Quaternion q) => Naturel(Compression.Rotation(q));

        /// <summary>Vecteur sans perte, pour la visée.</summary>
        public TamponEcriture Exact(Vector3 v) => Reel(v.x).Reel(v.y).Reel(v.z);

        TamponEcriture Vecteur(Vector3 p, float demiEtendue) => Court(Compression.Reduire(p.x, demiEtendue))
            .Court(Compression.Reduire(p.y, demiEtendue)).Court(Compression.Reduire(p.z, demiEtendue));

        void Reserver(int taille)
        {
            if (Longueur + taille > m_Octets.Length)
                Array.Resize(ref m_Octets, Mathf.Max(m_Octets.Length * 2, Longueur + taille));
        }
    }
}
