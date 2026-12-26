using System.Collections.Generic;
using UnityEngine.UIElements;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>Tableau des joueurs : le même en jeu, en pause, à la fin et en VR.</summary>
    public sealed class TableauJoueurs : VisualElement
    {
        sealed class Ligne
        {
            public VisualElement Racine;
            public Label Nom;
            public Label Etat;
            public readonly Nombre[] Nombres = new Nombre[5];
        }

        struct Nombre
        {
            public Label Texte;
            public int Valeur;
        }

        readonly List<Ligne> m_Lignes = new();

        public TableauJoueurs()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("tableau");
            var entete = Creer("Joueur", "État", "Points", "Tués", "Têtes", "Chutes", "Aides");
            entete.Racine.AddToClassList("ligne--entete");
        }

        /// <summary>Met à jour les cases qui ont changé.</summary>
        public void Actualiser(ClientPartie client)
        {
            while (m_Lignes.Count < client.Joueurs.Count)
                m_Lignes.Add(Creer(string.Empty, string.Empty, "0", "0", "0", "0", "0"));
            for (var i = 0; i < m_Lignes.Count; i++)
            {
                var ligne = m_Lignes[i];
                var existe = i < client.Joueurs.Count;
                ligne.Racine.EnableInClassList("cache", !existe);
                if (!existe)
                    continue;
                var fiche = client.Joueurs[i];
                ligne.Racine.EnableInClassList("ligne--moi", i == client.Numero);
                ligne.Racine.EnableInClassList("ligne--absent", !fiche.Connecte);
                ligne.Nom.text = fiche.Pseudo;
                ligne.Etat.text = Textes.Situation(fiche);
                Montrer(ref ligne.Nombres[0], fiche.Points);
                Montrer(ref ligne.Nombres[1], fiche.Eliminations);
                Montrer(ref ligne.Nombres[2], fiche.TirsTete);
                Montrer(ref ligne.Nombres[3], fiche.Chutes);
                Montrer(ref ligne.Nombres[4], fiche.Reanimations);
            }
        }

        static void Montrer(ref Nombre nombre, int valeur)
        {
            if (nombre.Valeur == valeur)
                return;
            nombre.Valeur = valeur;
            nombre.Texte.text = Textes.Nombre(valeur);
        }

        Ligne Creer(string nom, string etat, params string[] nombres)
        {
            var ligne = new Ligne { Racine = new VisualElement { pickingMode = PickingMode.Ignore } };
            ligne.Racine.AddToClassList("ligne");
            Add(ligne.Racine);
            ligne.Nom = Case(ligne, nom, "case--nom");
            for (var i = 0; i < nombres.Length; i++)
                ligne.Nombres[i].Texte = Case(ligne, nombres[i], null);
            ligne.Etat = Case(ligne, etat, "case--etat");
            return ligne;
        }

        static Label Case(Ligne ligne, string texte, string classe)
        {
            var etiquette = new Label(texte) { pickingMode = PickingMode.Ignore, enableRichText = false };
            etiquette.AddToClassList("case");
            if (classe != null)
                etiquette.AddToClassList(classe);
            ligne.Racine.Add(etiquette);
            return etiquette;
        }
    }
}
