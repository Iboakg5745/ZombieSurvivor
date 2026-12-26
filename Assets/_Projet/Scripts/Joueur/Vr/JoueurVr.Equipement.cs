using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    // Grenade et équipement pris sur soi puis lancés d'un vrai geste, gestes à maintenir, repères.
    public sealed partial class JoueurVr
    {
        /// <summary>Durée d'appui sur le joystick qui agit sur la lampe au lieu de poser un repère.</summary>
        const float k_AppuiLampe = 0.45f;

        float m_AppuiClic = -1f;

        /// <summary>Un bras dans une pièce va moins vite qu'un vrai lancer : la grenade part un peu plus fort que la main.</summary>
        const float k_ForceLancer = 1.6f;
        const float k_PeriodeTic = 0.15f;

        readonly ExplosifTenu[] m_Explosifs = new ExplosifTenu[4];
        MainVr m_MainMaintien;
        float m_ProchainTic;

        void PreparerExplosifs()
        {
            for (var i = 0; i < m_Explosifs.Length; i++)
                m_Explosifs[i] = new ExplosifTenu(Monde, transform);
        }

        ObjetTenu Explosif(PriseVr prise) => prise switch
        {
            PriseVr.Grenade => ObjetTenu.Grenade,
            PriseVr.Equipement when EquipementPorte is { } genre => ObjetsTenus.DuProjectile((int)genre),
            _ => ObjetTenu.Rien
        };

        bool Porte(PriseVr prise) => prise == PriseVr.Grenade ? Monde.Client.Moi.Grenades > 0 : EquipementPorte != null;

        /// <summary>Ouvre la main. Au-dessus de sa place, ou sans élan pour une grenade, la chose y retourne.</summary>
        void Lancer(MainVr main)
        {
            var prise = main.Tient;
            main.Tient = PriseVr.Rien;
            var genre = prise == PriseVr.Grenade ? GenreProjectile.Grenade : EquipementPorte;
            var geste = Origine.transform.rotation * main.Vitesse;
            if (genre is not { } lance || m_Etuis.Ecart(prise, main.Monde.position) < 1f
                || prise == PriseVr.Grenade && geste.magnitude < m_Mesures.vitesseLancer)
                return;
            if (Monde.Client.Lancer(lance, main.Monde.position, geste * k_ForceLancer + m_Locomotion.Vitesse))
                Vibrations.Vibrer(main.Gauche, 0.4f, 0.04f);
        }

        /// <summary>Montre la grenade et l'équipement dans les mains, sinon à leur place sur le joueur.</summary>
        void RangerExplosifs()
        {
            for (var i = 0; i < m_Mains.Length; i++)
                m_Explosifs[i].Montrer(EnVie ? Explosif(m_Mains[i].Tient) : ObjetTenu.Rien, m_Mains[i].Monde.position, m_Mains[i].Monde.rotation);
            Ranger(m_Explosifs[2], PriseVr.Grenade);
            Ranger(m_Explosifs[3], PriseVr.Equipement);

            void Ranger(ExplosifTenu explosif, PriseVr prise)
            {
                var visible = EnVie && Porte(prise) && m_Mains[0].Tient != prise && m_Mains[1].Tient != prise;
                explosif.Montrer(visible ? Explosif(prise) : ObjetTenu.Rien, m_Etuis.Centre(prise), m_Buste.Rotation);
            }
        }

        /// <summary>Poursuit le geste commencé par une main, tant que la poignée reste serrée devant la même chose.</summary>
        void Maintenir(double heure, float dt)
        {
            if (m_MainMaintien == null)
                return;
            var proche = m_Proches[m_MainMaintien.Gauche ? 0 : 1];
            var tient = m_MainMaintien.Serree && m_MainMaintien.Libre && proche.Existe;
            if (Actions.Utiliser(proche, false, tient, DerniereArme, heure))
                Vibrations.Vibrer(m_MainMaintien.Gauche, 0.8f, 0.08f);
            m_ProchainTic -= dt;
            if (tient && Actions.Avancement > 0f && m_ProchainTic <= 0f)
            {
                m_ProchainTic = k_PeriodeTic;
                Vibrations.Vibrer(m_MainMaintien.Gauche, 0.1f + 0.25f * Actions.Avancement, 0.02f);
            }
            if (!tient)
                m_MainMaintien = null;
        }

        /// <summary>Clic du joystick de la main d'arme : bref, il pose un repère ; tenu, il allume ou éteint la lampe.</summary>
        void Cliquer(float dt)
        {
            if (MainArme.DebutClic)
                m_AppuiClic = 0f;
            else if (m_AppuiClic < 0f)
                return;
            else if (!MainArme.ClicTenu)
            {
                m_AppuiClic = -1f;
                Marquer();
            }
            else if ((m_AppuiClic += dt) > k_AppuiLampe)
            {
                m_AppuiClic = -1f;
                BasculerLampe();
                Vibrations.Vibrer(MainArme.Gauche, 0.5f, 0.05f);
            }
        }

        /// <summary>Montre aux autres ce que vise l'arme, ou ce que le joueur regarde.</summary>
        void Marquer()
        {
            if (m_Tenue.Poignee != null)
                Actions.Marquer(Canon(m_Tenue.Vue.Modele.bouche.position), m_Tenue.Vue.Modele.bouche.forward);
            else
                Actions.Marquer(Tete.position, Tete.rotation * Vector3.forward);
            Vibrations.Vibrer(MainArme.Gauche, 0.3f, 0.03f);
        }

        /// <summary>L'image s'éteint puis le joueur est en bas : la caméra d'un joueur VR ne bouge jamais toute seule.</summary>
        protected override void Glisser(Vector3 arrivee, float lacet)
        {
            m_Voile.Fondre();
            Placer(arrivee, lacet);
        }
    }
}
