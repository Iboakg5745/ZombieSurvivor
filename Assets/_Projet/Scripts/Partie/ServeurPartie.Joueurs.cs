using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    // Joueurs : arrivée, départ, retour, vie, chute, réanimation, mort.
    public sealed partial class ServeurPartie
    {
        const int k_NumerosMaximum = 250;
        const float k_HauteurYeux = 1.65f;

        sealed class JoueurServeur
        {
            public readonly FicheJoueur Fiche = new();
            public Guid Id;
            public bool Hote;

            /// <summary>Connexion actuelle, ou -1.</summary>
            public int Client = -1;

            /// <summary>Map chargée : peut apparaître et reçoit les positions.</summary>
            public bool Pret;

            public PoseJoueur Pose;
            public uint HeurePose;

            /// <summary>Change à chaque déplacement forcé : une position envoyée avant est ignorée.</summary>
            public byte Placement;

            public double DernierDegat = double.NegativeInfinity;
            public double ProtegeJusqua = double.NegativeInfinity;
            public float Regeneration;
            public double DernierTir = double.NegativeInfinity;
            public double DernierCouteau = double.NegativeInfinity;
            public ushort DerniereDemande;
            public double DernierMaintien = double.NegativeInfinity;
            public double DernierLancer = double.NegativeInfinity;
            public double DerniereMarque = double.NegativeInfinity;

            /// <summary>Planches clouées pendant ce round.</summary>
            public int PlanchesPayees;

            /// <summary>Zone où il se trouve, ou -1.</summary>
            public int Zone = -1;

            /// <summary>Emplacement du pistolet prêté pendant qu'il est à terre, ou -1.</summary>
            public int PistoletPrete = -1;

            /// <summary>Fiche à envoyer à tous, tout de suite ou au prochain envoi groupé.</summary>
            public bool Modifiee;
            public bool Urgente;
            public double ProchaineFiche;
        }

        readonly List<JoueurServeur> m_Joueurs = new();

        public int Connectes
        {
            get
            {
                var nombre = 0;
                foreach (var joueur in m_Joueurs)
                    nombre += joueur.Fiche.Connecte ? 1 : 0;
                return nombre;
            }
        }

        /// <summary>Raison de refuser ce joueur, en français, ou null s'il peut entrer.</summary>
        public string Examiner(DemandeConnexion demande, bool hote = false)
        {
            var version = DemandeConnexion.VersionDuJeu(Application.version);
            if (demande.Version != version)
                return $"Version différente : l'hôte joue en {version}, toi en {demande.Version}. Installez la même version.";

            var connu = Trouver(demande.Joueur);
            if (connu is { Hote: true } && !hote)
                return "Ce jeu a le même identifiant de joueur que l'hôte. Pour lancer deux jeux sur un même PC, ajoute l'argument -playerId joueur2 au second.";
            if (connu is not { Fiche: { Connecte: true } } && Connectes >= m_Reglages.joueursMaximum)
                return $"Partie pleine : {m_Reglages.joueursMaximum} joueurs maximum.";
            if (connu == null && m_Joueurs.Count >= k_NumerosMaximum)
                return "Trop de joueurs différents sont déjà passés dans cette partie. L'hôte doit la relancer.";
            return null;
        }

        /// <summary>Fait entrer un joueur, nouveau ou de retour. Renvoie la raison d'un refus, ou null.</summary>
        public string Relier(int client, DemandeConnexion demande, bool hote = false)
        {
            var refus = Examiner(demande, hote);
            if (refus != null)
                return refus;

            var joueur = Trouver(demande.Joueur);
            if (joueur == null)
            {
                joueur = new JoueurServeur { Id = demande.Joueur, Hote = hote, Placement = (byte)m_Hasard.Next(256) };
                joueur.Fiche.Numero = (byte)m_Joueurs.Count;
                joueur.Fiche.Points = m_Reglages.pointsDepart;
                joueur.Fiche.ReanimationsSeul = (byte)m_Reglages.reanimationsSeul;
                Equiper(joueur);
                joueur.Fiche.Vie = joueur.Fiche.VieMaximale;
                m_Joueurs.Add(joueur);
            }
            else if (joueur.Client >= 0)
            {
                // Il revient avant que son ancienne connexion ait expiré : la nouvelle la remplace.
                var ancien = joueur.Client;
                Quitter(joueur);
                m_Envoi.Deconnecter(ancien, "Le même joueur s'est reconnecté.");
            }

            joueur.Client = client;
            joueur.Fiche.Pseudo = demande.Pseudo;
            joueur.Fiche.Connecte = true;
            joueur.Fiche.DernierGeste = 0; // son jeu recompte à partir de zéro
            joueur.DerniereDemande = 0;
            Changer(joueur, true);
            EnvoyerBienvenue(joueur);
            return null;
        }

        /// <summary>Connexion perdue ou fermée. L'état du joueur reste en mémoire pour son retour.</summary>
        public void Delier(int client)
        {
            var joueur = Trouver(client);
            if (joueur != null)
                Quitter(joueur);
        }

        void Quitter(JoueurServeur joueur)
        {
            joueur.Client = -1;
            joueur.Pret = false;
            joueur.Fiche.Connecte = false;
            ArreterDeReanimer(joueur);
            if (joueur.Fiche.Situation == SituationJoueur.ATerre)
                OublierChute(joueur);

            // Debout ou à terre, il reviendra avec tout son état. Mort, il suit la règle normale.
            if (joueur.Fiche.Situation != SituationJoueur.Mort)
                joueur.Fiche.Situation = SituationJoueur.Attente;
            Changer(joueur, true);
            VerifierFin();
        }

        /// <summary>Le joueur a fini de charger la map.</summary>
        void RecevoirPret(JoueurServeur joueur, Guid partie)
        {
            if (partie != Id || joueur.Pret)
                return;

            joueur.Pret = true;
            // Avant le premier round, on apparaît tout de suite. Ensuite, au début du round suivant.
            if (m_Round.Numero == 0)
                Apparaitre(joueur);
        }

        /// <summary>Met sur la map ceux qui attendent : nouveaux, revenus et morts du round précédent.</summary>
        void FaireEntrerLesJoueurs()
        {
            foreach (var joueur in m_Joueurs)
            {
                if (joueur.Pret && joueur.Fiche.Situation is SituationJoueur.Attente or SituationJoueur.Mort)
                    Apparaitre(joueur);
            }
        }

        void Apparaitre(JoueurServeur joueur)
        {
            if (!joueur.Pret)
                return;

            if (joueur.Fiche.Situation == SituationJoueur.Mort)
                Equiper(joueur);
            joueur.Fiche.Situation = SituationJoueur.Debout;
            joueur.Fiche.Vie = joueur.Fiche.VieMaximale;
            joueur.DernierDegat = double.NegativeInfinity;
            joueur.ProtegeJusqua = m_Heure + m_Reglages.protectionReleve;

            var departs = m_Map.Definition.departs;
            var depart = departs[joueur.Fiche.Numero % departs.Length];
            Placer(joueur, depart.Monde, depart.rotation);
            Changer(joueur, true);
        }

        void Placer(JoueurServeur joueur, Vector3 pieds, float lacet)
        {
            joueur.Placement++;
            joueur.HeurePose = 0;
            var droit = Quaternion.Euler(0f, lacet, 0f);
            joueur.Pose = new PoseJoueur
            {
                Pieds = pieds,
                Lacet = lacet,
                Tete = Vector3.up * k_HauteurYeux,
                RotationTete = droit,
                MainGauche = Vector3.up + droit * Vector3.left * 0.25f,
                RotationGauche = droit,
                MainDroite = Vector3.up + droit * Vector3.right * 0.25f,
                RotationDroite = droit
            };
            Message(VersClient.Placement).Octet(joueur.Placement).Exact(pieds).Reel(lacet);
            Envoyer(joueur, true);
        }

        /// <summary>Équipement de départ, atouts perdus. Les points restent.</summary>
        void Equiper(JoueurServeur joueur)
        {
            Depouiller(joueur);
            joueur.Fiche.Armes[0] = Neuve(m_Armes.armeDepart);
            joueur.Fiche.Grenades = (byte)m_Reglages.grenadesDepart;
        }

        void Depouiller(JoueurServeur joueur)
        {
            var fiche = joueur.Fiche;
            joueur.PistoletPrete = -1;
            fiche.Atouts = 0;
            fiche.EmplacementsOuverts = 2;
            fiche.VieMaximale = (ushort)m_Reglages.vie;
            fiche.Grenades = fiche.NombreEquipement = 0;
            fiche.Equipement = GenreEquipement.Aucun;
            for (var i = 0; i < FicheJoueur.Emplacements; i++)
                fiche.Armes[i] = EtatArme.Aucune;
        }

        /// <summary>Arme neuve. Améliorée, elle a aussi toute sa réserve.</summary>
        EtatArme Neuve(DonneesArme arme, int niveau = 0)
        {
            var etat = Mecanique.Neuve((byte)m_Armes.Numero(arme), arme);
            etat.Niveau = (byte)niveau;
            if (niveau > 0)
                etat.Reserve = (ushort)arme.ReserveAuNiveau(niveau);
            return etat;
        }

        void Avancer(JoueurServeur joueur, float dt)
        {
            if (!joueur.Fiche.Connecte)
                return;
            if (joueur.Fiche.Situation == SituationJoueur.ATerre)
                AvancerATerre(joueur);
            else if (joueur.Fiche.Situation == SituationJoueur.Debout)
                Regenerer(joueur, dt);
        }

        void Regenerer(JoueurServeur joueur, float dt)
        {
            var manque = joueur.Fiche.VieMaximale - joueur.Fiche.Vie;
            var the = joueur.Fiche.A(Atout.TheNoir);
            if (manque <= 0 || m_Heure < joueur.DernierDegat + m_Reglages.delaiRegeneration * (the ? m_Reglages.attenteThe : 1f))
                return;

            joueur.Regeneration += m_Reglages.regenerationParSeconde * (the ? m_Reglages.regenerationThe : 1f) * dt;
            var gain = Mathf.Min(manque, Mathf.FloorToInt(joueur.Regeneration));
            if (gain < Mathf.Min(manque, m_Reglages.pasRegeneration))
                return;
            joueur.Regeneration = 0f;
            joueur.Fiche.Vie += (ushort)gain;
            Changer(joueur);
        }

        /// <summary>Un ennemi touche un joueur, ou frappe un leurre.</summary>
        void Frapper(byte numero, float degats, Vector3 direction)
        {
            if (numero != Personne)
                BlesserJoueur(m_Joueurs[numero], degats, direction);
        }

        void BlesserJoueur(JoueurServeur joueur, float degats, Vector3 direction)
        {
            if (degats <= 0f || joueur.Fiche.Situation != SituationJoueur.Debout || m_Heure < joueur.ProtegeJusqua)
                return;

            joueur.DernierDegat = m_Heure;
            joueur.Regeneration = 0f;
            var perte = Mathf.Min(joueur.Fiche.Vie, Mathf.Max(1, Mathf.RoundToInt(degats)));
            joueur.Fiche.Vie -= (ushort)perte;
            Changer(joueur, true);
            Message(VersClient.Blessure).Octet((byte)Mathf.Min(perte, byte.MaxValue)).Exact(direction);
            Envoyer(joueur, true);

            if (joueur.Fiche.Vie == 0)
                Tomber(joueur);
        }

        void Tomber(JoueurServeur joueur)
        {
            ArreterDeReanimer(joueur);
            joueur.Fiche.Situation = SituationJoueur.ATerre;
            joueur.Fiche.Chutes++;
            joueur.Fiche.SeReleveSeul = false;
            joueur.Fiche.Reanimateur = -1;
            joueur.Fiche.FinATerre = m_Heure + m_Reglages.dureeAgonie;
            PreterPistolet(joueur);
            Changer(joueur, true);
            if (m_Monde.Defi.Genre == GenreDefi.SansChute)
                FinirDefi(false);
            VerifierFin();
        }

        /// <summary>À terre, on se défend au pistolet. Sans pistolet à soi, on en reçoit un le temps d'être relevé.</summary>
        void PreterPistolet(JoueurServeur joueur)
        {
            foreach (var etat in joueur.Fiche.Armes)
            {
                if (!etat.EstVide && m_Armes[etat.Arme].famille == FamilleArme.Pistolet)
                    return;
            }
            var place = Array.FindIndex(joueur.Fiche.Armes, a => a.EstVide);
            if (place < 0)
                return;
            joueur.Fiche.Armes[place] = Neuve(m_Armes.armeDepart);
            joueur.PistoletPrete = place;
        }

        void AvancerATerre(JoueurServeur joueur)
        {
            var fiche = joueur.Fiche;
            if (fiche.Reanimateur >= 0)
            {
                var aide = m_Joueurs[fiche.Reanimateur];
                if (!PeutAider(aide, joueur, 1.3f))
                    AnnulerReanimation(joueur);
                else if (m_Heure >= fiche.FinReanimation)
                {
                    Gagner(aide, m_Reglages.pointsReanimation);
                    aide.Fiche.Reanimations++;
                    Changer(aide, true);
                    Relever(joueur);
                }
            }
            else if (m_Heure >= fiche.FinATerre)
            {
                if (fiche.SeReleveSeul)
                    Relever(joueur);
                else
                    Mourir(joueur);
            }
        }

        void RecevoirReanimer(JoueurServeur aide, int numero, bool debut)
        {
            if (numero >= m_Joueurs.Count)
                return;
            var blesse = m_Joueurs[numero];
            if (!debut)
            {
                if (blesse.Fiche.Reanimateur == aide.Fiche.Numero)
                    AnnulerReanimation(blesse);
                return;
            }
            if (blesse.Fiche.Situation != SituationJoueur.ATerre || !blesse.Fiche.Connecte
                || blesse.Fiche.Reanimateur >= 0 || !PeutAider(aide, blesse, 1.15f))
                return;

            ArreterDeReanimer(aide);
            // Le temps restant avant la mort est mis de côté : il ne s'écoule pas pendant la réanimation.
            blesse.Fiche.FinATerre -= m_Heure;
            blesse.Fiche.Reanimateur = aide.Fiche.Numero;
            blesse.Fiche.FinReanimation = m_Heure + m_Reglages.dureeReanimation * (aide.Fiche.A(Atout.Fiole) ? m_Reglages.reanimationFiole : 1f);
            Changer(blesse, true);
        }

        bool PeutAider(JoueurServeur aide, JoueurServeur blesse, float marge)
        {
            var portee = m_Reglages.porteeReanimation * marge;
            return aide != blesse && aide.Fiche.Connecte && aide.Fiche.Situation == SituationJoueur.Debout
                && (aide.Pose.Pieds - blesse.Pose.Pieds).sqrMagnitude <= portee * portee;
        }

        void AnnulerReanimation(JoueurServeur blesse)
        {
            if (blesse.Fiche.Reanimateur < 0)
                return;
            blesse.Fiche.Reanimateur = -1;
            blesse.Fiche.FinATerre += m_Heure;
            Changer(blesse, true);
        }

        void ArreterDeReanimer(JoueurServeur aide)
        {
            foreach (var blesse in m_Joueurs)
            {
                if (blesse.Fiche.Reanimateur == aide.Fiche.Numero)
                    AnnulerReanimation(blesse);
            }
        }

        void Relever(JoueurServeur joueur)
        {
            OublierChute(joueur);
            joueur.Fiche.Situation = SituationJoueur.Debout;
            joueur.Fiche.Vie = (ushort)Mathf.Min(m_Reglages.vieApresReanimation, joueur.Fiche.VieMaximale);
            joueur.DernierDegat = m_Heure;
            joueur.Regeneration = 0f;
            joueur.ProtegeJusqua = m_Heure + m_Reglages.protectionReleve;
            Changer(joueur, true);
        }

        void OublierChute(JoueurServeur joueur)
        {
            joueur.Fiche.SeReleveSeul = false;
            joueur.Fiche.Reanimateur = -1;
            if (joueur.PistoletPrete >= 0)
                joueur.Fiche.Armes[joueur.PistoletPrete] = EtatArme.Aucune;
            joueur.PistoletPrete = -1;
        }

        void Mourir(JoueurServeur joueur)
        {
            OublierChute(joueur);
            joueur.Fiche.Situation = SituationJoueur.Mort;
            Depouiller(joueur);
            Changer(joueur, true);
            VerifierFin();
        }

        /// <summary>
        /// Fin de partie quand plus aucun joueur connecté n'est debout. Un joueur seul se relève d'abord sans aide,
        /// un nombre limité de fois. Ceux qui attendent ou sont déconnectés ne comptent pas.
        /// </summary>
        void VerifierFin()
        {
            if (m_Round.Numero == 0 || m_Round.Phase == PhaseRound.Termine)
                return;

            JoueurServeur dernier = null;
            var enJeu = 0;
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Fiche.Connecte || joueur.Fiche.Situation == SituationJoueur.Attente)
                    continue;
                if (joueur.Fiche.Situation == SituationJoueur.Debout
                    || joueur.Fiche is { Situation: SituationJoueur.ATerre, SeReleveSeul: true })
                    return;
                enJeu++;
                dernier = joueur;
            }

            if (enJeu == 1 && dernier.Fiche is { Situation: SituationJoueur.ATerre, ReanimationsSeul: > 0 })
            {
                dernier.Fiche.ReanimationsSeul--;
                dernier.Fiche.SeReleveSeul = true;
                dernier.Fiche.FinATerre = m_Heure + m_Reglages.delaiReanimationSeul;
                Changer(dernier, true);
                return;
            }

            m_Round.Phase = PhaseRound.Termine;
            m_Ennemis.Figer(m_Heure);
            DiffuserRound();
        }

        JoueurServeur Trouver(Guid id) => m_Joueurs.Find(j => j.Id == id);

        JoueurServeur Trouver(int client)
        {
            foreach (var joueur in m_Joueurs)
            {
                if (joueur.Client == client)
                    return joueur;
            }
            return null;
        }
    }
}
