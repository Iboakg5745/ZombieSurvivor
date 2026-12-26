using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    /// <summary>Envoi des messages d'un joueur : en mémoire chez l'hôte, par le réseau ailleurs.</summary>
    public interface ILienServeur
    {
        /// <summary>Le message est copié ou envoyé avant le retour : l'appelant réutilise son tampon.</summary>
        void Envoyer(TamponEcriture message, bool fiable);
    }

    /// <summary>Un ennemi vient de mourir.</summary>
    public struct EnnemiTue
    {
        public byte Ennemi;
        public byte Generation;
        public ZoneCorps Zone;
        public byte Tueur;
        public Vector3 Direction;
    }

    /// <summary>
    /// Une partie, vue par un joueur : ce que le serveur a dit, et les demandes à lui envoyer. L'hôte passe
    /// aussi par ici. Un message de bienvenue crée un nouvel objet : rien ne reste de la partie précédente.
    /// </summary>
    public sealed partial class ClientPartie
    {
        /// <summary>Retard d'affichage des autres joueurs et des ennemis, en secondes.</summary>
        public const double RetardJoueurs = 0.12d;
        public const double RetardEnnemis = 0.14d;

        const float k_Teleportation = 3f;

        sealed class JoueurVu
        {
            public readonly HorlogeServeur Horloge = new(); // l'heure de ce joueur, pas celle du serveur
            public readonly Historique<PoseJoueur> Poses = new(24, PoseJoueur.Melanger);
        }

        readonly ILienServeur m_Lien;
        readonly TamponEcriture m_Message = new();
        readonly List<FicheJoueur> m_Fiches = new();
        readonly List<JoueurVu> m_JoueursVus = new();
        readonly HorlogeServeur m_Horloge = new();
        readonly TirJoueur m_TirRecu = new();
        byte m_Placement;
        ushort m_DerniereDemande;

        public Guid Id { get; }

        /// <summary>Mon numéro dans <see cref="Joueurs"/>.</summary>
        public byte Numero { get; }
        public string MapId { get; }
        public string MapNom { get; }
        public int MapVersion { get; }
        public string MapEmpreinte { get; }

        public EtatRound Round { get; private set; }

        /// <summary>Ennemis encore à tuer, à jour pendant tout le round.</summary>
        public int Restants { get; private set; }
        public IReadOnlyList<FicheJoueur> Joueurs => m_Fiches;
        public FicheJoueur Moi => m_Fiches[Numero];
        public EnnemisVus Ennemis { get; } = new();

        /// <summary>Une demande, par exemple un achat, attend encore la réponse du serveur.</summary>
        public bool DemandeEnCours { get; private set; }

        /// <summary>Le round a changé de numéro ou de phase. Reçoit l'état précédent.</summary>
        public event Action<EtatRound> RoundChange;

        /// <summary>La fiche d'un joueur a changé.</summary>
        public event Action<FicheJoueur> FicheChangee;

        /// <summary>Le serveur place mon joueur : pieds, direction en degrés.</summary>
        public event Action<Vector3, float> Placement;

        /// <summary>Un ennemi m'a touché : dégâts, direction du coup.</summary>
        public event Action<int, Vector3> Blessure;

        /// <summary>Un autre joueur a tiré ou frappé au couteau. L'objet reçu ne vaut que pendant l'appel.</summary>
        public event Action<byte, TirJoueur> TirVu;
        public event Action<EnnemiTue> EnnemiMort;

        /// <summary>
        /// Réponse à une demande : résultat, objet de la map ou -1, emplacement de l'arme reçue ou -1.
        /// </summary>
        public event Action<ReponseServeur, int, int> Reponse;

        public static bool EstBienvenue(byte[] octets, int longueur) =>
            longueur > 0 && octets[0] == (byte)VersClient.Bienvenue;

        /// <param name="bienvenue">Message complet, voir <see cref="EstBienvenue"/>.</param>
        /// <param name="heure">Horloge locale, la même que pour les autres méthodes.</param>
        /// <exception cref="System.IO.InvalidDataException">Message abîmé.</exception>
        public ClientPartie(ILienServeur lien, CatalogueArmes armes, byte[] bienvenue, int longueur, double heure)
        {
            m_Lien = lien;
            m_CatalogueArmes = armes;
            var message = new TamponLecture().Lire(bienvenue, longueur);
            message.Octet();
            Id = message.Identifiant();
            Numero = message.Octet();
            m_Horloge.Recevoir(message.Temps(), heure);
            MapId = message.Texte();
            MapNom = message.Texte();
            MapVersion = message.Entier();
            MapEmpreinte = message.Texte();
            Round = EtatRound.Lire(message);
            Restants = Round.Restants;
            int nombre = message.Octet();
            for (var i = 0; i < nombre; i++)
                Fiche(i).Lire(message);
            Monde = new EtatMonde(message);
            for (int i = message.Octet(); i > 0; i--)
                m_AuSol.Add(ChoseAuSol.Lire(message));
            for (int i = message.Octet(); i > 0; i--)
                m_Projectiles.Add(Projectile.Lire(message));
            Fiche(Numero);
            AccorderArmes();
        }

        /// <summary>Heure du serveur, estimée.</summary>
        public double HeureServeur(double heure) => m_Horloge.Maintenant(heure);

        /// <summary>Heure à laquelle afficher les ennemis.</summary>
        public double HeureEnnemis(double heure) => m_Horloge.Maintenant(heure) - RetardEnnemis;

        /// <summary>Position à afficher pour un autre joueur, ou faux si elle n'est pas connue.</summary>
        public bool Pose(int joueur, double heure, out PoseJoueur pose)
        {
            var vu = m_JoueursVus[joueur];
            return vu.Poses.Lire(vu.Horloge.Maintenant(heure) - RetardJoueurs, out pose);
        }

        /// <summary>Map chargée : à partir de maintenant, le serveur peut placer le joueur.</summary>
        public void EnvoyerPret() => m_Lien.Envoyer(Message(VersServeur.Pret).Identifiant(Id), true);

        public void EnvoyerPose(in PoseJoueur pose, double heure)
        {
            // Une image de plus que zéro : zéro veut dire « aucune position reçue ».
            Message(VersServeur.Pose).Octet(m_Placement).Naturel((uint)(heure * 1000d) + 1u);
            pose.Ecrire(m_Message);
            m_Lien.Envoyer(m_Message, false);
        }

        /// <summary>Demande d'acheter ou d'utiliser un objet de la map. La réponse arrive par <see cref="Reponse"/>.</summary>
        /// <param name="emplacement">Arme en main, remplacée si tous les emplacements sont pris.</param>
        public void Utiliser(int objet, int emplacement) =>
            m_Lien.Envoyer(Demander(VersServeur.Utiliser).Octet((byte)objet).Octet((byte)emplacement), true);

        /// <summary>Commence un message qui attend une réponse. Son numéro empêche le serveur de le traiter deux fois.</summary>
        TamponEcriture Demander(VersServeur type)
        {
            DemandeEnCours = true;
            return Message(type).Court(++m_DerniereDemande);
        }

        /// <summary>Commence ou arrête de réanimer un joueur à terre. Le serveur mesure la durée.</summary>
        public void Reanimer(int joueur, bool debut) =>
            m_Lien.Envoyer(Message(VersServeur.Reanimer).Octet((byte)joueur).Booleen(debut), true);

        /// <summary>Traite un message du serveur, sauf la bienvenue.</summary>
        /// <exception cref="System.IO.InvalidDataException">Message abîmé, à ignorer.</exception>
        public void Recevoir(TamponLecture message, double heure)
        {
            switch ((VersClient)message.Octet())
            {
                case VersClient.Ennemis:
                    var heureServeur = message.Temps();
                    m_Horloge.Recevoir(heureServeur, heure);
                    var restants = message.Court();
                    if (Round.Phase == PhaseRound.EnCours)
                        Restants = restants;
                    Ennemis.Recevoir(heureServeur, message, message.Octet());
                    break;
                case VersClient.Poses:
                    RecevoirPoses(message, heure);
                    break;
                case VersClient.Fiche:
                    RecevoirFiche(message);
                    break;
                case VersClient.Round:
                    var ancien = Round;
                    Round = EtatRound.Lire(message);
                    Restants = Round.Restants;
                    RoundChange?.Invoke(ancien);
                    break;
                case VersClient.Objet:
                    RecevoirObjet(message);
                    break;
                case VersClient.Monde:
                    RecevoirMonde(message);
                    break;
                case VersClient.Annonce:
                    AnnonceRecue?.Invoke(new Annonce
                    {
                        Genre = (GenreAnnonce)message.Octet(), Valeur = message.Court(), Texte = message.Texte()
                    });
                    break;
                case VersClient.Projectile:
                    RecevoirProjectile(message);
                    break;
                case VersClient.Explosion:
                    var projectile = message.Court();
                    message.Octet();
                    RecevoirFin(projectile, message.Exact());
                    break;
                case VersClient.ProjectileRetire:
                    RecevoirFin(message.Court(), null);
                    break;
                case VersClient.Marque:
                    MarquePosee?.Invoke(Marque.Lire(message));
                    break;
                case VersClient.EnnemiMort:
                    var ennemi = new EnnemiTue { Ennemi = message.Octet() };
                    var zone = message.Octet();
                    ennemi.Zone = (ZoneCorps)(zone >> 4);
                    ennemi.Generation = (byte)(zone & 15);
                    ennemi.Tueur = message.Octet();
                    ennemi.Direction = message.Exact();
                    if (Ennemis.Tuer(ennemi.Ennemi, ennemi.Generation))
                        EnnemiMort?.Invoke(ennemi);
                    break;
                case VersClient.Tir:
                    var tireur = m_TirRecu.LireDuServeur(message);
                    if (tireur < m_Fiches.Count)
                        TirVu?.Invoke(tireur, m_TirRecu);
                    break;
                case VersClient.Blessure:
                    int degats = message.Octet();
                    Blessure?.Invoke(degats, message.Exact());
                    break;
                case VersClient.Placement:
                    m_Placement = message.Octet();
                    var pieds = message.Exact();
                    Placement?.Invoke(pieds, message.Reel());
                    break;
                case VersClient.Reponse:
                    var reponse = (ReponseServeur)message.Octet();
                    int utilise = message.Octet();
                    int emplacement = message.Octet();
                    DemandeEnCours = false;
                    if (m_Jetee >= 0)
                    {
                        m_Jetee = -1;
                        AccorderArmes(); // refusée, l'arme revient dans la main
                    }
                    Reponse?.Invoke(reponse, utilise == ServeurPartie.Personne ? -1 : utilise,
                        emplacement == ServeurPartie.Personne ? -1 : emplacement);
                    break;
                case VersClient.SolPose:
                    RecevoirSol(message);
                    break;
                case VersClient.SolRetire:
                    RecevoirSolRetire(message);
                    break;
            }
        }

        void RecevoirPoses(TamponLecture message, double heure)
        {
            int nombre = message.Octet();
            for (var i = 0; i < nombre; i++)
            {
                var numero = message.Octet();
                var heureJoueur = message.Naturel() / 1000d;
                var pose = PoseJoueur.Lire(message);
                if (numero == Numero || numero >= m_JoueursVus.Count)
                    continue;

                var vu = m_JoueursVus[numero];
                if (!vu.Poses.Vide && heureJoueur <= vu.Poses.DerniereHeure)
                    continue;
                // Placé ailleurs par le serveur : apparaître là-bas, sans traverser la map.
                if (vu.Poses.Lire(double.MaxValue, out var derniere)
                    && (derniere.Pieds - pose.Pieds).sqrMagnitude > k_Teleportation * k_Teleportation)
                    vu.Poses.Effacer();
                vu.Horloge.Recevoir(heureJoueur, heure);
                vu.Poses.Ajouter(heureJoueur, pose);
            }
        }

        void RecevoirFiche(TamponLecture message)
        {
            m_FicheRecue.Lire(message);
            var fiche = Fiche(m_FicheRecue.Numero);
            var change = m_FicheRecue.EnVie != fiche.EnVie;
            fiche.Copier(m_FicheRecue);
            if (change)
                m_JoueursVus[fiche.Numero] = new JoueurVu(); // son jeu a pu redémarrer entre-temps, et son horloge avec
            if (fiche.Numero == Numero)
                AccorderArmes();
            FicheChangee?.Invoke(fiche);
        }

        readonly FicheJoueur m_FicheRecue = new();

        FicheJoueur Fiche(int numero)
        {
            while (m_Fiches.Count <= numero)
            {
                m_Fiches.Add(new FicheJoueur { Numero = (byte)m_Fiches.Count });
                m_JoueursVus.Add(new JoueurVu());
            }
            return m_Fiches[numero];
        }

        TamponEcriture Message(VersServeur type) => m_Message.Vider().Octet((byte)type);
    }
}
