using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Le joueur de ce PC pendant une partie, sur écran plat ou en VR. On passe de l'un à l'autre en remplaçant
    /// cet objet : la partie, elle, continue.
    /// </summary>
    public abstract class JoueurLocal : MonoBehaviour
    {
        const float k_PorteeSouffle = 18f;

        protected MondePartie Monde { get; private set; }
        protected OrigineJoueur Origine { get; private set; }
        protected ReglagesJoueur Reglages => Monde.Contenu.joueur;
        protected CorpsJoueur Corps { get; private set; }

        public ActionsJoueur Actions { get; private set; }

        /// <summary>Emplacement de l'arme en main, ou -1.</summary>
        public int Emplacement { get; protected set; } = -1;

        /// <summary>Arme en main, ou la dernière tenue si les mains sont vides : celle à reprendre en changeant de mode.</summary>
        public virtual int DerniereArme => Emplacement;

        /// <summary>Ce que le joueur peut utiliser ici, à montrer dans l'aide.</summary>
        public Interaction Interaction { get; protected set; }

        /// <summary>
        /// Dos du poignet de la main libre, où afficher la montre en VR : +Z sort du bras, +Y vers le haut du texte.
        /// Null sur écran plat.
        /// </summary>
        public virtual Transform Poignet => null;

        public abstract Vector3 Pieds { get; }

        /// <summary>Lampe de poitrine allumée. La nuit est noire : elle l'est dès le début.</summary>
        public bool Lampe { get; private set; } = true;

        public void BasculerLampe() => Lampe = !Lampe;

        /// <summary>Direction du corps, en degrés.</summary>
        public abstract float Lacet { get; }

        /// <summary>Vrai s'il est sur la map avec un corps et des armes. Sinon, il se promène en spectateur invisible.</summary>
        public bool EnVie => Monde.Client.Moi.EnVie;
        protected bool Debout => Monde.Client.Moi.Situation == SituationJoueur.Debout;
        protected bool ATerre => Monde.Client.Moi.Situation == SituationJoueur.ATerre;

        /// <summary>Prépare le joueur. À appeler une fois, juste après sa création.</summary>
        /// <param name="arme">Emplacement de l'arme qu'il tenait dans l'autre mode, ou -1.</param>
        public void Entrer(MondePartie monde, OrigineJoueur origine, Vector3 pieds, float lacet, int arme = -1)
        {
            Monde = monde;
            Origine = origine;
            Emplacement = arme;
            Actions = new ActionsJoueur(monde);
            Corps = Instantiate(monde.Contenu.corps, transform);
            Corps.Preparer(true, monde.Client.Numero);
            monde.Client.Reponse += Repondre;
            Installer();
            Placer(pieds, lacet);
        }

        protected virtual void OnDestroy()
        {
            if (Monde != null)
                Monde.Client.Reponse -= Repondre;
        }

        /// <summary>Crée ce qui est propre à ce mode : collisions, armes, mains.</summary>
        protected abstract void Installer();

        /// <summary>Déplacement décidé par le serveur : apparition, nouveau round.</summary>
        public abstract void Placer(Vector3 pieds, float lacet);

        /// <summary>Déplacement et actions d'une image, après la lecture des messages du serveur.</summary>
        /// <param name="actif">Faux quand un menu est ouvert : le joueur ne fait plus rien, mais reste vivant.</param>
        public abstract void Avancer(double heure, float dt, bool actif);

        /// <summary>Place la caméra, l'arme et le corps, puis renvoie la pose à montrer aux autres.</summary>
        public abstract PoseJoueur Montrer(double heure, float dt);

        /// <summary>Un ennemi vient de toucher ce joueur.</summary>
        public virtual void Blesser(int degats, Vector3 direction) =>
            Monde.Sons.Jouer(Monde.Contenu.sons.blessures, Pieds + Vector3.up * 1.4f, 0.8f);

        /// <summary>Une explosion vient de se produire ici : plus elle est proche, plus le joueur la sent.</summary>
        public void Ebranler(Vector3 centre)
        {
            var force = 1f - Vector3.Distance(centre, Pieds) / k_PorteeSouffle;
            if (force > 0f)
                Trembler(force);
        }

        /// <param name="force">De 0 à 1.</param>
        protected abstract void Trembler(float force);

        /// <summary>Une arme vient d'être achetée ou ramassée : la prendre en main.</summary>
        protected abstract void Prendre(int emplacement);

        /// <summary>Une tyrolienne emmène le joueur jusqu'à ce point.</summary>
        protected abstract void Glisser(Vector3 arrivee, float lacet);

        /// <summary>Vitesse d'un lancer, selon la chose lancée. Une mine se pose devant soi, une grenade part loin.</summary>
        protected static float VitesseLancer(GenreProjectile genre) => genre switch
        {
            GenreProjectile.Grenade => 14f,
            GenreProjectile.Leurre => 9f,
            _ => 3.5f
        };

        /// <summary>Équipement porté, sous la forme qu'il prend une fois lancé. Null si le joueur n'en a pas.</summary>
        protected GenreProjectile? EquipementPorte => Monde.Client.Moi.Equipement switch
        {
            GenreEquipement.Leurre => GenreProjectile.Leurre,
            GenreEquipement.Mine => GenreProjectile.Mine,
            _ => null
        };

        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse != ReponseServeur.Accepte)
                return;
            if (emplacement >= 0)
                Prendre(emplacement);
            var definition = objet >= 0 ? Monde.Map.Definition.objets[objet] : null;
            if (definition?.type == ObjetMap.Tyrolienne)
                Glisser(definition.arrivee.Monde, definition.arrivee.rotation);
        }
    }
}
