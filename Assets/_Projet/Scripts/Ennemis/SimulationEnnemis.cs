using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using Random = System.Random;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Joueur debout ou leurre que les ennemis peuvent poursuivre.</summary>
    public struct Cible
    {
        public byte Joueur;
        public Vector3 Pieds;

        /// <summary>Leurre : les ennemis à cette distance le préfèrent à tous les joueurs. Zéro pour un joueur.</summary>
        public float Attirance;
    }

    /// <summary>Planches en travers d'un passage. Les ennemis s'arrêtent derrière pour les arracher.</summary>
    public sealed class ObstaclePlanches
    {
        const float k_DemiLargeur = 1.3f;
        const float k_Profondeur = 1f;
        const float k_Contact = 0.15f;
        const float k_Hauteur = 1.5f;

        readonly Vector3 m_Position;
        readonly Quaternion m_VersLocal;

        /// <summary>Il reste au moins une planche.</summary>
        public bool Fermee;

        /// <summary>Heure à partir de laquelle une autre planche peut céder.</summary>
        public double ProchaineCasse;

        /// <param name="lacet">Direction du côté des joueurs, en degrés.</param>
        public ObstaclePlanches(Vector3 position, float lacet)
        {
            m_Position = position;
            m_VersLocal = Quaternion.Inverse(Quaternion.Euler(0f, lacet, 0f));
        }

        /// <summary>Vrai si quelqu'un debout ici est arrêté : juste derrière les planches, du côté des ennemis.</summary>
        public bool Arrete(Vector3 pieds)
        {
            var local = m_VersLocal * (pieds - m_Position);
            return Fermee && local.z < -k_Contact && local.z > -k_Profondeur
                && Mathf.Abs(local.x) < k_DemiLargeur && Mathf.Abs(local.y) < k_Hauteur;
        }

        public Vector3 Position => m_Position;

        /// <summary>Vrai si ce point est du côté des ennemis, là où aucun joueur ne peut aller.</summary>
        /// <param name="devant">Point le plus proche du côté des joueurs.</param>
        public bool Derriere(Vector3 point, out Vector3 devant)
        {
            var local = m_VersLocal * (point - m_Position);
            devant = m_Position + Quaternion.Inverse(m_VersLocal) * Vector3.forward * 1.2f;
            return local.z < 0.4f && local.z > -6f && Mathf.Abs(local.x) < 3f && Mathf.Abs(local.y) < 2f;
        }
    }

    /// <summary>
    /// Tous les ennemis d'une partie, côté serveur : poursuite, attaque, vie. Aucun objet réseau par ennemi,
    /// leur état part dans des messages groupés.
    /// </summary>
    public sealed class SimulationEnnemis
    {
        /// <summary>Plus que les 64 vivants : une place reste vide un moment après une mort.</summary>
        public const int Places = 96;

        const double k_ReposPlace = 2d;
        const double k_DureeApparition = 1.2d;
        const double k_ChoixCible = 0.6d;
        const double k_PeriodeHistorique = 1d / 30d;
        const float k_DifferenceHauteur = 1.7f;

        /// <summary>Hauteurs d'un coup, au-dessus des pieds : par-dessus un muret, mais pas à travers un mur ou une porte.</summary>
        const float k_CoupBas = 1.2f;
        const float k_CoupHaut = 1.7f;

        /// <summary>Distance parcourue en deçà de laquelle un ennemi en poursuite est considéré comme bloqué.</summary>
        const float k_Progres = 0.6f;

        sealed class Ennemi
        {
            public bool Vivant;
            public byte Generation;
            public byte Type;
            public byte Variante;
            public DonneesEnnemi Donnees;
            public IMarcheur Marcheur;
            public float Vie;
            public float Vitesse;
            public bool Coureur;
            public AllureEnnemi Allure;
            public double DebutAllure;
            public bool CoupPorte;
            public Vector3 Position;
            public float Lacet;
            public int IndiceCible = -1;

            /// <summary>Barricade qu'il attaque, ou -1.</summary>
            public int Barricade = -1;
            public byte JoueurVise;
            public double ProchainChoix;
            public double ProchaineRoute;
            public Vector3 Repere;
            public double DebutRepere;
            public double LibreA;
            public readonly Historique<Vector3> Passe = new(36, Vector3.LerpUnclamped);
        }

        readonly Ennemi[] m_Places = new Ennemi[Places];
        readonly IMap m_Map;
        readonly CatalogueEnnemis m_Catalogue;
        readonly Random m_Hasard;
        readonly Dictionary<DonneesEnnemi, Stack<IMarcheur>> m_Marcheurs = new();
        double m_ProchainHistorique;

        /// <summary>Un ennemi touche un joueur : numéro du joueur, dégâts, direction du coup.</summary>
        public event Action<byte, float, Vector3> Frappe;

        /// <summary>Un ennemi donne un coup dans une barricade : numéro dans <see cref="Barricades"/>.</summary>
        public event Action<int> PlancheFrappee;

        public List<ObstaclePlanches> Barricades { get; } = new();

        public int Vivants { get; private set; }

        public SimulationEnnemis(IMap map, CatalogueEnnemis catalogue, Random hasard)
        {
            m_Map = map;
            m_Catalogue = catalogue;
            m_Hasard = hasard;
            for (var i = 0; i < Places; i++)
                m_Places[i] = new Ennemi();
        }

        /// <summary>Fait apparaître un ennemi. Renvoie sa place, ou -1 si c'est impossible ici.</summary>
        /// <param name="sol">Point donné par <see cref="IMap.AuSol"/>.</param>
        public int Ajouter(byte type, Vector3 sol, float vie, bool coureur, double heure)
        {
            var donnees = m_Catalogue[type];
            var id = PlaceLibre(heure);
            if (donnees == null || id < 0)
                return -1;

            var marcheur = PrendreMarcheur(donnees);
            if (!marcheur.Placer(sol))
            {
                m_Marcheurs[donnees].Push(marcheur);
                return -1;
            }

            var ennemi = m_Places[id];
            ennemi.Vivant = true;
            ennemi.Generation = (byte)(ennemi.Generation + 1 & 15);
            ennemi.Type = type;
            ennemi.Variante = (byte)m_Hasard.Next(32);
            ennemi.Donnees = donnees;
            ennemi.Marcheur = marcheur;
            ennemi.Vie = vie * donnees.vie;
            ennemi.Coureur = coureur;
            var vitesses = coureur ? donnees.vitesseCourse : donnees.vitesseMarche;
            ennemi.Vitesse = Mathf.Lerp(vitesses.x, vitesses.y, (float)m_Hasard.NextDouble());
            ennemi.Position = sol;
            ennemi.Lacet = (float)m_Hasard.NextDouble() * 360f;
            ennemi.IndiceCible = ennemi.Barricade = -1;
            ennemi.ProchainChoix = heure;
            ennemi.Passe.Effacer();
            ennemi.Passe.Ajouter(heure, sol);
            Changer(ennemi, AllureEnnemi.Apparition, heure);
            Reperer(ennemi, heure);
            Vivants++;
            return id;
        }

        public void Avancer(double heure, float dt, List<Cible> cibles)
        {
            var noter = heure >= m_ProchainHistorique;
            if (noter)
                m_ProchainHistorique = heure + k_PeriodeHistorique;

            for (var id = 0; id < Places; id++)
            {
                var ennemi = m_Places[id];
                if (!ennemi.Vivant)
                    continue;

                Penser(id, ennemi, heure, dt, cibles);
                ennemi.Position = ennemi.Marcheur.Position;
                if (noter)
                    ennemi.Passe.Ajouter(heure, ennemi.Position);
            }
        }

        /// <summary>Enlève de la vie. Renvoie vrai si l'ennemi meurt de ce coup.</summary>
        public bool Blesser(int id, float degats, double heure)
        {
            var ennemi = m_Places[id];
            if (!ennemi.Vivant || degats <= 0f)
                return false;

            ennemi.Vie -= degats;
            if (ennemi.Vie > 0f)
                return false;

            Enlever(ennemi, heure);
            return true;
        }

        /// <summary>Retire un ennemi sans le tuer, pour le faire réapparaître ailleurs. Renvoie la vie qui lui restait.</summary>
        public float Retirer(int id, double heure)
        {
            var ennemi = m_Places[id];
            var vie = ennemi.Vivant ? ennemi.Vie / ennemi.Donnees.vie : 0f;
            if (ennemi.Vivant)
                Enlever(ennemi, heure);
            return vie;
        }

        public bool EstVivant(int id, byte generation) =>
            id >= 0 && id < Places && m_Places[id].Vivant && m_Places[id].Generation == generation;

        public bool EstVivant(int id) => m_Places[id].Vivant;

        public Vector3 Position(int id) => m_Places[id].Position;

        public DonneesEnnemi Donnees(int id) => m_Places[id].Donnees;

        public bool EstCoureur(int id) => m_Places[id].Coureur;

        /// <summary>Où se trouvait l'ennemi à cette heure : ce qu'un joueur voyait en tirant.</summary>
        public Vector3 PositionA(int id, double heure) =>
            m_Places[id].Passe.Lire(heure, out var position) ? position : m_Places[id].Position;

        /// <summary>Secondes depuis lesquelles un ennemi en poursuite n'avance plus.</summary>
        public double DureeBlocage(int id, double heure) =>
            m_Places[id].Allure is AllureEnnemi.Marche or AllureEnnemi.Course ? heure - m_Places[id].DebutRepere : 0d;

        public EtatEnnemi Etat(int id)
        {
            var ennemi = m_Places[id];
            return new EtatEnnemi
            {
                Id = (byte)id,
                Generation = ennemi.Generation,
                Type = ennemi.Type,
                Variante = ennemi.Variante,
                Allure = ennemi.Allure,
                Position = ennemi.Position,
                Lacet = ennemi.Lacet
            };
        }

        /// <summary>Fige tout le monde : la partie est finie.</summary>
        public void Figer(double heure)
        {
            foreach (var ennemi in m_Places)
            {
                if (!ennemi.Vivant)
                    continue;
                ennemi.Marcheur.Arreter();
                Changer(ennemi, AllureEnnemi.Immobile, heure);
            }
        }

        void Penser(int id, Ennemi ennemi, double heure, float dt, List<Cible> cibles)
        {
            if (ennemi.Allure == AllureEnnemi.Apparition)
            {
                if (heure - ennemi.DebutAllure < k_DureeApparition)
                    return;
                Changer(ennemi, AllureEnnemi.Immobile, heure);
                Reperer(ennemi, heure);
            }

            if (heure >= ennemi.ProchainChoix)
            {
                ennemi.ProchainChoix = heure + k_ChoixCible + m_Hasard.NextDouble() * 0.2d;
                ennemi.IndiceCible = PlusProche(ennemi.Position, cibles);
                if (ennemi.IndiceCible >= 0)
                    ennemi.JoueurVise = cibles[ennemi.IndiceCible].Joueur;
            }

            var cible = Retrouver(ennemi, cibles);
            if (ennemi.Allure == AllureEnnemi.Attaque)
            {
                Attaquer(ennemi, cible, heure, dt, cibles);
                return;
            }

            if (cible < 0)
            {
                if (ennemi.Allure != AllureEnnemi.Immobile)
                {
                    ennemi.Marcheur.Arreter();
                    Changer(ennemi, AllureEnnemi.Immobile, heure);
                }
                return;
            }

            var versCible = cibles[cible].Pieds - ennemi.Position;
            if (APortee(ennemi, versCible) && SansMur(m_Map, ennemi.Position, cibles[cible].Pieds))
            {
                Frapper(ennemi, -1, heure);
                return;
            }
            var barricade = BarricadeDevant(ennemi.Position);
            if (barricade >= 0)
            {
                Frapper(ennemi, barricade, heure);
                return;
            }

            if (ennemi.Allure == AllureEnnemi.Immobile)
            {
                Changer(ennemi, ennemi.Coureur ? AllureEnnemi.Course : AllureEnnemi.Marche, heure);
                ennemi.ProchaineRoute = heure;
                Reperer(ennemi, heure);
            }

            if (heure >= ennemi.ProchaineRoute)
            {
                // Loin du joueur, la route change peu : on recalcule moins souvent. Le décalage par place
                // évite que tous les ennemis demandent un chemin à la même image.
                var distance = versCible.magnitude;
                ennemi.ProchaineRoute = heure + Mathf.Clamp(distance * 0.05f, 0.15f, 1.5f) + id % 8 * 0.01d;
                ennemi.Marcheur.Aller(cibles[cible].Pieds, ennemi.Vitesse);
            }

            if ((ennemi.Position - ennemi.Repere).sqrMagnitude > k_Progres * k_Progres)
                Reperer(ennemi, heure);

            var vitesse = ennemi.Marcheur.Vitesse;
            vitesse.y = 0f;
            Tourner(ennemi, vitesse.sqrMagnitude > 0.04f ? vitesse : versCible, dt);
        }

        int BarricadeDevant(Vector3 position)
        {
            for (var i = 0; i < Barricades.Count; i++)
            {
                if (Barricades[i].Arrete(position))
                    return i;
            }
            return -1;
        }

        static void Frapper(Ennemi ennemi, int barricade, double heure)
        {
            ennemi.Marcheur.Arreter();
            ennemi.CoupPorte = false;
            ennemi.Barricade = barricade;
            Changer(ennemi, AllureEnnemi.Attaque, heure);
        }

        void Attaquer(Ennemi ennemi, int cible, double heure, float dt, List<Cible> cibles)
        {
            var temps = heure - ennemi.DebutAllure;
            if (ennemi.Barricade >= 0)
            {
                Tourner(ennemi, Barricades[ennemi.Barricade].Position - ennemi.Position, dt);
                if (!ennemi.CoupPorte && temps >= ennemi.Donnees.momentImpact)
                {
                    ennemi.CoupPorte = true;
                    PlancheFrappee?.Invoke(ennemi.Barricade);
                }
            }
            else if (cible >= 0)
            {
                var versCible = cibles[cible].Pieds - ennemi.Position;
                Tourner(ennemi, versCible, dt);
                if (!ennemi.CoupPorte && temps >= ennemi.Donnees.momentImpact)
                {
                    ennemi.CoupPorte = true;
                    // Un peu plus de portée qu'au départ du coup : reculer d'un pas ne suffit pas, s'écarter suffit.
                    if (APortee(ennemi, versCible, 0.35f) && SansMur(m_Map, ennemi.Position, cibles[cible].Pieds))
                        Frappe?.Invoke(cibles[cible].Joueur, ennemi.Donnees.degats, versCible.normalized);
                }
            }

            if (temps < ennemi.Donnees.dureeAttaque)
                return;
            Changer(ennemi, AllureEnnemi.Immobile, heure);
            Reperer(ennemi, heure);
        }

        static bool APortee(Ennemi ennemi, Vector3 versCible, float marge = 0f)
        {
            var hauteur = Mathf.Abs(versCible.y);
            versCible.y = 0f;
            var portee = ennemi.Donnees.rayon + 0.3f + ennemi.Donnees.porteeAttaque + marge;
            return hauteur < k_DifferenceHauteur && versCible.sqrMagnitude <= portee * portee;
        }

        /// <summary>Vrai si le décor laisse passer un coup entre deux corps debout à ces endroits.</summary>
        public static bool SansMur(IMap map, Vector3 pieds, Vector3 cible) =>
            map.LigneDeVue(pieds + Vector3.up * k_CoupBas, cible + Vector3.up * k_CoupBas)
            || map.LigneDeVue(pieds + Vector3.up * k_CoupHaut, cible + Vector3.up * k_CoupHaut);

        static void Tourner(Ennemi ennemi, Vector3 direction, float dt)
        {
            if (direction.x * direction.x + direction.z * direction.z < 1e-4f)
                return;
            var voulu = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            ennemi.Lacet = Mathf.MoveTowardsAngle(ennemi.Lacet, voulu, 420f * dt);
        }

        static int PlusProche(Vector3 position, List<Cible> cibles)
        {
            var meilleure = -1;
            var distance = float.PositiveInfinity;
            for (var i = 0; i < cibles.Count; i++)
            {
                var d = (cibles[i].Pieds - position).sqrMagnitude;
                if (cibles[i].Attirance > 0f)
                    d = d <= cibles[i].Attirance * cibles[i].Attirance ? d * 1e-3f : float.PositiveInfinity;
                if (d >= distance)
                    continue;
                distance = d;
                meilleure = i;
            }
            return meilleure;
        }

        /// <summary>La liste des cibles change quand un joueur tombe : on retrouve le joueur visé par son numéro.</summary>
        static int Retrouver(Ennemi ennemi, List<Cible> cibles)
        {
            var i = ennemi.IndiceCible;
            if (i < 0)
                return -1;
            if (i < cibles.Count && cibles[i].Joueur == ennemi.JoueurVise)
                return i;

            for (i = 0; i < cibles.Count; i++)
            {
                if (cibles[i].Joueur == ennemi.JoueurVise)
                    return ennemi.IndiceCible = i;
            }
            ennemi.ProchainChoix = 0d; // la cible n'est plus debout : en choisir une autre tout de suite
            return ennemi.IndiceCible = -1;
        }

        static void Changer(Ennemi ennemi, AllureEnnemi allure, double heure)
        {
            ennemi.Allure = allure;
            ennemi.DebutAllure = heure;
        }

        static void Reperer(Ennemi ennemi, double heure)
        {
            ennemi.Repere = ennemi.Position;
            ennemi.DebutRepere = heure;
        }

        int PlaceLibre(double heure)
        {
            for (var i = 0; i < Places; i++)
            {
                if (!m_Places[i].Vivant && heure >= m_Places[i].LibreA)
                    return i;
            }
            return -1;
        }

        IMarcheur PrendreMarcheur(DonneesEnnemi donnees)
        {
            if (!m_Marcheurs.TryGetValue(donnees, out var pile))
                m_Marcheurs[donnees] = pile = new Stack<IMarcheur>();
            return pile.Count > 0 ? pile.Pop() : m_Map.CreerMarcheur(donnees.rayon, donnees.hauteur);
        }

        void Enlever(Ennemi ennemi, double heure)
        {
            ennemi.Vivant = false;
            ennemi.LibreA = heure + k_ReposPlace;
            ennemi.Marcheur.Retirer();
            m_Marcheurs[ennemi.Donnees].Push(ennemi.Marcheur);
            ennemi.Marcheur = null;
            Vivants--;
        }
    }
}
