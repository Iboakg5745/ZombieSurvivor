using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    // Objets de la map : achats, machines, caisse, barricades. Offres dit ce qui est permis, puis on l'applique ici.
    public sealed partial class ServeurPartie
    {
        /// <summary>Part de la durée à maintenir que le serveur exige entre deux demandes : le trajet des messages varie.</summary>
        const double k_ToleranceMaintien = 0.75d;
        const double k_PeriodePiege = 0.25d;

        readonly EtatMonde m_Monde;
        readonly Offres m_Offres;

        /// <summary>Numéro d'objet de chaque barricade, dans l'ordre de <see cref="SimulationEnnemis.Barricades"/>.</summary>
        readonly List<int> m_Barricades = new();
        int m_Tirages;
        double m_ProchainPiege;
        bool m_JoueursPiegesBlesses;

        void PreparerObjets()
        {
            var objets = m_Map.Definition.objets;
            for (var i = 0; i < objets.Length; i++)
            {
                if (objets[i].type != ObjetMap.Barricade)
                    continue;
                m_Barricades.Add(i);
                m_Ennemis.Barricades.Add(new ObstaclePlanches(PositionAuSol(objets[i]), objets[i].rotation) { Fermee = true });
            }
            m_Ennemis.PlancheFrappee += ArracherPlanche;

            var caisse = AutreEmplacement(ObjetMap.Caisse, -1);
            if (caisse >= 0)
                m_Monde.Objets[caisse] = new EtatObjet((byte)EtatCaisse.Fermee);
        }

        static Vector3 PositionAuSol(ObjetMap objet) => MapDefinition.Monde(objet.x, objet.y, objet.z);

        void ChangerObjet(int numero, EtatObjet etat)
        {
            var avant = m_Monde.Objets[numero].Etat;
            m_Monde.Objets[numero] = etat;
            Message(VersClient.Objet).Octet((byte)numero);
            etat.Ecrire(m_Message);
            Diffuser(true);
            if (avant != etat.Etat)
                Signaler(EvenementMap.Objet, numero, etat.Etat);
        }

        void DiffuserMonde()
        {
            Message(VersClient.Monde);
            m_Monde.EcrireCommun(m_Message);
            Diffuser(true);
        }

        /// <param name="pour">Seul joueur prévenu, ou null pour tous.</param>
        void Annoncer(GenreAnnonce genre, int valeur = 0, string texte = "", JoueurServeur pour = null)
        {
            Message(VersClient.Annonce).Octet((byte)genre).Court((ushort)Mathf.Clamp(valeur, 0, ushort.MaxValue)).Texte(texte);
            if (pour != null)
                Envoyer(pour, true);
            else
                Diffuser(true);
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
            if (!NouvelleDemande(joueur, numero))
                return;
            var reponse = Utiliser(joueur, objet, ref emplacement);
            Repondre(joueur, reponse, objet, emplacement);
        }

        /// <param name="emplacement">Arme en main, puis emplacement de l'arme reçue ou <see cref="Personne"/>.</param>
        ReponseServeur Utiliser(JoueurServeur joueur, int numero, ref byte emplacement)
        {
            var enMain = emplacement;
            emplacement = Personne;
            if (joueur.Fiche.Situation != SituationJoueur.Debout || numero >= m_Map.Definition.objets.Length)
                return ReponseServeur.Impossible;
            if (!APortee(joueur, m_Map.PositionObjet(numero)))
                return ReponseServeur.TropLoin;

            var offre = m_Offres.Lire(numero, joueur.Fiche, enMain, m_Round.Numero);
            if (!offre.Possible)
                return offre.Reponse == ReponseServeur.Accepte ? ReponseServeur.Impossible : offre.Reponse;
            if (offre.Maintien > 0f && !FinDeMaintien(joueur, offre.Maintien))
                return ReponseServeur.Impossible;
            var cible = Vector3.zero;
            if (offre.Action == ActionObjet.TirerMortier && !ViserGroupe(out cible))
                return ReponseServeur.SansCible;

            Payer(joueur, offre.Prix);
            Executer(joueur, numero, offre, enMain, cible, ref emplacement);
            Changer(joueur, true);
            return ReponseServeur.Accepte;
        }

        /// <summary>Le joueur mesure lui-même combien de temps il maintient : le serveur vérifie seulement la cadence.</summary>
        bool FinDeMaintien(JoueurServeur joueur, float duree)
        {
            if (m_Heure < joueur.DernierMaintien + duree * k_ToleranceMaintien)
                return false;
            joueur.DernierMaintien = m_Heure;
            return true;
        }

        void Executer(JoueurServeur joueur, int numero, in Offre offre, byte enMain, Vector3 cible, ref byte emplacement)
        {
            var objet = m_Map.Definition.objets[numero];
            var etat = m_Monde.Objets[numero];
            var fiche = joueur.Fiche;
            var fait = new EtatObjet(EtatObjet.Fait, 0d, fiche.Numero);
            switch (offre.Action)
            {
                case ActionObjet.Ouvrir:
                    OuvrirPorte(numero, fiche.Numero);
                    break;
                case ActionObjet.AcheterArme:
                    emplacement = Recevoir(joueur, Neuve(m_Armes[offre.Valeur]), enMain);
                    break;
                case ActionObjet.AcheterMunitions:
                    emplacement = (byte)fiche.EmplacementDe(offre.Valeur);
                    ref var garnie = ref fiche.Armes[emplacement];
                    garnie.Reserve = (ushort)m_Armes[offre.Valeur].ReserveAuNiveau(garnie.Niveau);
                    break;
                case ActionObjet.RetablirCourant:
                    ChangerObjet(numero, fait);
                    RetablirCourant();
                    break;
                case ActionObjet.Actionner:
                case ActionObjet.Ramasser:
                    ChangerObjet(numero, fait);
                    break;
                case ActionObjet.OuvrirCaisse:
                    m_Tirages++;
                    ChangerObjet(numero, new EtatObjet((byte)EtatCaisse.Tirage, m_Heure + m_Reglages.dureeTirage, fiche.Numero));
                    break;
                case ActionObjet.PrendreArme:
                    emplacement = Recevoir(joueur, Neuve(m_Armes[offre.Valeur], etat.Detail), enMain);
                    ChangerObjet(numero, new EtatObjet((byte)EtatCaisse.Fermee));
                    break;
                case ActionObjet.AcheterAtout:
                    Donner(joueur, (Atout)offre.Valeur);
                    break;
                case ActionObjet.Ameliorer:
                    emplacement = enMain;
                    fiche.Armes[enMain] = Neuve(m_Armes[offre.Valeur], fiche.Armes[enMain].Niveau + 1);
                    break;
                case ActionObjet.Electrifier:
                    ChangerObjet(numero, new EtatObjet((byte)EtatMachine.Active, m_Heure + m_Reglages.dureePiege, fiche.Numero));
                    break;
                case ActionObjet.Reparer:
                    if (joueur.PlanchesPayees++ < m_Reglages.planchesPayees)
                        Gagner(joueur, m_Reglages.pointsPlanche);
                    ChangerPlanches(numero, etat.Etat + 1);
                    break;
                case ActionObjet.Fabriquer:
                case ActionObjet.Reprendre:
                    if (offre.Action == ActionObjet.Fabriquer)
                        ChangerObjet(numero, fait);
                    fiche.DernierRetrait = m_Round.Numero;
                    var equipement = Equipements.Lire(objet.fabrique);
                    if (equipement != GenreEquipement.Aucun)
                        Donner(joueur, equipement);
                    else
                        emplacement = Recevoir(joueur, Neuve(m_Armes[m_Armes.Numero(objet.fabrique)]), enMain);
                    break;
                case ActionObjet.AcheterGrenades:
                    fiche.Grenades = (byte)m_Reglages.GrenadesMaximum(fiche);
                    break;
                case ActionObjet.TirerMortier:
                    ChangerObjet(numero, new EtatObjet((byte)EtatMachine.Active, m_Heure + m_Reglages.dureeChuteObus, fiche.Numero));
                    TirerObus(joueur, cible);
                    break;
                case ActionObjet.AcheterAuMarchand:
                    if (etat.Valeur == (byte)OffreMarchand.Arme)
                        emplacement = Recevoir(joueur, Neuve(m_Armes[offre.Valeur], Offres.NiveauMarchand), enMain);
                    else if (etat.Valeur == (byte)OffreMarchand.Atout)
                        Donner(joueur, (Atout)offre.Valeur);
                    else
                        Donner(joueur, (GenreEquipement)offre.Valeur);
                    ChangerObjet(numero, default); // il ne vend qu'une chose, au premier qui paie
                    break;
            }
        }

        /// <summary>Ouvre une porte, payée ou ouverte par une règle.</summary>
        void OuvrirPorte(int numero, byte joueur)
        {
            if (m_Monde.Objets[numero].Etat == EtatObjet.Fait)
                return;
            m_Map.Ouvrir(numero);
            OuvrirZones(m_Map.Definition.objets[numero].ouvre);
            ChangerObjet(numero, new EtatObjet(EtatObjet.Fait, 0d, joueur));
        }

        void RetablirCourant()
        {
            if (m_Monde.Courant)
                return;
            m_Monde.Courant = true;
            DiffuserMonde();
            Annoncer(GenreAnnonce.Courant);
            Signaler(EvenementMap.Courant, -1, 1);
        }

        /// <summary>
        /// Range une arme reçue. Celle qu'elle remplace tombe aux pieds du joueur, et la même arme déjà mieux améliorée garde
        /// son niveau : rien n'est perdu.
        /// </summary>
        byte Recevoir(JoueurServeur joueur, in EtatArme arme, byte enMain)
        {
            var place = enMain;
            if (!ChoisirPlace(joueur.Fiche, arme.Arme, ref place))
                place = 0; // main vide : la première arme laisse sa place
            var ancienne = joueur.Fiche.Armes[place];
            var identique = !ancienne.EstVide && ancienne.Arme == arme.Arme;
            var recue = identique && ancienne.Niveau > arme.Niveau ? Neuve(m_Armes[arme.Arme], ancienne.Niveau) : arme;
            if (identique)
                recue.Reserve = (ushort)Mathf.Max(recue.Reserve, ancienne.Reserve);
            joueur.Fiche.Armes[place] = recue;
            if (!ancienne.EstVide && !identique)
            {
                var mains = joueur.Pose.Yeux + Vector3.down * 0.5f;
                PoserArme(ancienne, mains, PointDeChute(joueur, mains, Quaternion.Euler(0f, joueur.Pose.Lacet, 0f) * Vector3.forward), joueur.Pose.Lacet + 60f);
            }
            return place;
        }

        void Donner(JoueurServeur joueur, Atout atout)
        {
            var fiche = joueur.Fiche;
            fiche.Atouts |= (byte)(1 << (int)atout);
            if (atout == Atout.Sacoche)
                fiche.EmplacementsOuverts = FicheJoueur.Emplacements;
            else if (atout == Atout.Fiole)
                fiche.ReanimationsSeul++;
            else if (atout == Atout.Gilet)
                fiche.Grenades += (byte)m_Reglages.grenadesGilet;
            else if (atout == Atout.Cuirasse)
            {
                fiche.VieMaximale = (ushort)m_Reglages.vieCuirasse;
                fiche.Vie = fiche.VieMaximale;
            }
            Changer(joueur, true);
        }

        void Donner(JoueurServeur joueur, GenreEquipement genre)
        {
            var fiche = joueur.Fiche;
            fiche.NombreEquipement = (byte)(fiche.Equipement == genre ? Mathf.Min(fiche.NombreEquipement + 1, m_Reglages.equipementMaximum) : 1);
            fiche.Equipement = genre;
            Changer(joueur, true);
        }

        /// <summary>Changements qui arrivent avec le temps : caisse, pièges, mortier, marchand.</summary>
        void AvancerObjets()
        {
            var objets = m_Map.Definition.objets;
            for (var i = 0; i < objets.Length; i++)
            {
                var etat = m_Monde.Objets[i];
                if (etat.Echeance <= 0d || m_Heure < etat.Echeance)
                    continue;
                if (objets[i].type == ObjetMap.Caisse)
                    AvancerCaisse(i, etat);
                else if (objets[i].type is ObjetMap.Piege or ObjetMap.Mortier && etat.Etat == (byte)EtatMachine.Active)
                    ChangerObjet(i, new EtatObjet((byte)EtatMachine.Recharge,
                        m_Heure + (objets[i].type == ObjetMap.Piege ? m_Reglages.rechargePiege : m_Reglages.rechargeMortier)));
                else
                    ChangerObjet(i, default); // machine de nouveau prête, ou marchand reparti
            }

            if (m_Heure < m_ProchainPiege)
                return;
            m_ProchainPiege = m_Heure + k_PeriodePiege;
            m_JoueursPiegesBlesses = !m_JoueursPiegesBlesses;
            for (var i = 0; i < objets.Length; i++)
            {
                if (objets[i].type == ObjetMap.Piege && m_Monde.Objets[i].Etat == (byte)EtatMachine.Active)
                    Electrocuter(objets[i].volume.Monde());
            }
        }

        void Electrocuter(Bounds volume)
        {
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (m_Ennemis.EstVivant(id) && volume.Contains(m_Ennemis.Position(id) + Vector3.up))
                    Tuer(id, Vector3.up);
            }
            if (!m_JoueursPiegesBlesses)
                return; // un joueur ne reçoit une décharge qu'une fois sur deux
            foreach (var joueur in m_Joueurs)
            {
                if (joueur.Fiche.EnVie && volume.Contains(joueur.Pose.Pieds + Vector3.up))
                    BlesserJoueur(joueur, m_Reglages.degatsPiege, Vector3.up);
            }
        }

        void AvancerCaisse(int numero, in EtatObjet etat)
        {
            switch ((EtatCaisse)etat.Etat)
            {
                case EtatCaisse.Tirage:
                    var ailleurs = AutreEmplacement(ObjetMap.Caisse, numero);
                    if (ailleurs >= 0 && m_Tirages > m_Reglages.tiragesSurs && m_Hasard.NextDouble() < m_Reglages.chanceDepart)
                    {
                        if (etat.Joueur < m_Joueurs.Count)
                        {
                            var objet = m_Map.Definition.objets[numero];
                            m_Joueurs[etat.Joueur].Fiche.Points += objet.prix > 0 ? objet.prix : m_Reglages.prixCaisse;
                            Changer(m_Joueurs[etat.Joueur], true);
                        }
                        ChangerObjet(numero, new EtatObjet((byte)EtatCaisse.Depart, m_Heure + m_Reglages.dureeDepart, etat.Joueur));
                        break;
                    }
                    TirerArme(etat.Joueur, out var arme, out var niveau);
                    ChangerObjet(numero, new EtatObjet((byte)EtatCaisse.Proposee, m_Heure + m_Reglages.dureeOffre, etat.Joueur, arme, niveau));
                    break;
                case EtatCaisse.Depart:
                    m_Tirages = 0;
                    var nouvelle = AutreEmplacement(ObjetMap.Caisse, numero);
                    ChangerObjet(numero, default);
                    ChangerObjet(nouvelle >= 0 ? nouvelle : numero, new EtatObjet((byte)EtatCaisse.Fermee));
                    Annoncer(GenreAnnonce.Caisse);
                    break;
                default:
                    ChangerObjet(numero, new EtatObjet((byte)EtatCaisse.Fermee)); // personne n'a pris l'arme
                    break;
            }
        }

        /// <summary>Un autre objet de ce type, au hasard, dans une zone ouverte. -1 s'il n'y en a pas.</summary>
        int AutreEmplacement(string type, int sauf)
        {
            var objets = m_Map.Definition.objets;
            int choisi = -1, vus = 0;
            for (var i = 0; i < objets.Length; i++)
            {
                if (i == sauf || objets[i].type != type)
                    continue;
                var zone = m_Map.ZoneA(PositionAuSol(objets[i]) + Vector3.up);
                if ((zone < 0 || m_ZonesOuvertes[zone]) && m_Hasard.Next(++vus) == 0)
                    choisi = i;
            }
            return choisi;
        }

        /// <summary>Arme de la caisse : pas une que le joueur a déjà aussi bonne, tant qu'il en existe une autre.</summary>
        void TirerArme(byte joueur, out byte arme, out byte niveau)
        {
            var tirage = m_Hasard.NextDouble();
            niveau = (byte)(tirage < m_Reglages.chancesNiveau.y ? 2 : tirage < m_Reglages.chancesNiveau.x + m_Reglages.chancesNiveau.y ? 1 : 0);
            var fiche = joueur < m_Joueurs.Count ? m_Joueurs[joueur].Fiche : null;
            for (; niveau < EtatArme.NiveauMaximal; niveau++)
            {
                var total = 0f;
                for (var i = 0; i < m_Armes.armes.Length; i++)
                    total += Chance(i, niveau, fiche);
                var reste = (float)m_Hasard.NextDouble() * total;
                for (var i = 0; i < m_Armes.armes.Length && total > 0f; i++)
                {
                    var chance = Chance(i, niveau, fiche);
                    reste -= chance;
                    arme = (byte)i;
                    if (chance > 0f && reste <= 0f)
                        return;
                }
            }
            arme = (byte)m_Armes.Numero(m_Armes.armeDepart);
        }

        float Chance(int arme, int niveau, FicheJoueur fiche)
        {
            var place = fiche?.EmplacementDe(arme) ?? -1;
            return place >= 0 && fiche.Armes[place].Niveau >= niveau ? 0f : m_Armes[arme].chanceCaisse;
        }

        void ArracherPlanche(int barricade)
        {
            var obstacle = m_Ennemis.Barricades[barricade];
            var numero = m_Barricades[barricade];
            if (!obstacle.Fermee || m_Heure < obstacle.ProchaineCasse)
                return;
            obstacle.ProchaineCasse = m_Heure + m_Reglages.intervalleArrachage;
            ChangerPlanches(numero, m_Monde.Objets[numero].Etat - 1);
        }

        void ChangerPlanches(int numero, int nombre)
        {
            m_Ennemis.Barricades[m_Barricades.IndexOf(numero)].Fermee = nombre > 0;
            ChangerObjet(numero, new EtatObjet((byte)nombre));
        }
    }
}
