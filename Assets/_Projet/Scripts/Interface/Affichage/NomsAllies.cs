using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Pseudos au-dessus de la tête des autres joueurs. Celui d'un joueur à terre reste au bord de l'écran quand on ne
    /// regarde pas vers lui : il faut pouvoir le retrouver.
    /// </summary>
    public sealed class NomsAllies
    {
        const float k_Portee = 45f;
        const float k_Marge = 0.06f;

        sealed class Nom
        {
            public VisualElement Racine;
            public Label Texte;
            public string Pseudo;
            public int Distance;
            public bool ATerre;
        }

        readonly VisualElement m_Parent;
        readonly List<Nom> m_Noms = new();

        public NomsAllies(VisualElement parent) => m_Parent = parent;

        public void Avancer(ClientPartie client, VueJoueurs autres, Camera camera)
        {
            var taille = m_Parent.layout.size;
            for (var i = 0; i < Mathf.Max(client.Joueurs.Count, m_Noms.Count); i++)
            {
                var nom = i < m_Noms.Count ? m_Noms[i] : Creer();
                var visible = i < client.Joueurs.Count && i != client.Numero && autres.Sommet(i, out var point)
                              && Placer(nom, client.Joueurs[i], point, camera, taille);
                nom.Racine.EnableInClassList("cache", !visible);
            }
        }

        static bool Placer(Nom nom, FicheJoueur fiche, Vector3 point, Camera camera, Vector2 taille)
        {
            var aTerre = fiche.Situation == SituationJoueur.ATerre;
            var ecran = camera.WorldToViewportPoint(point);
            var devant = ecran.z > 0f;
            var place = new Vector2(ecran.x, 1f - ecran.y);
            var distance = Vector3.Distance(camera.transform.position, point);
            if (aTerre)
            {
                if (!devant)
                {
                    // Derrière la caméra, la projection est inversée : on pousse le nom vers le bon bord.
                    place = Vector2.one - place;
                    place = new Vector2(place.x < 0.5f ? 0f : 1f, Mathf.Max(place.y, 0.5f));
                }
                place = new Vector2(Mathf.Clamp(place.x, k_Marge, 1f - k_Marge), Mathf.Clamp(place.y, k_Marge * 2f, 0.8f));
            }
            else if (!devant || distance > k_Portee)
                return false;

            nom.Racine.style.translate = new Translate(place.x * taille.x, place.y * taille.y);
            nom.Racine.style.opacity = aTerre ? 1f : Mathf.InverseLerp(k_Portee, k_Portee * 0.5f, distance);
            var metres = aTerre ? Mathf.RoundToInt(distance) : 0;
            if (nom.Pseudo != fiche.Pseudo || nom.ATerre != aTerre || nom.Distance != metres)
            {
                (nom.Pseudo, nom.ATerre, nom.Distance) = (fiche.Pseudo, aTerre, metres);
                nom.Texte.text = aTerre ? $"{fiche.Pseudo} à terre, {metres} m" : fiche.Pseudo;
                nom.Racine.EnableInClassList("nom--terre", aTerre);
            }
            return true;
        }

        Nom Creer()
        {
            var nom = new Nom
            {
                Racine = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform },
                Texte = new Label { pickingMode = PickingMode.Ignore, enableRichText = false }
            };
            nom.Racine.AddToClassList("nom");
            nom.Texte.AddToClassList("nom__texte");
            nom.Racine.Add(nom.Texte);
            m_Parent.Add(nom.Racine);
            m_Noms.Add(nom);
            return nom;
        }
    }
}
