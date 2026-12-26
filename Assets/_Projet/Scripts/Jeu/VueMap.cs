using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// La map telle que l'équipe l'a transformée : portes, lumières, brouillard, leviers, caisse surprise, planches, pièges,
    /// établi, marchand. Ne fait que montrer l'état donné par le serveur.
    /// </summary>
    public sealed class VueMap
    {
        const float k_DegresParSeconde = 40f;
        const float k_DureeNappe = 5f;

        const float k_FondDeCaisse = -0.55f;
        const float k_ArmesPendantTirage = 22f;
        const float k_VolFusee = 2.5f;
        const float k_EntreDeuxBouffees = 0.04f;

        const float k_EntreDeuxObus = 0.35f;
        const float k_PorteeMortier = 90f;
        const float k_DureeSonPiege = 1.9f;
        const float k_PorteePiege = 24f;

        sealed class Vue
        {
            public int Numero;
            public ObjetMap Objet;
            public ObjetAnime Anime;
            public Presentoir Presentoir;

            /// <summary>Coups que le mortier doit encore montrer.</summary>
            public int Coups;

            /// <summary>Heure du prochain effet répété : coup, bouffée ou étincelle. Puis celle du prochain son.</summary>
            public double ProchainEffet;
            public double ProchainSon;
        }

        readonly MondePartie m_Monde;
        readonly MapChargee m_Map;
        readonly List<Vue> m_Vues = new();
        readonly Vue[] m_ParNumero;
        float m_Nappe;

        public VueMap(MondePartie monde, MapChargee map)
        {
            m_Monde = monde;
            m_Map = map;
            var objets = map.Definition.objets;
            m_ParNumero = new Vue[objets.Length];
            for (var i = 0; i < objets.Length; i++)
            {
                SuivrePorte(i); // elle a pu s'ouvrir avant notre arrivée, ou pendant le chargement
                var ancre = map.AncreObjet(i);
                var anime = ancre != null ? ancre.GetComponentInParent<ObjetAnime>() : null;
                if (anime == null)
                    continue;
                var vue = m_ParNumero[i] = new Vue { Numero = i, Objet = objets[i], Anime = anime, Presentoir = new Presentoir(monde, ancre) };
                m_Vues.Add(vue);
                Montrer(vue, true);
            }
            map.Alimenter(monde.Client.Monde.Courant);
            monde.Client.ObjetChange += Changer;
            monde.Client.MondeChange += ToutRevoir;
            monde.Client.Reponse += Repondre;
        }

        /// <summary>Anime ce qui tourne, monte, tire ou crépite. Une fois par image.</summary>
        public void Afficher(double heure, float dt)
        {
            var serveur = m_Monde.Client.HeureServeur(heure);
            AvancerNappe(serveur, dt);
            foreach (var vue in m_Vues)
            {
                var etat = m_Monde.Client.Monde.Objets[vue.Numero];
                switch (vue.Objet.type)
                {
                    case ObjetMap.Caisse:
                        AnimerCaisse(vue, etat, serveur);
                        break;
                    case ObjetMap.Atout:
                    case ObjetMap.Marchand:
                    case ObjetMap.Etabli:
                        vue.Presentoir.Racine.Rotate(0f, k_DegresParSeconde * dt, 0f);
                        break;
                    case ObjetMap.Mortier when vue.Coups > 0 && serveur >= vue.ProchainEffet:
                        Tirer(vue, serveur);
                        break;
                    case ObjetMap.Piege when etat.Etat == (byte)EtatMachine.Active:
                        Crepiter(vue, serveur);
                        break;
                }
            }
        }

        void AvancerNappe(double serveur, float dt)
        {
            var voulue = serveur < m_Monde.Client.Monde.FinBrouillard ? 1f : 0f;
            if (Mathf.Approximately(m_Nappe, voulue))
                return;
            m_Nappe = Mathf.MoveTowards(m_Nappe, voulue, dt / k_DureeNappe);
            m_Map.Embrumer(Mathf.SmoothStep(0f, 1f, m_Nappe), m_Monde.Contenu.reglages.epaisseurBrouillard);
        }

        /// <summary>Un coup de mortier : recul, flamme et fumée. Le tube revient seul.</summary>
        void Tirer(Vue vue, double serveur)
        {
            vue.Coups--;
            vue.ProchainEffet = serveur + k_EntreDeuxObus;
            vue.Anime.Bouger(true, true);
            vue.Anime.Bouger(false);
            var bouche = vue.Anime.Ancre.position + Vector3.up * 0.2f;
            m_Monde.Effets.Souffle(bouche, Vector3.up, 0.6f);
            m_Monde.Sons.Jouer(m_Monde.Contenu.sons.mortier, bouche, 1f, k_PorteeMortier, 0.05f);
        }

        void Crepiter(Vue vue, double serveur)
        {
            if (serveur >= vue.ProchainSon)
            {
                vue.ProchainSon = serveur + k_DureeSonPiege;
                m_Monde.Sons.Jouer(m_Monde.Contenu.sons.pieges, vue.Anime.transform.position + Vector3.up, 0.8f, k_PorteePiege, 0f);
            }
            if (serveur < vue.ProchainEffet)
                return;
            vue.ProchainEffet = serveur + Random.Range(0.04f, 0.18f);
            m_Monde.Effets.Etinceler(vue.Anime.transform.TransformPoint(Random.Range(-1.3f, 1.3f), Random.Range(0.2f, 1f), Random.Range(-0.7f, 0.7f)), 4);
        }

        void AnimerCaisse(Vue vue, in EtatObjet etat, double serveur)
        {
            var reglages = m_Monde.Contenu.reglages;
            var reste = (float)(etat.Echeance - serveur);
            float hauteur;
            switch ((EtatCaisse)etat.Etat)
            {
                case EtatCaisse.Tirage:
                    var part = 1f - Mathf.Clamp01(reste / reglages.dureeTirage);
                    hauteur = Mathf.Lerp(k_FondDeCaisse, 0f, part * 1.5f);
                    // Les armes défilent vite, puis de plus en plus lentement.
                    vue.Presentoir.Arme((int)(Mathf.Pow(part, 0.55f) * k_ArmesPendantTirage) % m_Monde.Contenu.armes.armes.Length);
                    break;
                case EtatCaisse.Proposee:
                    hauteur = Mathf.Lerp(k_FondDeCaisse, 0f, reste / (reglages.dureeOffre * 0.5f)); // redescend quand le temps presse
                    vue.Presentoir.Arme(etat.Valeur);
                    break;
                case EtatCaisse.Depart:
                    var temps = Mathf.Max(0f, reglages.dureeDepart - reste);
                    hauteur = k_FondDeCaisse + 5f * temps * temps;
                    vue.Presentoir.Projectile(GenreProjectile.Obus);
                    if (temps < k_VolFusee && serveur >= vue.ProchainEffet)
                    {
                        vue.ProchainEffet = serveur + k_EntreDeuxBouffees;
                        m_Monde.Effets.Fumer(vue.Presentoir.Racine.position + Vector3.down * 0.2f, 0.16f);
                    }
                    break;
                default:
                    vue.Presentoir.Rien();
                    return;
            }
            vue.Presentoir.Racine.localPosition = new Vector3(0f, hauteur, 0f);
        }

        void SuivrePorte(int numero)
        {
            if (m_Map.Definition.objets[numero].type == ObjetMap.Porte && m_Monde.Client.Monde.Objets[numero].Etat == EtatObjet.Fait)
                m_Map.Ouvrir(numero);
        }

        void ToutRevoir()
        {
            m_Map.Alimenter(m_Monde.Client.Monde.Courant);
            foreach (var vue in m_Vues)
                Montrer(vue, false);
        }

        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse == ReponseServeur.Accepte && objet >= 0 && m_ParNumero[objet]?.Objet.type == ObjetMap.Forge)
                m_Monde.Effets.Etinceler(m_ParNumero[objet].Anime.Ancre.position, 24);
        }

        void Changer(int numero, EtatObjet avant)
        {
            SuivrePorte(numero);
            var vue = m_ParNumero[numero];
            if (vue == null)
                return;
            var etat = m_Monde.Client.Monde.Objets[numero].Etat;
            switch (vue.Objet.type)
            {
                case ObjetMap.Barricade:
                    for (var planche = etat; planche < avant.Etat; planche++)
                        m_Monde.Effets.Briser(vue.Anime.Element(planche));
                    break;
                case ObjetMap.Mortier when avant.Etat == (byte)EtatMachine.Prete && etat != avant.Etat:
                    vue.Coups = m_Monde.Contenu.reglages.obusMortier;
                    vue.ProchainEffet = 0d;
                    break;
                case ObjetMap.Caisse when (avant.Etat == (byte)EtatCaisse.Absente) != (etat == (byte)EtatCaisse.Absente):
                case ObjetMap.Marchand when avant.Etat != etat:
                    m_Monde.Effets.Nuage(vue.Anime.Ancre.position, 1f);
                    break;
            }
            Montrer(vue, false);
        }

        void Montrer(Vue vue, bool aussitot)
        {
            var monde = m_Monde.Client.Monde;
            var etat = monde.Objets[vue.Numero];
            var fait = etat.Etat == EtatObjet.Fait;
            var alimente = monde.Courant || !vue.Objet.courant;
            var (anime, presentoir) = (vue.Anime, vue.Presentoir);
            switch (vue.Objet.type)
            {
                case ObjetMap.Interrupteur:
                    anime.Bouger(fait, aussitot);
                    anime.Allumer(monde.Courant);
                    break;
                case ObjetMap.Levier:
                    anime.Bouger(fait, aussitot);
                    anime.Allumer(fait);
                    break;
                case ObjetMap.Caisse:
                    var ouverte = etat.Etat >= (byte)EtatCaisse.Tirage;
                    anime.Montrer(etat.Etat != (byte)EtatCaisse.Absente);
                    anime.Bouger(ouverte, aussitot);
                    anime.Allumer(ouverte);
                    break;
                case ObjetMap.Atout:
                    anime.Allumer(alimente);
                    presentoir.Atout(m_Monde.Contenu.reglages.NumeroAtout(vue.Objet.atout), alimente);
                    break;
                case ObjetMap.Forge:
                    anime.Allumer(alimente);
                    break;
                case ObjetMap.Piege:
                    anime.Bouger(etat.Etat != (byte)EtatMachine.Prete, aussitot);
                    anime.Allumer(etat.Etat == (byte)EtatMachine.Active);
                    break;
                case ObjetMap.Barricade:
                    anime.Montrer(etat.Etat);
                    break;
                case ObjetMap.Etabli:
                    anime.Allumer(fait);
                    var equipement = Equipements.Lire(vue.Objet.fabrique);
                    if (fait && equipement == GenreEquipement.Aucun)
                        presentoir.Arme(m_Monde.Contenu.armes.Numero(vue.Objet.fabrique));
                    else
                        presentoir.Equipement(fait ? equipement : GenreEquipement.Aucun);
                    presentoir.Racine.localPosition = Vector3.up * 0.15f;
                    break;
                case ObjetMap.Composant:
                    anime.Montrer(!fait);
                    break;
                case ObjetMap.Marchand:
                    anime.Montrer(fait);
                    anime.Allumer(fait);
                    MontrerMarchandise(presentoir, etat, fait);
                    break;
            }
        }

        static void MontrerMarchandise(Presentoir presentoir, in EtatObjet etat, bool present)
        {
            if (!present)
                presentoir.Rien();
            else if (etat.Valeur == (byte)OffreMarchand.Arme)
                presentoir.Arme(etat.Detail);
            else if (etat.Valeur == (byte)OffreMarchand.Atout)
                presentoir.Atout(etat.Detail, true);
            else
                presentoir.Equipement((GenreEquipement)etat.Detail);
        }
    }
}
