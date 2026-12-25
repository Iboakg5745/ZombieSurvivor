using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Un ennemi vivant dans un message du serveur : 10 octets.</summary>
    public struct EtatEnnemi
    {
        public const int Octets = 10;

        /// <summary>Place dans la liste des ennemis, réutilisée après une mort.</summary>
        public byte Id;

        /// <summary>De 0 à 15, change à chaque réutilisation de la place : évite de confondre deux ennemis.</summary>
        public byte Generation;
        public byte Type;
        public AllureEnnemi Allure;

        /// <summary>De 0 à 31, choisit l'apparence.</summary>
        public byte Variante;
        public Vector3 Position;
        public float Lacet;

        public void Ecrire(TamponEcriture message) => message
            .Octet(Id)
            .Octet((byte)(Type << 4 | Generation & 15))
            .Octet((byte)((byte)Allure << 5 | Variante & 31))
            .Position(Position)
            .Octet(Compression.Angle(Lacet));

        public static EtatEnnemi Lire(TamponLecture message)
        {
            var etat = new EtatEnnemi { Id = message.Octet() };
            var type = message.Octet();
            etat.Type = (byte)(type >> 4);
            etat.Generation = (byte)(type & 15);
            var allure = message.Octet();
            etat.Allure = (AllureEnnemi)(allure >> 5);
            etat.Variante = (byte)(allure & 31);
            etat.Position = message.Position();
            etat.Lacet = Compression.Angle(message.Octet());
            return etat;
        }

        public static EtatEnnemi Melanger(EtatEnnemi a, EtatEnnemi b, float part)
        {
            var etat = part < 0.5f ? a : b;
            etat.Position = Vector3.Lerp(a.Position, b.Position, part);
            etat.Lacet = Mathf.LerpAngle(a.Lacet, b.Lacet, part);
            return etat;
        }
    }
}
