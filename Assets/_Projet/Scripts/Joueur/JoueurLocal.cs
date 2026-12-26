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

        /// <summary>Une arme vient d'être achetée : la prendre en main.</summary>
        protected abstract void Prendre(int emplacement);

        void Repondre(ReponseServeur reponse, int objet, int emplacement)
        {
            if (reponse == ReponseServeur.Accepte && Monde.Map.Definition.objets[objet].type == ObjetMap.ArmeMurale)
                Prendre(emplacement);
        }
    }
}
