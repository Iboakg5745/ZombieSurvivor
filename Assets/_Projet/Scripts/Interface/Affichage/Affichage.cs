using System;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>Affichage pendant la partie, sur écran plat seulement. En VR, voir AffichageVr.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Affichage : MonoBehaviour
    {
        /// <summary>Part de vie sous laquelle les bords rougissent.</summary>
        const float k_VieFaible = 0.75f;

        /// <summary>Le 25 avril 1915, juste avant l'aube : l'horloge de la caméra-corps avance depuis là.</summary>
        static readonly DateTime s_Debut = new(1915, 4, 25, 3, 12, 0);

        [SerializeField] MaitreDuJeu m_Jeu;

        VisualElement m_Racine, m_BlocArme, m_BlocJoueur, m_LigneAide, m_ZoneReanimation, m_PleinReanimation, m_PleinVie;
        VisualElement m_ZoneSituation, m_Salon, m_ActionSalon, m_Scores, m_AideRecharger, m_LigneGrenades, m_LigneEquipement;
        Label m_Points, m_Vie, m_Chargees, m_Reserve, m_Arme, m_Round, m_Restants, m_Annonce, m_SousAnnonce;
        Label m_TexteAide, m_PrixAide, m_Refus, m_TexteReanimation, m_TitreSituation, m_TexteSituation;
        Label m_TitreSalon, m_TexteSalon, m_JoueursSalon, m_TexteRecharger;
        Label m_Grenades, m_Equipement, m_Atouts, m_Bonus, m_Defi;
        IconeCommande m_IconeAide, m_IconeRecharger, m_IconeGrenade, m_IconeEquipement;
        VisualElement m_LigneVie, m_Camera, m_Voyant;
        Label m_Date;
        int m_Seconde = -1;
        BordsRouges m_Bords;
        Viseur m_Viseur;
        NomsAllies m_Noms;
        TextesQuiDefilent m_Gains;
        TextesQuiDefilent m_Nouvelles;
        TableauJoueurs m_Tableau;

        MondePartie m_Monde;
        JoueurLocal m_Joueur;
        InfosPartie m_Infos;
        bool m_SalonARefaire;
        bool m_SalonOuvert;

        void OnEnable()
        {
            var document = GetComponent<UIDocument>().rootVisualElement;
            document.pickingMode = PickingMode.Ignore;
            m_Racine = document.Q("affichage");
            m_Racine.Q("bords").Add(m_Bords = new BordsRouges());
            m_Racine.Insert(1, m_Viseur = new Viseur());
            m_Noms = new NomsAllies(m_Racine.Q("noms"));
            m_Gains = new TextesQuiDefilent(m_Racine.Q("gains"), "gain", 8, 1.3f, 110f);
            m_Nouvelles = new TextesQuiDefilent(m_Racine.Q("nouvelles"), "nouvelle", 5, 6f, 0f);
            m_BlocArme = m_Racine.Q("blocArme");
            m_BlocJoueur = m_Racine.Q("blocJoueur");
            m_PleinVie = m_Racine.Q("pleinVie");
            m_LigneVie = m_Racine.Q("ligneVie");
            m_Camera = m_Racine.Q("camera");
            m_Voyant = m_Racine.Q("voyant");
            m_Date = m_Racine.Q<Label>("date");
            m_LigneAide = m_Racine.Q("ligneAide");
            m_LigneAide.Insert(0, m_IconeAide = new IconeCommande());
            m_ZoneReanimation = m_Racine.Q("reanimation");
            m_PleinReanimation = m_Racine.Q("pleinReanimation");
            m_ZoneSituation = m_Racine.Q("situation");
            m_Salon = m_Racine.Q("salon");
            m_ActionSalon = m_Racine.Q("actionSalon");
            m_Scores = m_Racine.Q("scores");
            m_Scores.Add(m_Tableau = new TableauJoueurs());
            m_AideRecharger = m_Racine.Q("aideRecharger");
            m_AideRecharger.Insert(0, m_IconeRecharger = new IconeCommande());
            m_LigneGrenades = m_Racine.Q("ligneGrenades");
            m_LigneGrenades.Insert(0, m_IconeGrenade = new IconeCommande());
            m_LigneEquipement = m_Racine.Q("ligneEquipement");
            m_LigneEquipement.Insert(0, m_IconeEquipement = new IconeCommande());
            m_Grenades = m_Racine.Q<Label>("grenades");
            m_Equipement = m_Racine.Q<Label>("equipement");
            m_Atouts = m_Racine.Q<Label>("atouts");
            m_Bonus = m_Racine.Q<Label>("bonus");
            m_Defi = m_Racine.Q<Label>("defi");
            m_Points = m_Racine.Q<Label>("points");
            m_Vie = m_Racine.Q<Label>("vie");
            m_Chargees = m_Racine.Q<Label>("chargees");
            m_Reserve = m_Racine.Q<Label>("reserve");
            m_Arme = m_Racine.Q<Label>("arme");
            m_Round = m_Racine.Q<Label>("round");
            m_Restants = m_Racine.Q<Label>("restants");
            m_Annonce = m_Racine.Q<Label>("annonce");
            m_SousAnnonce = m_Racine.Q<Label>("sousAnnonce");
            m_TexteAide = m_Racine.Q<Label>("texteAide");
            m_PrixAide = m_Racine.Q<Label>("prixAide");
            m_Refus = m_Racine.Q<Label>("refus");
            m_TexteReanimation = m_Racine.Q<Label>("texteReanimation");
            m_TitreSituation = m_Racine.Q<Label>("titreSituation");
            m_TexteSituation = m_Racine.Q<Label>("texteSituation");
            m_TitreSalon = m_Racine.Q<Label>("titreSalon");
            m_TexteSalon = m_Racine.Q<Label>("texteSalon");
            m_JoueursSalon = m_Racine.Q<Label>("joueursSalon");
            m_TexteRecharger = m_Racine.Q<Label>("texteRecharger");
            Suivre(null, null);
        }

        void OnDisable() => Suivre(null, null);

        /// <summary>Après la partie, qui vient de placer la caméra et les corps.</summary>
        void LateUpdate()
        {
            var montrer = m_Jeu.Etat == EtatJeu.EnPartie && !m_Jeu.Origine.EnVr;
            if (!montrer)
                Suivre(null, null);
            else if (m_Jeu.Monde != m_Monde || m_Jeu.Joueur != m_Joueur)
                Suivre(m_Jeu.Monde, m_Jeu.Joueur);
            Voir(m_Racine, montrer && !m_Jeu.MenuOuvert);
            if (montrer)
                Avancer(Time.timeAsDouble, Time.deltaTime);
        }

        /// <summary>Date et heure incrustées par la caméra-corps, si elle est réglée dans les options.</summary>
        void Dater(double heure)
        {
            Voir(m_Camera, m_Jeu.Image.Reglages is { cameraCorps: > 0.01f });
            m_Voyant.style.opacity = Time.unscaledTime % 1.6f < 1f ? 1f : 0f;
            if ((int)heure == m_Seconde)
                return;
            m_Seconde = (int)heure;
            m_Date.text = s_Debut.AddSeconds(m_Seconde).ToString("dd.MM.yyyy   HH:mm:ss");
        }

        void Suivre(MondePartie monde, JoueurLocal joueur)
        {
            if (m_Monde == monde && m_Joueur == joueur)
                return;
            if (m_Monde != null)
            {
                m_Infos.Gain -= MontrerGain;
                m_Infos.Nouvelle -= MontrerNouvelle;
                m_Infos.Dispose();
                m_Monde.Client.Blessure -= MontrerCoup;
                m_Monde.Client.FicheChangee -= RefaireSalon;
                m_Joueur.Actions.Touche -= m_Viseur.Toucher;
            }
            (m_Monde, m_Joueur) = (monde, joueur);
            m_Gains.Vider();
            m_Nouvelles.Vider();
            if (monde == null)
                return;
            m_Infos = new InfosPartie(monde);
            m_Infos.Gain += MontrerGain;
            m_Infos.Nouvelle += MontrerNouvelle;
            monde.Client.Blessure += MontrerCoup;
            monde.Client.FicheChangee += RefaireSalon;
            joueur.Actions.Touche += m_Viseur.Toucher;
            m_SalonARefaire = true;
        }

        void Avancer(double heure, float dt)
        {
            var client = m_Monde.Client;
            var infos = m_Infos;
            infos.Avancer(m_Joueur, heure, Time.unscaledTime);
            var fini = client.Round.Phase == PhaseRound.Termine;

            m_Points.text = infos.Points;
            m_Vie.text = infos.Vie;
            m_Round.text = infos.Round;
            m_Restants.text = infos.Restants;
            m_Annonce.text = infos.Annonce;
            m_SousAnnonce.text = infos.SousAnnonce;
            Remplir(m_PleinVie, infos.PartVie);
            m_PleinVie.EnableInClassList("jauge__plein--faible", infos.PartVie < 0.35f);
            m_LigneVie.EnableInClassList("vie--pleine", infos.PartVie >= 0.999f);
            Dater(heure);
            Voir(m_BlocJoueur, !fini);
var blessure = m_Joueur.EnVie && !fini ? Mathf.InverseLerp(k_VieFaible, 0f, infos.PartVie) : 0f;
            m_Bords.Regler(blessure);
            m_Jeu.Image.Blessure = blessure;

            Voir(m_BlocArme, infos.Arme.Length > 0 && m_Joueur.EnVie && !fini);
            m_Arme.text = infos.Arme;
            m_Chargees.text = infos.Chargees;
            m_Reserve.text = infos.Reserve;
            m_Chargees.EnableInClassList("munitions__chargees--peu", infos.PeuChargee);
            MontrerRechargement(infos);
            MontrerPorte(m_LigneGrenades, m_IconeGrenade, Commandes.NomGrenade, m_Grenades, fini ? string.Empty : infos.Grenades);
            MontrerPorte(m_LigneEquipement, m_IconeEquipement, Commandes.NomEquipement, m_Equipement, fini ? string.Empty : infos.Equipement);
            Ecrire(m_Atouts, infos.Atouts);
            Ecrire(m_Bonus, fini ? string.Empty : infos.Bonus);
            Ecrire(m_Defi, fini ? string.Empty : infos.Defi);
            MontrerAide(infos, fini);

            Voir(m_ZoneSituation, infos.Situation.Length > 0);
            m_TitreSituation.text = infos.Situation;
            m_TexteSituation.text = infos.DetailSituation;

            MontrerSalon(client);
            m_Noms.Avancer(client, m_Jeu.Autres, m_Jeu.Origine.Camera);
            m_Gains.Avancer(dt);
            m_Nouvelles.Avancer(dt);
            Viser(dt, fini);

            var scores = m_Jeu.Commandes.Scores.IsPressed();
            Voir(m_Scores, scores);
            if (scores)
                m_Tableau.Actualiser(client);
        }

        void Viser(float dt, bool fini)
        {
            var plat = m_Joueur as JoueurPlat;
            var camera = m_Jeu.Origine.Camera;
            var ecart = 0f;
            var opacite = 0f;
            if (plat != null)
            {
                ecart = Mathf.Max(4f, Mathf.Tan(plat.Dispersion * Mathf.Deg2Rad) / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad)
                                      * m_Racine.layout.height * 0.5f);
                opacite = plat.EnVie && plat.Emplacement >= 0 && !fini ? Mathf.Clamp01(1f - plat.Visee * 2f) : 0f;
            }
            m_Viseur.Avancer(ecart, opacite, m_Joueur.Lacet, dt);
            if (m_Joueur is JoueurPlat surEcran)
                m_Viseur.style.translate = new Translate(surEcran.EcartViseur.x * m_Racine.layout.width, -surEcran.EcartViseur.y * m_Racine.layout.height);
        }

        void MontrerRechargement(InfosPartie infos)
        {
            var commande = infos.PeuChargee && !infos.SansMunitions ? m_Jeu.Commandes.Trouver(Commandes.NomRecharger) : null;
            Voir(m_AideRecharger, infos.PeuChargee);
            Voir(m_IconeRecharger, commande != null);
            if (commande != null)
                m_IconeRecharger.Montrer(commande);
            m_TexteRecharger.text = infos.SansMunitions ? "Plus de munitions" : "Recharger";
        }

        /// <summary>Ce que le joueur porte, avec la touche pour s'en servir.</summary>
        void MontrerPorte(VisualElement ligne, IconeCommande icone, string nom, Label texte, string valeur)
        {
            Voir(ligne, valeur.Length > 0);
            if (valeur.Length == 0)
                return;
            texte.text = valeur;
            if (m_Jeu.Commandes.Trouver(nom) is { } commande)
                icone.Montrer(commande);
        }

        void MontrerAide(InfosPartie infos, bool fini)
        {
            var aide = infos.Aide.Length > 0 && infos.Reanimation < 0f && !fini;
            Voir(m_LigneAide, aide);
            if (aide)
            {
                var commande = m_Jeu.Commandes.Trouver(Commandes.NomUtiliser);
                if (commande != null)
                    m_IconeAide.Montrer(commande);
                m_TexteAide.text = infos.Aide;
                m_PrixAide.text = infos.Prix;
                m_PrixAide.EnableInClassList("aide__prix--cher", infos.TropCher);
            }
            Voir(m_Refus, infos.Refus.Length > 0);
            m_Refus.text = infos.Refus;
            Voir(m_ZoneReanimation, infos.Reanimation >= 0f);
            m_TexteReanimation.text = infos.TexteReanimation;
            Remplir(m_PleinReanimation, infos.Reanimation);
        }

        void MontrerSalon(ClientPartie client)
        {
            var salon = client.Round.Phase == PhaseRound.Salon;
            Voir(m_Salon, salon);
            if (!salon || !m_SalonARefaire && m_SalonOuvert == m_Jeu.Liaison.EstOuverte)
                return;
            m_SalonARefaire = false;
            m_SalonOuvert = m_Jeu.Liaison.EstOuverte;

            m_TitreSalon.text = m_Jeu.EstHote ? "Ta partie est ouverte" : "En attente de l'hôte";
            m_TexteSalon.text = m_Jeu.EstHote
                ? $"{Textes.AdressesHote(m_Jeu.Liaison.Reseau.Port)}\n{Textes.AidePareFeu}"
                : "La partie commence quand l'hôte la lance. En attendant, promène-toi.";
            var joueurs = new StringBuilder();
            var presents = 0;
            foreach (var fiche in client.Joueurs)
            {
                if (!fiche.Connecte)
                    continue;
                joueurs.Append(presents++ == 0 ? string.Empty : ", ").Append(fiche.Pseudo);
            }
            m_JoueursSalon.text = $"{presents}/{m_Monde.Contenu.reglages.joueursMaximum} joueurs : {joueurs}";

            m_ActionSalon.Clear();
            Voir(m_ActionSalon, m_Jeu.EstHote);
            if (!m_Jeu.EstHote)
                return;
            var touche = new IconeCommande();
            touche.Montrer("<Keyboard>/enter");
            m_ActionSalon.Add(touche);
            var texte = new Label("pour lancer la partie") { pickingMode = PickingMode.Ignore };
            texte.AddToClassList("petit");
            m_ActionSalon.Add(texte);
        }

        void RefaireSalon(FicheJoueur fiche) => m_SalonARefaire = true;

        void MontrerGain(int gain) => m_Gains.Ajouter(gain > 0 ? $"+{Textes.Nombre(gain)}" : $"−{Textes.Nombre(-gain)}")
            .EnableInClassList("gain--perte", gain < 0);

        void MontrerNouvelle(string texte) => m_Nouvelles.Ajouter(texte);

        void MontrerCoup(int degats, Vector3 direction) => m_Viseur.Blesser(direction);

        static void Voir(VisualElement element, bool visible) => element.EnableInClassList("cache", !visible);

        /// <summary>Un texte vide ne prend pas de place.</summary>
        static void Ecrire(Label label, string texte)
        {
            label.text = texte;
            Voir(label, texte.Length > 0);
        }

        /// <summary>Largeur par échelle : la mise en page n'est pas refaite.</summary>
        static void Remplir(VisualElement jauge, float part) => jauge.style.scale = new Scale(new Vector3(Mathf.Clamp01(part), 1f, 1f));
    }
}
