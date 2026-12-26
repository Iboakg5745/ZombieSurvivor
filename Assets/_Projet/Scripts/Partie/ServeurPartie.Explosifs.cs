using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Partie
{
    // Grenades, leurres, mines, obus.
    public sealed partial class ServeurPartie
    {
        const int k_ProjectilesMaximum = 64;
        const int k_MinesParJoueur = 4;
        const float k_LancerMaximal = 18f;
        const double k_EntreDeuxLancers = 0.35d;

        /// <summary>Part des dégâts qui reste au bord d'une explosion.</summary>
        const float k_DegatsAuBord = 0.35f;
        const float k_DegatsSurSoi = 110f;

        /// <summary>Hauteur libre au-dessus d'un point pour qu'un obus puisse y tomber.</summary>
        const float k_CielLibre = 25f;

        sealed class ProjectileServeur
        {
            public Projectile Donnees;
            public Trajectoire Vol;
        }

        readonly List<ProjectileServeur> m_Projectiles = new();
        ushort m_DernierProjectile;
        int m_ObusRestants;
        double m_ProchainObus;

        void RecevoirLancer(JoueurServeur joueur, TamponLecture message)
        {
            var genre = (GenreProjectile)message.Octet();
            var depart = message.Exact();
            var elan = message.Exact();
            var fiche = joueur.Fiche;
            if (fiche.Situation != SituationJoueur.Debout || m_Heure < joueur.DernierLancer + k_EntreDeuxLancers)
                return;

            double duree;
            switch (genre)
            {
                case GenreProjectile.Grenade when fiche.Grenades > 0:
                    fiche.Grenades--;
                    duree = m_Reglages.meche;
                    break;
                case GenreProjectile.Leurre when fiche.Equipement == GenreEquipement.Leurre:
                    duree = m_Reglages.dureeLeurre;
                    break;
                case GenreProjectile.Mine when fiche.Equipement == GenreEquipement.Mine:
                    duree = m_Reglages.dureeMine.y;
                    LimiterLesMines(fiche.Numero);
                    break;
                default:
                    return;
            }
            if (genre != GenreProjectile.Grenade && --fiche.NombreEquipement == 0)
                fiche.Equipement = GenreEquipement.Aucun;

            joueur.DernierLancer = m_Heure;
            Changer(joueur, true);
            Lancer(new Projectile
            {
                Genre = genre,
                Joueur = fiche.Numero,
                Depart = MainPlausible(joueur, depart),
                Elan = Vector3.ClampMagnitude(elan, k_LancerMaximal),
                Fin = m_Heure + duree
            });
        }

        void Lancer(Projectile projectile)
        {
            if (m_Projectiles.Count >= k_ProjectilesMaximum)
                RetirerProjectile(0);
            projectile.Numero = ++m_DernierProjectile;
            projectile.Debut = m_Heure;
            m_Projectiles.Add(new ProjectileServeur { Donnees = projectile, Vol = new Trajectoire(projectile) });
            Message(VersClient.Projectile);
            projectile.Ecrire(m_Message);
            Diffuser(true);
        }

        void LimiterLesMines(byte joueur)
        {
            var posees = m_Projectiles.FindAll(p => p.Donnees.Genre == GenreProjectile.Mine && p.Donnees.Joueur == joueur);
            if (posees.Count >= k_MinesParJoueur)
                RetirerProjectile(m_Projectiles.IndexOf(posees[0]));
        }

        void RetirerProjectile(int indice)
        {
            Message(VersClient.ProjectileRetire).Court(m_Projectiles[indice].Donnees.Numero);
            m_Projectiles.RemoveAt(indice);
            Diffuser(true);
        }

        void AvancerProjectiles()
        {
            for (var i = m_Projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = m_Projectiles[i];
                var donnees = projectile.Donnees;
                if (!donnees.EstObus)
                    projectile.Vol.Avancer(m_Map, m_Heure);
                var fini = m_Heure >= donnees.Fin;
                if (donnees.Genre == GenreProjectile.Mine)
                {
                    if (projectile.Vol.Posee && m_Heure > donnees.Debut + m_Reglages.dureeMine.x && EnnemiPres(projectile.Vol.Position, m_Reglages.declenchementMine))
                        Exploser(i);
                    else if (fini)
                        RetirerProjectile(i);
                }
                else if (fini && donnees.Genre == GenreProjectile.Leurre)
                    RetirerProjectile(i);
                else if (fini)
                    Exploser(i);
            }
            AvancerBombardement();
        }

        bool EnnemiPres(Vector3 point, float distance)
        {
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (m_Ennemis.EstVivant(id) && (m_Ennemis.Position(id) - point).sqrMagnitude < distance * distance)
                    return true;
            }
            return false;
        }

        void Exploser(int indice)
        {
            var donnees = m_Projectiles[indice].Donnees;
            var centre = m_Projectiles[indice].Vol.Position;
            m_Projectiles.RemoveAt(indice);
            Message(VersClient.Explosion).Court(donnees.Numero).Octet((byte)donnees.Genre).Exact(centre);
            Diffuser(true);

            centre += Vector3.up * 0.3f;
            var rayon = donnees.EstObus ? m_Reglages.rayonObus : m_Reglages.rayonGrenade;
            var auteur = donnees.Joueur < m_Joueurs.Count ? m_Joueurs[donnees.Joueur] : null;
            var degats = m_Reglages.DegatsExplosion(m_Round.Numero) * (donnees.EstObus ? 2f : 1f);
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (!m_Ennemis.EstVivant(id))
                    continue;
                var pieds = m_Ennemis.Position(id);
                var part = Souffle(centre, pieds, rayon);
                if (part <= 0f)
                    continue;
                var direction = (pieds + Vector3.up - centre).normalized;
                if (auteur != null)
                    Blesser(auteur, id, ZoneCorps.Torse, degats * part, Cause.Explosion, direction);
                else
                    Tuer(id, direction);
            }

            foreach (var joueur in m_Joueurs)
            {
                // Pas de tir allié : seuls un obus ennemi et ses propres explosifs blessent un joueur.
                var force = donnees.Genre == GenreProjectile.Obus ? m_Reglages.degatsObusJoueur
                    : donnees.Genre != GenreProjectile.ObusAllie && joueur == auteur ? k_DegatsSurSoi * m_Reglages.degatsSurSoi : 0f;
                if (force > 0f && joueur.Fiche.EnVie && !joueur.Fiche.A(Atout.Gilet))
                    BlesserJoueur(joueur, force * Souffle(centre, joueur.Pose.Pieds, rayon), (joueur.Pose.Pieds + Vector3.up - centre).normalized);
            }
        }

        /// <summary>Force d'une explosion sur un corps debout : 1 au centre, zéro hors de portée ou derrière un mur.</summary>
        float Souffle(Vector3 centre, Vector3 pieds, float rayon)
        {
            var distance = Vector3.Distance(centre, pieds + Vector3.up * Mathf.Clamp(centre.y - pieds.y, 0f, 1.7f));
            return distance > rayon || !CorpsDecouvert(centre, pieds) ? 0f : Mathf.Lerp(1f, k_DegatsAuBord, distance / rayon);
        }

        /// <summary>Milieu du plus gros groupe d'ennemis à ciel ouvert, loin de tous les joueurs.</summary>
        bool ViserGroupe(out Vector3 cible)
        {
            cible = default;
            var meilleur = 0;
            for (var id = 0; id < SimulationEnnemis.Places; id++)
            {
                if (!m_Ennemis.EstVivant(id))
                    continue;
                var position = m_Ennemis.Position(id);
                if (PlusProche(position, out var distance) != null && distance < m_Reglages.distanceMortier || !SousLeCiel(position))
                    continue;
                var groupe = 0;
                for (var autre = 0; autre < SimulationEnnemis.Places; autre++)
                    groupe += m_Ennemis.EstVivant(autre) && (m_Ennemis.Position(autre) - position).sqrMagnitude < 16f ? 1 : 0;
                if (groupe <= meilleur)
                    continue;
                meilleur = groupe;
                cible = position;
            }
            return meilleur > 0;
        }

        bool SousLeCiel(Vector3 sol) => m_Map.LigneDeVue(sol + Vector3.up * 0.5f, sol + Vector3.up * k_CielLibre);

        void TirerObus(JoueurServeur joueur, Vector3 cible)
        {
            for (var i = 0; i < m_Reglages.obusMortier; i++)
                LancerObus(GenreProjectile.ObusAllie, cible + Autour(0f, i == 0 ? 0f : 2.5f), joueur.Fiche.Numero, i * 0.35d);
        }

        void LancerObus(GenreProjectile genre, Vector3 cible, byte joueur, double retard)
        {
            if (m_Map.AuSol(cible, 3f, out var sol))
                Lancer(new Projectile { Genre = genre, Joueur = joueur, Depart = sol, Fin = m_Heure + m_Reglages.dureeChuteObus + retard });
        }

        Vector3 Autour(float minimum, float maximum)
        {
            var angle = (float)m_Hasard.NextDouble() * 2f * Mathf.PI;
            var distance = Mathf.Lerp(minimum, maximum, (float)m_Hasard.NextDouble());
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        }

        void Bombarder(int obus)
        {
            m_ObusRestants = Mathf.Min(m_ObusRestants + obus, 60);
            m_ProchainObus = m_Heure + 2d;
            Annoncer(GenreAnnonce.Bombardement);
        }

        void AvancerBombardement()
        {
            if (m_ObusRestants == 0 || m_Heure < m_ProchainObus)
                return;
            m_ObusRestants--;
            m_ProchainObus = m_Heure + 0.4d + m_Hasard.NextDouble();
            var vivants = m_Joueurs.FindAll(j => j.Fiche.EnVie);
            if (vivants.Count == 0)
                return;
            // Près d'un joueur, jamais sur lui : un obus se voit et s'évite.
            var cible = vivants[m_Hasard.Next(vivants.Count)].Pose.Pieds + Autour(3f, 12f);
            if (SousLeCiel(cible))
                LancerObus(GenreProjectile.Obus, cible, Personne, 0d);
        }
    }
}
