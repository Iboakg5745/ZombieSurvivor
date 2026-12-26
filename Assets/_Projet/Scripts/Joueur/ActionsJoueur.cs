using System;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Tirer, poignarder, acheter, ramasser, réanimer : les actions du joueur de ce PC, communes à la VR et à l'écran plat.
    /// L'effet se voit tout de suite, la demande part au serveur, qui décide.
    /// </summary>
    public sealed class ActionsJoueur
    {
        /// <summary>Le serveur peut avoir refusé une réanimation, par exemple trop loin : on redemande après ce temps.</summary>
        const double k_NouvelleDemande = 0.5d;

        /// <summary>Un second appui aussi proche est un rebond : il achèterait des munitions pour l'arme à peine reçue.</summary>
        const double k_EntreDeuxAchats = 0.5d;

        /// <summary>Une porte est large et cache son propre centre. Une arme au mur doit être vraiment visible.</summary>
        const float k_MargePorte = 1.2f;
        const float k_MargeArme = 0.12f;
        const float k_MargeSol = 0.25f;
        const float k_HauteurAuSol = 0.1f;
        const float k_EcartVertical = 2f;

        readonly MondePartie m_Monde;
        readonly TirJoueur m_Tir = new();
        int m_Reanime = -1;
        double m_DerniereDemande;
        double m_DernierAchat = double.NegativeInfinity;

        /// <summary>Un de mes coups a touché cette zone : retour à l'écran ou dans la manette.</summary>
        public event Action<ZoneCorps> Touche;

        public ActionsJoueur(MondePartie monde) => m_Monde = monde;

        /// <summary>Tire si l'arme le permet, et montre tout ce qui se voit et s'entend.</summary>
        /// <param name="yeux">Position des yeux : une arme passée à travers un mur ne tire pas de l'autre côté.</param>
        /// <param name="origine">Départ de la balle : le canon en VR, l'œil sur écran plat.</param>
        /// <param name="direction">Direction normalisée.</param>
        /// <param name="vitesse">Vitesse du joueur.</param>
        public bool Tirer(int emplacement, Vector3 yeux, Vector3 origine, Vector3 direction, ArmeVue arme, Vector3 vitesse, double heure)
        {
            var client = m_Monde.Client;
            if (!client.PeutTirer(emplacement, heure))
                return false;

            var donnees = client.DonneesArme(emplacement);
            Viser(origine, direction);
            m_Monde.Ennemis.Toucher(origine, direction, EffetsTir.Arret(origine, direction, donnees.portee, out _), donnees.penetration, m_Tir);
            if (!m_Monde.Map.LigneDeVue(yeux, origine))
                RetirerLesCaches(yeux);
            if (!client.Tirer(emplacement, m_Tir, heure))
                return false;

            m_Monde.Tirs.Tirer(donnees, arme, m_Tir, vitesse);
            for (var i = 0; i < m_Tir.Nombre; i++)
                Touche?.Invoke(m_Tir.Touches[i].Zone);
            return true;
        }

        public bool PeutPoignarder(double heure) =>
            m_Monde.Client.PeutPoignarder(heure, m_Monde.Contenu.reglages.intervalleCouteau);

        /// <summary>Coup de couteau le long d'une ligne. Faux si rien n'est touché.</summary>
        /// <param name="marge">Largeur du coup, en mètres : grande au clavier, fine en VR.</param>
        public bool Poignarder(Vector3 origine, Vector3 direction, float portee, float marge, double heure)
        {
            if (!PeutPoignarder(heure))
                return false;
            var libre = EffetsTir.Arret(origine, direction, portee, out _);
            if (!m_Monde.Ennemis.ToucherLame(origine, direction, libre, marge, out var touche))
                return false;

            Viser(origine, direction);
            m_Tir.Ajouter(touche);
            m_Monde.Client.Poignarder(m_Tir, heure);
            m_Monde.Tirs.Frapper(m_Tir);
            Touche?.Invoke(touche.Zone);
            return true;
        }

        /// <summary>Cherche ce que le joueur peut utiliser : d'abord un allié à terre, puis ce qui est le plus en face.</summary>
        /// <param name="origine">Yeux sur écran plat, main ou yeux en VR.</param>
        /// <param name="angle">Écart maximal avec la direction, en degrés.</param>
        public Interaction Chercher(Vector3 pieds, Vector3 origine, Vector3 direction, double heure, float angle = 55f)
        {
            var client = m_Monde.Client;
            if (client.Moi.Situation != SituationJoueur.Debout)
                return default;

            var blesse = AllieATerre(pieds, heure);
            if (blesse >= 0)
                return new Interaction { Type = TypeInteraction.Reanimer, Numero = blesse };

            var trouvee = default(Interaction);
            var objets = m_Monde.Map.Definition.objets;
            for (var i = 0; i < objets.Length; i++)
            {
                var porte = objets[i].type == ObjetMap.Porte;
                if ((!porte || !client.EstUtilise(i))
                    && Devant(origine, direction, m_Monde.Map.PositionObjet(i), porte ? k_MargePorte : k_MargeArme, ref angle))
                    trouvee = Decrire(i, objets[i]);
            }
            for (var i = 0; i < client.AuSol.Count; i++) // foreach allouerait à chaque image, à travers l'interface
            {
                if (Devant(origine, direction, client.AuSol[i].Position + Vector3.up * k_HauteurAuSol, k_MargeSol, ref angle))
                    trouvee = Decrire(client.AuSol[i]);
            }
            return trouvee;
        }

        /// <summary>Ce point est à portée, visible, et plus en face que le précédent. L'écart devient alors le nouveau maximum.</summary>
        bool Devant(Vector3 origine, Vector3 direction, Vector3 point, float marge, ref float angle)
        {
            var portee = m_Monde.Contenu.reglages.porteeObjets;
            var vers = point - origine;
            var ecart = Vector3.Angle(direction, vers);
            if (new Vector2(vers.x, vers.z).sqrMagnitude > portee * portee || Mathf.Abs(vers.y) > k_EcartVertical || ecart > angle)
                return false;
            var distance = vers.magnitude;
            if (EffetsTir.Arret(origine, vers / Mathf.Max(distance, 0.001f), distance, out _) < distance - marge)
                return false;
            angle = ecart;
            return true;
        }

        /// <summary>
        /// Demande d'ouvrir, d'acheter ou de ramasser. La réponse du serveur arrive par <see cref="ClientPartie.Reponse"/>.
        /// Faux si rien n'est demandé : la demande précédente vient de partir ou attend encore sa réponse.
        /// </summary>
        /// <param name="emplacement">Arme en main, ou -1.</param>
        public bool Utiliser(in Interaction interaction, int emplacement, double heure)
        {
            if (interaction.Type is TypeInteraction.Aucune or TypeInteraction.Reanimer
                || m_Monde.Client.DemandeEnCours || heure < m_DernierAchat + k_EntreDeuxAchats)
                return false;
            m_DernierAchat = heure;
            emplacement = Mathf.Max(emplacement, 0);
            if (interaction.Type == TypeInteraction.ArmeAuSol)
                m_Monde.Client.Ramasser(interaction.Numero, emplacement);
            else
                m_Monde.Client.Utiliser(interaction.Numero, emplacement);
            return true;
        }

        /// <summary>À appeler à chaque image, avec le joueur à réanimer tant que le geste dure, sinon -1.</summary>
        public void Reanimer(int joueur, double heure)
        {
            var client = m_Monde.Client;
            if (joueur != m_Reanime)
            {
                if (m_Reanime >= 0)
                    client.Reanimer(m_Reanime, false);
                m_Reanime = joueur;
                m_DerniereDemande = double.NegativeInfinity;
            }
            if (joueur < 0 || heure < m_DerniereDemande + k_NouvelleDemande || client.Joueurs[joueur].Reanimateur == client.Numero)
                return;
            m_DerniereDemande = heure;
            client.Reanimer(joueur, true);
        }

        int AllieATerre(Vector3 pieds, double heure)
        {
            var client = m_Monde.Client;
            var meilleur = -1;
            var distance = m_Monde.Contenu.reglages.porteeReanimation;
            for (var i = 0; i < client.Joueurs.Count; i++)
            {
                var fiche = client.Joueurs[i];
                if (i == client.Numero || !fiche.Connecte || fiche.Situation != SituationJoueur.ATerre
                    || fiche.Reanimateur >= 0 && fiche.Reanimateur != client.Numero
                    || !client.Pose(i, heure, out var pose))
                    continue;
                var d = Vector3.Distance(pose.Pieds, pieds);
                if (d > distance)
                    continue;
                distance = d;
                meilleur = i;
            }
            return meilleur;
        }

        Interaction Decrire(int numero, ObjetMap objet)
        {
            var position = m_Monde.Map.PositionObjet(numero);
            if (objet.type == ObjetMap.Porte)
                return new Interaction { Type = TypeInteraction.Porte, Numero = numero, Position = position, Prix = objet.prix };

            var arme = m_Monde.Contenu.armes.Numero(objet.arme);
            var donnees = m_Monde.Contenu.armes[arme];
            var munitions = m_Monde.Client.Moi.EmplacementDe(arme) >= 0;
            return new Interaction
            {
                Type = TypeInteraction.ArmeMurale,
                Numero = numero,
                Position = position,
                Arme = arme,
                Munitions = munitions,
                Prix = munitions ? donnees.prixMunitions : objet.prix > 0 ? objet.prix : donnees.prix
            };
        }

        Interaction Decrire(in ChoseAuSol chose)
        {
            var moi = m_Monde.Client.Moi;
            return new Interaction
            {
                Type = TypeInteraction.ArmeAuSol,
                Numero = chose.Numero,
                Position = chose.Position,
                Arme = chose.Arme.Arme,
                Echange = moi.EmplacementLibre() < 0 || moi.EmplacementDe(chose.Arme.Arme) >= 0
            };
        }

        void Viser(Vector3 origine, Vector3 direction)
        {
            m_Tir.Origine = origine;
            m_Tir.Direction = direction;
            m_Tir.Nombre = 0;
        }

        void RetirerLesCaches(Vector3 yeux)
        {
            var gardes = 0;
            for (var i = 0; i < m_Tir.Nombre; i++)
            {
                var point = m_Tir.Origine + m_Tir.Direction * Mathf.Max(0f, m_Tir.Touches[i].Distance - 0.05f);
                if (m_Monde.Map.LigneDeVue(yeux, point))
                    m_Tir.Touches[gardes++] = m_Tir.Touches[i];
            }
            m_Tir.Nombre = gardes;
        }
    }
}
