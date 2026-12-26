using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Les autres joueurs : leur corps, ce qu'ils tiennent, leurs tirs et leurs pas.</summary>
    public sealed class VueJoueurs
    {
        const float k_VolumePas = 0.6f;

        sealed class Vue
        {
            public CorpsJoueur Corps;
            public ModeleCouteau Couteau;
            public BruitsDePas Pas;

            /// <summary>Une par arme du catalogue, créée la première fois qu'il la tient.</summary>
            public ArmeVue[] Armes;
            public ExplosifTenu Gauche;
            public ExplosifTenu Droite;
            public bool Visible;
        }

        readonly MondePartie m_Monde;
        readonly Transform m_Racine;
        readonly List<Vue> m_Vues = new();

        public VueJoueurs(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Racine = racine;
            monde.Client.TirVu += MontrerTir;
        }

        /// <summary>Place tous les autres joueurs. Une fois par image.</summary>
        public void Afficher(double heure, float dt)
        {
            var client = m_Monde.Client;
            for (var i = 0; i < client.Joueurs.Count; i++)
            {
                if (i == client.Numero)
                    continue;
                var vue = VueDe(i);
                var fiche = client.Joueurs[i];
                var visible = client.Pose(i, heure, out var pose) && fiche.EnVie;
                if (visible)
                    Placer(vue, fiche, pose, dt);
                if (vue.Visible == visible)
                    continue;
                vue.Visible = visible;
                vue.Corps.gameObject.SetActive(visible);
                if (!visible)
                    Desarmer(vue);
            }
        }

        /// <summary>Point au-dessus de la tête d'un joueur, pour son nom. Faux s'il n'est pas visible.</summary>
        public bool Sommet(int numero, out Vector3 point)
        {
            var visible = numero < m_Vues.Count && m_Vues[numero] is { Visible: true };
            point = visible ? m_Vues[numero].Corps.Sommet.position : default;
            return visible;
        }

        void Placer(Vue vue, FicheJoueur fiche, in PoseJoueur pose, float dt)
        {
            vue.Corps.Appliquer(pose, fiche.Situation == SituationJoueur.ATerre, dt);
            vue.Pas.Avancer(pose.Pieds, pose.Posture, k_VolumePas);

            // L'arme de la pose est celle de la main droite, ou de la gauche si la droite n'en tient pas.
            var droite = Arme(vue, fiche, pose.TenuDroite);
            var gauche = Arme(vue, fiche, pose.TenuGauche);
            var principale = droite ?? gauche;
            foreach (var arme in vue.Armes)
                arme?.Montrer(arme == droite || arme == gauche);
            if (principale != null)
                principale.Placer(pose.Pieds + pose.Arme, pose.RotationArme);
            if (gauche != null && gauche != principale)
                Accrocher(gauche, vue.Corps.Paume(true));
            Suivre(droite, fiche, pose.TenuDroite, dt);
            Suivre(gauche, fiche, pose.TenuGauche, dt);
            Munitions(vue, principale, pose);

            var couteauGauche = pose.TenuGauche == ObjetTenu.Couteau;
            var couteau = couteauGauche || pose.TenuDroite == ObjetTenu.Couteau;
            vue.Couteau.gameObject.SetActive(couteau);
            if (couteau)
            {
                var paume = vue.Corps.Paume(couteauGauche);
                TenueArme.Accrocher(vue.Couteau, new Pose(paume.position, paume.rotation));
            }
            vue.Gauche.Montrer(pose.TenuGauche, vue.Corps.Paume(true).position, pose.RotationGauche);
            vue.Droite.Montrer(pose.TenuDroite, vue.Corps.Paume(false).position, pose.RotationDroite);
        }

        ArmeVue Arme(Vue vue, FicheJoueur fiche, ObjetTenu objet)
        {
            var emplacement = objet.Emplacement();
            return emplacement < 0 || fiche.Armes[emplacement].EstVide ? null : Arme(vue, fiche.Armes[emplacement].Arme);
        }

        ArmeVue Arme(Vue vue, int numero)
        {
            var donnees = m_Monde.Contenu.armes[numero];
            return donnees == null ? null : vue.Armes[numero] ??= new ArmeVue(donnees, m_Racine);
        }

        static void Suivre(ArmeVue arme, FicheJoueur fiche, ObjetTenu objet, float dt) =>
            arme?.Suivre(fiche.Armes[objet.Emplacement()], dt);

        static void Accrocher(ArmeVue arme, Transform paume)
        {
            var racine = arme.Modele.transform;
            var prise = arme.Modele.prise;
            var rotation = paume.rotation * Quaternion.Inverse(Quaternion.Inverse(racine.rotation) * prise.rotation);
            arme.Placer(paume.position - rotation * racine.InverseTransformPoint(prise.position), rotation);
        }

        /// <summary>Chargeur ou lame-chargeur dans la main libre pendant un rechargement.</summary>
        static void Munitions(Vue vue, ArmeVue arme, in PoseJoueur pose)
        {
            if (arme == null)
                return;
            var gauche = pose.TenuGauche == ObjetTenu.Munitions;
            if (!gauche && pose.TenuDroite != ObjetTenu.Munitions)
            {
                arme.RangerMunitions();
                return;
            }
            var paume = vue.Corps.Paume(gauche);
            arme.MontrerMunitions(paume.position, arme.Modele.transform.rotation);
        }

        static void Desarmer(Vue vue)
        {
            vue.Couteau.gameObject.SetActive(false);
            vue.Gauche.Cacher();
            vue.Droite.Cacher();
            foreach (var arme in vue.Armes)
                arme?.Montrer(false);
        }

        void MontrerTir(byte tireur, TirJoueur tir)
        {
            if (tir.Arme == TirJoueur.Couteau)
            {
                m_Monde.Tirs.Frapper(tir);
                return;
            }
            var arme = Arme(VueDe(tireur), tir.Arme);
            if (arme == null)
                return;
            if (!arme.Modele.gameObject.activeSelf)
                arme.Placer(tir.Origine, Quaternion.LookRotation(tir.Direction)); // pas encore affichée : l'effet part d'où il a tiré
            m_Monde.Tirs.Tirer(arme.Donnees, arme, tir, Vector3.zero);
        }

        Vue VueDe(int numero)
        {
            while (m_Vues.Count <= numero)
                m_Vues.Add(null);
            return m_Vues[numero] ??= Creer(numero);
        }

        Vue Creer(int numero)
        {
            var vue = new Vue
            {
                Corps = Object.Instantiate(m_Monde.Contenu.corps, m_Racine),
                Couteau = Object.Instantiate(m_Monde.Contenu.couteau, m_Racine),
                Pas = new BruitsDePas(m_Monde.Sons, m_Monde.Contenu.sons),
                Armes = new ArmeVue[m_Monde.Contenu.armes.armes.Length],
                Gauche = new ExplosifTenu(m_Monde, m_Racine),
                Droite = new ExplosifTenu(m_Monde, m_Racine)
            };
            vue.Corps.Preparer(false, numero);
            vue.Corps.gameObject.SetActive(false);
            vue.Couteau.gameObject.SetActive(false);
            return vue;
        }
    }
}
