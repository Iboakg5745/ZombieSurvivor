using System;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Armes
{
    public enum Chambre : byte
    {
        Vide,
        Cartouche,

        /// <summary>Cartouche déjà tirée, à éjecter en ouvrant la culasse.</summary>
        Douille
    }

    /// <summary>Une arme d'un joueur et ses munitions. Le serveur a la version qui fait foi.</summary>
    public struct EtatArme : IEquatable<EtatArme>
    {
        public const int NiveauMaximal = 3;

        const byte k_Aucune = byte.MaxValue;

        /// <summary>Numéro dans le catalogue des armes.</summary>
        public byte Arme;

        /// <summary>Cartouches dans le chargeur en place, ou dans le magasin fixe.</summary>
        public byte Magasin;

        /// <summary>Cartouches portées sur soi.</summary>
        public ushort Reserve;

        public Chambre Chambre;
        public bool ChargeurEnPlace;
        public bool CulasseOuverte;

        /// <summary>Améliorations faites à la forge, de 0 à <see cref="NiveauMaximal"/>. Elles suivent l'arme quand elle change de main.</summary>
        public byte Niveau;

        public static EtatArme Aucune => new() { Arme = k_Aucune };

        public bool EstVide => Arme == k_Aucune;

        /// <summary>Cartouches tirables sans recharger.</summary>
        public int Chargees => Magasin + (Chambre == Chambre.Cartouche ? 1 : 0);

        public void Ecrire(TamponEcriture message)
        {
            message.Octet(Arme);
            if (EstVide)
                return;
            message.Octet(Magasin).Court(Reserve)
                .Octet((byte)((int)Chambre | (ChargeurEnPlace ? 4 : 0) | (CulasseOuverte ? 8 : 0) | (Niveau & 3) << 4));
        }

        public static EtatArme Lire(TamponLecture message)
        {
            var etat = new EtatArme { Arme = message.Octet() };
            if (etat.EstVide)
                return etat;
            etat.Magasin = message.Octet();
            etat.Reserve = message.Court();
            var drapeaux = message.Octet();
            etat.Chambre = (Chambre)(drapeaux & 3);
            etat.ChargeurEnPlace = (drapeaux & 4) != 0;
            etat.CulasseOuverte = (drapeaux & 8) != 0;
            etat.Niveau = (byte)(drapeaux >> 4 & 3);
            return etat;
        }

        public bool Equals(EtatArme autre) => Arme == autre.Arme && Magasin == autre.Magasin
            && Reserve == autre.Reserve && Chambre == autre.Chambre
            && ChargeurEnPlace == autre.ChargeurEnPlace && CulasseOuverte == autre.CulasseOuverte && Niveau == autre.Niveau;

        public override bool Equals(object autre) => autre is EtatArme etat && Equals(etat);

        public override int GetHashCode() =>
            HashCode.Combine(Arme, Magasin, Reserve, Chambre, ChargeurEnPlace, CulasseOuverte, Niveau);

        public override string ToString() => EstVide
            ? "aucune arme"
            : $"arme {Arme}{(Niveau > 0 ? $" (niveau {Niveau})" : "")} : {Magasin} + {Chambre} / {Reserve}{(ChargeurEnPlace ? "" : ", sans chargeur")}{(CulasseOuverte ? ", culasse ouverte" : "")}";
    }
}
