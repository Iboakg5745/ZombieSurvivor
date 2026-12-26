using System.IO;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    /// <summary>Un ennemi touché par une balle ou une lame, vu par celui qui frappe.</summary>
    public struct Touche
    {
        public byte Ennemi;
        public byte Generation;
        public ZoneCorps Zone;

        /// <summary>Distance le long du tir, en mètres.</summary>
        public float Distance;
    }

    /// <summary>
    /// Un tir ou un coup de couteau, du joueur vers le serveur, puis vers les autres joueurs pour l'affichage.
    /// Se réutilise d'un tir à l'autre.
    /// </summary>
    public sealed class TirJoueur
    {
        public const int TouchesMaximum = 8;

        /// <summary>À la place du numéro d'arme, pour un coup de couteau.</summary>
        public const byte Couteau = byte.MaxValue;

        /// <summary>Numéro du geste, voir <see cref="FicheJoueur.DernierGeste"/>. Inutilisé pour le couteau.</summary>
        public ushort Geste;
        public byte Emplacement;

        /// <summary>Numéro de l'arme dans le catalogue, ou <see cref="Couteau"/>.</summary>
        public byte Arme;

        /// <summary>Heure du serveur au moment du tir, estimée par le tireur.</summary>
        public double Heure;

        /// <summary>Retard des ennemis affichés sur cette heure, en secondes : le tireur vise dans le passé.</summary>
        public float Retard;
        public Vector3 Origine;
        public Vector3 Direction;
        public int Nombre;
        public readonly Touche[] Touches = new Touche[TouchesMaximum];

        public void Ajouter(in Touche touche)
        {
            if (Nombre < TouchesMaximum)
                Touches[Nombre++] = touche;
        }

        public void EcrirePourServeur(TamponEcriture message)
        {
            message.Court(Geste).Octet(Emplacement).Octet(Arme).Temps(Heure).Reel(Retard);
            Ecrire(message);
        }

        public void LireDuJoueur(TamponLecture message)
        {
            Geste = message.Court();
            Emplacement = message.Octet();
            Arme = message.Octet();
            Heure = message.Temps();
            Retard = message.Reel();
            Lire(message);
        }

        public void EcrirePourJoueurs(TamponEcriture message, byte tireur)
        {
            message.Octet(tireur).Octet(Arme);
            Ecrire(message);
        }

        /// <summary>Renvoie le numéro du tireur.</summary>
        public byte LireDuServeur(TamponLecture message)
        {
            var tireur = message.Octet();
            Arme = message.Octet();
            Lire(message);
            return tireur;
        }

        void Ecrire(TamponEcriture message)
        {
            message.Exact(Origine).Exact(Direction).Octet((byte)Nombre);
            for (var i = 0; i < Nombre; i++)
            {
                var touche = Touches[i];
                message.Octet(touche.Ennemi).Octet((byte)((byte)touche.Zone << 4 | touche.Generation & 15)).Reel(touche.Distance);
            }
        }

        void Lire(TamponLecture message)
        {
            Origine = message.Exact();
            Direction = message.Exact();
            if (Mathf.Abs(Direction.sqrMagnitude - 1f) > 0.01f)
                throw new InvalidDataException("Direction de tir invalide.");

            Nombre = message.Octet();
            if (Nombre > TouchesMaximum)
                throw new InvalidDataException("Trop d'ennemis touchés par un seul tir.");
            for (var i = 0; i < Nombre; i++)
            {
                var touche = new Touche { Ennemi = message.Octet() };
                var zone = message.Octet();
                touche.Zone = (ZoneCorps)(zone >> 4);
                touche.Generation = (byte)(zone & 15);
                touche.Distance = message.Reel();
                Touches[i] = touche;
            }
        }
    }
}
