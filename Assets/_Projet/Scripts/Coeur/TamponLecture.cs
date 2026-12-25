using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Lecture d'un message réseau. Un message trop court ou abîmé lève <see cref="InvalidDataException"/> :
    /// celui qui reçoit l'ignore, sans planter la partie.
    /// </summary>
    public sealed class TamponLecture
    {
        byte[] m_Octets = Array.Empty<byte>();
        int m_Position;
        int m_Fin;

        public int Restant => m_Fin - m_Position;

        public TamponLecture Lire(byte[] octets, int longueur)
        {
            m_Octets = octets;
            m_Position = 0;
            m_Fin = longueur;
            return this;
        }

        public byte Octet()
        {
            Exiger(1);
            return m_Octets[m_Position++];
        }

        public bool Booleen() => Octet() != 0;

        public ushort Court()
        {
            Exiger(2);
            var valeur = (ushort)(m_Octets[m_Position] | m_Octets[m_Position + 1] << 8);
            m_Position += 2;
            return valeur;
        }

        public uint Naturel()
        {
            uint bas = Court();
            return bas | (uint)Court() << 16;
        }

        public int Entier() => unchecked((int)Naturel());

        /// <summary>Refuse NaN et l'infini, qui se propageraient dans les positions et les dégâts.</summary>
        public float Reel()
        {
            var valeur = BitConverter.Int32BitsToSingle(Entier());
            if (!float.IsFinite(valeur))
                throw new InvalidDataException("Nombre invalide dans un message.");
            return valeur;
        }

        public double Temps()
        {
            ulong bas = Naturel();
            var valeur = BitConverter.Int64BitsToDouble(unchecked((long)(bas | (ulong)Naturel() << 32)));
            if (!double.IsFinite(valeur))
                throw new InvalidDataException("Temps invalide dans un message.");
            return valeur;
        }

        public Guid Identifiant()
        {
            Exiger(16);
            var valeur = new Guid(new ReadOnlySpan<byte>(m_Octets, m_Position, 16));
            m_Position += 16;
            return valeur;
        }

        public string Texte(int longueurMaximale = 256)
        {
            int taille = Court();
            Exiger(taille);
            var valeur = Encoding.UTF8.GetString(m_Octets, m_Position, taille);
            m_Position += taille;
            if (valeur.Length > longueurMaximale)
                throw new InvalidDataException("Texte trop long dans un message.");
            return valeur;
        }

        public Vector3 Position() => Vecteur(Compression.DemiCarte);

        public Vector3 Ecart() => Vecteur(Compression.DemiPortee);

        public Quaternion Rotation() => Compression.Rotation(Naturel());

        public Vector3 Exact() => new(Reel(), Reel(), Reel());

        Vector3 Vecteur(float demiEtendue) => new(Compression.Etendre(Court(), demiEtendue),
            Compression.Etendre(Court(), demiEtendue), Compression.Etendre(Court(), demiEtendue));

        void Exiger(int taille)
        {
            if (Restant < taille)
                throw new InvalidDataException("Message réseau incomplet.");
        }
    }
}
