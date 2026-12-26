using System;
using System.Collections.Generic;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Messages en attente de lecture. Relie l'hôte à sa propre partie sans passer par le réseau, et garde
    /// les messages reçus jusqu'au moment choisi pour les traiter. Peut imiter un mauvais réseau, pour les essais.
    /// </summary>
    public sealed class FileMessages
    {
        struct Message
        {
            public double Heure;
            public int Client;
            public byte[] Octets;
            public int Longueur;
        }

        readonly List<Message> m_Messages = new();
        readonly Stack<byte[]> m_Libres = new();
        readonly Random m_Hasard = new(1915); // toujours les mêmes pertes : un essai se refait à l'identique
        byte[] m_EnLecture;
        double m_DernierFiable;

        /// <summary>Retard ajouté à chaque message, en secondes.</summary>
        public double Retard;

        /// <summary>Retard variable en plus, en secondes : des messages non fiables arrivent dans le désordre.</summary>
        public double Gigue;

        /// <summary>Part des messages non fiables perdus, de 0 à 1.</summary>
        public double Perte;

        public int Nombre => m_Messages.Count;

        /// <summary>Copie un message dans la file.</summary>
        /// <param name="fiable">Vrai : jamais perdu, et livré après tous les messages fiables déjà déposés.</param>
        public void Deposer(int client, byte[] octets, int longueur, bool fiable, double heure)
        {
            if (!fiable && Perte > 0d && m_Hasard.NextDouble() < Perte)
                return;

            var arrivee = heure + Retard + (Gigue > 0d ? m_Hasard.NextDouble() * Gigue : 0d);
            if (fiable)
                arrivee = m_DernierFiable = Math.Max(arrivee, m_DernierFiable);
            var place = m_Messages.Count;
            while (place > 0 && m_Messages[place - 1].Heure > arrivee)
                place--;

            var copie = m_Libres.Count > 0 ? m_Libres.Pop() : new byte[1024];
            if (copie.Length < longueur)
                copie = new byte[longueur];
            Buffer.BlockCopy(octets, 0, copie, 0, longueur);
            m_Messages.Insert(place, new Message
            {
                Heure = arrivee, Client = client, Octets = copie, Longueur = longueur
            });
        }

        /// <summary>Prochain message arrivé, ou faux. Les octets sont valables jusqu'au prochain appel.</summary>
        public bool Retirer(double heure, out int client, out byte[] octets, out int longueur)
        {
            if (m_EnLecture != null)
                m_Libres.Push(m_EnLecture);
            m_EnLecture = null;
            client = longueur = 0;
            octets = null;
            if (m_Messages.Count == 0 || m_Messages[0].Heure > heure)
                return false;

            var message = m_Messages[0];
            m_Messages.RemoveAt(0);
            m_EnLecture = octets = message.Octets;
            client = message.Client;
            longueur = message.Longueur;
            return true;
        }

        public void Vider()
        {
            foreach (var message in m_Messages)
                m_Libres.Push(message.Octets);
            m_Messages.Clear();
            m_DernierFiable = 0d;
        }
    }
}
