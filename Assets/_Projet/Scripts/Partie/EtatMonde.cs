using System;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    /// <summary>États d'un emplacement de la caisse surprise.</summary>
    public enum EtatCaisse : byte
    {
        Absente,
        Fermee,

        /// <summary>Ouverte par un joueur : l'arme n'est pas encore connue.</summary>
        Tirage,

        /// <summary>Une arme attend celui qui a payé.</summary>
        Proposee,

        /// <summary>Elle contenait une fusée : la caisse va réapparaître ailleurs.</summary>
        Depart
    }

    /// <summary>États d'un piège ou d'un mortier.</summary>
    public enum EtatMachine : byte
    {
        Prete,
        Active,
        Recharge
    }

    /// <summary>Ce que propose le marchand de passage. L'ordre part sur le réseau.</summary>
    public enum OffreMarchand : byte
    {
        /// <summary>Arme déjà améliorée.</summary>
        Arme,
        Atout,
        Equipement
    }

    /// <summary>
    /// État d'un objet de la map, le même pour tous les types. Une porte, un interrupteur, un levier, un composant ou un
    /// établi vaut 0, puis <see cref="Fait"/>. Une barricade compte ses planches. Les autres ont leur énumération.
    /// </summary>
    public struct EtatObjet
    {
        public const byte Fait = 1;

        public byte Etat;

        /// <summary>Arme de la caisse, ou <see cref="OffreMarchand"/>.</summary>
        public byte Valeur;

        /// <summary>Niveau de l'arme de la caisse, ou ce que vend le marchand.</summary>
        public byte Detail;

        /// <summary>Joueur concerné, ou <see cref="ServeurPartie.Personne"/>.</summary>
        public byte Joueur;

        /// <summary>Heure du serveur où l'état change tout seul, ou zéro.</summary>
        public double Echeance;

        public EtatObjet(byte etat, double echeance = 0d, byte joueur = ServeurPartie.Personne, byte valeur = 0, byte detail = 0)
        {
            Etat = etat;
            Echeance = echeance;
            Joueur = joueur;
            Valeur = valeur;
            Detail = detail;
        }

        public void Ecrire(TamponEcriture message) =>
            message.Octet(Etat).Octet(Valeur).Octet(Detail).Octet(Joueur).Temps(Echeance);

        public static EtatObjet Lire(TamponLecture message) => new()
        {
            Etat = message.Octet(),
            Valeur = message.Octet(),
            Detail = message.Octet(),
            Joueur = message.Octet(),
            Echeance = message.Temps()
        };
    }

    /// <summary>Bonus lâché par un ennemi, pour toute l'équipe. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum GenreBonus : byte
    {
        /// <summary>Munitions et grenades au complet.</summary>
        Ravitaillement,

        /// <summary>Chaque coup tue.</summary>
        Colere,
        DoubleSolde,

        /// <summary>Tous les ennemis présents meurent.</summary>
        Salve,

        /// <summary>Toutes les barricades sont réparées.</summary>
        Planches,

        /// <summary>Tout le monde est soigné et relevé.</summary>
        Trousse
    }

    public static class Bonus
    {
        /// <summary>Bonus qui porte ce nom dans une map, par exemple « ravitaillement ».</summary>
        public static bool Lire(string id, out GenreBonus genre)
        {
            for (genre = 0; (int)genre < EtatMonde.Bonus; genre++)
            {
                if (string.Equals(genre.ToString(), id, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    /// <summary>Défi proposé à l'équipe pendant un round. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum GenreDefi : byte
    {
        Aucun,
        Tetes,
        Couteau,
        Pistolet,

        /// <summary>Personne à terre jusqu'à la fin du round.</summary>
        SansChute,

        /// <summary>Un nombre d'ennemis en temps limité.</summary>
        Rapide
    }

    public struct Defi
    {
        public GenreDefi Genre;
        public ushort Objectif;
        public ushort Progres;

        /// <summary>Heure limite, ou zéro : la fin du round.</summary>
        public double Fin;
    }

    /// <summary>
    /// Tout ce qui est commun à l'équipe et change pendant la partie : objets de la map, courant, bonus, défi, brouillard.
    /// Le serveur a la version qui fait foi, chaque joueur en a une copie.
    /// </summary>
    public sealed class EtatMonde
    {
        public static readonly int Bonus = Enum.GetValues(typeof(GenreBonus)).Length;

        public readonly EtatObjet[] Objets;
        public bool Courant;

        /// <summary>Heure du serveur où chaque bonus s'arrête.</summary>
        public readonly double[] FinBonus = new double[Bonus];
        public double FinBrouillard;
        public Defi Defi;

        /// <summary>État au début d'une partie.</summary>
        public EtatMonde(MapDefinition map, int planches)
        {
            Objets = new EtatObjet[map.objets.Length];
            Courant = true;
            for (var i = 0; i < Objets.Length; i++)
            {
                Objets[i] = new EtatObjet(map.objets[i].type == ObjetMap.Barricade ? (byte)planches : (byte)0);
                Courant &= map.objets[i].type != ObjetMap.Interrupteur; // sans interrupteur, tout marche dès le début
            }
        }

        /// <summary>Copie d'un joueur, lue dans le message de bienvenue.</summary>
        public EtatMonde(TamponLecture message)
        {
            Objets = new EtatObjet[message.Octet()];
            for (var i = 0; i < Objets.Length; i++)
                Objets[i] = EtatObjet.Lire(message);
            LireCommun(message);
        }

        public bool Actif(GenreBonus bonus, double heureServeur) => heureServeur < FinBonus[(int)bonus];

        public void Ecrire(TamponEcriture message)
        {
            message.Octet((byte)Objets.Length);
            foreach (var objet in Objets)
                objet.Ecrire(message);
            EcrireCommun(message);
        }

        /// <summary>Tout, sauf les objets : chacun d'eux a son propre message quand il change.</summary>
        public void EcrireCommun(TamponEcriture message)
        {
            message.Booleen(Courant).Temps(FinBrouillard)
                .Octet((byte)Defi.Genre).Court(Defi.Objectif).Court(Defi.Progres).Temps(Defi.Fin);
            foreach (var fin in FinBonus)
                message.Temps(fin);
        }

        public void LireCommun(TamponLecture message)
        {
            Courant = message.Booleen();
            FinBrouillard = message.Temps();
            Defi = new Defi
            {
                Genre = (GenreDefi)message.Octet(),
                Objectif = message.Court(),
                Progres = message.Court(),
                Fin = message.Temps()
            };
            for (var i = 0; i < FinBonus.Length; i++)
                FinBonus[i] = message.Temps();
        }
    }
}
