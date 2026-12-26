using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    // Armes, tirs, couteau, achats. Le joueur voit l'effet tout de suite ; ici, tout est vérifié puis appliqué.
    public sealed partial class ServeurPartie
    {
        /// <summary>Écart accepté sur la cadence : l'heure estimée par le joueur bouge un peu.</summary>
        const float k_ToleranceCadence = 0.8f;

        /// <summary>Distance acceptée entre un tir et la dernière position connue du tireur, en mètres.</summary>
        const float k_EcartOrigine = 3f;

        /// <summary>Avance acceptée de l'heure estimée par un joueur, en secondes.</summary>
        const double k_Avance = 0.15d;

        readonly TirJoueur m_Tir = new();
        readonly bool[] m_ObjetsUtilises;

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
            for (var i = 0; i < m_Tir.Nombre && acceptes < arme.penetration; i++)
            {
                var touche = m_Tir.Touches[i];
                if (!TouchePlausible(joueur, touche, arme.portee))
                    continue;
                m_Tir.Touches[acceptes++] = touche;
                Blesser(joueur, touche, arme.DegatsSur(touche.Zone, touche.Distance), false);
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
            Blesser(joueur, touche, m_Reglages.degatsCouteau, true);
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

        void Blesser(JoueurServeur joueur, in Touche touche, float degats, bool couteau)
        {
            if (m_Round.Phase != PhaseRound.EnCours)
                return;

            Changer(joueur);
            var fiche = joueur.Fiche;
            if (!m_Ennemis.Blesser(touche.Ennemi, degats, m_Heure))
            {
                fiche.Points += m_Reglages.pointsTouche;
                return;
            }

            fiche.Points += m_Reglages.pointsElimination;
            fiche.Eliminations++;
            if (couteau)
                fiche.Points += m_Reglages.pointsCouteau;
            else if (touche.Zone == ZoneCorps.Tete)
            {
                fiche.Points += m_Reglages.pointsTete;
                fiche.TirsTete++;
            }

            Message(VersClient.EnnemiMort).Octet(touche.Ennemi)
                .Octet((byte)((byte)touche.Zone << 4 | touche.Generation & 15)).Octet(fiche.Numero).Exact(m_Tir.Direction);
            Diffuser(true);
            CompterMort();
        }

        /// <summary>Montre le tir aux autres : éclair, traînée, sang. Sans effet sur le jeu, donc sans garantie d'arrivée.</summary>
        void MontrerTir(JoueurServeur tireur)
        {
            Message(VersClient.Tir);
            m_Tir.EcrirePourJoueurs(m_Message, tireur.Fiche.Numero);
            Diffuser(false, tireur);
        }

        /// <summary>
        /// Achat ou utilisation d'un objet de la map. Les demandes sont traitées une par une, dans l'ordre d'arrivée :
        /// deux joueurs qui achètent la même porte au même moment ne la paient pas deux fois.
        /// </summary>
        void RecevoirUtiliser(JoueurServeur joueur, TamponLecture message)
        {
            var numero = message.Court();
            var objet = message.Octet();
            var emplacement = message.Octet();
            if ((short)(numero - joueur.DerniereDemande) <= 0)
                return; // demande déjà traitée
            joueur.DerniereDemande = numero;

            var reponse = Utiliser(joueur, objet, ref emplacement);
            if (joueur.Modifiee)
                EnvoyerFiche(joueur); // avant la réponse : le joueur prend tout de suite en main ce qu'il vient d'acheter
            Message(VersClient.Reponse).Octet((byte)reponse).Octet(objet).Octet(emplacement);
            Envoyer(joueur, true);
        }

        ReponseServeur Utiliser(JoueurServeur joueur, int numero, ref byte emplacement)
        {
            var objets = m_Map.Definition.objets;
            if (joueur.Fiche.Situation != SituationJoueur.Debout || numero >= objets.Length)
                return ReponseServeur.Impossible;

            var portee = m_Reglages.porteeObjets + 1f; // le joueur a pu bouger pendant le trajet du message
            var position = m_Map.PositionObjet(numero);
            var ecart = position - joueur.Pose.Pieds;
            ecart.y = Mathf.Max(0f, Mathf.Abs(ecart.y) - k_HauteurYeux);
            if (ecart.sqrMagnitude > portee * portee)
                return ReponseServeur.TropLoin;

            var objet = objets[numero];
            return objet.type switch
            {
                ObjetMap.Porte => OuvrirPorte(joueur, numero, objet),
                ObjetMap.ArmeMurale => AcheterArme(joueur, objet, ref emplacement),
                _ => ReponseServeur.Impossible
            };
        }

        ReponseServeur OuvrirPorte(JoueurServeur joueur, int numero, ObjetMap porte)
        {
            if (m_ObjetsUtilises[numero])
                return ReponseServeur.DejaOuvert;
            if (!Payer(joueur, porte.prix))
                return ReponseServeur.PointsInsuffisants;

            m_ObjetsUtilises[numero] = true;
            m_Map.Ouvrir(numero);
            OuvrirZones(porte.ouvre);
            Message(VersClient.Objet).Octet((byte)numero).Octet(joueur.Fiche.Numero);
            Diffuser(true);
            return ReponseServeur.Accepte;
        }

        ReponseServeur AcheterArme(JoueurServeur joueur, ObjetMap objet, ref byte emplacement)
        {
            var numero = m_Armes.Numero(objet.arme);
            var arme = m_Armes[numero];
            if (arme == null)
                return ReponseServeur.Impossible;

            var place = joueur.Fiche.EmplacementDe(numero);
            if (place >= 0)
            {
                ref var etat = ref joueur.Fiche.Armes[place];
                if (etat.Reserve >= arme.reserveMaximale)
                    return ReponseServeur.MunitionsPleines;
                if (!Payer(joueur, arme.prixMunitions))
                    return ReponseServeur.PointsInsuffisants;
                etat.Reserve = (ushort)arme.reserveMaximale;
            }
            else
            {
                place = joueur.Fiche.EmplacementLibre();
                if (place < 0)
                    place = emplacement; // l'arme en main est remplacée
                if (place >= joueur.Fiche.EmplacementsOuverts)
                    return ReponseServeur.Impossible;
                if (!Payer(joueur, objet.prix > 0 ? objet.prix : arme.prix))
                    return ReponseServeur.PointsInsuffisants;
                joueur.Fiche.Armes[place] = Neuve(arme);
            }
            emplacement = (byte)place;
            Changer(joueur, true);
            return ReponseServeur.Accepte;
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
