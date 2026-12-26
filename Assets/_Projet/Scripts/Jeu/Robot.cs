using UnityEngine;
using UnityEngine.AI;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Joue à la place de quelqu'un, pour les essais automatiques : vise, tire, recharge, lance des grenades, se sert des
    /// machines de la map, jette et ramasse des armes, partage ses points, réanime, recule.
    /// Il remplace seulement le clavier : ce qu'il réussit passe par le même chemin que les actions d'un vrai joueur.
    /// </summary>
    public sealed class Robot
    {
        const float k_DegresParSeconde = 420f;
        const float k_DistanceTir = 40f;
        const float k_DistanceTete = 9f;
        const float k_DistanceCouteau = 1.35f;
        const float k_DistancePeur = 3.5f;
        const float k_DureeBut = 6f;

        /// <summary>Un robot jette une de ses armes de temps en temps, en secondes : les autres la ramassent.</summary>
        static readonly Vector2 k_EntreDeuxJets = new(12f, 35f);
        static readonly Vector2 k_EntreDeuxLancers = new(4f, 9f);
        static readonly Vector2 k_EntreDeuxReperes = new(8f, 25f);
        static readonly Vector2 k_EntreDeuxDons = new(15f, 40f);

        /// <summary>Distances d'un lancer utile et sans danger, et rayon d'un groupe qui en vaut la peine.</summary>
        static readonly Vector2 k_DistancesLancer = new(6.5f, 18f);
        const float k_RayonGroupe = 3.5f;
        const float k_DureeDon = 1.5f;
        const int k_PointsGardes = 2000;

        readonly MondePartie m_Monde;
        readonly JoueurPlat m_Joueur;
        readonly bool m_Combat;
        readonly NavMeshPath m_Chemin = new();
        readonly NavMeshQueryFilter m_Filtre = new() { agentTypeID = 0, areaMask = 1 };
        readonly Vector3[] m_Coins = new Vector3[64];
        Vector3 m_But;
        Vector3 m_Etape;
        float m_FinBut;
        float m_ProchainJet;
        float m_ProchainLancer;
        float m_ProchainRepere;
        float m_ProchainDon;
        float m_FinDon;
        bool m_Appuye;

        /// <param name="combat">Faux : il se promène sans se battre, pour garder un maximum d'ennemis en vie.</param>
        public Robot(MondePartie monde, JoueurPlat joueur, bool combat)
        {
            m_Monde = monde;
            m_Joueur = joueur;
            m_Combat = combat;
            m_ProchainJet = Dans(k_EntreDeuxJets);
            m_ProchainRepere = Dans(k_EntreDeuxReperes);
        }

        static float Dans(Vector2 secondes) => Time.time + Random.Range(secondes.x, secondes.y);

        public EntreesJoueur Decider()
        {
            var entrees = EntreesJoueur.Aucune;
            var moi = m_Monde.Client.Moi;
            if (!moi.EnVie)
                return entrees;

            var dt = Time.deltaTime;
            var cible = PlusProche(out var distance, out var point);
            var debout = moi.Situation == SituationJoueur.Debout;
            if (Time.time > m_ProchainRepere)
            {
                m_ProchainRepere = Dans(k_EntreDeuxReperes);
                entrees.Marquer = true;
            }
            var regard = point;
            if (debout && Blesse(out var allie) && (cible < 0 || distance > k_DistancePeur))
            {
                Marcher(ref entrees, allie);
                entrees.Utiliser = m_Joueur.Interaction.Type == TypeInteraction.Reanimer;
                if (entrees.Utiliser)
                    return entrees;
            }
            else if (debout && cible >= 0 && distance < k_DistancePeur)
                Fuir(ref entrees, point);
            else if (debout)
                Explorer(ref entrees, moi, cible >= 0);

            if (cible < 0 || !m_Combat)
            {
                var pres = (m_But - m_Joueur.Pieds).sqrMagnitude < 6f;
                Regarder(ref entrees, m_Joueur.Yeux + ((pres ? m_But : m_Etape) - m_Joueur.Pieds), dt);
                entrees.Recharger = m_Combat && m_Joueur.Emplacement >= 0 && !Chargee();
                return entrees;
            }

            var ecart = Regarder(ref entrees, regard, dt);
            if (debout && ecart < 15f)
                Lancer(ref entrees, moi, distance, point);
            entrees.Viser = distance > 6f;
            entrees.Couteau = distance < k_DistanceCouteau && ecart < 20f;
            // La détente d'une arme à répétition doit être relâchée entre deux tirs.
            m_Appuye = !m_Appuye && ecart < Mathf.Rad2Deg * Mathf.Atan2(0.12f, distance);
            entrees.Tirer = entrees.DebutTir = m_Appuye;
            return entrees;
        }

        /// <summary>Une grenade dans un groupe, sinon ce qu'il porte d'autre.</summary>
        void Lancer(ref EntreesJoueur entrees, FicheJoueur moi, float distance, Vector3 cible)
        {
            if (Time.time < m_ProchainLancer || distance < k_DistancesLancer.x || distance > k_DistancesLancer.y)
                return;
            entrees.Grenade = moi.Grenades > 0 && Groupe(cible) > 1;
            entrees.Equipement = !entrees.Grenade && moi.NombreEquipement > 0;
            if (entrees.Grenade || entrees.Equipement)
                m_ProchainLancer = Dans(k_EntreDeuxLancers);
        }

        int Groupe(Vector3 centre)
        {
            var nombre = 0;
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (m_Monde.Ennemis.Position(id, out var pieds) && (pieds - centre).sqrMagnitude < k_RayonGroupe * k_RayonGroupe)
                    nombre++;
            }
            return nombre;
        }

        /// <summary>Ennemi visible le plus proche, ou -1.</summary>
        int PlusProche(out float distance, out Vector3 point)
        {
            var meilleur = -1;
            distance = k_DistanceTir;
            point = default;
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (!m_Monde.Ennemis.Position(id, out var pieds))
                    continue;
                var d = Vector3.Distance(pieds, m_Joueur.Pieds);
                if (d >= distance || !m_Monde.Ennemis.Centre(id, d < k_DistanceTete ? ZoneCorps.Tete : ZoneCorps.Torse, out var centre)
                    || !m_Monde.Map.LigneDeVue(m_Joueur.Yeux, centre))
                    continue;
                distance = d;
                meilleur = id;
                point = centre;
            }
            return meilleur;
        }

        bool Blesse(out Vector3 position)
        {
            var client = m_Monde.Client;
            position = default;
            foreach (var fiche in client.Joueurs)
            {
                if (fiche.Numero == client.Numero || !fiche.EnVie || fiche.Situation != SituationJoueur.ATerre
                    || fiche.Reanimateur >= 0 && fiche.Reanimateur != client.Numero
                    || !client.Pose(fiche.Numero, Time.timeAsDouble, out var pose))
                    continue;
                position = pose.Pieds;
                return true;
            }
            return false;
        }

        /// <summary>Va vers ce qu'il peut s'offrir, sinon se promène.</summary>
        void Explorer(ref EntreesJoueur entrees, FicheJoueur moi, bool ennemi)
        {
            var interaction = m_Joueur.Interaction;
            if (interaction.Type == TypeInteraction.Objet && interaction.Offre.Possible && Utile(interaction.Offre, moi) && !ennemi
                || interaction.Type == TypeInteraction.ArmeAuSol && !interaction.Echange)
            {
                entrees.Utiliser = true;
                entrees.DebutUtiliser = Random.value < 0.05f; // pas à chaque image : la réponse met du temps
                if (interaction.Offre.Maintien > 0f)
                    return; // il reste devant jusqu'au bout
            }
            else if (interaction.Type == TypeInteraction.Donner && moi.Points > k_PointsGardes && !ennemi
                && (Time.time < m_FinDon || Time.time > m_ProchainDon))
            {
                if (Time.time > m_FinDon)
                {
                    m_FinDon = Time.time + k_DureeDon;
                    m_ProchainDon = Dans(k_EntreDeuxDons);
                }
                entrees.Utiliser = true;
                return;
            }
            if (Time.time > m_ProchainJet && !ennemi)
            {
                m_ProchainJet = Dans(k_EntreDeuxJets);
                entrees.Jeter = moi.EmplacementLibre() < 0;
            }

            if (Time.time > m_FinBut || (m_But - m_Joueur.Pieds).sqrMagnitude < 1f)
                ChoisirBut(moi);
            Marcher(ref entrees, m_But);
        }

        void ChoisirBut(FicheJoueur moi)
        {
            m_FinBut = Time.time + k_DureeBut;
            var map = m_Monde.Map.Definition;
            var auSol = m_Monde.Client.AuSol;
            if (auSol.Count > 0 && moi.EmplacementLibre() >= 0)
            {
                m_But = auSol[Random.Range(0, auSol.Count)].Position;
                return;
            }
            m_But = map.departs[Random.Range(0, map.departs.Length)].Monde;
            for (var essai = 0; essai < 12 && map.objets.Length > 0; essai++)
            {
                var objet = Random.Range(0, map.objets.Length);
                var offre = m_Monde.Offres.Lire(objet, moi, m_Joueur.Emplacement, m_Monde.Client.Round.Numero);
                if (!offre.Possible || !Utile(offre, moi) || !Accessible(m_Monde.Map.PositionObjet(objet)))
                    continue;
                m_But = m_Monde.Map.PositionObjet(objet);
                return;
            }
        }

        /// <summary>Aucune porte fermée sur le chemin. Un invité n'a pas de NavMesh : il essaie quand même.</summary>
        bool Accessible(Vector3 but) =>
            !NavMesh.SamplePosition(m_Joueur.Pieds, out var ici, 2f, m_Filtre) || !NavMesh.SamplePosition(but, out var labas, 3f, m_Filtre)
            || NavMesh.CalculatePath(ici.position, labas.position, m_Filtre, m_Chemin) && m_Chemin.status == NavMeshPathStatus.PathComplete;

        /// <summary>Il achète tout ce qui est permis, sauf des munitions dont il n'a pas besoin.</summary>
        static bool Utile(in Offre offre, FicheJoueur moi) =>
            offre.Action != ActionObjet.AcheterMunitions || moi.Armes[moi.EmplacementDe(offre.Valeur)].Reserve < 10;

        bool Chargee()
        {
            var arme = m_Monde.Client.Arme(m_Joueur.Emplacement);
            return arme.Chargees * 2 > m_Monde.Client.DonneesArme(m_Joueur.Emplacement).capacite;
        }

        void Fuir(ref EntreesJoueur entrees, Vector3 danger)
        {
            var loin = m_Joueur.Pieds - danger;
            loin.y = 0f;
            Marcher(ref entrees, m_Joueur.Pieds + Quaternion.Euler(0f, 35f, 0f) * loin.normalized * 4f);
        }

        /// <summary>Avance vers un point en suivant le NavMesh, sans changer la direction du regard.</summary>
        void Marcher(ref EntreesJoueur entrees, Vector3 but)
        {
            var pieds = m_Joueur.Pieds;
            var vers = but;
            if (NavMesh.SamplePosition(pieds, out var ici, 2f, m_Filtre) && NavMesh.SamplePosition(but, out var labas, 3f, m_Filtre)
                && NavMesh.CalculatePath(ici.position, labas.position, m_Filtre, m_Chemin))
            {
                var nombre = m_Chemin.GetCornersNonAlloc(m_Coins);
                vers = nombre > 1 ? m_Coins[1] : labas.position;
                if (nombre > 2 && (vers - pieds).sqrMagnitude < 0.16f)
                    vers = m_Coins[2];
            }
            m_Etape = vers;
            var direction = Quaternion.Euler(0f, -m_Joueur.Lacet, 0f) * (vers - pieds);
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.04f)
                return;
            direction.Normalize();
            entrees.Deplacement = new Vector2(direction.x, direction.z);
            entrees.Courir = direction.z > 0.8f && (but - pieds).sqrMagnitude > 16f;
        }

        /// <summary>Tourne vers un point, à une vitesse humaine. Renvoie l'écart qui reste, en degrés.</summary>
        float Regarder(ref EntreesJoueur entrees, Vector3 point, float dt)
        {
            var direction = point - m_Joueur.Yeux;
            if (direction.sqrMagnitude < 0.01f)
                return 180f;
            var angles = Quaternion.LookRotation(direction).eulerAngles;
            var lacet = Mathf.DeltaAngle(m_Joueur.Lacet, angles.y);
            var tangage = Mathf.DeltaAngle(0f, -angles.x) - m_Joueur.Tangage;
            var pas = k_DegresParSeconde * dt;
            entrees.Regard = new Vector2(Mathf.Clamp(lacet, -pas, pas), Mathf.Clamp(tangage, -pas, pas));
            return Vector3.Angle(m_Joueur.Direction, direction);
        }
    }
}
