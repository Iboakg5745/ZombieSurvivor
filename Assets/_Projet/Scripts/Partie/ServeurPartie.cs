using System;
using System.Collections.Generic;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;
using Random = System.Random;

namespace ZombieSurvivor.Partie
{
    /// <summary>Envoi des messages du serveur : en mémoire pour l'hôte, par le réseau pour ses amis.</summary>
    public interface IEnvoiServeur
    {
        /// <summary>Le message est copié ou envoyé avant le retour : l'appelant réutilise son tampon.</summary>
        /// <param name="fiable">Vrai : arrive toujours, dans l'ordre. Faux : peut se perdre.</param>
        void Envoyer(int client, TamponEcriture message, bool fiable);

        void Deconnecter(int client, string raison);
    }

    /// <summary>
    /// Une partie, du côté de l'hôte. Décide de tout ce qui compte : rounds, ennemis, vie, dégâts, points, achats.
    /// Une nouvelle partie crée un nouvel objet : aucun état ne peut survivre à l'ancienne.
    /// </summary>
    public sealed partial class ServeurPartie
    {
        /// <summary>Secondes entre deux messages sur les ennemis.</summary>
        public const double PeriodeEnnemis = 1d / 15d;

        /// <summary>Secondes entre deux messages sur la position des joueurs.</summary>
        public const double PeriodePoses = 1d / 30d;

        readonly ReglagesPartie m_Reglages;
        readonly CatalogueArmes m_Armes;
        readonly IMap m_Map;
        readonly IEnvoiServeur m_Envoi;
        readonly Random m_Hasard;
        readonly SimulationEnnemis m_Ennemis;
        double m_Heure;

        /// <summary>Identifiant de cette partie, différent à chaque relance.</summary>
        public Guid Id { get; } = Guid.NewGuid();

        public EtatRound Round => m_Round;
        public int EnnemisVivants => m_Ennemis.Vivants;

        /// <summary>
        /// Plafond d'ennemis vivants choisi par l'hôte selon son PC, en plus de celui des règles. Peut changer en
        /// pleine partie. Le nombre d'ennemis à tuer reste le même : ils arrivent seulement moins vite.
        /// </summary>
        public int PlafondVivants { get; set; } = int.MaxValue;

        /// <summary>Tirs refusés par les contrôles, pour les tests et le journal.</summary>
        public int TirsRefuses { get; private set; }

        /// <param name="salon">Vrai : le premier round attend <see cref="Lancer"/>.</param>
        /// <param name="graine">Hasard de la partie : la même graine redonne les mêmes tirages.</param>
        public ServeurPartie(ReglagesPartie reglages, CatalogueArmes armes, CatalogueEnnemis ennemis, IMap map,
            IEnvoiServeur envoi, bool salon, int graine)
        {
            m_Reglages = reglages;
            m_Armes = armes;
            m_Map = map;
            m_Envoi = envoi;
            m_Hasard = new Random(graine);
            m_Ennemis = new SimulationEnnemis(map, ennemis, m_Hasard);
            m_Ennemis.Frappe += Frapper;
            m_Monde = new EtatMonde(map.Definition, reglages.planches);
            m_Offres = new Offres(map.Definition, reglages, armes, m_Monde);
            m_Round.Phase = salon ? PhaseRound.Salon : PhaseRound.Attente;
            PreparerApparitions();
            PreparerObjets();
            PreparerRegles();
        }

        /// <summary>Fait avancer la partie. À appeler une fois par image chez l'hôte, après la lecture des messages.</summary>
        /// <param name="heure">Horloge de l'hôte, en secondes. S'arrête pendant une pause en solo.</param>
        public void Avancer(double heure, float dt)
        {
            m_Heure = heure;
            foreach (var joueur in m_Joueurs)
                Avancer(joueur, dt);

            AvancerRound();
            AvancerSol();
            RamasserBonus();
            AvancerObjets();
            AvancerProjectiles();
            if (m_Monde.Defi.Fin > 0d && m_Heure >= m_Monde.Defi.Fin)
                FinirDefi(false);
            AvancerRegles();
            m_Ennemis.Avancer(heure, dt, Cibles());
            EnvoyerEtats();
        }

        /// <summary>Quitte le salon et commence le compte à rebours du premier round.</summary>
        public void Lancer()
        {
            if (m_Round.Phase != PhaseRound.Salon)
                return;
            m_Round.Phase = PhaseRound.Attente;
            m_DebutChargement = m_Heure;
            DiffuserRound();
        }

        List<Cible> Cibles()
        {
            m_Cibles.Clear();
            foreach (var joueur in m_Joueurs)
            {
                if (joueur.Fiche.Connecte && joueur.Fiche.Situation == SituationJoueur.Debout)
                    m_Cibles.Add(new Cible { Joueur = joueur.Fiche.Numero, Pieds = joueur.Pose.Pieds });
            }
            foreach (var projectile in m_Projectiles)
            {
                if (projectile.Donnees.Genre == GenreProjectile.Leurre && projectile.Vol.Posee)
                    m_Cibles.Add(new Cible { Joueur = Personne, Pieds = projectile.Vol.Position, Attirance = m_Reglages.porteeLeurre });
            }
            return m_Cibles;
        }

        readonly List<Cible> m_Cibles = new();
    }
}
