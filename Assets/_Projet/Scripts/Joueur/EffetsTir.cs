using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Ce qui se voit et s'entend quand un joueur tire ou frappe : le joueur de ce PC comme les autres.</summary>
    public sealed class EffetsTir
    {
        const float k_PorteeSonTir = 90f;
        const float k_PorteeSonImpact = 18f;

        readonly MondePartie m_Monde;

        public EffetsTir(MondePartie monde) => m_Monde = monde;

        /// <param name="vitesse">Vitesse du tireur : la douille part avec lui.</param>
        public void Tirer(DonneesArme donnees, ArmeVue arme, TirJoueur tir, Vector3 vitesse)
        {
            for (var i = 0; i < tir.Nombre; i++)
            {
                var touche = tir.Touches[i];
                var point = tir.Origine + tir.Direction * touche.Distance;
                m_Monde.Ennemis.Tressaillir(touche, tir.Direction);
                m_Monde.Effets.ImpactChair(point, tir.Direction, touche.Zone == ZoneCorps.Tete);
                m_Monde.Sons.Jouer(m_Monde.Contenu.sons.impactsChair, point, 0.7f, k_PorteeSonImpact);
            }

            float distance;
            if (tir.Nombre > 0 && tir.Nombre >= donnees.penetration)
                distance = tir.Touches[tir.Nombre - 1].Distance;
            else
            {
                distance = Arret(tir.Origine, tir.Direction, donnees.portee, out var normale);
                if (distance < donnees.portee)
                {
                    var point = tir.Origine + tir.Direction * distance;
                    m_Monde.Effets.ImpactDecor(point, normale);
                    m_Monde.Sons.Jouer(m_Monde.Contenu.sons.impactsDecor, point, 0.5f, k_PorteeSonImpact);
                }
            }

            // La traînée part du canon dessiné et rejoint le vrai point d'arrivée.
            var bouche = arme.Modele.bouche.position;
            var trajet = tir.Origine + tir.Direction * distance - bouche;
            m_Monde.Effets.Tir(donnees, arme.Modele.bouche, trajet.sqrMagnitude > 0.01f ? trajet.normalized : tir.Direction, trajet.magnitude);
            m_Monde.Sons.Jouer(donnees.sonTir, bouche, 1f, k_PorteeSonTir, 0.03f);
            arme.Tirer();
            if (donnees.mecanisme == Mecanisme.ChargeurAmovible)
                m_Monde.Effets.Douille(arme.Modele, vitesse);
        }

        /// <summary>Coup de couteau qui touche.</summary>
        public void Frapper(TirJoueur coup)
        {
            for (var i = 0; i < coup.Nombre; i++)
            {
                var touche = coup.Touches[i];
                var point = coup.Origine + coup.Direction * touche.Distance;
                m_Monde.Ennemis.Tressaillir(touche, coup.Direction);
                m_Monde.Effets.ImpactChair(point, coup.Direction, touche.Zone == ZoneCorps.Tete);
                m_Monde.Sons.Jouer(m_Monde.Contenu.sons.couteauTouche, point, 0.9f, k_PorteeSonImpact);
            }
        }

        /// <summary>Distance jusqu'au décor le long d'une ligne, ou <paramref name="portee"/> s'il n'y a rien.</summary>
        public static float Arret(Vector3 origine, Vector3 direction, float portee, out Vector3 normale)
        {
            normale = default;
            if (!Physics.Raycast(origine, direction, out var decor, portee, Couches.MasqueMap, QueryTriggerInteraction.Ignore))
                return portee;
            normale = decor.normal;
            return decor.distance;
        }
    }
}
