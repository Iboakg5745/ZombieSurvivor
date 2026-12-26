using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    /// <summary>Nature d'une chose posée au sol. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum GenreAuSol : byte
    {
        /// <summary>Arme jetée par un joueur, avec ses munitions et ses améliorations.</summary>
        Arme,

        /// <summary>Bonus lâché par un ennemi. Il se ramasse en marchant dessus.</summary>
        Bonus
    }

    /// <summary>Ce qui se trouve par terre et peut être ramassé. Décidé par le serveur, le même chez tous.</summary>
    public struct ChoseAuSol
    {
        /// <summary>Identifiant dans la partie, jamais réutilisé tant que la chose existe.</summary>
        public ushort Numero;
        public GenreAuSol Genre;
        public EtatArme Arme;

        /// <summary>Pour un bonus : <see cref="GenreBonus"/>.</summary>
        public byte Valeur;

        /// <summary>D'où elle est partie et où elle est tombée : on la voit voler de l'un à l'autre.</summary>
        public Vector3 Depart;
        public Vector3 Position;
        public float Lacet;

        /// <summary>Heures du serveur où elle a été posée et où elle disparaît.</summary>
        public double Debut;
        public double Fin;

        public void Ecrire(TamponEcriture message)
        {
            message.Court(Numero).Octet((byte)Genre).Octet(Valeur).Position(Depart).Position(Position)
                .Court((ushort)Mathf.RoundToInt(Mathf.Repeat(Lacet, 360f) / 360f * 65535f)).Temps(Debut).Temps(Fin);
            Arme.Ecrire(message);
        }

        public static ChoseAuSol Lire(TamponLecture message) => new()
        {
            Numero = message.Court(),
            Genre = (GenreAuSol)message.Octet(),
            Valeur = message.Octet(),
            Depart = message.Position(),
            Position = message.Position(),
            Lacet = message.Court() / 65535f * 360f,
            Debut = message.Temps(),
            Fin = message.Temps(),
            Arme = EtatArme.Lire(message)
        };
    }
}
