using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Partie;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Tests.EditMode
{
    /// <summary>
    /// Une partie complète sans Unity : un serveur et plusieurs joueurs reliés en mémoire, une horloge avancée
    /// à la main. Passe par les vrais messages, comme en réseau.
    /// </summary>
    sealed class PartieDeTest : IEnvoiServeur, IDisposable
    {
        public const float Image = 1f / 60f;

        public sealed class Poste : ILienServeur
        {
            public PartieDeTest Partie;
            public int Client;
            public DemandeConnexion Demande;
            public ClientPartie Jeu;
            public PoseJoueur Pose;
            public bool Bouge = true;

            /// <summary>Avance de l'horloge de ce PC sur celle de l'hôte, en secondes. Ne sert qu'aux positions.</summary>
            public double Decalage;
            public string RaisonDepart;
            public readonly List<ReponseServeur> Reponses = new();
            public readonly List<EnnemiTue> Morts = new();
            public readonly FileMessages Recus = new();
            public readonly FileMessages Envoyes = new();

            public FicheJoueur Fiche => Jeu.Moi;

            public void Envoyer(TamponEcriture message, bool fiable) =>
                Envoyes.Deposer(Client, message.Octets, message.Longueur, fiable, Partie.Heure);
        }

        public readonly MapFactice Map = new();
        public readonly ReglagesPartie Reglages = ScriptableObject.CreateInstance<ReglagesPartie>();
        public readonly CatalogueArmes Armes = ScriptableObject.CreateInstance<CatalogueArmes>();
        public readonly CatalogueEnnemis Ennemis = ScriptableObject.CreateInstance<CatalogueEnnemis>();
        public readonly DonneesArme Pistolet = ScriptableObject.CreateInstance<DonneesArme>();
        public readonly DonneesArme Fusil = ScriptableObject.CreateInstance<DonneesArme>();
        public readonly DonneesEnnemi Zombie = ScriptableObject.CreateInstance<DonneesEnnemi>();
        public readonly List<Poste> Postes = new();
        public ServeurPartie Serveur;
        public double Heure = 100d;
        readonly TamponLecture m_Lecture = new();
        int m_ProchainClient;

        public PartieDeTest(int joueurs = 1, bool salon = false)
        {
            Pistolet.id = "pistolet";
            Pistolet.cadence = 600f;
            Pistolet.capacite = 7;
            Pistolet.reserveDepart = 35;
            Fusil.id = "fusil";
            Fusil.famille = FamilleArme.Fusil;
            Fusil.mecanisme = Mecanisme.VerrouLameChargeur;
            Fusil.capacite = 5;
            Fusil.prix = 400;
            Fusil.prixMunitions = 200;
            Fusil.reserveDepart = 20;
            Fusil.reserveMaximale = 40;
            Fusil.degats = 1000f;
            Fusil.penetration = 3;
            Armes.armes = new[] { Pistolet, Fusil };
            Armes.armeDepart = Pistolet;
            Zombie.id = "zombie";
            Ennemis.ennemis = new[] { Zombie };
            Reglages.attentePremiere = 1f;
            Reglages.attenteEntre = 1f;
            Nouvelle(salon);
            for (var i = 0; i < joueurs; i++)
                Arriver("Joueur " + (i + 1));
        }

        public void Nouvelle(bool salon = false)
        {
            Serveur = new ServeurPartie(Reglages, Armes, Ennemis, Map, this, salon, 1234);
            Serveur.Avancer(Heure, 0f);
        }

        public Poste Arriver(string pseudo, Guid? identite = null)
        {
            var poste = new Poste
            {
                Partie = this,
                Client = m_ProchainClient++,
                Demande = new DemandeConnexion
                {
                    Version = DemandeConnexion.VersionDuJeu(Application.version),
                    Joueur = identite ?? Guid.NewGuid(),
                    Pseudo = pseudo
                }
            };
            Postes.Add(poste);
            var refus = Relier(poste);
            if (refus == null)
                return poste;
            Postes.Remove(poste);
            throw new InvalidOperationException(refus);
        }

        public string Relier(Poste poste) => Serveur.Relier(poste.Client, poste.Demande, poste == Postes[0]);

        public void Partir(Poste poste)
        {
            Postes.Remove(poste);
            Serveur.Delier(poste.Client);
        }

        /// <summary>Fait revenir un joueur, comme si son jeu venait de redémarrer.</summary>
        public Poste Revenir(Poste poste) => Arriver(poste.Demande.Pseudo, poste.Demande.Joueur);

        public void Avancer(float duree)
        {
            for (var fin = Heure + duree; Heure < fin;)
                UneImage();
        }

        /// <summary>Avance jusqu'à ce que la condition soit vraie. Lève une exception après la durée maximale.</summary>
        public void AvancerJusqua(Func<bool> condition, float dureeMaximale = 30f)
        {
            for (var fin = Heure + dureeMaximale; !condition();)
            {
                if (Heure > fin)
                    throw new TimeoutException("La condition attendue n'est jamais arrivée.");
                UneImage();
            }
        }

        public void UneImage()
        {
            Heure += Image;
            foreach (var marcheur in Map.Marcheurs)
                marcheur.Avancer(Image);
            foreach (var poste in Postes)
            {
                if (poste.Jeu != null && poste.Bouge)
                    poste.Jeu.EnvoyerPose(poste.Pose, Heure + poste.Decalage);
            }
            Livrer();
            Serveur.Avancer(Heure, Image);
            Livrer();
        }

        public void Livrer()
        {
            foreach (var poste in Postes.ToArray())
            {
                while (poste.Envoyes.Retirer(Heure, out var client, out var octets, out var longueur))
                    Serveur.Recevoir(client, octets, longueur);
                while (poste.Recus.Retirer(Heure, out _, out var octets, out var longueur))
                    Recevoir(poste, octets, longueur);
            }
        }

        void Recevoir(Poste poste, byte[] octets, int longueur)
        {
            if (!ClientPartie.EstBienvenue(octets, longueur))
            {
                poste.Jeu.Recevoir(m_Lecture.Lire(octets, longueur), Heure);
                return;
            }

            var jeu = poste.Jeu = new ClientPartie(poste, Armes, octets, longueur, Heure);
            jeu.Placement += (pieds, lacet) => poste.Pose = Debout(pieds, lacet);
            jeu.Reponse += (reponse, _, _) => poste.Reponses.Add(reponse);
            jeu.EnnemiMort += poste.Morts.Add;
            jeu.EnvoyerPret();
        }

        public static PoseJoueur Debout(Vector3 pieds, float lacet = 0f) => new()
        {
            Pieds = pieds,
            Lacet = lacet,
            Tete = Vector3.up * 1.65f,
            RotationTete = Quaternion.Euler(0f, lacet, 0f),
            MainGauche = new Vector3(-0.2f, 1.2f, 0.4f),
            RotationGauche = Quaternion.identity,
            MainDroite = new Vector3(0.2f, 1.2f, 0.4f),
            RotationDroite = Quaternion.identity
        };

        /// <summary>Avance jusqu'à ce que ce round soit en cours.</summary>
        public void JusquAuRound(int numero) => AvancerJusqua(() =>
            Postes[0].Jeu?.Round is { Phase: PhaseRound.EnCours } round && round.Numero == numero, 60f);

        /// <summary>Distance en dessous de laquelle un ennemi n'est plus visé.</summary>
        public float ViseeMinimale;

        /// <summary>Place d'un ennemi vivant que ce joueur a sous les yeux, ou -1.</summary>
        public int EnnemiVisible(Poste poste, out EtatEnnemi etat)
        {
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (poste.Jeu.Ennemis.Lire(id, poste.Jeu.HeureEnnemis(Heure), out etat)
                    && Map.LigneDeVue(poste.Pose.Yeux, etat.Position)
                    && Vector3.Distance(poste.Pose.Pieds, etat.Position) >= ViseeMinimale)
                    return id;
            }
            etat = default;
            return -1;
        }

        /// <summary>Tir vers le premier ennemi affiché, dirigé vers sa poitrine.</summary>
        public TirJoueur Viser(Poste poste, ZoneCorps zone = ZoneCorps.Torse)
        {
            if (EnnemiVisible(poste, out var etat) < 0)
                throw new InvalidOperationException("Aucun ennemi à viser.");
            var tir = new TirJoueur { Origine = poste.Pose.Yeux };
            var vers = etat.Position + Vector3.up * 1.2f - tir.Origine;
            tir.Direction = vers.normalized;
            tir.Ajouter(new Touche
            {
                Ennemi = etat.Id, Generation = etat.Generation, Zone = zone, Distance = vers.magnitude - 0.3f
            });
            return tir;
        }

        /// <summary>Tue tous les ennemis du round en cours, par de vrais tirs du premier joueur.</summary>
        public void FinirLeRound()
        {
            var poste = Postes[0];
            var numero = poste.Jeu.Round.Numero;
            var fin = Heure + 400d;
            while (poste.Jeu.Round.Phase == PhaseRound.EnCours && poste.Jeu.Round.Numero == numero)
            {
                if (Heure > fin)
                    throw new TimeoutException($"Le round {numero} ne se termine pas : {poste.Jeu.Restants} restants.");
                if (poste.Jeu.PeutTirer(0, Heure) && EnnemiVisible(poste, out _) >= 0)
                    poste.Jeu.Tirer(0, Viser(poste, ZoneCorps.Tete), Heure);
                else if (!Mecanique.PeutTirer(poste.Jeu.Arme(0))
                         && Mecanique.ProchainGeste(poste.Jeu.Arme(0), poste.Jeu.DonneesArme(0)) is { } geste)
                    poste.Jeu.Faire(0, geste);
                UneImage();
            }
        }

        void IEnvoiServeur.Envoyer(int client, TamponEcriture message, bool fiable)
        {
            var poste = Postes.Find(p => p.Client == client);
            poste?.Recus.Deposer(0, message.Octets, message.Longueur, fiable, Heure);
        }

        void IEnvoiServeur.Deconnecter(int client, string raison)
        {
            var poste = Postes.Find(p => p.Client == client);
            if (poste == null)
                return;
            poste.RaisonDepart = raison;
            Postes.Remove(poste);
        }

        public void Dispose()
        {
            foreach (var objet in new Object[] { Reglages, Armes, Ennemis, Pistolet, Fusil, Zombie })
                Object.DestroyImmediate(objet);
        }
    }
}
