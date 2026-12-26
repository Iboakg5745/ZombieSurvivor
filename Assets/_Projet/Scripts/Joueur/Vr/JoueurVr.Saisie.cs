using UnityEngine;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    // Ce que fait une main qui se serre ou se relâche : armes, munitions, couteau, achats, portes, réanimation.
    public sealed partial class JoueurVr
    {
        enum Cible
        {
            Aucune,
            Poignee,
            Avant,
            Culasse,
            Etui,
            Couteau,
            Munitions,
            Grenade,
            Equipement
        }

        /// <summary>Temps laissé pour serrer la poignée sur une arme arrivée toute seule dans la main.</summary>
        const float k_Sursis = 1.2f;

        /// <summary>Le prochain geste attendu se saisit d'un peu plus loin que les autres.</summary>
        const float k_Attendu = 0.6f;
        const float k_AngleMainTendue = 40f;

        readonly bool[] m_Survol = new bool[2];
        readonly Interaction[] m_Proches = new Interaction[2];
        MainVr m_MainAchat;

        /// <summary>L'achat en cours concerne une arme que le joueur porte déjà : elle reste où elle est.</summary>
        bool m_DejaPortee;
        float m_Sursis;
        int m_Allie = -1;
        int m_DerniereArme;

        /// <summary>Cherche ce que chaque main libre peut utiliser. À défaut, l'aide montre ce que le joueur regarde.</summary>
        void Observer(double heure)
        {
            var tete = Tete;
            var regard = Actions.Chercher(Pieds, tete.position, tete.rotation * Vector3.forward, DerniereArme, heure);
            Interaction = regard;
            for (var i = 0; i < m_Mains.Length; i++)
            {
                m_Proches[i] = m_Mains[i].Libre && !m_Voile.Aveugle ? SousLaMain(m_Mains[i], regard, heure) : default;
                // Une arme au sol ou un ami ne gêne jamais la main qui va vers un étui ou vers l'arme tenue.
                if (m_Proches[i].Type is TypeInteraction.ArmeAuSol or TypeInteraction.Donner && Chercher(m_Mains[i], out _) != Cible.Aucune)
                    m_Proches[i] = default;
                if (m_Proches[i].Existe)
                    Interaction = m_Proches[i];
            }
        }

        Interaction SousLaMain(MainVr main, in Interaction regard, double heure)
        {
            if (regard.Type == TypeInteraction.Reanimer)
                return PresDe(main, regard.Numero, heure) ? regard : default;

            var position = main.Monde.position;
            var vers = position - Tete.position;
            var tendue = new Vector2(vers.x, vers.z).magnitude >= m_Mesures.mainTendue;
            if (!tendue && position.y - Pieds.y > m_Mesures.mainBasse)
                return default;
            var trouvee = Actions.Chercher(Pieds, Tete.position, vers.normalized, DerniereArme, heure, k_AngleMainTendue);
            return trouvee.Type switch
            {
                // Une arme se prend là où elle est. Une porte ou une machine est grande : tendre la main vers elle suffit.
                TypeInteraction.Objet when tendue && trouvee.Offre.Action is ActionObjet.AcheterArme or ActionObjet.AcheterMunitions
                    or ActionObjet.PrendreArme => Touche(position, trouvee) ? trouvee : default,
                TypeInteraction.Objet when tendue || trouvee.Offre.Action == ActionObjet.Ramasser && Touche(position, trouvee) => trouvee,
                TypeInteraction.Donner when Touche(position, trouvee) => trouvee,
                TypeInteraction.ArmeAuSol when AuDessus(position - trouvee.Position) => trouvee,
                _ => default
            };
        }

        bool Touche(Vector3 main, in Interaction chose) => Vector3.Distance(main, chose.Position) < m_Mesures.rayonArmeMurale;

        bool AuDessus(Vector3 ecart) =>
            ecart.y < m_Mesures.hauteurAuSol && new Vector2(ecart.x, ecart.z).magnitude < m_Mesures.rayonAuSol;

        bool PresDe(MainVr main, int joueur, double heure)
        {
            if (!Monde.Client.Pose(joueur, heure, out var pose))
                return false;
            var ecart = main.Monde.position - pose.Pieds;
            return ecart.y < m_Mesures.hauteurAllie && new Vector2(ecart.x, ecart.z).magnitude < m_Mesures.rayonAllie;
        }

        void Saisir(MainVr main, double heure, float dt)
        {
            if (!main.Libre)
            {
                m_Survol[main.Gauche ? 0 : 1] = true; // pas de tic en relâchant au même endroit
                if (DoitLacher(main, heure, dt))
                    Lacher(main);
                return;
            }

            var proche = m_Proches[main.Gauche ? 0 : 1];
            var cible = proche.Existe ? Cible.Aucune : Chercher(main, out _);
            var survol = proche.Existe || cible != Cible.Aucune;
            if (survol && !m_Survol[main.Gauche ? 0 : 1])
                Vibrations.Vibrer(main.Gauche, 0.12f, 0.015f); // la main trouve l'étui sans regarder
            m_Survol[main.Gauche ? 0 : 1] = survol;
            if (!main.DebutSerre)
                return;

            if (proche.Existe)
                Utiliser(main, proche, heure);
            else if (cible != Cible.Aucune)
                Prendre(main, cible);
        }

        /// <summary>Ce qui est le plus près de cette main, chaque zone ayant son rayon.</summary>
        Cible Chercher(MainVr main, out int emplacement)
        {
            var position = main.Monde.position;
            var client = Monde.Client;
            var cible = Cible.Aucune;
            var meilleur = 1f;
            emplacement = -1;

            for (var i = 0; i < FicheJoueur.Emplacements; i++)
            {
                if (i == m_Tenue.Emplacement || !client.Utilisable(i))
                    continue;
                var ecart = m_Etuis.Ecart(i, position);
                if (ecart >= meilleur)
                    continue;
                (meilleur, cible, emplacement) = (ecart, Cible.Etui, i);
            }
            if (Debout && Autre(main).Tient != PriseVr.Couteau)
                Essayer(Cible.Couteau, m_Etuis.EcartCouteau(position));
            if (Debout && Porte(PriseVr.Grenade) && Autre(main).Tient != PriseVr.Grenade)
                Essayer(Cible.Grenade, m_Etuis.Ecart(PriseVr.Grenade, position));
            if (Debout && Porte(PriseVr.Equipement) && Autre(main).Tient != PriseVr.Equipement)
                Essayer(Cible.Equipement, m_Etuis.Ecart(PriseVr.Equipement, position));
            if (!m_Tenue.Existe)
                return cible;

            var modele = m_Tenue.Vue.Modele;
            if (m_Tenue.Poignee == null)
                Essayer(Cible.Poignee, Vector3.Distance(position, modele.prise.position) / m_Mesures.rayonPoignee);
            if (m_Tenue.Avant == null)
                Essayer(Cible.Avant, EcartAvant(position));
            Essayer(Cible.Culasse, Vector3.Distance(position, modele.priseCulasse.position) / m_Mesures.rayonCulasse
                * (m_Manipulation.AttendCulasse ? k_Attendu : 1f));
            if (client.Arme(m_Tenue.Emplacement).Reserve > 0)
                Essayer(Cible.Munitions, m_Etuis.EcartPoche(position) * (m_Manipulation.AttendMunitions ? k_Attendu : 1f));
            return cible;

            void Essayer(Cible candidate, float ecart)
            {
                if (ecart >= meilleur)
                    return;
                meilleur = ecart;
                cible = candidate;
            }
        }

        float EcartAvant(Vector3 main)
        {
            var modele = m_Tenue.Vue.Modele;
            var axe = modele.transform.forward;
            var prise = modele.priseAvant.position;
            if (m_Tenue.Longue)
                prise += axe * Mathf.Clamp(Vector3.Dot(main - prise, axe), -m_Mesures.longueurAvant, m_Mesures.longueurAvant);
            return Vector3.Distance(main, prise) / m_Mesures.rayonAvant;
        }

        void Prendre(MainVr main, Cible cible)
        {
            switch (cible)
            {
                case Cible.Etui:
                    Chercher(main, out var emplacement);
                    PrendreArme(emplacement, main);
                    break;
                case Cible.Couteau:
                    main.Tient = PriseVr.Couteau;
                    m_Couteau.Commencer();
                    Vibrations.Vibrer(main.Gauche, 0.4f, 0.05f);
                    break;
                case Cible.Grenade or Cible.Equipement:
                    main.Tient = cible == Cible.Grenade ? PriseVr.Grenade : PriseVr.Equipement;
                    Vibrations.Vibrer(main.Gauche, 0.4f, 0.05f);
                    break;
                case Cible.Poignee:
                    m_Tenue.Saisir(main, PriseVr.Poignee);
                    Vibrations.Vibrer(main.Gauche, 0.4f, 0.04f);
                    break;
                case Cible.Avant:
                    m_Tenue.Saisir(main, PriseVr.Avant);
                    Vibrations.Vibrer(main.Gauche, 0.3f, 0.04f);
                    break;
                case Cible.Culasse:
                    m_Manipulation.SaisirCulasse(main);
                    break;
                case Cible.Munitions:
                    m_Manipulation.SaisirMunitions(main);
                    break;
            }
        }

        void PrendreArme(int emplacement, MainVr main)
        {
            var vue = m_Vues[Monde.Client.Arme(emplacement).Arme];
            if (!vue.Modele.gameObject.activeSelf)
                vue.Placer(main.Monde.position, main.Monde.rotation); // tout juste achetée : elle n'a pas encore d'étui
            m_Tenue.Prendre(emplacement, vue, main, Origine.transform);
            m_Manipulation.Preparer();
            m_DerniereArme = emplacement;
            m_TirVoulu = 0f;
            m_Sursis = 0f;
            Vibrations.Vibrer(main.Gauche, 0.5f, 0.06f);
        }

        /// <summary>Une arme et un couteau suivent le choix du joueur. Tout le reste se tient poignée serrée.</summary>
        bool DoitLacher(MainVr main, double heure, float dt)
        {
            switch (main.Tient)
            {
                case PriseVr.Poignee or PriseVr.Couteau when !Monde.Options.serrerEnMaintenant:
                    return main.DebutSerre;
                case PriseVr.Poignee when m_Sursis > 0f:
                    m_Sursis = main.Serree ? 0f : m_Sursis - dt;
                    return m_Sursis <= 0f && !main.Serree;
                case PriseVr.Allie:
                    return !main.Serree || Monde.Client.Joueurs[m_Allie].Situation != SituationJoueur.ATerre || !PresDe(main, m_Allie, heure);
                default:
                    return !main.Serree;
            }
        }

        void Lacher(MainVr main)
        {
            switch (main.Tient)
            {
                case PriseVr.Poignee or PriseVr.Avant:
                    if (m_Tenue.Lacher(main))
                        break;
                    if (Lancee(main, out var elan) && Monde.Client.Jeter(m_Tenue.Emplacement, m_Tenue.Racine.position, elan))
                        Vibrations.Vibrer(main.Gauche, 0.5f, 0.05f);
                    m_Tenue.Ranger();
                    break;
                case PriseVr.Culasse or PriseVr.Munitions:
                    m_Manipulation.Lacher(main, m_Locomotion.Vitesse);
                    break;
                case PriseVr.Grenade or PriseVr.Equipement:
                    Lancer(main);
                    break;
                case PriseVr.Allie:
                    m_Allie = -1;
                    main.Tient = PriseVr.Rien;
                    break;
                default:
                    main.Tient = PriseVr.Rien;
                    break;
            }
        }

        /// <summary>
        /// Lâchée dans un geste vif vers l'extérieur, l'arme est jetée. Sinon, elle retourne à son étui : une main qui revient
        /// vers le corps ne jette jamais rien.
        /// </summary>
        bool Lancee(MainVr main, out Vector3 elan)
        {
            var geste = Origine.transform.rotation * main.Vitesse;
            elan = geste + m_Locomotion.Vitesse;
            var dehors = main.Monde.position - Tete.position;
            dehors.y = 0f;
            return geste.magnitude > m_Mesures.vitesseJet && Vector3.Dot(geste, dehors.normalized) > m_Mesures.vitesseJet * 0.6f;
        }

        void Utiliser(MainVr main, in Interaction interaction, double heure)
        {
            Vibrations.Vibrer(main.Gauche, 0.4f, 0.05f);
            if (interaction.Type == TypeInteraction.Reanimer)
            {
                if (m_Allie >= 0)
                    return; // l'autre main s'en occupe déjà
                m_Allie = interaction.Numero;
                main.Tient = PriseVr.Allie;
                return;
            }
            m_MainAchat = main;
            m_MainMaintien = main;
            m_DejaPortee = interaction.Est(ActionObjet.AcheterMunitions) || interaction.Est(ActionObjet.Ameliorer);
            // Les deux étuis pleins, l'achat remplace l'arme tenue, sinon la dernière utilisée.
            Actions.Utiliser(interaction, true, true, DerniereArme, heure);
        }

        /// <summary>L'arme achetée ou ramassée arrive dans la main qui l'a prise.</summary>
        protected override void Prendre(int emplacement)
        {
            var main = m_MainAchat ?? MainArme;
            m_MainAchat = null;
            Vibrations.Vibrer(main.Gauche, 0.7f, 0.12f);
            if (m_DejaPortee || !Monde.Client.Utilisable(emplacement))
                return;
            if (!main.Libre)
                Lacher(main);
            PrendreArme(emplacement, main);
            m_Sursis = k_Sursis;
        }
    }
}
