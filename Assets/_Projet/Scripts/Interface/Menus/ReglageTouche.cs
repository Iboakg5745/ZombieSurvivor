using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Interface
{
    /// <summary>Une touche modifiable. La ligne entière sert de bouton.</summary>
    public sealed class ReglageTouche : Reglage
    {
        readonly IconeCommande m_Icone = new();
        readonly Label m_Attente;
        readonly Label m_Conflit;
        readonly Action<ReglageTouche> m_Choisir;

        public CommandeReglable Commande { get; }

        public ReglageTouche(CommandeReglable commande, Action<ReglageTouche> choisir) : base(commande.Nom, null)
        {
            Commande = commande;
            m_Choisir = choisir;
            m_Conflit = Etiquette(string.Empty, "reglage__aide");
            m_Conflit.AddToClassList("conflit");
            this.Q(className: "reglage__textes").Add(m_Conflit);
            var touche = Bloc(this, "reglage__touche");
            m_Attente = Etiquette(commande.Manette ? "Appuie sur un bouton…" : "Appuie sur une touche…", "reglage__nom");
            m_Attente.AddToClassList("cache");
            touche.Add(m_Attente);
            touche.Add(m_Icone);
            RegisterCallback<ClickEvent>(_ => choisir(this));
            Relire();
        }

        public override void Relire() => m_Icone.Montrer(Commande);

        public void Attendre(bool attend)
        {
            m_Attente.EnableInClassList("cache", !attend);
            m_Icone.EnableInClassList("cache", attend);
            if (attend)
                m_Conflit.text = "Échap pour annuler";
        }

        /// <summary>Signale les autres commandes qui utilisent la même touche.</summary>
        public void Comparer(IReadOnlyList<CommandeReglable> commandes)
        {
            string autres = null;
            foreach (var autre in commandes)
            {
                if (autre != Commande && autre.Manette == Commande.Manette && Chemin(autre) == Chemin(Commande) && !Prevu(autre))
                    autres = autres == null ? autre.Nom : $"{autres}, {autre.Nom}";
            }
            m_Conflit.text = autres == null ? string.Empty : $"Touche déjà utilisée par : {autres}";
        }

        protected override void Valider() => m_Choisir(this);

        /// <summary>
        /// Sur manette, utiliser et recharger partagent un bouton exprès : ce qui est devant le joueur passe avant.
        /// </summary>
        bool Prevu(CommandeReglable autre) => Commande.Manette && Partageable(Commande) && Partageable(autre);

        static bool Partageable(CommandeReglable commande) =>
            commande.Nom is Commandes.NomUtiliser or Commandes.NomRecharger;

        static string Chemin(CommandeReglable commande) => commande.Action.bindings[commande.Liaison].effectivePath;
    }
}
