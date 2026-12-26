using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Affichage pendant la partie en VR. Rien n'est collé au regard : une montre au poignet, une étiquette près de ce
    /// qu'on peut utiliser, les annonces devant soi et les pseudos au-dessus des alliés.
    /// </summary>
    public sealed class AffichageVr : MonoBehaviour
    {
        const float k_EchelleMontre = 0.2f;
        const float k_DistanceAnnonce = 1.9f;
        const float k_HauteurAnnonce = 0.28f;
        const float k_VitesseAnnonce = 3f;
        const float k_DistanceAide = 0.5f;
        const float k_DureeNouvelle = 3.5f;

        [SerializeField] MaitreDuJeu m_Jeu;
        [SerializeField] PanelSettings m_Panneau;
        [SerializeField] VisualTreeAsset m_ModeleMontre;
        [SerializeField] VisualTreeAsset m_ModeleAide;
        [SerializeField] VisualTreeAsset m_ModeleAnnonce;
        [SerializeField] VisualTreeAsset m_ModeleNom;

        sealed class Nom
        {
            public PanneauMonde Panneau;
            public Label Texte;
            public string Pseudo;
            public int Metres = -1;
        }

        readonly List<Nom> m_Noms = new();
        readonly Queue<string> m_Nouvelles = new();
        PanneauMonde m_Montre, m_Aide, m_Annonce;
        VisualElement m_PleinVie, m_Munitions, m_ZoneReanimation, m_PleinReanimation;
        Label m_Points, m_Vie, m_Chargees, m_Reserve, m_Round;
        Label m_Grenades, m_Equipement, m_Atouts, m_Bonus, m_Defi;
        Label m_TexteAide, m_PrixAide, m_GesteAide, m_RefusAide;
        Label m_Titre, m_Detail, m_Refus, m_TexteReanimation;
        MondePartie m_Monde;
        JoueurLocal m_Joueur;
        InfosPartie m_Infos;
        string m_Nouvelle = string.Empty;
        float m_FinNouvelle;
        float m_LacetAnnonce;
        float m_TailleAnnonce = 1f;
        bool m_MontreRetournee;

        void Start()
        {
            m_Montre = Creer("Montre", m_ModeleMontre, new Vector2(400f, 390f));
            m_Aide = Creer("Aide", m_ModeleAide, new Vector2(700f, 260f));
            m_Annonce = Creer("Annonce", m_ModeleAnnonce, new Vector2(1300f, 420f));
            m_Points = m_Montre.Racine.Q<Label>("points");
            m_Vie = m_Montre.Racine.Q<Label>("vie");
            m_PleinVie = m_Montre.Racine.Q("pleinVie");
            m_Munitions = m_Montre.Racine.Q("munitions");
            m_Chargees = m_Montre.Racine.Q<Label>("chargees");
            m_Reserve = m_Montre.Racine.Q<Label>("reserve");
            m_Round = m_Montre.Racine.Q<Label>("round");
            m_Grenades = m_Montre.Racine.Q<Label>("grenades");
            m_Equipement = m_Montre.Racine.Q<Label>("equipement");
            m_Atouts = m_Montre.Racine.Q<Label>("atouts");
            m_Bonus = m_Montre.Racine.Q<Label>("bonus");
            m_Defi = m_Montre.Racine.Q<Label>("defi");
            m_TexteAide = m_Aide.Racine.Q<Label>("texteAide");
            m_PrixAide = m_Aide.Racine.Q<Label>("prixAide");
            m_GesteAide = m_Aide.Racine.Q<Label>("geste");
            m_RefusAide = m_Aide.Racine.Q<Label>("refusAide");
            m_Titre = m_Annonce.Racine.Q<Label>("titre");
            m_Detail = m_Annonce.Racine.Q<Label>("detail");
            m_Refus = m_Annonce.Racine.Q<Label>("refus");
            m_ZoneReanimation = m_Annonce.Racine.Q("reanimation");
            m_PleinReanimation = m_Annonce.Racine.Q("pleinReanimation");
            m_TexteReanimation = m_Annonce.Racine.Q<Label>("texteReanimation");
        }

        void OnDisable() => Suivre(null, null);

        /// <summary>Après la partie, qui vient de placer la tête, les mains et les corps.</summary>
        void LateUpdate()
        {
            var montrer = m_Jeu.Etat == EtatJeu.EnPartie && m_Jeu.Origine.EnVr;
            if (!montrer)
                Suivre(null, null);
            else if (m_Jeu.Monde != m_Monde || m_Jeu.Joueur != m_Joueur)
                Suivre(m_Jeu.Monde, m_Jeu.Joueur);
            if (!montrer)
                return;

            m_Infos.Avancer(m_Joueur, Time.timeAsDouble, Time.unscaledTime);
            AvancerNouvelles(Time.unscaledTime);
            var tete = m_Jeu.Origine.Camera.transform;
            MontrerMontre(tete);
            var aide = !m_Jeu.MenuOuvert && MontrerAide(tete.position);
            m_Aide.Montrer(aide);
            MontrerAnnonce(tete, aide);
            MontrerNoms(tete.position);
        }

        void Suivre(MondePartie monde, JoueurLocal joueur)
        {
            if (m_Monde == monde && m_Joueur == joueur)
                return;
            m_Infos?.Dispose();
            m_Infos = monde != null ? new InfosPartie(monde, true) : null;
            if (m_Infos != null)
                m_Infos.Nouvelle += m_Nouvelles.Enqueue;
            m_Nouvelles.Clear();
            m_Nouvelle = string.Empty;
            (m_Monde, m_Joueur) = (monde, joueur);
            if (monde != null)
            {
                m_LacetAnnonce = m_Jeu.Origine.Camera.transform.eulerAngles.y;
                return;
            }
            m_Montre.Montrer(false);
            m_Aide.Montrer(false);
            m_Annonce.Montrer(false);
            foreach (var nom in m_Noms)
                nom.Panneau.Montrer(false);
        }

        /// <summary>Une nouvelle à la fois. Elle passe plus vite quand une autre attend.</summary>
        void AvancerNouvelles(float maintenant)
        {
            if (maintenant < m_FinNouvelle - (m_Nouvelles.Count > 0 ? k_DureeNouvelle * 0.5f : 0f))
                return;
            if (!m_Nouvelles.TryDequeue(out m_Nouvelle))
                m_Nouvelle = string.Empty;
            m_FinNouvelle = maintenant + (m_Nouvelle.Length > 0 ? k_DureeNouvelle : 0f);
        }

        void MontrerMontre(Transform tete)
        {
            var poignet = m_Joueur.Poignet;
            // Vue par derrière, à travers le bras, elle serait écrite à l'envers.
            var visible = poignet != null && m_Joueur.EnVie && Vector3.Dot(poignet.forward, tete.position - poignet.position) > 0f;
            m_Montre.Montrer(visible);
            if (!visible)
                return;

            // Le haut du texte est du côté du pouce ou de l'autre, selon la façon de lever le bras. La marge évite
            // que le texte se retourne sans arrêt quand le bras est entre les deux.
            var haut = Vector3.Dot(poignet.up, tete.up);
            if (Mathf.Abs(haut) > 0.2f)
                m_MontreRetournee = haut < 0f;
            // Le texte d'un panneau se lit en regardant vers son +Z ; le +Z du poignet, lui, sort du bras.
            m_Montre.Placer(poignet.position, poignet.rotation * Quaternion.Euler(0f, 180f, m_MontreRetournee ? 180f : 0f), k_EchelleMontre);
            m_Points.text = m_Infos.Points;
            m_Vie.text = m_Infos.Vie;
            Remplir(m_PleinVie, m_Infos.PartVie);
            m_PleinVie.EnableInClassList("jauge__plein--faible", m_Infos.PartVie < 0.35f);
            m_Chargees.text = m_Infos.Chargees;
            m_Reserve.text = m_Infos.Reserve;
            m_Chargees.EnableInClassList("munitions__chargees--peu", m_Infos.PeuChargee);
            m_Round.text = m_Infos.Round;
            m_Munitions.EnableInClassList("cache", m_Infos.Arme.Length == 0);
            m_Grenades.text = m_Infos.Grenades;
            m_Equipement.text = m_Infos.Equipement;
            Ecrire(m_Atouts, m_Infos.Atouts);
            Ecrire(m_Bonus, m_Infos.Bonus);
            Ecrire(m_Defi, m_Infos.Defi);
        }

        bool MontrerAide(Vector3 tete)
        {
            var objet = m_Joueur.Interaction;
            if (!objet.Existe || m_Infos.Reanimation >= 0f)
                return false;
            Vector3 point;
            if (objet.Type != TypeInteraction.Reanimer)
                point = objet.Position;
            else if (!m_Jeu.Autres.Sommet(objet.Numero, out point))
                return false;

            // Entre l'objet et le joueur : la main qui se tend passe dessous.
            var vers = tete - point;
            var distance = vers.magnitude;
            var avance = Mathf.Min(k_DistanceAide, distance * 0.4f);
            point += vers * (avance / Mathf.Max(distance, 0.01f)) + Vector3.up * 0.22f;
            m_Aide.Regarder(point, tete, Mathf.Clamp((distance - avance) * 0.75f, 0.4f, 1.2f));
            m_TexteAide.text = m_Infos.Aide;
            m_PrixAide.text = m_Infos.Prix;
            m_PrixAide.EnableInClassList("aide__prix--cher", m_Infos.TropCher);
            m_GesteAide.text = objet.Type switch
            {
                TypeInteraction.Reanimer => "Approche la main et garde la poignée serrée",
                TypeInteraction.ArmeAuSol => "Baisse la main vers elle et serre la poignée",
                TypeInteraction.Donner => "Touche son épaule et garde la poignée serrée",
                TypeInteraction.Objet when objet.Offre.Maintien > 0f => "Tends la main et garde la poignée serrée",
                _ => "Tends la main et serre la poignée"
            };
            m_RefusAide.text = m_Infos.Refus;
            return true;
        }

        void MontrerAnnonce(Transform tete, bool aide)
        {
            var salon = m_Monde.Client.Round.Phase == PhaseRound.Salon;
            var titre = m_Infos.Annonce;
            var detail = m_Infos.SousAnnonce;
            if (salon)
            {
                titre = m_Infos.Round;
                detail = m_Jeu.EstHote
                    ? "Bouton menu de la manette gauche, puis « Lancer la partie »"
                    : "La partie commence quand l'hôte la lance";
            }
            else if (m_Infos.Situation.Length > 0)
            {
                titre = m_Infos.Situation;
                detail = m_Infos.DetailSituation;
            }
            if (detail.Length == 0)
                detail = m_Nouvelle;
            var refus = aide ? string.Empty : m_Infos.Refus;
            var visible = !m_Jeu.MenuOuvert && (titre.Length > 0 || detail.Length > 0 || refus.Length > 0 || m_Infos.Reanimation >= 0f);
            m_Annonce.Montrer(visible);

            // Suit le regard avec du retard, et seulement en tournant : le texte reste posé dans le monde.
            var devant = Vector3.ProjectOnPlane(tete.forward, Vector3.up);
            if (devant.sqrMagnitude > 0.05f)
            {
                var cible = Mathf.Atan2(devant.x, devant.z) * Mathf.Rad2Deg;
                m_LacetAnnonce = visible
                    ? Mathf.LerpAngle(m_LacetAnnonce, cible, 1f - Mathf.Exp(-k_VitesseAnnonce * Time.unscaledDeltaTime))
                    : cible;
            }
            if (!visible)
                return;
            var sens = Quaternion.Euler(0f, m_LacetAnnonce, 0f);
            // Un mur devant soi ne doit pas cacher le texte : il s'approche et rétrécit d'autant.
            var vers = sens * new Vector3(0f, k_HauteurAnnonce, k_DistanceAnnonce);
            var taille = Physics.SphereCast(tete.position, 0.25f, vers, out var mur, vers.magnitude, Couches.MasqueMap, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0.35f, mur.distance / vers.magnitude)
                : 1f;
            m_TailleAnnonce = Mathf.MoveTowards(m_TailleAnnonce, taille, (taille < m_TailleAnnonce ? 4f : 0.8f) * Time.unscaledDeltaTime);
            m_Annonce.Placer(tete.position + vers * m_TailleAnnonce, sens, m_TailleAnnonce);
            m_Titre.text = titre;
            m_Detail.text = detail;
            m_Refus.text = refus;
            m_ZoneReanimation.EnableInClassList("cache", m_Infos.Reanimation < 0f);
            m_TexteReanimation.text = m_Infos.TexteReanimation;
            Remplir(m_PleinReanimation, m_Infos.Reanimation);
        }

        void MontrerNoms(Vector3 tete)
        {
            var joueurs = m_Monde.Client.Joueurs;
            for (var i = 0; i < Mathf.Max(joueurs.Count, m_Noms.Count); i++)
            {
                if (i >= m_Noms.Count)
                {
                    var nouveau = new Nom { Panneau = Creer($"Nom {i}", m_ModeleNom, new Vector2(700f, 80f)) };
                    nouveau.Texte = nouveau.Panneau.Racine.Q<Label>();
                    nouveau.Texte.enableRichText = false;
                    m_Noms.Add(nouveau);
                }
                var nom = m_Noms[i];
                var point = Vector3.zero;
                var visible = i < joueurs.Count && i != m_Monde.Client.Numero && m_Jeu.Autres.Sommet(i, out point);
                nom.Panneau.Montrer(visible);
                if (!visible)
                    continue;
                var fiche = joueurs[i];
                var distance = Vector3.Distance(tete, point);
                var metres = fiche.Situation == SituationJoueur.ATerre ? Mathf.RoundToInt(distance) : 0;
                if (nom.Pseudo != fiche.Pseudo || nom.Metres != metres)
                {
                    (nom.Pseudo, nom.Metres) = (fiche.Pseudo, metres);
                    nom.Texte.text = metres > 0 ? $"{fiche.Pseudo} à terre, {metres} m" : fiche.Pseudo;
                    nom.Texte.EnableInClassList("nomVr--terre", metres > 0);
                }
                nom.Panneau.Regarder(point + Vector3.up * 0.2f, tete, Mathf.Clamp(distance * 0.5f, 1f, 8f));
            }
        }

        PanneauMonde Creer(string nom, VisualTreeAsset modele, Vector2 pixels) => new(nom, transform, m_Panneau, modele, pixels);

        /// <summary>Un texte vide ne prend pas de place.</summary>
        static void Ecrire(Label label, string texte)
        {
            label.text = texte;
            label.EnableInClassList("cache", texte.Length == 0);
        }

        static void Remplir(VisualElement jauge, float part) => jauge.style.scale = new Scale(new Vector3(Mathf.Clamp01(part), 1f, 1f));
    }
}
