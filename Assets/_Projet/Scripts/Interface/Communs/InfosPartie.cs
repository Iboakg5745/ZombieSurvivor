using System;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Ce que le joueur doit savoir pendant la partie, déjà mis en phrases. L'affichage sur écran plat et la montre VR
    /// lisent les mêmes textes. Un texte n'est refabriqué que si sa valeur change.
    /// </summary>
    public sealed class InfosPartie : IDisposable
    {
        const float k_DureeAnnonce = 4f;
        const float k_DureeRefus = 1.8f;

        /// <summary>Texte d'un nombre, gardé tant que le nombre ne change pas.</summary>
        struct Memoire
        {
            int m_Valeur;
            bool m_Pleine;

            public bool Change(int valeur)
            {
                if (m_Pleine && valeur == m_Valeur)
                    return false;
                m_Pleine = true;
                m_Valeur = valeur;
                return true;
            }
        }

        readonly MondePartie m_Monde;
        readonly ClientPartie m_Client;
        readonly SituationJoueur[] m_Situations = new SituationJoueur[256];
        readonly bool[] m_Connectes = new bool[256];
        Memoire m_Points, m_Vie, m_Chargees, m_Reserve, m_Round, m_Restants, m_Objet, m_CompteRound, m_CompteSituation, m_Reanime;
        Memoire m_Musette, m_Atouts, m_Bonus, m_Defi;
        float m_FinAnnonce;
        float m_FinRefus;
        string m_Titre = string.Empty;
        string m_SousTitre = string.Empty;
        int m_DerniersPoints;

        public string Points { get; private set; } = "0";
        public string Vie { get; private set; } = string.Empty;
        public float PartVie { get; private set; } = 1f;
        public string Chargees { get; private set; } = string.Empty;
        public string Reserve { get; private set; } = string.Empty;
        public string Arme { get; private set; } = string.Empty;

        /// <summary>Il reste peu de cartouches dans l'arme.</summary>
        public bool PeuChargee { get; private set; }

        /// <summary>L'arme et la réserve sont vides.</summary>
        public bool SansMunitions { get; private set; }
        public string Round { get; private set; } = string.Empty;
        public string Restants { get; private set; } = string.Empty;

        /// <summary>Annonce importante, ou vide.</summary>
        public string Annonce { get; private set; } = string.Empty;
        public string SousAnnonce { get; private set; } = string.Empty;

        /// <summary>Ce qu'on peut faire ici, ou vide.</summary>
        public string Aide { get; private set; } = string.Empty;
        public string Prix { get; private set; } = string.Empty;
        public bool TropCher { get; private set; }

        /// <summary>Raison du dernier refus du serveur, pendant un court moment.</summary>
        public string Refus { get; private set; } = string.Empty;

        /// <summary>Pourquoi le joueur est à terre ou spectateur, ou vide s'il est debout.</summary>
        public string Situation { get; private set; } = string.Empty;
        public string DetailSituation { get; private set; } = string.Empty;

        /// <summary>Réanimation en cours, donnée ou reçue, de 0 à 1. Négatif s'il n'y en a pas.</summary>
        public float Reanimation { get; private set; } = -1f;
        public string TexteReanimation { get; private set; } = string.Empty;

        /// <summary>Grenades portées, ou vide.</summary>
        public string Grenades { get; private set; } = string.Empty;

        /// <summary>Équipement porté et son nombre, ou vide.</summary>
        public string Equipement { get; private set; } = string.Empty;

        /// <summary>Noms des atouts, séparés par des virgules, ou vide.</summary>
        public string Atouts { get; private set; } = string.Empty;

        /// <summary>Bonus en cours, avec leurs secondes, ou vide.</summary>
        public string Bonus { get; private set; } = string.Empty;

        /// <summary>Défi du round et son avancement, ou vide.</summary>
        public string Defi { get; private set; } = string.Empty;

        /// <summary>Points gagnés ou dépensés.</summary>
        public event Action<int> Gain;

        /// <summary>Nouvelle courte sur un autre joueur ou sur la partie.</summary>
        public event Action<string> Nouvelle;

        /// <summary>Noms abrégés, pour un petit écran comme la montre.</summary>
        readonly bool m_Court;

        public InfosPartie(MondePartie monde, bool court = false)
        {
            m_Court = court;
            m_Monde = monde;
            m_Client = monde.Client;
            m_DerniersPoints = m_Client.Moi.Points;
            foreach (var fiche in m_Client.Joueurs)
                Retenir(fiche);
            m_Client.RoundChange += ChangerRound;
            m_Client.FicheChangee += ChangerFiche;
            m_Client.Reponse += Repondre;
            m_Client.AnnonceRecue += Annoncer;
            m_Client.ChoseRetiree += AnnoncerBonus;
        }

        public void Dispose()
        {
            m_Client.RoundChange -= ChangerRound;
            m_Client.FicheChangee -= ChangerFiche;
            m_Client.Reponse -= Repondre;
            m_Client.AnnonceRecue -= Annoncer;
            m_Client.ChoseRetiree -= AnnoncerBonus;
        }

        /// <summary>Une fois par image, après la partie.</summary>
        public void Avancer(JoueurLocal joueur, double heure, float maintenant)
        {
            var moi = m_Client.Moi;
            var serveur = m_Client.HeureServeur(heure);
            if (m_Points.Change(moi.Points))
                Points = Textes.Nombre(moi.Points);
            if (m_Vie.Change(moi.EnVie ? moi.Vie : 0))
                Vie = Textes.Nombre(moi.EnVie ? moi.Vie : 0);
            PartVie = moi.EnVie ? moi.Vie / (float)Mathf.Max(1, (int)moi.VieMaximale) : 0f;

            AvancerArme(joueur.Emplacement);
            AvancerRound(serveur, maintenant);
            AvancerObjet(joueur.Interaction);
            AvancerMusette(moi);
            AvancerEquipe(serveur);
            if (maintenant >= m_FinRefus)
                Refus = string.Empty;
            AvancerReanimation(serveur);
            if (Reanimation < 0f && joueur.Actions.Avancement > 0f)
            {
                Reanimation = joueur.Actions.Avancement;
                TexteReanimation = joueur.Interaction.Type == TypeInteraction.Donner ? "Tu donnes des points" : "Encore un instant";
                m_Reanime = default;
            }
            AvancerSituation(moi, serveur);
        }

        void AvancerArme(int emplacement)
        {
            var donnees = emplacement >= 0 ? m_Client.DonneesArme(emplacement) : null;
            if (donnees == null)
            {
                Arme = Chargees = Reserve = string.Empty;
                m_Chargees = m_Reserve = default;
                PeuChargee = SansMunitions = false;
                return;
            }
            var arme = m_Client.Arme(emplacement);
            Arme = Textes.Arme(donnees, arme.Niveau);
            if (m_Chargees.Change(arme.Chargees))
                Chargees = Textes.Nombre(arme.Chargees);
            if (m_Reserve.Change(arme.Reserve))
                Reserve = Textes.Nombre(arme.Reserve);
            PeuChargee = arme.Chargees * 4 <= donnees.capacite;
            SansMunitions = arme.Chargees == 0 && arme.Reserve == 0;
        }

        void AvancerRound(double serveur, float maintenant)
        {
            var round = m_Client.Round;
            if (m_Round.Change(round.Numero * 4 + (int)round.Phase))
                Round = round.Phase == PhaseRound.Salon ? "Avant la partie" : $"Round {Math.Max(1, (int)round.Numero)}";
            if (m_Restants.Change(round.Phase == PhaseRound.EnCours ? m_Client.Restants : -1))
                Restants = round.Phase == PhaseRound.EnCours
                    ? Textes.Compter(m_Client.Restants, "zombie restant", "zombies restants")
                    : string.Empty;

            var titre = maintenant < m_FinAnnonce ? m_Titre : string.Empty;
            var sous = maintenant < m_FinAnnonce ? m_SousTitre : string.Empty;
            if (round.Phase == PhaseRound.Attente && round.Echeance > 0d)
            {
                var secondes = Mathf.Max(0, Mathf.CeilToInt((float)(round.Echeance - serveur)));
                if (m_CompteRound.Change(secondes))
                    m_SousTitre = secondes > 0 ? $"Round {round.Numero + 1} dans {secondes} s" : string.Empty;
                sous = m_SousTitre;
            }
            else if (round.Phase == PhaseRound.Attente)
                sous = "Les autres joueurs chargent la map…";
            else if (round.Phase == PhaseRound.Termine)
                titre = m_Titre;
            Annonce = titre;
            SousAnnonce = sous;
        }

        void AvancerObjet(in Interaction objet)
        {
            var offre = objet.Offre;
            var cle = HashCode.Combine((int)objet.Type, objet.Numero, offre.Prix, (int)offre.Action, (int)offre.Reponse, offre.Valeur, objet.Echange);
            if (!m_Objet.Change(cle))
                return;
            Aide = Decrire(objet);
            var refuse = objet.Type == TypeInteraction.Objet && !offre.Possible;
            TropCher = refuse;
            Prix = objet.Type == TypeInteraction.ArmeAuSol ? Cartouches(objet.Numero)
                : refuse && offre.Reponse == ReponseServeur.PiecesManquantes ? Textes.Compter(offre.Valeur, "pièce manque", "pièces manquent")
                : refuse && offre.Reponse != ReponseServeur.PointsInsuffisants ? Textes.Refus(offre.Reponse)
                : offre.Prix > 0 ? $"{Textes.Nombre(offre.Prix)} points" : string.Empty;
        }

        string Decrire(in Interaction objet) => objet.Type switch
        {
            TypeInteraction.Objet => Decrire(objet.Numero, objet.Offre),
            TypeInteraction.ArmeAuSol when objet.Echange => $"Échanger contre {m_Monde.Contenu.armes[objet.Arme].nom}",
            TypeInteraction.ArmeAuSol => $"Ramasser {m_Monde.Contenu.armes[objet.Arme].nom}",
            TypeInteraction.Reanimer => $"Réanimer {m_Client.Joueurs[objet.Numero].Pseudo}",
            TypeInteraction.Donner => $"Maintiens pour donner {m_Monde.Contenu.reglages.pointsDon} points à {m_Client.Joueurs[objet.Numero].Pseudo}",
            _ => string.Empty
        };

        string Decrire(int numero, in Offre offre)
        {
            var objet = m_Monde.Map.Definition.objets[numero];
            var etat = m_Client.Monde.Objets[numero];
            switch (offre.Action)
            {
                case ActionObjet.Ouvrir: return "Ouvrir le passage";
                case ActionObjet.AcheterArme: return $"Acheter {NomArme(offre.Valeur)}";
                case ActionObjet.AcheterMunitions: return $"Munitions pour {NomArme(offre.Valeur)}";
                case ActionObjet.RetablirCourant: return "Maintiens pour rétablir le courant";
                case ActionObjet.Actionner: return "Actionner le levier";
                case ActionObjet.OuvrirCaisse: return "Ouvrir la caisse surprise";
                case ActionObjet.PrendreArme: return $"Prendre {Textes.Arme(m_Monde.Contenu.armes[offre.Valeur], etat.Detail)}";
                case ActionObjet.AcheterAtout: return NomAtout(offre.Valeur);
                case ActionObjet.Ameliorer:
                    return offre.Reponse == ReponseServeur.MainVide ? "Forge de campagne" : $"Tremper {NomArme(offre.Valeur)} à la forge";
                case ActionObjet.Electrifier: return "Électrifier les barbelés";
                case ActionObjet.Reparer: return "Maintiens pour clouer une planche";
                case ActionObjet.Ramasser: return $"Ramasser : {objet.nom}";
                case ActionObjet.Fabriquer: return $"Maintiens pour fabriquer : {NomFabrique(objet)}";
                case ActionObjet.Reprendre: return $"Prendre : {NomFabrique(objet)}";
                case ActionObjet.AcheterGrenades: return "Remplir ta musette de grenades";
                case ActionObjet.TirerMortier: return "Mortier : tirer sur le plus gros groupe";
                case ActionObjet.Glisser: return "Descendre par le câble";
                case ActionObjet.AcheterAuMarchand:
                    return "Marchand : " + (OffreMarchand)etat.Valeur switch
                    {
                        OffreMarchand.Arme => Textes.Arme(m_Monde.Contenu.armes[offre.Valeur], Offres.NiveauMarchand),
                        OffreMarchand.Atout => NomAtout(offre.Valeur),
                        _ => Textes.Equipement((GenreEquipement)offre.Valeur)
                    };
                default: return string.Empty;
            }
        }

        string NomArme(int arme) => m_Monde.Contenu.armes[arme].nom;

        string NomFabrique(ObjetMap etabli)
        {
            var equipement = Equipements.Lire(etabli.fabrique);
            return equipement != GenreEquipement.Aucun ? Textes.Equipement(equipement) : NomArme(m_Monde.Contenu.armes.Numero(etabli.fabrique));
        }

        string NomAtout(int atout)
        {
            var reglage = m_Monde.Contenu.reglages.atouts[atout];
            return $"{reglage.nom} : {char.ToLowerInvariant(reglage.effet[0])}{reglage.effet[1..]}";
        }

        void AvancerMusette(FicheJoueur moi)
        {
            if (m_Musette.Change(moi.EnVie ? moi.Grenades << 16 | (int)moi.Equipement << 8 | moi.NombreEquipement : -1))
            {
                Grenades = !moi.EnVie || moi.Grenades == 0 ? string.Empty : Textes.Compter(moi.Grenades, "grenade", "grenades");
                Equipement = !moi.EnVie || moi.Equipement == GenreEquipement.Aucun ? string.Empty
                    : $"{Textes.Equipement(moi.Equipement)} × {moi.NombreEquipement}";
            }
            if (!m_Atouts.Change(moi.Atouts))
                return;
            Atouts = string.Empty;
            for (var i = 0; i < m_Monde.Contenu.reglages.atouts.Length; i++)
            {
                if (moi.A((Atout)i))
                    Atouts += (Atouts.Length > 0 ? ", " : "") + Nom(m_Monde.Contenu.reglages.atouts[i].nom);
            }
        }

        void AvancerEquipe(double serveur)
        {
            var monde = m_Client.Monde;
            var colere = Reste(monde.FinBonus[(int)GenreBonus.Colere], serveur);
            var solde = Reste(monde.FinBonus[(int)GenreBonus.DoubleSolde], serveur);
            if (m_Bonus.Change(colere << 8 | solde))
                Bonus = (colere > 0 ? $"{Nom(Textes.Bonus(GenreBonus.Colere))} {colere} s" : "")
                    + (colere > 0 && solde > 0 ? " · " : "") + (solde > 0 ? $"{Nom(Textes.Bonus(GenreBonus.DoubleSolde))} {solde} s" : "");

            var defi = monde.Defi;
            var reste = Reste(defi.Fin, serveur);
            if (m_Defi.Change((int)defi.Genre << 24 | defi.Progres << 16 | defi.Objectif << 8 | reste))
                Defi = Textes.Defi(defi) + (defi.Genre == GenreDefi.Rapide ? $", {reste} s" : "");
        }

        string Nom(string nom) => m_Court ? Textes.Court(nom) : nom;

        /// <summary>Secondes entières jusqu'à cette heure, entre 0 et 255.</summary>
        static int Reste(double fin, double serveur) => Mathf.Clamp(Mathf.CeilToInt((float)(fin - serveur)), 0, 255);

        void Annoncer(Annonce annonce) => Nouvelle?.Invoke(annonce.Genre switch
        {
            GenreAnnonce.Courant => "Le courant est rétabli",
            GenreAnnonce.DefiReussi => $"Défi réussi : {Textes.Nombre(annonce.Valeur)} points pour chacun",
            GenreAnnonce.DefiManque => "Défi manqué",
            GenreAnnonce.Brouillard => "Le brouillard monte de la mer",
            GenreAnnonce.Bombardement => "Bombardement ! Mets-toi à couvert",
            GenreAnnonce.Marchand => "Un marchand s'est arrêté dans le coin",
            GenreAnnonce.Caisse => "La caisse surprise a changé d'endroit",
            GenreAnnonce.Don when annonce.Valeur < m_Client.Joueurs.Count =>
                $"{m_Client.Joueurs[annonce.Valeur].Pseudo} t'a donné {m_Monde.Contenu.reglages.pointsDon} points",
            _ => annonce.Texte
        });

        void AnnoncerBonus(ChoseAuSol chose, byte joueur)
        {
            if (chose.Genre == GenreAuSol.Bonus && joueur != ServeurPartie.Personne)
                Nouvelle?.Invoke(Textes.Bonus((GenreBonus)chose.Valeur));
        }

        string Cartouches(int numero) => m_Client.TrouverAuSol(numero, out var chose)
            ? Textes.Compter(chose.Arme.Chargees + chose.Arme.Reserve, "cartouche", "cartouches")
            : string.Empty;

        void AvancerReanimation(double serveur)
        {
            var moi = m_Client.Moi;
            FicheJoueur blesse = null;
            if (moi.Situation == SituationJoueur.ATerre && moi.Reanimateur >= 0)
                blesse = moi;
            else
            {
                for (var i = 0; i < m_Client.Joueurs.Count && blesse == null; i++)
                {
                    var fiche = m_Client.Joueurs[i];
                    if (fiche.Situation == SituationJoueur.ATerre && fiche.Reanimateur == m_Client.Numero)
                        blesse = fiche;
                }
            }

            if (blesse == null)
            {
                Reanimation = -1f;
                m_Reanime = default;
                return;
            }
            var reste = (float)(blesse.FinReanimation - serveur);
            Reanimation = Mathf.Clamp01(1f - reste / m_Monde.Contenu.reglages.dureeReanimation);
            if (m_Reanime.Change(blesse.Numero << 8 | blesse.Reanimateur))
                TexteReanimation = blesse == moi
                    ? $"{m_Client.Joueurs[moi.Reanimateur].Pseudo} te réanime"
                    : $"Tu réanimes {blesse.Pseudo}";
        }

        void AvancerSituation(FicheJoueur moi, double serveur)
        {
            var secondes = moi.Situation == SituationJoueur.ATerre
                ? Mathf.Max(0, Mathf.CeilToInt((float)moi.AgonieRestante(serveur)))
                : (int)m_Client.Round.Phase;
            if (!m_CompteSituation.Change((int)moi.Situation << 16 | (moi.SeReleveSeul ? 1 << 15 : 0) | (moi.Reanimateur >= 0 ? 1 << 14 : 0) | secondes))
                return;

            var enCours = m_Client.Round.Phase == PhaseRound.EnCours;
            (Situation, DetailSituation) = moi.Situation switch
            {
                _ when m_Client.Round.Phase == PhaseRound.Termine => (string.Empty, string.Empty),
                SituationJoueur.ATerre when moi.SeReleveSeul =>
                    ("Tu es à terre", $"Tu te relèves dans {secondes} s. Défends-toi au pistolet."),
                SituationJoueur.ATerre when moi.Reanimateur >= 0 => ("Tu es à terre", "Ne bouge pas, on te relève."),
                SituationJoueur.ATerre => ("Tu es à terre", $"Un allié doit te réanimer. Il te reste {secondes} s."),
                SituationJoueur.Mort => ("Tu es mort", "Tu observes la partie. Tu reviens au prochain round."),
                SituationJoueur.Attente when enCours => ("Tu observes la partie", "Le round a déjà commencé : tu entres au prochain."),
                SituationJoueur.Attente => ("Tu observes la partie", "Tu entres au début du round."),
                _ => (string.Empty, string.Empty)
            };
        }

        void ChangerRound(EtatRound ancien)
        {
            var round = m_Client.Round;
            if (round.Phase == ancien.Phase)
                return;
            switch (round.Phase)
            {
                case PhaseRound.EnCours:
                    Annoncer($"Round {round.Numero}", Textes.Compter(round.Total, "zombie", "zombies"));
                    break;
                case PhaseRound.Attente when ancien.Phase == PhaseRound.EnCours:
                    Annoncer($"Round {round.Numero} terminé", string.Empty);
                    break;
                case PhaseRound.Termine:
                    Annoncer("Partie terminée", $"Round {round.Numero}");
                    break;
            }
        }

        void Annoncer(string titre, string sous)
        {
            (m_Titre, m_SousTitre) = (titre, sous);
            m_FinAnnonce = Time.unscaledTime + k_DureeAnnonce;
            m_CompteRound = default;
        }

        void ChangerFiche(FicheJoueur fiche)
        {
            var situation = m_Situations[fiche.Numero];
            var connecte = m_Connectes[fiche.Numero];
            Retenir(fiche);
            if (fiche.Numero == m_Client.Numero)
            {
                var gain = fiche.Points - m_DerniersPoints;
                m_DerniersPoints = fiche.Points;
                if (gain != 0)
                    Gain?.Invoke(gain);
                return;
            }
            if (connecte != fiche.Connecte)
                Nouvelle?.Invoke($"{fiche.Pseudo} {(fiche.Connecte ? "a rejoint" : "a quitté")} la partie");
            else if (situation != fiche.Situation && fiche.Situation == SituationJoueur.ATerre)
                Nouvelle?.Invoke($"{fiche.Pseudo} est à terre");
            else if (situation != fiche.Situation && fiche.Situation == SituationJoueur.Mort)
                Nouvelle?.Invoke($"{fiche.Pseudo} est mort");
        }

        void Retenir(FicheJoueur fiche)
        {
            m_Situations[fiche.Numero] = fiche.Situation;
            m_Connectes[fiche.Numero] = fiche.Connecte;
        }

        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse == ReponseServeur.Accepte)
                return;
            Refus = Textes.Refus(reponse);
            m_FinRefus = Time.unscaledTime + k_DureeRefus;
        }
    }
}
