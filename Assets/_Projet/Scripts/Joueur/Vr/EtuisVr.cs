using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Ce que le joueur porte sur lui : pistolet à la hanche, fusil dans le dos, couteau sur la poitrine, munitions
    /// à la ceinture. Tout suit le buste, et se range du côté de la main d'arme.
    /// </summary>
    public sealed class EtuisVr
    {
        enum Place
        {
            Hanche,
            AutreHanche,
            Dos,
            AutreEpaule
        }

        readonly MondePartie m_Monde;
        readonly MesuresVr m_Mesures;
        readonly ReperesVr m_Reperes;
        readonly Place[] m_Places = new Place[FicheJoueur.Emplacements];

        public EtuisVr(MondePartie monde, MesuresVr mesures, ReperesVr reperes)
        {
            m_Monde = monde;
            m_Mesures = mesures;
            m_Reperes = reperes;
        }

        /// <summary>1 si la main d'arme est la droite, -1 pour un gaucher.</summary>
        float Cote => m_Monde.Options.gaucher ? -1f : 1f;

        /// <summary>Attribue une place à chaque arme. À appeler quand les armes ou les options peuvent avoir changé.</summary>
        public void Attribuer()
        {
            for (var i = 0; i < m_Places.Length; i++)
            {
                var donnees = m_Monde.Client.DonneesArme(i);
                if (donnees == null)
                    continue;
                var place = donnees.famille == FamilleArme.Pistolet ? Place.Hanche : Place.Dos;
                while (Prise(place, i))
                    place = (Place)(((int)place + 1) % 4);
                m_Places[i] = place;
            }
        }

        bool Prise(Place place, int avant)
        {
            for (var i = 0; i < avant; i++)
            {
                if (m_Places[i] == place && m_Monde.Client.DonneesArme(i) != null)
                    return true;
            }
            return false;
        }

        /// <summary>Éloignement d'une main par rapport à l'étui d'une arme : 0 au centre, 1 au bord de la zone.</summary>
        public float Ecart(int emplacement, Vector3 main) => Vector3.Distance(main, Centre(emplacement))
            / (m_Places[emplacement] is Place.Hanche or Place.AutreHanche ? m_Mesures.rayonHanche : m_Mesures.rayonDos);

        public float EcartCouteau(Vector3 main) => Vector3.Distance(main, Point(m_Mesures.couteau, Cote)) / m_Mesures.rayonCouteau;

        public float EcartPoche(Vector3 main) => Vector3.Distance(main, Poche(main)) / m_Mesures.rayonPoche;

        /// <summary>Centre de l'étui de cette arme, dans le monde.</summary>
        public Vector3 Centre(int emplacement) => m_Places[emplacement] switch
        {
            Place.Hanche => Point(m_Mesures.hanche, Cote),
            Place.AutreHanche => Point(m_Mesures.hanche, -Cote),
            Place.Dos => Point(m_Mesures.dos, Cote),
            _ => Point(m_Mesures.dos, -Cote)
        };

        /// <summary>Place de la grenade ou de l'équipement, dans le monde.</summary>
        public Vector3 Centre(PriseVr explosif) => Point(explosif == PriseVr.Grenade ? m_Mesures.grenade : m_Mesures.equipement, Cote);

        public float Ecart(PriseVr explosif, Vector3 main) => Vector3.Distance(main, Centre(explosif))
            / (explosif == PriseVr.Grenade ? m_Mesures.rayonGrenade : m_Mesures.rayonEquipement);

        public Vector3 CentreCouteau => Point(m_Mesures.couteau, Cote);

        /// <summary>Poche à munitions la plus proche d'une main.</summary>
        public Vector3 Poche(Vector3 main)
        {
            var droite = Point(m_Mesures.poche, 1f);
            var gauche = Point(m_Mesures.poche, -1f);
            return (droite - main).sqrMagnitude < (gauche - main).sqrMagnitude ? droite : gauche;
        }

        /// <summary>Dessine une arme au repos, sa poignée au centre de son étui.</summary>
        public void Ranger(int emplacement, ArmeVue vue)
        {
            var place = m_Places[emplacement];
            var cote = place is Place.Hanche or Place.Dos ? Cote : -Cote;
            var buste = m_Reperes.Rotation;
            // À la hanche, le canon vers le sol. Dans le dos, en travers, la crosse au-dessus de l'épaule.
            var rotation = buste * (place is Place.Hanche or Place.AutreHanche
                ? Quaternion.Euler(78f, 0f, 0f)
                : Quaternion.LookRotation(new Vector3(-cote * 0.42f, -1f, -0.06f), Vector3.back));
            var racine = vue.Modele.transform;
            var prise = Quaternion.Inverse(racine.rotation) * (vue.Modele.prise.position - racine.position);
            vue.Placer(Centre(emplacement) - rotation * prise, rotation);
        }

        /// <summary>Couteau dans son fourreau, le manche vers le haut.</summary>
        public void Ranger(ModeleCouteau couteau)
        {
            var rotation = m_Reperes.Rotation * Quaternion.LookRotation(new Vector3(-Cote * 0.15f, -1f, 0.05f), Vector3.forward);
            var racine = couteau.transform;
            var prise = Quaternion.Inverse(racine.rotation) * (couteau.prise.position - racine.position);
            racine.SetPositionAndRotation(CentreCouteau - rotation * prise, rotation);
        }

        Vector3 Point(Vector3 mesure, float cote)
        {
            mesure.x *= cote;
            if (m_Monde.Options.assis)
                mesure += m_Mesures.decalageAssis;
            return m_Reperes.Point(mesure);
        }
    }
}
