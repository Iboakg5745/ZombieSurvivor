using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Sons des événements de la partie : rounds, portes, achats, chutes et retours. Et le fond sonore.</summary>
    public sealed class SonsPartie
    {
        const float k_PorteePorte = 45f;
        const float k_PorteeChute = 30f;

        readonly MondePartie m_Monde;
        readonly CatalogueSons m_Sons;
        readonly AudioSource m_Ambiance;
        readonly SituationJoueur[] m_Situations = new SituationJoueur[256];

        /// <param name="racine">Porte le fond sonore. La détruire l'arrête.</param>
        public SonsPartie(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Sons = monde.Contenu.sons;
            m_Ambiance = racine.gameObject.AddComponent<AudioSource>();
            m_Ambiance.clip = m_Sons.ambiance;
            m_Ambiance.loop = true;
            m_Ambiance.volume = 0f;
            m_Ambiance.Play();

            var client = monde.Client;
            foreach (var fiche in client.Joueurs)
                m_Situations[fiche.Numero] = fiche.Situation;
            client.RoundChange += ChangerRound;
            client.ObjetUtilise += (objet, _) => Jouer(m_Sons.porte, monde.Map.PositionObjet(objet), k_PorteePorte);
            client.Reponse += Repondre;
            client.FicheChangee += ChangerFiche;
        }

        public void Avancer(float dt) =>
            m_Ambiance.volume = Mathf.MoveTowards(m_Ambiance.volume, m_Monde.Options.volumeAmbiance, dt * 0.5f);

        /// <summary>Un achat tinte, une arme ramassée claque dans la main, une arme jetée ne s'entend qu'en tombant.</summary>
        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse != ReponseServeur.Accepte)
                m_Monde.Sons.JouerInterface(m_Sons.refus, m_Monde.Options.volumeInterface);
            else if (objet >= 0)
                m_Monde.Sons.JouerInterface(m_Sons.achat, m_Monde.Options.volumeInterface);
            else if (emplacement >= 0)
                m_Monde.Sons.JouerInterface(m_Monde.Client.DonneesArme(emplacement).sonFermeture, m_Monde.Options.volumeInterface);
        }

        void ChangerRound(EtatRound ancien)
        {
            var round = m_Monde.Client.Round;
            if (round.Phase == ancien.Phase)
                return;
            var son = round.Phase switch
            {
                PhaseRound.EnCours => m_Sons.debutRound,
                PhaseRound.Termine => m_Sons.finPartie,
                PhaseRound.Attente when ancien.Phase == PhaseRound.EnCours => m_Sons.finRound,
                _ => null
            };
            m_Monde.Sons.JouerInterface(son, m_Monde.Options.volumeInterface);
        }

        void ChangerFiche(FicheJoueur fiche)
        {
            var avant = m_Situations[fiche.Numero];
            m_Situations[fiche.Numero] = fiche.Situation;
            if (avant == fiche.Situation)
                return;
            var son = fiche.Situation switch
            {
                SituationJoueur.ATerre => m_Sons.aTerre,
                SituationJoueur.Debout when avant == SituationJoueur.ATerre => m_Sons.releve,
                _ => null
            };
            if (fiche.Numero == m_Monde.Client.Numero)
                m_Monde.Sons.JouerInterface(son, m_Monde.Options.volumeInterface);
            else if (m_Monde.Client.Pose(fiche.Numero, Time.timeAsDouble, out var pose))
                Jouer(son, pose.Pieds + Vector3.up, k_PorteeChute);
        }

        void Jouer(AudioClip son, Vector3 position, float portee) => m_Monde.Sons.Jouer(son, position, 1f, portee);
    }
}
