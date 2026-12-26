using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Essai automatique d'une vraie partie, actif seulement avec l'argument -robot : ouvre ou rejoint une partie,
    /// y fait jouer un robot, mesure, écrit un rapport, puis quitte. Code de sortie 0 si la partie a tourné sans
    /// erreur, 1 sinon. Lancé plusieurs fois avec des -playerId différents, il remplace des amis.
    /// </summary>
    [RequireComponent(typeof(MaitreDuJeu))]
    public sealed class EssaiPartie : MonoBehaviour
    {
        const float k_Connexion = 60f;

        [Serializable]
        sealed class Resultat
        {
            public string joueur;
            public bool hote;
            public int erreurs;
            public string premiereErreur = string.Empty;
            public string message = string.Empty;
            public int joueurs;
            public int round;
            public int roundMaximum;
            public int parties;
            public int eliminations;
            public int points;
            public int chutes;
            public int reanimations;
            public int armes;
            public int portes;
            public int armesJetees;
            public int armesRamassees;
            public int grenades;
            public int equipements;
            public int explosions;
            public int bonus;
            public int dons;
            public int atouts;
            public int niveauMaximum;

            /// <summary>Ce que ce joueur a utilisé, et combien de fois.</summary>
            public string utilisations = string.Empty;

            /// <summary>Annonces reçues : les mêmes chez tous les joueurs présents.</summary>
            public string annonces = string.Empty;
            public int tirsRefuses;
            public int ennemisMaximum;
            public int autresVisibles;
            public int ping;
            public int images;
            public float imagesParSeconde;
            public float moyenneMs;
            public float mediane;
            public float centile95;
            public float centile99;
            public float pireMs;

            /// <summary>Les cinq images les plus lentes et leur moment, pour retrouver ce qui a figé le jeu.</summary>
            public string pires = string.Empty;
        }

        readonly Resultat m_Resultat = new();
        readonly List<float> m_Durees = new(100000);
        readonly Dictionary<string, int> m_Utilisations = new();
        readonly Dictionary<string, int> m_Annonces = new();
        ArgumentsLancement m_Arguments;
        MaitreDuJeu m_Jeu;
        int m_Erreurs;
        bool m_Combat;

        void Awake()
        {
            m_Arguments = ArgumentsLancement.DuProcessus();
            m_Jeu = GetComponent<MaitreDuJeu>();
            enabled = m_Arguments.Contient(ArgumentsLancement.Robot);
            if (enabled)
                Application.logMessageReceivedThreaded += Compter;
        }

        void OnDestroy() => Application.logMessageReceivedThreaded -= Compter;

        IEnumerator Start()
        {
            m_Combat = !(m_Arguments.TryValeur(ArgumentsLancement.Robot, out var genre) && genre == "passif");
            m_Jeu.Automatique = true;
            m_Jeu.Liaison.Reseau.Retard = m_Arguments.Nombre(ArgumentsLancement.Latence, 0f) / 1000d;
            m_Jeu.Liaison.Reseau.Gigue = m_Jeu.Liaison.Reseau.Retard * 0.3d;
            m_Jeu.Liaison.Reseau.Perte = m_Arguments.Nombre(ArgumentsLancement.Perte, 0f) / 100d;
            if (m_Arguments.Contient(ArgumentsLancement.ImagesLibres))
                QualitySettings.vSyncCount = 0;
            if (m_Arguments.Contient(ArgumentsLancement.Charge))
                m_Jeu.ReglagesEssai = Charge(m_Jeu.Contenu.reglages, (int)m_Arguments.Nombre(ArgumentsLancement.Charge, 64f));
            yield return null;

            yield return Entrer();
            if (m_Jeu.Etat == EtatJeu.EnPartie)
                yield return Jouer(m_Arguments.Nombre(ArgumentsLancement.Duree, 60f));
            else
                Debug.LogError($"[Essai] Partie jamais commencée : {m_Jeu.Etat}, {m_Jeu.Message}");

            Conclure();
            m_Jeu.QuitterLeJeu(m_Resultat.erreurs == 0 ? 0 : 1);
        }

        IEnumerator Entrer()
        {
            var limite = Time.realtimeSinceStartup + k_Connexion;
            if (m_Arguments.TryValeur(ArgumentsLancement.Rejoindre, out var texte)
                && AdressesReseau.Lire(texte, AdressesReseau.PortParDefaut, out var adresse, out var port))
            {
                // L'hôte démarre en même temps que nous : il faut parfois l'attendre.
                do
                {
                    m_Jeu.Rejoindre(adresse, port);
                    while (m_Jeu.Etat is EtatJeu.Connexion or EtatJeu.Chargement)
                        yield return null;
                    if (m_Jeu.Etat == EtatJeu.Menu)
                        Debug.Log($"[Essai] Nouvel essai de connexion : {m_Jeu.Message}");
                    yield return null;
                } while (m_Jeu.Etat == EtatJeu.Menu && Time.realtimeSinceStartup < limite);
                yield break;
            }

            if (m_Arguments.TryValeur(ArgumentsLancement.Heberger, out _))
                m_Jeu.CreerPartie((ushort)m_Arguments.Nombre(ArgumentsLancement.Heberger, AdressesReseau.PortParDefaut));
            else
                m_Jeu.JouerSeul();
            while (m_Jeu.Etat == EtatJeu.Chargement)
                yield return null;

            var attendus = (int)m_Arguments.Nombre(ArgumentsLancement.Joueurs, 1f);
            while (m_Jeu.EstHote && m_Jeu.Monde.Client.Joueurs.Count(j => j.Connecte) < attendus && Time.realtimeSinceStartup < limite)
                yield return null;
            m_Jeu.Lancer();
        }

        IEnumerator Jouer(float duree)
        {
            var fin = Time.realtimeSinceStartup + duree;
            var relance = m_Arguments.Contient(ArgumentsLancement.Relance)
                ? Time.realtimeSinceStartup + m_Arguments.Nombre(ArgumentsLancement.Relance, 30f)
                : float.PositiveInfinity;
            var photo = m_Arguments.TryValeur(ArgumentsLancement.Capture, out var image)
                ? Time.realtimeSinceStartup + duree * 0.6f
                : float.PositiveInfinity;
            var partie = Guid.Empty;
            while (Time.realtimeSinceStartup < fin && m_Jeu.Etat is EtatJeu.EnPartie or EtatJeu.Chargement)
            {
                if (Time.realtimeSinceStartup > relance)
                {
                    relance = float.PositiveInfinity;
                    m_Jeu.Relancer();
                }
                if (Time.realtimeSinceStartup > photo)
                {
                    photo = float.PositiveInfinity;
                    ScreenCapture.CaptureScreenshot(image);
                }
                if (m_Jeu.Etat == EtatJeu.EnPartie)
                {
                    if (m_Jeu.Monde.Client.Id != partie)
                    {
                        partie = m_Jeu.Monde.Client.Id;
                        m_Resultat.parties++;
                        Compter(m_Jeu.Monde.Client, m_Jeu.Monde.Map.Definition);
                    }
                    if (m_Jeu.Joueur is JoueurPlat { Source: null } joueur)
                        joueur.Source = new Robot(m_Jeu.Monde, joueur, m_Combat).Decider;
                    Mesurer();
                }
                yield return null;
            }
        }

        void Compter(ClientPartie client, MapDefinition map)
        {
            client.ChosePosee += chose => m_Resultat.armesJetees += chose.Genre == GenreAuSol.Arme ? 1 : 0;
            client.ChoseRetiree += (chose, joueur) =>
            {
                if (joueur == ServeurPartie.Personne)
                    return;
                if (chose.Genre == GenreAuSol.Arme)
                    m_Resultat.armesRamassees++;
                else
                    m_Resultat.bonus++;
            };
            client.ProjectileLance += projectile =>
            {
                if (projectile.Joueur != client.Numero)
                    return;
                if (projectile.Genre == GenreProjectile.Grenade)
                    m_Resultat.grenades++;
                else if (!projectile.EstObus)
                    m_Resultat.equipements++;
            };
            client.ProjectileFini += (_, explosion) => m_Resultat.explosions += explosion.HasValue ? 1 : 0;
            client.Reponse += (reponse, objet, _) =>
            {
                if (reponse == ReponseServeur.Accepte && objet >= 0 && objet < map.objets.Length)
                    Ajouter(m_Utilisations, map.objets[objet].type);
            };
            client.AnnonceRecue += annonce =>
            {
                Ajouter(m_Annonces, annonce.Genre.ToString());
                if (annonce.Genre == GenreAnnonce.Don)
                    m_Resultat.dons++;
            };
        }

        static void Ajouter(Dictionary<string, int> comptes, string nom) => comptes[nom] = comptes.GetValueOrDefault(nom) + 1;

        static string Ecrire(Dictionary<string, int> comptes) =>
            string.Join(", ", comptes.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key} {c.Value}"));

        void Mesurer()
        {
            var client = m_Jeu.Monde.Client;
            var moi = client.Moi;
            m_Durees.Add(Time.unscaledDeltaTime * 1000f);
            m_Resultat.hote = m_Jeu.EstHote;
            m_Resultat.joueurs = client.Joueurs.Count(j => j.Connecte);
            m_Resultat.round = client.Round.Numero;
            m_Resultat.roundMaximum = Mathf.Max(m_Resultat.roundMaximum, client.Round.Numero);
            m_Resultat.eliminations = moi.Eliminations;
            m_Resultat.points = moi.Points;
            m_Resultat.chutes = moi.Chutes;
            m_Resultat.reanimations = moi.Reanimations;
            m_Resultat.armes = moi.Armes.Count(a => !a.EstVide);
            m_Resultat.atouts = Mathf.Max(m_Resultat.atouts, moi.NombreAtouts);
            m_Resultat.niveauMaximum = Mathf.Max(m_Resultat.niveauMaximum, moi.Armes.Max(a => a.EstVide ? 0 : a.Niveau));
            m_Resultat.portes = m_Jeu.Monde.Map.Definition.objets.Where((o, i) => o.type == ObjetMap.Porte && client.Monde.Objets[i].Etat == EtatObjet.Fait).Count();
            m_Resultat.tirsRefuses = m_Jeu.EstHote ? m_Jeu.Liaison.Serveur.TirsRefuses : 0;
            m_Resultat.ennemisMaximum = Mathf.Max(m_Resultat.ennemisMaximum, m_Jeu.Monde.Ennemis.Visibles);
            m_Resultat.autresVisibles = Mathf.Max(m_Resultat.autresVisibles,
                client.Joueurs.Count(j => j.Numero != client.Numero && m_Jeu.Autres.Sommet(j.Numero, out _)));
            m_Resultat.ping = m_Jeu.EstHote ? 0 : m_Jeu.Liaison.Reseau.Ping();
        }

        void Conclure()
        {
            Application.logMessageReceivedThreaded -= Compter;
            m_Resultat.joueur = m_Jeu.Options.pseudo;
            m_Resultat.message = m_Jeu.Message;
            m_Resultat.erreurs = m_Erreurs;
            m_Resultat.utilisations = Ecrire(m_Utilisations);
            m_Resultat.annonces = Ecrire(m_Annonces);
            m_Resultat.images = m_Durees.Count;
            if (m_Durees.Count > 0)
            {
                var tri = m_Durees.OrderBy(d => d).ToArray();
                m_Resultat.moyenneMs = tri.Average();
                m_Resultat.imagesParSeconde = 1000f / m_Resultat.moyenneMs;
                m_Resultat.mediane = tri[tri.Length / 2];
                m_Resultat.centile95 = tri[(int)(tri.Length * 0.95f)];
                m_Resultat.centile99 = tri[(int)(tri.Length * 0.99f)];
                m_Resultat.pireMs = tri[^1];
                var ecoule = 0f;
                m_Resultat.pires = string.Join(" ; ", m_Durees.Select(d => (Duree: d, Fin: ecoule += d / 1000f))
                    .OrderByDescending(i => i.Duree).Take(5).Select(i => $"{i.Duree:0} ms à {i.Fin:0.0} s"));
            }
            var texte = JsonUtility.ToJson(m_Resultat, true);
            Debug.Log($"[Essai] {texte}");
            if (m_Arguments.TryValeur(ArgumentsLancement.Rapport, out var chemin))
                File.WriteAllText(chemin, texte);
        }

        void Compter(string message, string pile, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert && Interlocked.Increment(ref m_Erreurs) == 1)
                m_Resultat.premiereErreur = $"{message}\n{pile}";
        }

        /// <summary>Règles pour mesurer les performances : autant d'ennemis que demandé, et personne ne meurt.</summary>
        static ReglagesPartie Charge(ReglagesPartie normaux, int ennemis)
        {
            var reglages = Instantiate(normaux);
            reglages.vie = ushort.MaxValue;
            reglages.vivantsBase = reglages.vivantsPlafond = ennemis;
            reglages.totalBase = 5000f;
            reglages.intervalle = reglages.intervalleMinimum = 0.05f;
            reglages.attentePremiere = 1f;
            reglages.distanceAbandon = 500f;
            return reglages;
        }
    }
}
