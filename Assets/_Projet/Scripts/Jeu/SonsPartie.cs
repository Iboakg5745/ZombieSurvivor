using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Sons des événements de la partie : rounds, machines, achats, nouvelles de l'équipe. Et le fond sonore.</summary>
    public sealed class SonsPartie
    {
        const float k_PorteePorte = 45f;
        const float k_PorteeChute = 30f;
        const float k_PorteeMachine = 28f;

        readonly MondePartie m_Monde;
        readonly CatalogueSons m_Sons;
        readonly AudioSource m_Ambiance;
        readonly Musique m_Musique;
        readonly Canonnade m_Canonnade;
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
            m_Musique = new Musique(monde, racine);
            m_Canonnade = new Canonnade(monde, racine);

            var client = monde.Client;
            foreach (var fiche in client.Joueurs)
                m_Situations[fiche.Numero] = fiche.Situation;
            client.RoundChange += ChangerRound;
            client.ObjetChange += ChangerObjet;
            client.Reponse += Repondre;
            client.FicheChangee += ChangerFiche;
            client.AnnonceRecue += Annoncer;
            client.ChoseRetiree += Ramasser;
        }

        /// <param name="oreille">Position de la tête du joueur.</param>
        public void Avancer(Vector3 oreille, double heure, float dt)
        {
            m_Ambiance.volume = Mathf.MoveTowards(m_Ambiance.volume, m_Monde.Options.volumeAmbiance, dt * 0.5f);
            m_Musique.Avancer(oreille, heure, dt);
            m_Canonnade.Avancer(oreille, dt);
        }

        /// <summary>À la fin de la partie, avant de détruire ses objets.</summary>
        public void Arreter() => m_Canonnade.Arreter();

        /// <summary>Un achat tinte, une arme ramassée claque dans la main, une arme jetée ne s'entend qu'en tombant.</summary>
        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse != ReponseServeur.Accepte)
                Prevenir(m_Sons.refus);
            else if (objet >= 0)
                Prevenir(SonDUsage(m_Monde.Map.Definition.objets[objet].type));
            else if (emplacement >= 0)
                Prevenir(m_Monde.Client.DonneesArme(emplacement).sonFermeture);
        }

        /// <summary>Ce qu'entend celui qui se sert d'un objet, en plus du bruit de l'objet lui-même.</summary>
        AudioClip SonDUsage(string type) => type switch
        {
            ObjetMap.Atout => m_Sons.atout,
            ObjetMap.Forge => m_Sons.forge,
            ObjetMap.Tyrolienne => m_Sons.cable,
            ObjetMap.Etabli or ObjetMap.Grenades => m_Sons.ramasser,
            ObjetMap.Interrupteur or ObjetMap.Levier or ObjetMap.Barricade or ObjetMap.Composant => null,
            _ => m_Sons.achat
        };

        void ChangerObjet(int numero, EtatObjet avant)
        {
            var place = m_Monde.Map.PositionObjet(numero);
            var etat = m_Monde.Client.Monde.Objets[numero].Etat;
            switch (m_Monde.Map.Definition.objets[numero].type)
            {
                case ObjetMap.Porte when avant.Etat != EtatObjet.Fait:
                    Jouer(m_Sons.porte, place, k_PorteePorte);
                    break;
                case ObjetMap.Interrupteur when avant.Etat != etat:
                case ObjetMap.Levier when avant.Etat != etat:
                case ObjetMap.Piege when etat == (byte)EtatMachine.Active:
                    Jouer(m_Sons.levier, place, k_PorteeMachine);
                    break;
                case ObjetMap.Barricade when etat > avant.Etat:
                    m_Monde.Sons.Jouer(m_Sons.planches, place, 1f, k_PorteeMachine);
                    break;
                case ObjetMap.Barricade when etat < avant.Etat:
                    m_Monde.Sons.Jouer(m_Sons.planchesArrachees, place, 1f, k_PorteePorte);
                    break;
                case ObjetMap.Composant when etat == EtatObjet.Fait:
                    Jouer(m_Sons.ramasser, place, k_PorteeChute);
                    break;
                case ObjetMap.Etabli when etat == EtatObjet.Fait:
                    Jouer(m_Sons.fabriquer, place, k_PorteeMachine);
                    break;
                case ObjetMap.Caisse when etat != avant.Etat:
                    ChangerCaisse((EtatCaisse)etat, place);
                    break;
            }
        }

        void ChangerCaisse(EtatCaisse etat, Vector3 place)
        {
            if (etat == EtatCaisse.Tirage)
            {
                Jouer(m_Sons.caisseOuverture, place, k_PorteeMachine);
                Jouer(m_Sons.caisseTirage, place, k_PorteeMachine);
            }
            else if (etat == EtatCaisse.Proposee)
                Jouer(m_Sons.caisseArme, place, k_PorteeMachine);
            else if (etat == EtatCaisse.Depart)
                Jouer(m_Sons.caisseDepart, place, k_PorteePorte);
        }

        void Annoncer(Annonce annonce) => Prevenir(annonce.Genre switch
        {
            GenreAnnonce.Courant => m_Sons.courant,
            GenreAnnonce.DefiReussi => m_Sons.defiReussi,
            GenreAnnonce.DefiManque => m_Sons.defiManque,
            GenreAnnonce.Brouillard => m_Sons.brume,
            GenreAnnonce.Bombardement => m_Sons.alerte,
            GenreAnnonce.Marchand => m_Sons.marchand,
            GenreAnnonce.Don => m_Sons.achat,
            _ => null
        });

        void Ramasser(ChoseAuSol chose, byte joueur)
        {
            if (chose.Genre == GenreAuSol.Bonus && joueur != ServeurPartie.Personne)
                Prevenir(m_Sons.bonus);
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
            Prevenir(son);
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
                Prevenir(son);
            else if (m_Monde.Client.Pose(fiche.Numero, Time.timeAsDouble, out var pose))
                Jouer(son, pose.Pieds + Vector3.up, k_PorteeChute);
        }

        void Jouer(AudioClip son, Vector3 position, float portee) => m_Monde.Sons.Jouer(son, position, 1f, portee);

        /// <summary>Son sans position, pour ce joueur seulement.</summary>
        void Prevenir(AudioClip son) => m_Monde.Sons.JouerInterface(son, m_Monde.Options.volumeInterface);
    }
}
