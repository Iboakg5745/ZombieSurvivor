using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    // Rounds et apparition des ennemis.
    public sealed partial class ServeurPartie
    {
        const byte k_Zombie = 0;
        const int k_Essais = 6;
        const double k_DelaiEchec = 0.1d;
        const double k_PeriodeControle = 1d;

        /// <summary>Secondes laissées aux joueurs lents pour charger la map avant le premier round.</summary>
        const double k_AttenteChargement = 25d;

        /// <summary>
        /// Après ce temps sans point valable, on accepte un trajet plus long, ou un point dans le dos des joueurs :
        /// un groupe dispersé peut couvrir tous les points à la fois. Jamais un point dans leur champ de vision.
        /// </summary>
        const double k_Patience = 6d;

        /// <summary>Un ennemi bloqué depuis très longtemps est déplacé même sous les yeux d'un joueur.</summary>
        const double k_BlocageInsupportable = 30d;

        /// <summary>Au-delà, un joueur ne remarque que ce qui est devant lui. En deçà, il peut se retourner à temps.</summary>
        const float k_VuePeripherique = 25f;

        struct Apparition
        {
            public Vector3 Sol;
            public int Zone;
        }

        struct Remplacant
        {
            public float Vie;
            public bool Coureur;
        }

        readonly List<Apparition> m_Apparitions = new();
        readonly Queue<Remplacant> m_AReplacer = new();
        bool[] m_ZonesOuvertes;
        EtatRound m_Round;
        int m_AApparaitre;
        double m_ProchaineApparition;
        double m_DerniereApparition;
        double m_ProchainControle;
        double m_DebutChargement;

        void PreparerApparitions()
        {
            var zones = m_Map.Definition.zones;
            m_ZonesOuvertes = Array.ConvertAll(zones, z => z.ouverte);
            foreach (var point in m_Map.Definition.apparitions)
            {
                // Le point dessiné sur la map est ramené une fois pour toutes sur le sol praticable.
                if (m_Map.AuSol(point.Monde, 2f, out var sol))
                    m_Apparitions.Add(new Apparition { Sol = sol, Zone = Array.FindIndex(zones, z => z.id == point.zone) });
                else
                    Debug.LogWarning($"Point d'apparition hors du sol praticable, ignoré : {point.Monde}");
            }
        }

        void OuvrirZones(string[] identifiants)
        {
            for (var i = 0; i < m_ZonesOuvertes.Length; i++)
                m_ZonesOuvertes[i] |= Array.IndexOf(identifiants, m_Map.Definition.zones[i].id) >= 0;
        }

        void AvancerRound()
        {
            if (m_Round.Phase == PhaseRound.Attente && m_Round.Echeance == 0d)
                CommencerCompteARebours();
            else if (m_Round.Phase == PhaseRound.Attente && m_Heure >= m_Round.Echeance && m_Joueurs.Exists(j => j.Pret))
                CommencerRound(); // sans personne sur la map, le round n'aurait ni cible ni fin
            if (m_Round.Phase != PhaseRound.EnCours)
                return;

            if (m_Heure >= m_ProchaineApparition)
                FaireApparaitre();
            if (m_Heure >= m_ProchainControle)
            {
                m_ProchainControle = m_Heure + k_PeriodeControle;
                ReplacerLesPerdus();
            }
        }

        /// <summary>Le premier round attend que tous aient chargé la map, mais pas indéfiniment.</summary>
        void CommencerCompteARebours()
        {
            var tous = true;
            var un = false;
            foreach (var joueur in m_Joueurs)
            {
                un |= joueur.Pret;
                tous &= joueur.Pret || !joueur.Fiche.Connecte;
            }
            if (!un)
            {
                m_DebutChargement = m_Heure;
                return;
            }
            if (!tous && m_Heure < m_DebutChargement + k_AttenteChargement)
                return;
            m_Round.Echeance = m_Heure + m_Reglages.attentePremiere;
            DiffuserRound();
        }

        void CommencerRound()
        {
            var numero = (ushort)Math.Min(m_Round.Numero + 1, ushort.MaxValue);
            m_Round.Numero = numero;
            m_Round.Phase = PhaseRound.EnCours;
            m_Round.Echeance = 0d;
            FaireEntrerLesJoueurs();
            m_AApparaitre = m_Reglages.Total(numero, JoueursEnJeu());
            m_Round.Total = m_Round.Restants = (ushort)m_AApparaitre;
            m_ProchaineApparition = m_DerniereApparition = m_Heure;
            DiffuserRound();
            PreparerRound(numero);
        }

        int JoueursEnJeu()
        {
            var nombre = 0;
            foreach (var joueur in m_Joueurs)
                nombre += joueur.Fiche.EnVie ? 1 : 0;
            return nombre;
        }

        /// <summary>Un ennemi de moins à tuer. Le dernier termine le round.</summary>
        void CompterMort()
        {
            m_Round.Restants--;
            Signaler(EvenementMap.Tues, -1, ++m_EnnemisTues);
            if (m_Round.Restants > 0)
                return;
            m_Round.Phase = PhaseRound.Attente;
            m_Round.Echeance = m_Heure + m_Reglages.attenteEntre;
            DiffuserRound();
            FinirRound();
        }

        void FaireApparaitre()
        {
            var joueurs = JoueursEnJeu();
            var aReplacer = m_AReplacer.Count > 0;
            if (!aReplacer && m_AApparaitre == 0
                || m_Ennemis.Vivants >= Math.Min(m_Reglages.VivantsMaximum(joueurs), PlafondVivants))
                return;

            if (!ChoisirApparition(out var sol))
            {
                m_ProchaineApparition = m_Heure + k_DelaiEchec;
                return;
            }

            var ennemi = aReplacer
                ? m_AReplacer.Peek()
                : new Remplacant
                {
                    Vie = m_Reglages.VieEnnemi(m_Round.Numero),
                    Coureur = m_Hasard.NextDouble() < m_Reglages.PartCoureurs(m_Round.Numero)
                };
            if (m_Ennemis.Ajouter(k_Zombie, sol, ennemi.Vie, ennemi.Coureur, m_Heure) < 0)
            {
                m_ProchaineApparition = m_Heure + k_DelaiEchec;
                return;
            }

            if (aReplacer)
                m_AReplacer.Dequeue();
            else
                m_AApparaitre--;
            m_DerniereApparition = m_Heure;
            m_ProchaineApparition = m_Heure + m_Reglages.Intervalle(m_Round.Numero, joueurs);
        }

        /// <summary>
        /// Point d'une zone ouverte, ni visible ni collé à un joueur, avec un trajet raisonnable jusqu'à l'un d'eux.
        /// </summary>
        bool ChoisirApparition(out Vector3 sol)
        {
            sol = default;
            if (m_Apparitions.Count == 0)
                return false;

            var presse = m_Heure - m_DerniereApparition > k_Patience;
            var trajetMaximal = presse ? float.PositiveInfinity : m_Reglages.trajetMaximal;
            for (var essai = 0; essai < k_Essais; essai++)
            {
                var candidat = m_Apparitions[m_Hasard.Next(m_Apparitions.Count)];
                if (candidat.Zone < 0 || !m_ZonesOuvertes[candidat.Zone])
                    continue;

                var proche = PlusProche(candidat.Sol, out var distance);
                if (proche == null || distance < m_Reglages.distanceMinimale || EstVisible(candidat.Sol, presse ? 0f : k_VuePeripherique))
                    continue;
                if (!m_Map.Trajet(candidat.Sol, proche.Pose.Pieds, out var longueur) || longueur > trajetMaximal)
                    continue;
                sol = candidat.Sol;
                return true;
            }
            return false;
        }

        JoueurServeur PlusProche(Vector3 point, out float distance)
        {
            JoueurServeur proche = null;
            distance = float.PositiveInfinity;
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Fiche.EnVie)
                    continue;
                var d = Vector3.Distance(joueur.Pose.Pieds, point);
                if (d >= distance)
                    continue;
                distance = d;
                proche = joueur;
            }
            return proche;
        }

        /// <summary>Vrai si un joueur en vie pourrait voir un corps debout à cet endroit.</summary>
        /// <param name="alentour">Jusqu'à cette distance, ce qui est dans le dos du joueur compte aussi.</param>
        bool EstVisible(Vector3 pieds, float alentour = k_VuePeripherique)
        {
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Fiche.EnVie)
                    continue;

                var yeux = joueur.Pose.Yeux;
                var vers = pieds + Vector3.up - yeux;
                if (vers.sqrMagnitude > alentour * alentour
                    && Vector3.Angle(joueur.Pose.RotationTete * Vector3.forward, vers) > 75f)
                    continue;
                if (CorpsDecouvert(yeux, pieds))
                    return true;
            }
            return false;
        }

        /// <summary>Vrai si le décor ne cache pas entièrement un corps debout à cet endroit.</summary>
        bool CorpsDecouvert(Vector3 yeux, Vector3 pieds) => m_Map.LigneDeVue(yeux, pieds + Vector3.up * 1.7f)
            || m_Map.LigneDeVue(yeux, pieds + Vector3.up) || m_Map.LigneDeVue(yeux, pieds + Vector3.up * 0.25f);

        /// <summary>
        /// Les ennemis bloqués ou loin de tous réapparaissent ailleurs, avec la vie qui leur restait.
        /// Le nombre d'ennemis à tuer ne change pas.
        /// </summary>
        void ReplacerLesPerdus()
        {
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (!m_Ennemis.EstVivant(id))
                    continue;

                var position = m_Ennemis.Position(id);
                var blocage = m_Ennemis.DureeBlocage(id, m_Heure);
                if (PlusProche(position, out var distance) == null)
                    return;
                if (blocage < m_Reglages.delaiBlocage && distance < m_Reglages.distanceAbandon)
                    continue;
                if (blocage < k_BlocageInsupportable && EstVisible(position))
                    continue;

                var coureur = m_Ennemis.EstCoureur(id);
                m_AReplacer.Enqueue(new Remplacant { Vie = m_Ennemis.Retirer(id, m_Heure), Coureur = coureur });
            }
        }
    }
}
