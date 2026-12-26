using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    /// <summary>L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum GenreProjectile : byte
    {
        Grenade,
        Leurre,
        Mine,

        /// <summary>Tombe du ciel. Ennemi : blesse aussi les joueurs.</summary>
        Obus,

        /// <summary>Tiré par le mortier de l'équipe : ne blesse que les ennemis.</summary>
        ObusAllie
    }

    /// <summary>Chose lancée, ou obus annoncé. Chacun calcule le même vol, le serveur décide de l'explosion.</summary>
    public struct Projectile
    {
        public ushort Numero;
        public GenreProjectile Genre;
        public byte Joueur;

        /// <summary>Point de départ. Pour un obus : là où il va tomber.</summary>
        public Vector3 Depart;
        public Vector3 Elan;

        /// <summary>Heures du serveur où il est parti, puis où il explose ou disparaît.</summary>
        public double Debut;
        public double Fin;

        public bool EstObus => Genre is GenreProjectile.Obus or GenreProjectile.ObusAllie;

        public void Ecrire(TamponEcriture message) => message.Court(Numero).Octet((byte)Genre).Octet(Joueur)
            .Exact(Depart).Exact(Elan).Temps(Debut).Temps(Fin);

        public static Projectile Lire(TamponLecture message) => new()
        {
            Numero = message.Court(),
            Genre = (GenreProjectile)message.Octet(),
            Joueur = message.Octet(),
            Depart = message.Exact(),
            Elan = message.Exact(),
            Debut = message.Temps(),
            Fin = message.Temps()
        };
    }

    /// <summary>
    /// Vol d'un projectile, par petits pas réguliers : avec le même décor, tout le monde trouve le même chemin.
    /// </summary>
    public struct Trajectoire
    {
        const float k_Pas = 1f / 50f;
        const float k_Rayon = 0.05f;
        const float k_VitesseArret = 0.7f;

        public Vector3 Position;
        public Vector3 Vitesse;

        /// <summary>Arrêtée au sol.</summary>
        public bool Posee;

        /// <summary>Nombre de rebonds : le joueur entend chacun d'eux.</summary>
        public int Rebonds;
        readonly float m_Rebond;
        double m_Heure;

        public Trajectoire(in Projectile projectile)
        {
            Position = projectile.Depart;
            Vitesse = projectile.Elan;
            Posee = false;
            Rebonds = 0;
            // Une grenade roule un peu. Un leurre ou une mine reste où il tombe.
            m_Rebond = projectile.Genre == GenreProjectile.Grenade ? 0.42f : 0.05f;
            m_Heure = projectile.Debut;
        }

        /// <summary>Position entre deux pas, pour un mouvement fluide à l'écran.</summary>
        public readonly Vector3 Lisser(double heure) => Posee ? Position : Position + Vitesse * Mathf.Clamp((float)(heure - m_Heure), 0f, k_Pas);

        public void Avancer(IMap map, double heure)
        {
            for (; m_Heure + k_Pas <= heure; m_Heure += k_Pas)
            {
                if (Posee)
                    continue;
                Vitesse += Physics.gravity * k_Pas;
                var suivante = Position + Vitesse * k_Pas;
                if (!map.Obstacle(Position, suivante, out var point, out var normale))
                {
                    Position = suivante;
                    continue;
                }

                Rebonds++;
                Position = point + normale * k_Rayon;
                Vitesse = Vector3.Reflect(Vitesse, normale) * m_Rebond;
                Posee = normale.y > 0.6f && Vitesse.sqrMagnitude < k_VitesseArret * k_VitesseArret;
            }
        }
    }

    /// <summary>L'ordre part sur le réseau.</summary>
    public enum GenreMarque : byte
    {
        Lieu,
        Danger,
        Objet
    }

    /// <summary>Repère posé par un joueur pour montrer quelque chose aux autres. Un seul par joueur.</summary>
    public struct Marque
    {
        public byte Joueur;
        public GenreMarque Genre;
        public Vector3 Position;

        public void Ecrire(TamponEcriture message) => message.Octet(Joueur).Octet((byte)Genre).Position(Position);

        public static Marque Lire(TamponLecture message) => new()
        {
            Joueur = message.Octet(),
            Genre = (GenreMarque)message.Octet(),
            Position = message.Position()
        };
    }

    /// <summary>Nouvelle à montrer aux joueurs. Le texte est écrit par l'interface, sauf pour une règle de map.</summary>
    public enum GenreAnnonce : byte
    {
        Texte,
        Courant,

        /// <summary>Défi réussi. La valeur donne les points gagnés.</summary>
        DefiReussi,
        DefiManque,
        Brouillard,
        Bombardement,
        Marchand,

        /// <summary>La caisse a changé d'endroit.</summary>
        Caisse,

        /// <summary>Un ami m'a donné des points. La valeur donne son numéro.</summary>
        Don
    }

    public struct Annonce
    {
        public GenreAnnonce Genre;
        public ushort Valeur;
        public string Texte;
    }
}
