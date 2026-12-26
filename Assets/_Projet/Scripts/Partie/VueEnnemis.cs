using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Partie
{
    /// <summary>
    /// Ennemis visibles chez un joueur : place et anime les corps d'après les messages du serveur, les réutilise
    /// d'un ennemi à l'autre, et calcule ce que touchent ses balles et ses lames.
    /// </summary>
    public sealed class VueEnnemis
    {
        const float k_PorteeRale = 24f;
        const float k_RayonLarge = 1.3f;
        const float k_EcartVertical = 1.7f;

        sealed class Vue
        {
            public CorpsEnnemi Corps;
            public DonneesEnnemi Donnees;
            public byte Type;
            public byte Generation;
            public AllureEnnemi Allure;
            public float TempsAllure;
            public float Vitesse;
            public float ProchainRale;
        }

        readonly ClientPartie m_Client;
        readonly CatalogueEnnemis m_Catalogue;
        readonly Transform m_Racine;
        readonly LecteurSons m_Lecteur;
        readonly CatalogueSons m_Sons;
        readonly Vue[] m_Vues = new Vue[SimulationEnnemis.Places];
        readonly Stack<CorpsEnnemi>[] m_Libres;
        readonly List<(CorpsEnnemi Corps, byte Type)> m_Cadavres = new();

        /// <summary>Ennemis affichés en ce moment, sans les cadavres.</summary>
        public int Visibles { get; private set; }

        /// <param name="racine">Reçoit les corps. La détruire suffit à tout enlever.</param>
        public VueEnnemis(ClientPartie client, CatalogueEnnemis catalogue, Transform racine, LecteurSons lecteur, CatalogueSons sons)
        {
            m_Client = client;
            m_Catalogue = catalogue;
            m_Racine = racine;
            m_Lecteur = lecteur;
            m_Sons = sons;
            for (var i = 0; i < m_Vues.Length; i++)
                m_Vues[i] = new Vue();
            m_Libres = new Stack<CorpsEnnemi>[catalogue.ennemis.Length];
            for (var i = 0; i < m_Libres.Length; i++)
                m_Libres[i] = new Stack<CorpsEnnemi>();
            client.EnnemiMort += Mourir;
        }

        /// <summary>Crée des corps d'avance, pendant le chargement : aucun à-coup à la première vague.</summary>
        public void Preparer(byte type, int nombre)
        {
            for (var i = 0; i < nombre; i++)
                m_Libres[type].Push(Creer(type));
        }

        /// <summary>Place et anime tous les ennemis. Une fois par image.</summary>
        /// <param name="heure">Horloge locale, la même que pour <see cref="ClientPartie"/>.</param>
        public void Afficher(double heure, Vector3 camera, float dt)
        {
            var vue = m_Client.HeureEnnemis(heure);
            Visibles = 0;
            for (var id = 0; id < m_Vues.Length; id++)
            {
                var ennemi = m_Vues[id];
                if (!m_Client.Ennemis.Lire(id, vue, out var etat) || etat.Type >= m_Libres.Length)
                {
                    if (ennemi.Corps != null)
                        Ranger(ennemi);
                    continue;
                }
                if (ennemi.Corps != null && ennemi.Generation != etat.Generation)
                    Ranger(ennemi);
                if (ennemi.Corps == null)
                    Montrer(ennemi, etat);
                Animer(ennemi, etat, m_Client.Ennemis.Dernier(id).Allure, camera, dt);
                Visibles++;
            }

            for (var i = m_Cadavres.Count - 1; i >= 0; i--)
            {
                var (corps, type) = m_Cadavres[i];
                if (!corps.Libre)
                    continue;
                corps.gameObject.SetActive(false);
                m_Libres[type].Push(corps);
                m_Cadavres.RemoveAt(i);
            }
        }

        /// <summary>Ennemis traversés par une balle, du plus proche au plus loin, ajoutés à <paramref name="tir"/>.</summary>
        /// <param name="maximum">Nombre d'ennemis qu'une balle peut traverser.</param>
        public void Toucher(Vector3 origine, Vector3 direction, float portee, int maximum, TirJoueur tir)
        {
            maximum = Mathf.Min(maximum, TirJoueur.TouchesMaximum);
            for (var id = 0; id < m_Vues.Length; id++)
            {
                if (!Toucher(id, origine, direction, portee, 0f, out var touche))
                    continue;

                var place = tir.Nombre;
                while (place > 0 && tir.Touches[place - 1].Distance > touche.Distance)
                    place--;
                if (place >= maximum)
                    continue;
                tir.Nombre = Mathf.Min(tir.Nombre + 1, maximum);
                for (var i = tir.Nombre - 1; i > place; i--)
                    tir.Touches[i] = tir.Touches[i - 1];
                tir.Touches[place] = touche;
            }
        }

        /// <summary>Ennemi le plus proche touché par une lame. La marge pardonne un geste imprécis.</summary>
        public bool ToucherLame(Vector3 origine, Vector3 direction, float portee, float marge, out Touche touche)
        {
            touche = default;
            var trouve = false;
            for (var id = 0; id < m_Vues.Length; id++)
            {
                if (!Toucher(id, origine, direction, portee, marge, out var candidat)
                    || trouve && candidat.Distance >= touche.Distance)
                    continue;
                touche = candidat;
                trouve = true;
            }
            return trouve;
        }

        /// <summary>Réaction visible du corps, tout de suite, sans attendre le serveur.</summary>
        public void Tressaillir(in Touche touche, Vector3 direction)
        {
            var vue = m_Vues[touche.Ennemi];
            if (vue.Corps != null && vue.Generation == touche.Generation)
                vue.Corps.Tressaillir(touche.Zone, direction);
        }

        /// <summary>
        /// Déplacement qui sort un joueur du corps des ennemis. Les zombies n'ont pas de collision Unity :
        /// ce calcul les remplace pour le seul joueur de ce PC.
        /// </summary>
        public Vector3 Repousser(Vector3 pieds, float rayon)
        {
            var total = Vector3.zero;
            foreach (var vue in m_Vues)
            {
                if (vue.Corps == null || vue.Allure == AllureEnnemi.Apparition)
                    continue;
                var ecart = pieds + total - vue.Corps.transform.position;
                if (Mathf.Abs(ecart.y) > k_EcartVertical)
                    continue;
                ecart.y = 0f;
                var minimum = rayon + vue.Donnees.rayon;
                var distance = ecart.magnitude;
                if (distance < minimum && distance > 0.001f)
                    total += ecart * ((minimum - distance) / distance);
            }
            return total;
        }

        /// <summary>Position affichée d'un ennemi, ou faux s'il n'est pas visible.</summary>
        public bool Position(int id, out Vector3 pieds)
        {
            var corps = m_Vues[id].Corps;
            pieds = corps != null ? corps.transform.position : default;
            return corps != null;
        }

        /// <summary>Milieu d'une partie du corps d'un ennemi, ou faux s'il n'est pas visible.</summary>
        public bool Centre(int id, ZoneCorps zone, out Vector3 centre)
        {
            centre = default;
            var corps = m_Vues[id].Corps;
            if (corps == null)
                return false;
            foreach (var volume in corps.Volumes)
            {
                if (volume.zone != zone)
                    continue;
                centre = volume.os.TransformPoint((volume.debut + volume.fin) * 0.5f);
                return true;
            }
            return false;
        }

        bool Toucher(int id, Vector3 origine, Vector3 direction, float portee, float marge, out Touche touche)
        {
            touche = default;
            var vue = m_Vues[id];
            if (vue.Corps == null)
                return false;

            // D'abord un contrôle grossier : la plupart des ennemis sont loin de la ligne de tir.
            var centre = vue.Corps.transform.position + Vector3.up * (vue.Donnees.hauteur * 0.5f);
            var longueur = Mathf.Clamp(Vector3.Dot(centre - origine, direction), 0f, portee);
            var large = k_RayonLarge + marge;
            if ((origine + direction * longueur - centre).sqrMagnitude > large * large)
                return false;

            // Une balle traverse un bras tendu devant la tête : c'est la zone la plus grave qui compte.
            var gravite = -1;
            foreach (var volume in vue.Corps.Volumes)
            {
                if (!volume.Toucher(origine, direction, portee, marge, out var distance))
                    continue;
                var g = Gravite(volume.zone);
                if (g < gravite || g == gravite && distance >= touche.Distance)
                    continue;
                gravite = g;
                touche = new Touche { Ennemi = (byte)id, Generation = vue.Generation, Zone = volume.zone, Distance = distance };
            }
            return gravite >= 0;
        }

        static int Gravite(ZoneCorps zone) => zone switch
        {
            ZoneCorps.Tete => 2,
            ZoneCorps.Torse => 1,
            _ => 0
        };

        void Montrer(Vue vue, in EtatEnnemi etat)
        {
            vue.Type = etat.Type;
            vue.Generation = etat.Generation;
            vue.Donnees = m_Catalogue[etat.Type];
            vue.Allure = etat.Allure;
            vue.TempsAllure = 0f;
            vue.Vitesse = 0f;
            vue.ProchainRale = Random.Range(0.5f, 6f);
            var libres = m_Libres[etat.Type];
            vue.Corps = libres.Count > 0 ? libres.Pop() : Creer(etat.Type);
            vue.Corps.transform.SetPositionAndRotation(etat.Position, Quaternion.Euler(0f, etat.Lacet, 0f));
            vue.Corps.gameObject.SetActive(true);
            vue.Corps.Preparer(etat.Variante);
        }

        void Animer(Vue vue, in EtatEnnemi etat, AllureEnnemi derniere, Vector3 camera, float dt)
        {
            var corps = vue.Corps.transform;
            var parcours = etat.Position - corps.position;
            parcours.y = 0f;
            corps.SetPositionAndRotation(etat.Position, Quaternion.Euler(0f, etat.Lacet, 0f));
            if (dt > 0f)
                vue.Vitesse = Mathf.Lerp(vue.Vitesse, Mathf.Min(parcours.magnitude / dt, 8f), 1f - Mathf.Exp(-12f * dt));

            // Le coup s'affiche sans le retard des positions : l'impact visible tombe avec la blessure.
            var allure = etat.Allure == AllureEnnemi.Attaque || derniere == AllureEnnemi.Attaque ? derniere : etat.Allure;
            vue.TempsAllure += dt;
            if (allure != vue.Allure || allure == AllureEnnemi.Attaque && vue.TempsAllure >= vue.Donnees.dureeAttaque)
            {
                vue.Allure = allure;
                vue.TempsAllure = 0f;
                if (allure == AllureEnnemi.Attaque)
                    m_Lecteur.Jouer(m_Sons.zombieAttaques, corps.position + Vector3.up * 1.5f, 0.8f, k_PorteeRale);
            }

            var distance = Vector3.Distance(camera, corps.position);
            vue.ProchainRale -= dt;
            if (vue.ProchainRale <= 0f)
            {
                vue.ProchainRale = Random.Range(4f, 11f);
                if (distance < k_PorteeRale)
                    m_Lecteur.Jouer(m_Sons.zombieRales, corps.position + Vector3.up * 1.5f, 0.7f, k_PorteeRale);
            }
            vue.Corps.Animer(allure, vue.TempsAllure, vue.Vitesse, distance, dt);
        }

        void Mourir(EnnemiTue mort)
        {
            var vue = m_Vues[mort.Ennemi];
            if (vue.Corps == null || vue.Generation != mort.Generation)
                return;
            m_Lecteur.Jouer(m_Sons.zombieMorts, vue.Corps.transform.position + Vector3.up * 1.4f, 0.8f, k_PorteeRale);
            vue.Corps.Mourir(mort.Zone, mort.Direction);
            m_Cadavres.Add((vue.Corps, vue.Type));
            vue.Corps = null;
        }

        void Ranger(Vue vue)
        {
            vue.Corps.gameObject.SetActive(false);
            m_Libres[vue.Type].Push(vue.Corps);
            vue.Corps = null;
        }

        CorpsEnnemi Creer(byte type)
        {
            var corps = Object.Instantiate(m_Catalogue[type].prefab, m_Racine);
            corps.gameObject.SetActive(false);
            return corps;
        }
    }
}
