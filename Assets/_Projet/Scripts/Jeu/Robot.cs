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
    /// Joue à la place de quelqu'un, pour les essais automatiques : vise, tire, recharge, achète, ouvre, jette, ramasse,
    /// réanime, recule.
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
        bool m_Appuye;

        /// <param name="combat">Faux : il se promène sans se battre, pour garder un maximum d'ennemis en vie.</param>
        public Robot(MondePartie monde, JoueurPlat joueur, bool combat)
        {
            m_Monde = monde;
            m_Joueur = joueur;
            m_Combat = combat;
            m_ProchainJet = Time.time + Random.Range(k_EntreDeuxJets.x, k_EntreDeuxJets.y);
        }

        public EntreesJoueur Decider()
        {
            var entrees = EntreesJoueur.Aucune;
            var moi = m_Monde.Client.Moi;
            if (!moi.EnVie)
                return entrees;

            var dt = Time.deltaTime;
            var cible = PlusProche(out var distance, out var point);
            var debout = moi.Situation == SituationJoueur.Debout;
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
            entrees.Viser = distance > 6f;
            entrees.Couteau = distance < k_DistanceCouteau && ecart < 20f;
            // La détente d'une arme à répétition doit être relâchée entre deux tirs.
            m_Appuye = !m_Appuye && ecart < Mathf.Rad2Deg * Mathf.Atan2(0.12f, distance);
            entrees.Tirer = entrees.DebutTir = m_Appuye;
            return entrees;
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
            if (interaction.Type is TypeInteraction.Porte or TypeInteraction.ArmeMurale && interaction.Prix <= moi.Points
                && Utile(interaction.Numero, moi) && !ennemi
                || interaction.Type == TypeInteraction.ArmeAuSol && !interaction.Echange)
                entrees.Utiliser = entrees.DebutUtiliser = Random.value < 0.05f; // pas à chaque image : la réponse met du temps
            if (Time.time > m_ProchainJet && !ennemi)
            {
                m_ProchainJet = Time.time + Random.Range(k_EntreDeuxJets.x, k_EntreDeuxJets.y);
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
            var objet = Random.Range(0, map.objets.Length);
            if (map.objets.Length > 0 && Prix(objet) <= moi.Points && Utile(objet, moi))
                m_But = m_Monde.Map.PositionObjet(objet);
            else
                m_But = map.departs[Random.Range(0, map.departs.Length)].Monde;
        }

        int Prix(int objet)
        {
            var definition = m_Monde.Map.Definition.objets[objet];
            return definition.prix > 0 || definition.type == ObjetMap.Porte
                ? definition.prix
                : m_Monde.Contenu.armes[m_Monde.Contenu.armes.Numero(definition.arme)].prix;
        }

        bool Utile(int objet, FicheJoueur moi)
        {
            var definition = m_Monde.Map.Definition.objets[objet];
            if (definition.type == ObjetMap.Porte)
                return !m_Monde.Client.EstUtilise(objet);
            var emplacement = moi.EmplacementDe(m_Monde.Contenu.armes.Numero(definition.arme));
            return emplacement < 0 || moi.Armes[emplacement].Reserve < 10;
        }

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
