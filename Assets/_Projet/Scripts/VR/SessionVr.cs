using System;
using System.Collections;
using UnityEngine;

namespace ZombieSurvivor.VR
{
    public enum EtatVr
    {
        Arretee,
        Demarrage,
        Active,
        Echec
    }

    /// <summary>
    /// Passage de l'écran plat à la VR et retour. En cas d'échec, tout est arrêté :
    /// le joueur reste sur écran plat avec un message clair.
    /// </summary>
    public sealed class SessionVr
    {
        public const string MessageAucunCasque =
            "Aucun casque VR détecté. Branche le casque, lance Link, Air Link, Steam Link ou Virtual Desktop, puis réessaie.";

        readonly IMoteurXr m_Moteur;
        readonly Func<float> m_Horloge;
        readonly float m_DelaiAffichage;

        public EtatVr Etat { get; private set; } = EtatVr.Arretee;
        public event Action<EtatVr> EtatChange;

        public SessionVr(IMoteurXr moteur, float delaiAffichage = 5f, Func<float> horloge = null)
        {
            m_Moteur = moteur;
            m_DelaiAffichage = delaiAffichage;
            m_Horloge = horloge ?? (() => Time.realtimeSinceStartup);
        }

        public IEnumerator Demarrer()
        {
            if (Etat is EtatVr.Demarrage or EtatVr.Active)
                yield break;

            Changer(EtatVr.Demarrage);

            var etapes = m_Moteur.Initialiser();
            while (Avancer(etapes))
            {
                yield return etapes.Current;
                if (Etat != EtatVr.Demarrage)
                    yield break; // arrêt demandé pendant le démarrage
            }

            if (!m_Moteur.EstInitialise)
            {
                Echouer();
                yield break;
            }

            m_Moteur.DemarrerAffichage();
            var limite = m_Horloge() + m_DelaiAffichage;
            while (!m_Moteur.AffichageActif && m_Horloge() < limite)
            {
                yield return null;
                if (Etat != EtatVr.Demarrage)
                    yield break;
            }

            if (m_Moteur.AffichageActif)
                Changer(EtatVr.Active);
            else
                Echouer();
        }

        public void Arreter()
        {
            if (Etat is EtatVr.Arretee or EtatVr.Echec)
                return;

            m_Moteur.Arreter();
            Changer(EtatVr.Arretee);
        }

        void Echouer()
        {
            m_Moteur.Arreter();
            Changer(EtatVr.Echec);
        }

        static bool Avancer(IEnumerator etapes)
        {
            try
            {
                return etapes.MoveNext();
            }
            catch (Exception erreur)
            {
                // Un runtime VR défaillant ne doit pas empêcher de jouer sur écran plat.
                Debug.LogWarning($"Le démarrage de la VR a échoué : {erreur}");
                return false;
            }
        }

        void Changer(EtatVr etat)
        {
            Etat = etat;
            EtatChange?.Invoke(etat);
        }
    }
}
