using System;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    /// <summary>Ce qu'un objet de la map permet de faire.</summary>
    public enum ActionObjet : byte
    {
        Aucune,
        Ouvrir,
        AcheterArme,
        AcheterMunitions,
        RetablirCourant,
        Actionner,
        OuvrirCaisse,
        PrendreArme,
        AcheterAtout,
        Ameliorer,
        Electrifier,
        Reparer,
        Ramasser,
        Fabriquer,
        Reprendre,
        AcheterGrenades,
        TirerMortier,
        Glisser,
        AcheterAuMarchand
    }

    /// <summary>Ce qu'un objet propose à un joueur, à cet instant.</summary>
    public struct Offre
    {
        public ActionObjet Action;

        /// <summary><see cref="ReponseServeur.Accepte"/> si c'est possible, sinon la raison du refus.</summary>
        public ReponseServeur Reponse;
        public int Prix;

        /// <summary>Secondes pendant lesquelles il faut maintenir. Zéro : un appui suffit.</summary>
        public float Maintien;

        /// <summary>Numéro de l'arme ou de l'atout concerné, ou nombre de composants qui manquent.</summary>
        public int Valeur;

        public bool Possible => Action != ActionObjet.Aucune && Reponse == ReponseServeur.Accepte;
    }

    /// <summary>
    /// Règles d'achat et d'utilisation des objets. Le serveur décide avec, l'affichage s'en sert pour écrire le prix ou la
    /// raison d'un refus : les deux disent toujours la même chose.
    /// </summary>
    public sealed class Offres
    {
        readonly MapDefinition m_Map;
        readonly ReglagesPartie m_Reglages;
        readonly CatalogueArmes m_Armes;
        readonly EtatMonde m_Monde;

        /// <summary>Numéros des composants de chaque établi, cherchés une seule fois : une offre se lit à chaque image.</summary>
        readonly int[][] m_Composants;

        /// <summary>Niveau des armes que vend le marchand.</summary>
        public const int NiveauMarchand = 2;

        public Offres(MapDefinition map, ReglagesPartie reglages, CatalogueArmes armes, EtatMonde monde)
        {
            m_Map = map;
            m_Reglages = reglages;
            m_Armes = armes;
            m_Monde = monde;
            m_Composants = Array.ConvertAll(map.objets,
                objet => Array.ConvertAll(objet.composants, id => Array.FindIndex(map.objets, o => o.id == id)));
        }

        /// <param name="emplacement">Arme en main, ou un nombre hors limites si la main est vide.</param>
        /// <param name="round">Numéro du round en cours.</param>
        public Offre Lire(int numero, FicheJoueur fiche, int emplacement, int round)
        {
            var objet = m_Map.objets[numero];
            var offre = Proposer(numero, objet, m_Monde.Objets[numero], fiche, emplacement, round);
            if (offre.Reponse != ReponseServeur.Accepte)
                return offre;
            if (objet.courant && !m_Monde.Courant)
                offre.Reponse = ReponseServeur.SansCourant;
            else if (fiche.Points < offre.Prix)
                offre.Reponse = ReponseServeur.PointsInsuffisants;
            return offre;
        }

        Offre Proposer(int numero, ObjetMap objet, in EtatObjet etat, FicheJoueur fiche, int emplacement, int round)
        {
            var fait = etat.Etat == EtatObjet.Fait;
            switch (objet.type)
            {
                case ObjetMap.Porte:
                    return fait ? Rien(ReponseServeur.DejaOuvert)
                        : Sauf(objet.verrouillee, ReponseServeur.Verrouille, ActionObjet.Ouvrir, objet.prix);
                case ObjetMap.ArmeMurale:
                    return ArmeMurale(objet, fiche);
                case ObjetMap.Interrupteur:
                    return fait ? Rien() : Pour(ActionObjet.RetablirCourant, 0, m_Reglages.dureeInterrupteur);
                case ObjetMap.Levier:
                    return fait ? Rien() : Pour(ActionObjet.Actionner);
                case ObjetMap.Caisse:
                    return Caisse(objet, etat, fiche);
                case ObjetMap.Atout:
                    var atout = m_Reglages.NumeroAtout(objet.atout);
                    return atout < 0 ? Rien() : Atout(atout, Prix(objet, m_Reglages.atouts[atout].prix), fiche, ActionObjet.AcheterAtout);
                case ObjetMap.Forge:
                    return Forge(objet, fiche, emplacement);
                case ObjetMap.Piege:
                    return Sauf(etat.Etat != (byte)EtatMachine.Prete, ReponseServeur.PasPret, ActionObjet.Electrifier, Prix(objet, m_Reglages.prixPiege));
                case ObjetMap.Barricade:
                    return etat.Etat >= m_Reglages.planches ? Rien() : Pour(ActionObjet.Reparer, 0, m_Reglages.dureePlanche);
                case ObjetMap.Etabli:
                    return Etabli(numero, objet, fait, fiche, round);
                case ObjetMap.Composant:
                    return fait ? Rien() : Pour(ActionObjet.Ramasser);
                case ObjetMap.Grenades:
                    return Sauf(fiche.Grenades >= m_Reglages.GrenadesMaximum(fiche), ReponseServeur.MunitionsPleines,
                        ActionObjet.AcheterGrenades, Prix(objet, m_Reglages.prixGrenades));
                case ObjetMap.Mortier:
                    return Sauf(etat.Etat != (byte)EtatMachine.Prete, ReponseServeur.PasPret, ActionObjet.TirerMortier, Prix(objet, m_Reglages.prixMortier));
                case ObjetMap.Tyrolienne:
                    return Pour(ActionObjet.Glisser, objet.prix);
                case ObjetMap.Marchand:
                    return fait ? Marchand(etat, fiche) : Rien();
                default:
                    return Rien();
            }
        }

        Offre ArmeMurale(ObjetMap objet, FicheJoueur fiche)
        {
            var numero = m_Armes.Numero(objet.arme);
            var arme = m_Armes[numero];
            if (arme == null)
                return Rien();
            var place = fiche.EmplacementDe(numero);
            if (place < 0)
                return Pour(ActionObjet.AcheterArme, Prix(objet, arme.prix), 0f, numero);
            var etat = fiche.Armes[place];
            var offre = Sauf(etat.Reserve >= arme.ReserveAuNiveau(etat.Niveau), ReponseServeur.MunitionsPleines,
                ActionObjet.AcheterMunitions, arme.prixMunitions * (1 + etat.Niveau));
            offre.Valeur = numero;
            return offre;
        }

        Offre Caisse(ObjetMap objet, in EtatObjet etat, FicheJoueur fiche)
        {
            if (etat.Etat == (byte)EtatCaisse.Fermee)
                return Pour(ActionObjet.OuvrirCaisse, Prix(objet, m_Reglages.prixCaisse));
            if (etat.Etat != (byte)EtatCaisse.Proposee)
                return Rien();
            var offre = Sauf(etat.Joueur != fiche.Numero, ReponseServeur.PasAToi, ActionObjet.PrendreArme);
            offre.Valeur = etat.Valeur;
            return offre;
        }

        Offre Atout(int atout, int prix, FicheJoueur fiche, ActionObjet action)
        {
            var offre = Sauf(fiche.A((Atout)atout), ReponseServeur.DejaPossede, action, prix);
            offre.Valeur = atout;
            if (offre.Possible && fiche.NombreAtouts >= m_Reglages.atoutsMaximum)
                offre.Reponse = ReponseServeur.TropDAtouts;
            return offre;
        }

        Offre Forge(ObjetMap objet, FicheJoueur fiche, int emplacement)
        {
            if (emplacement < 0 || emplacement >= FicheJoueur.Emplacements || fiche.Armes[emplacement].EstVide)
                return Rien(ReponseServeur.MainVide, ActionObjet.Ameliorer);
            var niveau = fiche.Armes[emplacement].Niveau;
            var offre = niveau >= m_Reglages.prixForge.Length || niveau >= EtatArme.NiveauMaximal
                ? Rien(ReponseServeur.NiveauMaximal, ActionObjet.Ameliorer)
                : Pour(ActionObjet.Ameliorer, m_Reglages.prixForge[niveau]);
            offre.Valeur = fiche.Armes[emplacement].Arme;
            return offre;
        }

        Offre Etabli(int etabli, ObjetMap objet, bool fait, FicheJoueur fiche, int round)
        {
            var equipement = Equipements.Lire(objet.fabrique);
            var arme = equipement == GenreEquipement.Aucun ? m_Armes.Numero(objet.fabrique) : -1;
            if (equipement == GenreEquipement.Aucun && arme < 0)
                return Rien();
            var offre = Pour(fait ? ActionObjet.Reprendre : ActionObjet.Fabriquer, 0, fait ? 0f : m_Reglages.dureeFabrication);
            if (fait)
            {
                var place = arme >= 0 ? fiche.EmplacementDe(arme) : -1;
                if (place >= 0 && fiche.Armes[place].Reserve >= m_Armes[arme].ReserveAuNiveau(fiche.Armes[place].Niveau)
                    || arme < 0 && fiche.Equipement == equipement && fiche.NombreEquipement >= m_Reglages.equipementMaximum)
                    offre.Reponse = ReponseServeur.MunitionsPleines;
                else if (fiche.DernierRetrait >= round && round > 0)
                    offre.Reponse = ReponseServeur.ProchainRound;
                return offre;
            }
            foreach (var composant in m_Composants[etabli])
                offre.Valeur += composant >= 0 && m_Monde.Objets[composant].Etat == EtatObjet.Fait ? 0 : 1;
            if (offre.Valeur > 0)
                offre.Reponse = ReponseServeur.PiecesManquantes;
            return offre;
        }

        Offre Marchand(in EtatObjet etat, FicheJoueur fiche)
        {
            var prix = m_Reglages.prixMarchand;
            switch ((OffreMarchand)etat.Valeur)
            {
                case OffreMarchand.Arme:
                    var place = fiche.EmplacementDe(etat.Detail);
                    var arme = Sauf(place >= 0 && fiche.Armes[place].Niveau >= NiveauMarchand, ReponseServeur.DejaPossede,
                        ActionObjet.AcheterAuMarchand, prix);
                    arme.Valeur = etat.Detail;
                    return arme;
                case OffreMarchand.Atout:
                    return Atout(etat.Detail, prix, fiche, ActionObjet.AcheterAuMarchand);
                default:
                    var plein = (byte)fiche.Equipement == etat.Detail && fiche.NombreEquipement >= m_Reglages.equipementMaximum;
                    var offre = Sauf(plein, ReponseServeur.MunitionsPleines, ActionObjet.AcheterAuMarchand, prix);
                    offre.Valeur = etat.Detail;
                    return offre;
            }
        }

        static int Prix(ObjetMap objet, int normal) => objet.prix > 0 ? objet.prix : normal;

        static Offre Pour(ActionObjet action, int prix = 0, float maintien = 0f, int valeur = 0) =>
            new() { Action = action, Prix = prix, Maintien = maintien, Valeur = valeur };

        static Offre Rien(ReponseServeur raison = ReponseServeur.Impossible, ActionObjet action = ActionObjet.Aucune) =>
            new() { Action = action, Reponse = raison };

        static Offre Sauf(bool empeche, ReponseServeur raison, ActionObjet action, int prix = 0) =>
            new() { Action = action, Prix = prix, Reponse = empeche ? raison : ReponseServeur.Accepte };
    }
}
