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

        /// <summary>La VR n'a pas démarré, ou s'est arrêtée toute seule. <see cref="SessionVr.Message"/> dit pourquoi.</summary>
        Echec
    }

    /// <summary>
    /// Passage de l'écran plat à la VR et retour. Si la VR échoue ou se coupe, tout est arrêté :
    /// le joueur reste sur écran plat avec un message clair.
    /// </summary>
    public sealed class SessionVr
    {
        public const string MessageRecherche = "Recherche du casque…";

        public const string MessageAttente = "Casque détecté. Mets-le sur la tête pour démarrer l'affichage.";

        public const string MessageAucunCasque =
            "Aucun casque VR détecté. Branche le casque, lance Link, Air Link, Steam Link ou Virtual Desktop, puis réessaie.";

        public const string MessageAffichageAbsent =
            "Le casque est détecté, mais l'affichage VR n'a pas démarré. Mets-le sur la tête, vérifie sa connexion au PC, puis réessaie.";

        public const string MessageCoupure =
            "La VR s'est arrêtée : casque débranché, ou VR fermée depuis le casque. Le jeu continue sur écran plat.";

        readonly IMoteurXr m_Moteur;
        readonly Func<float> m_Horloge;
        readonly float m_DelaiAffichage;
        int m_Essai;

        public EtatVr Etat { get; private set; } = EtatVr.Arretee;

        /// <summary>Explication pour le joueur pendant <see cref="EtatVr.Demarrage"/> et après <see cref="EtatVr.Echec"/>.</summary>
        public string Message { get; private set; } = string.Empty;

        public event Action<EtatVr> EtatChange;

        /// <param name="delaiAffichage">
        /// En secondes. Assez long pour mettre le casque : certains logiciels VR attendent qu'il soit porté.
        /// </param>
        public SessionVr(IMoteurXr moteur, float delaiAffichage = 15f, Func<float> horloge = null)
        {
            m_Moteur = moteur;
            m_DelaiAffichage = delaiAffichage;
            m_Horloge = horloge ?? (() => Time.realtimeSinceStartup);
        }

        public IEnumerator Demarrer()
        {
            if (Etat is EtatVr.Demarrage or EtatVr.Active)
                yield break;

            var essai = ++m_Essai;
            Changer(EtatVr.Demarrage, MessageRecherche);

            // L'initialisation d'OpenXR bloque le jeu : l'écran doit d'abord montrer que la recherche commence.
            yield return null;
            if (essai != m_Essai)
                yield break; // arrêt demandé pendant le démarrage

            var etapes = m_Moteur.Initialiser();
            while (Tenter("initialisation", etapes.MoveNext))
            {
                yield return etapes.Current;
                if (essai != m_Essai)
                    yield break;
            }

            if (!m_Moteur.EstInitialise)
            {
                Echouer(MessageAucunCasque);
                yield break;
            }

            if (Tenter("affichage", m_Moteur.DemarrerAffichage))
            {
                if (!m_Moteur.AffichageActif)
                    Changer(EtatVr.Demarrage, MessageAttente);
                var limite = m_Horloge() + m_DelaiAffichage;
                while (!m_Moteur.AffichageActif && m_Moteur.EstInitialise && m_Horloge() < limite)
                {
                    yield return null;
                    if (essai != m_Essai)
                        yield break;
                }
            }

            if (m_Moteur.AffichageActif)
                Changer(EtatVr.Active);
            else
                Echouer(m_Moteur.EstInitialise ? MessageAffichageAbsent : MessageCoupure);
        }

        /// <summary>
        /// À appeler à chaque image. Le casque ou son logiciel peut fermer la VR sans passer par le jeu :
        /// câble débranché, Link coupé, sortie depuis le menu du casque.
        /// </summary>
        public void Surveiller()
        {
            if (Etat == EtatVr.Active && !m_Moteur.EstInitialise)
                Echouer(MessageCoupure);
        }

        public void Arreter()
        {
            if (Etat is not (EtatVr.Demarrage or EtatVr.Active))
                return;

            ArreterMoteur();
            Changer(EtatVr.Arretee);
        }

        void Echouer(string message)
        {
            Debug.LogWarning($"VR indisponible. {message}");
            ArreterMoteur();
            Changer(EtatVr.Echec, message);
        }

        void ArreterMoteur()
        {
            m_Essai++; // annule le démarrage en cours
            Tenter("arrêt", m_Moteur.Arreter);
        }

        static bool Tenter(string etape, Action action) => Tenter(etape, () =>
        {
            action();
            return true;
        });

        /// <summary>Un runtime VR défaillant ne doit empêcher ni de jouer sur écran plat, ni de quitter.</summary>
        static bool Tenter(string etape, Func<bool> action)
        {
            try
            {
                return action();
            }
            catch (Exception erreur)
            {
                Debug.LogWarning($"Erreur du système VR ({etape}) : {erreur}");
                return false;
            }
        }

        void Changer(EtatVr etat, string message = "")
        {
            Etat = etat;
            Message = message;
            EtatChange?.Invoke(etat);
        }
    }
}
