using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    // Choses au sol. Une arme est soit dans la fiche d'un joueur, soit ici, jamais aux deux endroits : elle passe
    // de l'un à l'autre dans la même demande, et ne peut donc être ni perdue ni dupliquée.
    public sealed partial class ServeurPartie
    {
        /// <summary>Numéro de joueur envoyé quand personne n'a ramassé la chose : son temps est écoulé.</summary>
        public const byte Personne = byte.MaxValue;

        /// <summary>Au-delà, la plus ancienne disparaît : personne ne peut noyer la partie sous les objets.</summary>
        const int k_AuSolMaximum = 48;

        const float k_PasDeChute = 1f / 30f;
        const float k_DureeDeChute = 2f;
        const float k_ElanMaximal = 8f;

        /// <summary>Distance maximale entre les yeux et la main qui jette.</summary>
        const float k_Bras = 1.6f;

        readonly List<ChoseAuSol> m_AuSol = new();
        ushort m_DernierNumeroAuSol;

        void AvancerSol()
        {
            for (var i = m_AuSol.Count - 1; i >= 0; i--)
            {
                if (m_Heure >= m_AuSol[i].Fin)
                    EnleverDuSol(i, Personne);
            }
        }

        void RecevoirJeter(JoueurServeur joueur, TamponLecture message)
        {
            var numero = message.Court();
            var emplacement = message.Octet();
            var arme = message.Octet();
            var depart = message.Exact();
            var elan = message.Exact();
            if (NouvelleDemande(joueur, numero))
                Repondre(joueur, Jeter(joueur, emplacement, arme, depart, elan));
        }

        ReponseServeur Jeter(JoueurServeur joueur, byte emplacement, byte arme, Vector3 depart, Vector3 elan)
        {
            var fiche = joueur.Fiche;
            if (fiche.Situation != SituationJoueur.Debout || emplacement >= FicheJoueur.Emplacements
                || fiche.Armes[emplacement].EstVide || fiche.Armes[emplacement].Arme != arme)
                return ReponseServeur.Impossible;

            depart = MainPlausible(joueur, depart);
            var etat = fiche.Armes[emplacement];
            fiche.Armes[emplacement] = EtatArme.Aucune;
            Changer(joueur, true);
            PoserArme(etat, depart, PointDeChute(joueur, depart, elan), joueur.Pose.Lacet + 60f);
            return ReponseServeur.Accepte;
        }

        void RecevoirRamasser(JoueurServeur joueur, TamponLecture message)
        {
            var numero = message.Court();
            var chose = message.Court();
            var emplacement = message.Octet();
            if (!NouvelleDemande(joueur, numero))
                return;
            var reponse = Ramasser(joueur, chose, ref emplacement);
            Repondre(joueur, reponse, emplacement: emplacement);
        }

        /// <summary>
        /// Les demandes sont traitées une par une : si deux joueurs tendent la main ensemble, le second trouve la place vide.
        /// </summary>
        ReponseServeur Ramasser(JoueurServeur joueur, ushort numero, ref byte emplacement)
        {
            var fiche = joueur.Fiche;
            if (fiche.Situation != SituationJoueur.Debout)
                return ReponseServeur.Impossible;
            var indice = m_AuSol.FindIndex(c => c.Numero == numero);
            if (indice < 0)
                return ReponseServeur.DejaPris;
            var chose = m_AuSol[indice];
            if (chose.Genre != GenreAuSol.Arme)
                return ReponseServeur.Impossible;
            if (!APortee(joueur, chose.Position))
                return ReponseServeur.TropLoin;
            if (!ChoisirPlace(fiche, chose.Arme.Arme, ref emplacement))
                return ReponseServeur.Impossible;

            EnleverDuSol(indice, fiche.Numero);
            var ancienne = fiche.Armes[emplacement];
            fiche.Armes[emplacement] = chose.Arme;
            Changer(joueur, true);
            if (!ancienne.EstVide)
                PoserArme(ancienne, joueur.Pose.Pieds + Vector3.up, chose.Position, chose.Lacet);
            return ReponseServeur.Accepte;
        }

        /// <summary>
        /// Où ranger une arme reçue : à la place de la même arme, sinon dans un emplacement vide, sinon à la place de celle
        /// en main. Un joueur n'a donc jamais deux fois la même arme.
        /// </summary>
        /// <param name="emplacement">Arme en main, puis emplacement choisi.</param>
        static bool ChoisirPlace(FicheJoueur fiche, int arme, ref byte emplacement)
        {
            var place = fiche.EmplacementDe(arme);
            if (place < 0)
                place = fiche.EmplacementLibre();
            if (place >= 0)
                emplacement = (byte)place;
            return emplacement < fiche.EmplacementsOuverts;
        }

        void PoserArme(in EtatArme arme, Vector3 depart, Vector3 position, float lacet) => PoserAuSol(new ChoseAuSol
        {
            Genre = GenreAuSol.Arme,
            Arme = arme,
            Depart = depart,
            Position = position,
            Lacet = lacet,
            Fin = m_Heure + m_Reglages.dureeAuSol
        });

        void PoserAuSol(ChoseAuSol chose)
        {
            if (m_AuSol.Count >= k_AuSolMaximum)
                EnleverDuSol(0, Personne);
            chose.Numero = ++m_DernierNumeroAuSol;
            chose.Debut = m_Heure;
            m_AuSol.Add(chose);
            Message(VersClient.SolPose);
            chose.Ecrire(m_Message);
            Diffuser(true);
        }

        void EnleverDuSol(int indice, byte joueur)
        {
            Message(VersClient.SolRetire).Court(m_AuSol[indice].Numero).Octet(joueur);
            m_AuSol.RemoveAt(indice);
            Diffuser(true);
        }

        /// <summary>Départ d'une chose lancée : la main annoncée, si elle est bien au bout du bras et du bon côté du mur.</summary>
        Vector3 MainPlausible(JoueurServeur joueur, Vector3 main)
        {
            var yeux = joueur.Pose.Yeux;
            // Écrit à l'envers, le test refuse aussi un nombre abîmé.
            return !((main - yeux).sqrMagnitude <= (k_Bras + 1f) * (k_Bras + 1f)) || !m_Map.LigneDeVue(yeux, main)
                ? yeux + Vector3.down * 0.4f
                : main;
        }

        /// <summary>Où s'arrête une arme jetée. Toujours sur un sol où l'on peut marcher, au pire aux pieds du joueur.</summary>
        Vector3 PointDeChute(JoueurServeur joueur, Vector3 depart, Vector3 elan)
        {
            if (!(elan.sqrMagnitude <= k_ElanMaximal * k_ElanMaximal * 4f))
                elan = Vector3.zero;
            elan = Vector3.ClampMagnitude(elan, k_ElanMaximal);
            var position = depart;
            for (var temps = 0f; temps < k_DureeDeChute; temps += k_PasDeChute)
            {
                elan += Physics.gravity * k_PasDeChute;
                var suivante = position + elan * k_PasDeChute;
                if (!m_Map.Obstacle(position, suivante, out var point, out var normale))
                {
                    position = suivante;
                    continue;
                }
                position = point + normale * 0.03f;
                if (normale.y > 0.6f)
                    break;
                elan = Vector3.Reflect(elan, normale) * 0.2f; // un mur : elle retombe à son pied
            }

            if (!m_Map.AuSol(position, 1.5f, out var sol) || !m_Map.LigneDeVue(sol + Vector3.up * 0.5f, position + Vector3.up * 0.1f))
                sol = joueur.Pose.Pieds;
            // La surface de marche flotte de quelques centimètres : l'arme, elle, touche le sol.
            return m_Map.Obstacle(sol + Vector3.up * 0.5f, sol + Vector3.down * 0.5f, out var contact, out _) ? contact : sol;
        }
    }
}
