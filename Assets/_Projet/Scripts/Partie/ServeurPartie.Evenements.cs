using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    // Bonus, défis, événements de round, marchand, entraide.
    public sealed partial class ServeurPartie
    {
        const double k_EntreDeuxMarques = 0.25d;
        const double k_DureeDefiRapide = 60d;

        int m_BonusDuRound;

        void PreparerRound(int numero)
        {
            m_BonusDuRound = 0;
            foreach (var joueur in m_Joueurs)
            {
                joueur.PlanchesPayees = 0;
                if (!joueur.Fiche.EnVie)
                    continue;
                joueur.Fiche.Grenades = (byte)Mathf.Max(joueur.Fiche.Grenades,
                    Mathf.Min(joueur.Fiche.Grenades + m_Reglages.grenadesParRound, m_Reglages.GrenadesMaximum(joueur.Fiche)));
                Changer(joueur, true);
            }
            if (numero >= m_Reglages.premierRoundDefi && m_Hasard.NextDouble() < m_Reglages.chanceDefi)
                ProposerDefi();
            if (numero >= m_Reglages.premierRoundEvenement)
            {
                var tirage = m_Hasard.NextDouble();
                if (tirage < m_Reglages.chanceBrouillard)
                    Embrumer(m_Reglages.dureeBrouillard);
                else if (tirage < m_Reglages.chanceBrouillard + m_Reglages.chanceBombardement)
                    Bombarder(m_Reglages.obusBombardement);
            }
            Signaler(EvenementMap.Round, -1, numero);
        }

        void FinirRound()
        {
            if (m_Monde.Defi.Genre != GenreDefi.Aucun)
                FinirDefi(m_Monde.Defi.Genre == GenreDefi.SansChute);
            if (m_Round.Numero >= m_Reglages.premierRoundMarchand && m_Hasard.NextDouble() < m_Reglages.chanceMarchand)
                FaireVenirLeMarchand();
            Signaler(EvenementMap.FinRound, -1, m_Round.Numero);
        }

        void Embrumer(float duree)
        {
            m_Monde.FinBrouillard = Math.Max(m_Monde.FinBrouillard, m_Heure + duree);
            DiffuserMonde();
            Annoncer(GenreAnnonce.Brouillard);
        }

        void FaireVenirLeMarchand()
        {
            var etal = AutreEmplacement(ObjetMap.Marchand, -1);
            if (etal < 0)
                return;
            var offre = (OffreMarchand)m_Hasard.Next(3);
            int detail;
            if (offre == OffreMarchand.Arme)
            {
                TirerArme(Personne, out var arme, out _);
                detail = arme;
            }
            else
                detail = offre == OffreMarchand.Atout ? m_Hasard.Next(m_Reglages.atouts.Length) : 1 + m_Hasard.Next(2);
            ChangerObjet(etal, new EtatObjet(EtatObjet.Fait, m_Heure + m_Reglages.dureeMarchand, Personne, (byte)offre, (byte)detail));
            Annoncer(GenreAnnonce.Marchand);
        }

        // ---------------------------------------------------------------- Défis

        void ProposerDefi()
        {
            var joueurs = JoueursEnJeu();
            var genre = (GenreDefi)(1 + m_Hasard.Next(5));
            var objectif = genre switch
            {
                GenreDefi.Couteau => 2 + joueurs,
                GenreDefi.SansChute => 0,
                GenreDefi.Rapide => 8 + 4 * joueurs,
                _ => 4 + 2 * joueurs
            };
            m_Monde.Defi = new Defi
            {
                Genre = genre,
                Objectif = (ushort)Mathf.Min(objectif, m_Round.Total),
                Fin = genre == GenreDefi.Rapide ? m_Heure + k_DureeDefiRapide : 0d
            };
            DiffuserMonde();
        }

        void AvancerDefi(Cause cause, ZoneCorps zone)
        {
            var compte = m_Monde.Defi.Genre switch
            {
                GenreDefi.Tetes => zone == ZoneCorps.Tete && cause is Cause.Balle or Cause.Pistolet,
                GenreDefi.Couteau => cause == Cause.Couteau,
                GenreDefi.Pistolet => cause == Cause.Pistolet,
                GenreDefi.Rapide => true,
                _ => false
            };
            if (!compte)
                return;
            if (++m_Monde.Defi.Progres >= m_Monde.Defi.Objectif)
                FinirDefi(true);
            else
                DiffuserMonde();
        }

        void FinirDefi(bool reussi)
        {
            m_Monde.Defi = default;
            DiffuserMonde();
            Annoncer(reussi ? GenreAnnonce.DefiReussi : GenreAnnonce.DefiManque, m_Reglages.pointsDefi);
            foreach (var joueur in m_Joueurs)
            {
                if (!reussi || !joueur.Fiche.EnVie)
                    continue;
                joueur.Fiche.Points += m_Reglages.pointsDefi;
                Changer(joueur, true);
            }
        }

        // ---------------------------------------------------------------- Bonus

        void LacherBonus(Vector3 position)
        {
            if (m_BonusDuRound >= m_Reglages.bonusParRound || m_Hasard.NextDouble() >= m_Reglages.chanceBonus)
                return;
            foreach (var barricade in m_Ennemis.Barricades)
            {
                if (barricade.Derriere(position, out var devant))
                    position = devant; // les joueurs ne peuvent pas aller derrière
            }
            if (!m_Map.AuSol(position, 2f, out var sol))
                return;
            m_BonusDuRound++;
            var bonus = (GenreBonus)m_Hasard.Next(EtatMonde.Bonus);
            if (bonus == GenreBonus.Planches && m_Barricades.Count == 0)
                bonus = GenreBonus.Ravitaillement;
            PoserAuSol(new ChoseAuSol
            {
                Genre = GenreAuSol.Bonus,
                Arme = EtatArme.Aucune,
                Valeur = (byte)bonus,
                Depart = position + Vector3.up,
                Position = sol,
                Fin = m_Heure + m_Reglages.dureeBonusAuSol
            });
        }

        /// <summary>Un joueur debout ramasse un bonus en marchant dessus.</summary>
        void RamasserBonus()
        {
            for (var i = m_AuSol.Count - 1; i >= 0; i--)
            {
                if (m_AuSol[i].Genre != GenreAuSol.Bonus)
                    continue;
                foreach (var joueur in m_Joueurs)
                {
                    var ecart = joueur.Pose.Pieds - m_AuSol[i].Position;
                    if (!joueur.Fiche.Connecte || joueur.Fiche.Situation != SituationJoueur.Debout || Mathf.Abs(ecart.y) > 1.5f
                        || ecart.x * ecart.x + ecart.z * ecart.z > m_Reglages.porteeBonus * m_Reglages.porteeBonus)
                        continue;
                    var bonus = (GenreBonus)m_AuSol[i].Valeur;
                    EnleverDuSol(i, joueur.Fiche.Numero);
                    Appliquer(bonus);
                    break;
                }
            }
        }

        void Appliquer(GenreBonus bonus)
        {
            switch (bonus)
            {
                case GenreBonus.Colere:
                case GenreBonus.DoubleSolde:
                    ref var fin = ref m_Monde.FinBonus[(int)bonus];
                    fin = Math.Max(fin, m_Heure) + (bonus == GenreBonus.Colere ? m_Reglages.dureeColere : m_Reglages.dureeDoubleSolde);
                    DiffuserMonde();
                    break;
                case GenreBonus.Salve:
                    for (var id = 0; id < SimulationEnnemis.Places; id++)
                    {
                        if (m_Ennemis.EstVivant(id))
                            Tuer(id, Vector3.up);
                    }
                    break;
                case GenreBonus.Planches:
                    foreach (var numero in m_Barricades)
                        ChangerPlanches(numero, m_Reglages.planches);
                    break;
            }
            foreach (var joueur in m_Joueurs)
            {
                if (!joueur.Fiche.EnVie)
                    continue;
                if (bonus == GenreBonus.Ravitaillement)
                    Ravitailler(joueur);
                else if (bonus == GenreBonus.Salve)
                    Gagner(joueur, m_Reglages.pointsSalve);
                else if (bonus == GenreBonus.Trousse)
                {
                    if (joueur.Fiche.Situation == SituationJoueur.ATerre)
                        Relever(joueur);
                    joueur.Fiche.Vie = joueur.Fiche.VieMaximale;
                    Changer(joueur, true);
                }
            }
        }

        void Ravitailler(JoueurServeur joueur)
        {
            var fiche = joueur.Fiche;
            for (var i = 0; i < FicheJoueur.Emplacements; i++)
            {
                if (!fiche.Armes[i].EstVide)
                    fiche.Armes[i].Reserve = (ushort)Mathf.Max(fiche.Armes[i].Reserve, m_Armes[fiche.Armes[i].Arme].ReserveAuNiveau(fiche.Armes[i].Niveau));
            }
            fiche.Grenades = (byte)Mathf.Max(fiche.Grenades, m_Reglages.GrenadesMaximum(fiche));
            Changer(joueur, true);
        }

        /// <summary>Points gagnés au combat ou au travail : le double pendant un bonus.</summary>
        void Gagner(JoueurServeur joueur, int points)
        {
            joueur.Fiche.Points += m_Monde.Actif(GenreBonus.DoubleSolde, m_Heure) ? points * 2 : points;
            Changer(joueur);
        }

        // ---------------------------------------------------------------- Entraide

        void RecevoirDonner(JoueurServeur joueur, TamponLecture message)
        {
            var numero = message.Court();
            var ami = message.Octet();
            if (NouvelleDemande(joueur, numero))
                Repondre(joueur, Donner(joueur, ami));
        }

        ReponseServeur Donner(JoueurServeur joueur, int numero)
        {
            if (numero >= m_Joueurs.Count || joueur.Fiche.Situation != SituationJoueur.Debout)
                return ReponseServeur.Impossible;
            var ami = m_Joueurs[numero];
            if (ami == joueur || !ami.Fiche.EnVie)
                return ReponseServeur.Impossible;
            if (!APortee(joueur, ami.Pose.Pieds + Vector3.up))
                return ReponseServeur.TropLoin;
            if (!FinDeMaintien(joueur, m_Reglages.dureeDon))
                return ReponseServeur.Impossible;
            if (!Payer(joueur, m_Reglages.pointsDon))
                return ReponseServeur.PointsInsuffisants;
            ami.Fiche.Points += m_Reglages.pointsDon;
            Changer(ami, true);
            Annoncer(GenreAnnonce.Don, joueur.Fiche.Numero, "", ami);
            return ReponseServeur.Accepte;
        }

        void RecevoirMarquer(JoueurServeur joueur, TamponLecture message)
        {
            var marque = Marque.Lire(message);
            if (!joueur.Fiche.EnVie || m_Heure < joueur.DerniereMarque + k_EntreDeuxMarques)
                return;
            joueur.DerniereMarque = m_Heure;
            marque.Joueur = joueur.Fiche.Numero;
            Message(VersClient.Marque);
            marque.Ecrire(m_Message);
            Diffuser(true);
        }
    }
}
