using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    // Objets de la map, bonus, défi, projectiles, repères et nouvelles.
    public sealed partial class ClientPartie
    {
        readonly List<Projectile> m_Projectiles = new();

        /// <summary>État commun à toute l'équipe, à jour.</summary>
        public EtatMonde Monde { get; }

        /// <summary>Projectiles en vol, posés ou annoncés.</summary>
        public IReadOnlyList<Projectile> Projectiles => m_Projectiles;

        /// <summary>Un objet de la map a changé : numéro, état précédent.</summary>
        public event Action<int, EtatObjet> ObjetChange;

        /// <summary>Courant, bonus, défi ou brouillard ont changé.</summary>
        public event Action MondeChange;
        public event Action<Annonce> AnnonceRecue;
        public event Action<Projectile> ProjectileLance;

        /// <summary>Un projectile n'existe plus. Le point est celui de l'explosion, ou null s'il a seulement disparu.</summary>
        public event Action<Projectile, Vector3?> ProjectileFini;
        public event Action<Marque> MarquePosee;

        /// <summary>Lance une grenade ou un équipement. Le serveur vérifie qu'il m'en reste.</summary>
        /// <param name="depart">Position de la main.</param>
        /// <param name="elan">Vitesse donnée, en m/s.</param>
        public bool Lancer(GenreProjectile genre, Vector3 depart, Vector3 elan)
        {
            if (Moi.Situation != SituationJoueur.Debout || !Reste(genre))
                return false;
            m_Lien.Envoyer(Message(VersServeur.Lancer).Octet((byte)genre).Exact(depart).Exact(elan), true);
            return true;
        }

        /// <summary>Vrai s'il me reste de quoi lancer cela.</summary>
        public bool Reste(GenreProjectile genre) => genre switch
        {
            GenreProjectile.Grenade => Moi.Grenades > 0,
            GenreProjectile.Leurre => Moi.Equipement == GenreEquipement.Leurre,
            GenreProjectile.Mine => Moi.Equipement == GenreEquipement.Mine,
            _ => false
        };

        /// <summary>Donne des points à un joueur proche. La réponse arrive par <see cref="Reponse"/>.</summary>
        public void Donner(int joueur) => m_Lien.Envoyer(Demander(VersServeur.Donner).Octet((byte)joueur), true);

        public void Marquer(GenreMarque genre, Vector3 position)
        {
            Message(VersServeur.Marquer);
            new Marque { Joueur = Numero, Genre = genre, Position = position }.Ecrire(m_Message);
            m_Lien.Envoyer(m_Message, true);
        }

        void RecevoirObjet(TamponLecture message)
        {
            var numero = message.Octet();
            var etat = EtatObjet.Lire(message);
            if (numero >= Monde.Objets.Length)
                return;
            var avant = Monde.Objets[numero];
            Monde.Objets[numero] = etat;
            ObjetChange?.Invoke(numero, avant);
        }

        void RecevoirMonde(TamponLecture message)
        {
            Monde.LireCommun(message);
            MondeChange?.Invoke();
        }

        void RecevoirProjectile(TamponLecture message)
        {
            var projectile = Projectile.Lire(message);
            m_Projectiles.Add(projectile);
            ProjectileLance?.Invoke(projectile);
        }

        void RecevoirFin(ushort numero, Vector3? explosion)
        {
            var indice = m_Projectiles.FindIndex(p => p.Numero == numero);
            if (indice < 0)
                return;
            var projectile = m_Projectiles[indice];
            m_Projectiles.RemoveAt(indice);
            ProjectileFini?.Invoke(projectile, explosion);
        }
    }
}
