using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Partie
{
    // Règles « Quand → Si → Alors » écrites dans la map.
    public sealed partial class ServeurPartie
    {
        /// <summary>Événements traités par image. Deux règles qui se relancent sans fin ne peuvent donc pas figer le jeu.</summary>
        const int k_EvenementsParImage = 32;
        const int k_EvenementsEnAttente = 256;

        struct Evenement
        {
            public string Type;

            /// <summary>Numéro de l'objet ou de la zone, ou -1.</summary>
            public int Cible;
            public string Compteur;
            public int Nombre;
        }

        readonly Queue<Evenement> m_Evenements = new();
        readonly Dictionary<string, int> m_Compteurs = new();
        bool[] m_ReglesFaites;
        int m_EnnemisTues;

        void PreparerRegles() => m_ReglesFaites = new bool[m_Map.Definition.regles.Length];

        void Signaler(string type, int cible, int nombre, string compteur = null)
        {
            if (m_ReglesFaites.Length > 0 && m_Evenements.Count < k_EvenementsEnAttente)
                m_Evenements.Enqueue(new Evenement { Type = type, Cible = cible, Nombre = nombre, Compteur = compteur });
        }

        void AvancerRegles()
        {
            if (m_ReglesFaites.Length == 0)
                return;

            foreach (var joueur in m_Joueurs)
            {
                var zone = joueur.Fiche.EnVie ? m_Map.ZoneA(joueur.Pose.Pieds + Vector3.up) : -1;
                if (zone >= 0 && zone != joueur.Zone)
                    Signaler(EvenementMap.Zone, zone, 0);
                joueur.Zone = zone;
            }

            for (var i = 0; i < k_EvenementsParImage && m_Evenements.Count > 0; i++)
            {
                var evenement = m_Evenements.Dequeue();
                for (var r = 0; r < m_ReglesFaites.Length; r++)
                {
                    var regle = m_Map.Definition.regles[r];
                    if (m_ReglesFaites[r] || !Declenche(regle.quand, evenement) || !Array.TrueForAll(regle.si, EstVraie))
                        continue;
                    m_ReglesFaites[r] = !regle.repeter;
                    foreach (var action in regle.alors)
                        Faire(action);
                }
            }
        }

        bool Declenche(EvenementMap quand, in Evenement evenement)
        {
            if (quand.type != evenement.Type)
                return false;
            return quand.type switch
            {
                EvenementMap.Objet => NumeroObjet(quand.cible) == evenement.Cible && quand.nombre == evenement.Nombre,
                EvenementMap.Zone => NumeroZone(quand.cible) == evenement.Cible,
                EvenementMap.Compteur => quand.cible == evenement.Compteur && quand.nombre == evenement.Nombre,
                EvenementMap.Round or EvenementMap.FinRound => quand.nombre == 0 || quand.nombre == evenement.Nombre,
                EvenementMap.Tues => quand.nombre == evenement.Nombre,
                _ => true
            };
        }

        bool EstVraie(ConditionMap condition) => condition.inverse != condition.type switch
        {
            ConditionMap.Objet => m_Monde.Objets[NumeroObjet(condition.cible)].Etat == condition.nombre,
            ConditionMap.Courant => m_Monde.Courant,
            ConditionMap.Round => m_Round.Numero >= condition.nombre,
            ConditionMap.Joueurs => JoueursEnJeu() >= condition.nombre,
            ConditionMap.Compteur => m_Compteurs.GetValueOrDefault(condition.cible) >= condition.nombre,
            ConditionMap.ZoneOuverte => m_ZonesOuvertes[NumeroZone(condition.cible)],
            _ => false
        };

        void Faire(ActionMap action)
        {
            switch (action.type)
            {
                case ActionMap.Ouvrir:
                    OuvrirPorte(NumeroObjet(action.cible), Personne);
                    break;
                case ActionMap.Etat:
                    ChangerObjet(NumeroObjet(action.cible), new EtatObjet((byte)action.nombre));
                    break;
                case ActionMap.Courant:
                    RetablirCourant();
                    break;
                case ActionMap.Message:
                    Annoncer(GenreAnnonce.Texte, 0, action.texte);
                    break;
                case ActionMap.Points:
                    foreach (var joueur in m_Joueurs)
                    {
                        if (!joueur.Fiche.Connecte)
                            continue;
                        joueur.Fiche.Points += action.nombre;
                        Changer(joueur, true);
                    }
                    break;
                case ActionMap.Bonus:
                    if (Bonus.Lire(action.cible, out var bonus))
                        Appliquer(bonus);
                    break;
                case ActionMap.Compteur:
                    var valeur = m_Compteurs.GetValueOrDefault(action.cible) + action.nombre;
                    m_Compteurs[action.cible] = valeur;
                    Signaler(EvenementMap.Compteur, -1, valeur, action.cible);
                    break;
                case ActionMap.Brouillard:
                    Embrumer(action.nombre);
                    break;
                case ActionMap.Bombardement:
                    Bombarder(action.nombre);
                    break;
            }
        }

        int NumeroObjet(string id) => Array.FindIndex(m_Map.Definition.objets, o => o.id == id);

        int NumeroZone(string id) => Array.FindIndex(m_Map.Definition.zones, z => z.id == id);
    }
}
