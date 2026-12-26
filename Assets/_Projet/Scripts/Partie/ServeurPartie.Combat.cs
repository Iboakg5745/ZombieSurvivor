using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Partie
{
    // Armes, tirs, couteau. Le joueur voit l'effet tout de suite ; ici, tout est vérifié puis appliqué.
    public sealed partial class ServeurPartie
    {
        /// <summary>Écart accepté sur la cadence : l'heure estimée par le joueur bouge un peu.</summary>
        const float k_ToleranceCadence = 0.8f;

        /// <summary>Distance acceptée entre un tir et la dernière position connue du tireur, en mètres.</summary>
        const float k_EcartOrigine = 3f;

        /// <summary>Avance acceptée de l'heure estimée par un joueur, en secondes.</summary>
        const double k_Avance = 0.15d;

        /// <summary>Ce qui a blessé un ennemi.</summary>
        enum Cause
        {
            Balle,
            Pistolet,
            Couteau,
            Explosion
        }

        readonly TirJoueur m_Tir = new();

        void RecevoirGeste(JoueurServeur joueur, TamponLecture message)
        {
            var geste = message.Court();
            var emplacement = message.Octet();
            var arme = message.Octet();
            var action = (ActionArme)message.Octet();
            joueur.Fiche.DernierGeste = geste;
            if (action != ActionArme.Tirer && Tient(joueur, emplacement, arme))
                Mecanique.Appliquer(ref joueur.Fiche.Armes[emplacement], action, m_Armes[arme]);
            Changer(joueur); // en cas de refus aussi : la fiche remet le joueur d'accord avec le serveur
        }

        void RecevoirTir(JoueurServeur joueur, TamponLecture message)
        {
            m_Tir.LireDuJoueur(message);
            joueur.Fiche.DernierGeste = m_Tir.Geste;
            Changer(joueur);

            if (!Tient(joueur, m_Tir.Emplacement, m_Tir.Arme))
            {
                TirsRefuses++;
                return;
            }
            var arme = m_Armes[m_Tir.Arme];
            if (!TirPlausible(joueur, arme.IntervalleTir)
                || !Mecanique.Appliquer(ref joueur.Fiche.Armes[m_Tir.Emplacement], ActionArme.Tirer, arme))
            {
                TirsRefuses++;
                return;
            }

            joueur.DernierTir = m_Tir.Heure;
            var acceptes = 0;
            var niveau = joueur.Fiche.Armes[m_Tir.Emplacement].Niveau;
            var cause = arme.famille == FamilleArme.Pistolet ? Cause.Pistolet : Cause.Balle;
            for (var i = 0; i < m_Tir.Nombre && acceptes < arme.PenetrationAuNiveau(niveau); i++)
            {
                var touche = m_Tir.Touches[i];
                if (!TouchePlausible(joueur, touche, arme.portee))
                    continue;
                m_Tir.Touches[acceptes++] = touche;
                var degats = arme.DegatsSur(touche.Zone, touche.Distance) * arme.FacteurAuNiveau(niveau);
                if (touche.Zone == ZoneCorps.Tete && joueur.Fiche.A(Atout.OeilBleu))
                    degats *= m_Reglages.teteOeilBleu;
                Blesser(joueur, touche.Ennemi, touche.Zone, degats, cause, m_Tir.Direction);
            }
            m_Tir.Nombre = acceptes;
            MontrerTir(joueur);
        }

        void RecevoirCouteau(JoueurServeur joueur, TamponLecture message)
        {
            m_Tir.LireDuJoueur(message);
            if (joueur.Fiche.Situation != SituationJoueur.Debout || m_Tir.Nombre == 0 || !HeurePlausible()
                || m_Tir.Heure < joueur.DernierCouteau + m_Reglages.intervalleCouteau * k_ToleranceCadence)
                return;

            var touche = m_Tir.Touches[0];
            if (!m_Ennemis.EstVivant(touche.Ennemi, touche.Generation))
                return;
            var pieds = m_Ennemis.PositionA(touche.Ennemi, HeureVue());
            var ecart = pieds - joueur.Pose.Pieds;
            var portee = m_Reglages.porteeCouteau + m_Reglages.toleranceTir;
            if (Mathf.Abs(ecart.y) > 2f || ecart.x * ecart.x + ecart.z * ecart.z > portee * portee
                || !CorpsDecouvert(joueur.Pose.Yeux, pieds))
                return;

            joueur.DernierCouteau = m_Tir.Heure;
            m_Tir.Arme = TirJoueur.Couteau;
            m_Tir.Nombre = 1;
            Blesser(joueur, touche.Ennemi, touche.Zone, m_Reglages.degatsCouteau, Cause.Couteau, m_Tir.Direction);
            MontrerTir(joueur);
        }

        /// <summary>Le joueur peut se servir de l'arme qu'il dit avoir à cet emplacement.</summary>
        bool Tient(JoueurServeur joueur, byte emplacement, byte arme)
        {
            if (emplacement >= FicheJoueur.Emplacements || joueur.Fiche.Armes[emplacement].EstVide
                || joueur.Fiche.Armes[emplacement].Arme != arme)
                return false;
            return joueur.Fiche.Situation == SituationJoueur.Debout
                || joueur.Fiche.Situation == SituationJoueur.ATerre && m_Armes[arme].famille == FamilleArme.Pistolet;
        }

        bool TirPlausible(JoueurServeur joueur, float intervalle)
        {
            return HeurePlausible() && m_Tir.Heure >= joueur.DernierTir + intervalle * k_ToleranceCadence
                && (m_Tir.Origine - joueur.Pose.Yeux).sqrMagnitude <= k_EcartOrigine * k_EcartOrigine;
        }

        bool HeurePlausible() =>
            m_Tir.Heure <= m_Heure + k_Avance && m_Tir.Heure >= m_Heure - m_Reglages.retardMaximal;

        /// <summary>Heure des ennemis que le tireur avait sous les yeux.</summary>
        double HeureVue() =>
            Math.Max(m_Heure - m_Reglages.retardMaximal, m_Tir.Heure - Mathf.Clamp(m_Tir.Retard, 0f, 0.5f));

        /// <summary>
        /// Le serveur ne connaît pas la pose exacte du corps : il vérifie que la balle passait près de l'ennemi,
        /// là où il se trouvait pour le tireur, et que le décor ne l'arrêtait pas.
        /// </summary>
        bool TouchePlausible(JoueurServeur tireur, in Touche touche, float portee)
        {
            if (!m_Ennemis.EstVivant(touche.Ennemi, touche.Generation) || touche.Distance < 0f || touche.Distance > portee)
                return false;

            var donnees = m_Ennemis.Donnees(touche.Ennemi);
            var pieds = m_Ennemis.PositionA(touche.Ennemi, HeureVue());
            var rayon = donnees.rayon + m_Reglages.toleranceTir;
            var bas = pieds + Vector3.up * donnees.rayon;
            var haut = pieds + Vector3.up * (donnees.hauteur - donnees.rayon);
            if (!VolumeTouche.RayonCapsule(m_Tir.Origine, m_Tir.Direction, portee, bas, haut, rayon, out var entree)
                || touche.Distance < entree - 0.3f || touche.Distance > entree + rayon * 2f + donnees.hauteur)
                return false;

            // En VR, le canon peut dépasser à travers un mur : il faut aussi que le tireur voie le canon ou sa cible.
            var point = m_Tir.Origine + m_Tir.Direction * Mathf.Max(0f, touche.Distance - 0.05f);
            var yeux = tireur.Pose.Yeux;
            return m_Map.LigneDeVue(m_Tir.Origine, point)
                && (m_Map.LigneDeVue(yeux, m_Tir.Origine) || m_Map.LigneDeVue(yeux, point));
        }

        /// <summary>Un joueur blesse un ennemi : points, bonus et défi en découlent.</summary>
        void Blesser(JoueurServeur joueur, int ennemi, ZoneCorps zone, float degats, Cause cause, Vector3 direction)
        {
            if (m_Round.Phase != PhaseRound.EnCours)
                return;

            var position = m_Ennemis.Position(ennemi);
            if (m_Monde.Actif(GenreBonus.Colere, m_Heure))
                degats = float.MaxValue;
            if (!m_Ennemis.Blesser(ennemi, degats, m_Heure))
            {
                Gagner(joueur, m_Reglages.pointsTouche);
                return;
            }

            var tete = zone == ZoneCorps.Tete && cause is Cause.Balle or Cause.Pistolet;
            joueur.Fiche.Eliminations++;
            joueur.Fiche.TirsTete += (ushort)(tete ? 1 : 0);
            Gagner(joueur, m_Reglages.pointsElimination
                + (cause == Cause.Couteau ? m_Reglages.pointsCouteau : tete ? m_Reglages.pointsTete : 0));
            MontrerMort(ennemi, zone, joueur.Fiche.Numero, direction);
            AvancerDefi(cause, zone);
            LacherBonus(position);
            CompterMort();
        }

        /// <summary>Un ennemi meurt sans récompense : piège, salve, obus ennemi.</summary>
        void Tuer(int ennemi, Vector3 direction)
        {
            if (m_Round.Phase != PhaseRound.EnCours || !m_Ennemis.Blesser(ennemi, float.MaxValue, m_Heure))
                return;
            MontrerMort(ennemi, ZoneCorps.Torse, Personne, direction);
            CompterMort();
        }

        void MontrerMort(int ennemi, ZoneCorps zone, byte tueur, Vector3 direction)
        {
            Message(VersClient.EnnemiMort).Octet((byte)ennemi)
                .Octet((byte)((byte)zone << 4 | m_Ennemis.Etat(ennemi).Generation & 15)).Octet(tueur).Exact(direction);
            Diffuser(true);
        }

        /// <summary>Montre le tir aux autres : éclair, traînée, sang. Sans effet sur le jeu, donc sans garantie d'arrivée.</summary>
        void MontrerTir(JoueurServeur tireur)
        {
            Message(VersClient.Tir);
            m_Tir.EcrirePourJoueurs(m_Message, tireur.Fiche.Numero);
            Diffuser(false, tireur);
        }

        /// <summary>Ce point est assez près pour s'en servir, à la main ou d'une touche.</summary>
        bool APortee(JoueurServeur joueur, Vector3 position)
        {
            var portee = m_Reglages.porteeObjets + 1f; // le joueur a pu bouger pendant le trajet du message
            var ecart = position - joueur.Pose.Pieds;
            ecart.y = Mathf.Max(0f, Mathf.Abs(ecart.y) - k_HauteurYeux);
            return ecart.sqrMagnitude <= portee * portee;
        }

        bool Payer(JoueurServeur joueur, int prix)
        {
            if (joueur.Fiche.Points < prix)
                return false;
            joueur.Fiche.Points -= prix;
            Changer(joueur, true);
            return true;
        }
    }
}
