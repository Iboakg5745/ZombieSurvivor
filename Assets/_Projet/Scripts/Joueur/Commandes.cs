using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Une touche que le joueur peut changer dans les options.</summary>
    public sealed class CommandeReglable
    {
        public string Nom;
        public InputAction Action;

        /// <summary>Place dans les liaisons de l'action.</summary>
        public int Liaison;
        public bool Manette;

        /// <summary>Texte de la touche actuelle, selon la disposition du clavier.</summary>
        public string Touche => Action.GetBindingDisplayString(Liaison);
    }

    /// <summary>
    /// Clavier, souris et manette. Les chemins du clavier désignent la place des touches : « w » est la touche Z
    /// d'un clavier français, sans aucun réglage.
    /// </summary>
    public sealed class Commandes : IDisposable
    {
        const float k_DegresParPoint = 0.09f;
        const float k_DegresManette = 210f;
        const char k_Separateur = '|';

        public const string NomUtiliser = "Utiliser, acheter, réanimer";
        public const string NomRecharger = "Recharger";
        public const string NomScores = "Tableau des scores";
        public const string NomGrenade = "Lancer une grenade";
        public const string NomEquipement = "Poser l'équipement";

        readonly InputActionMap m_Carte = new("Jeu");
        readonly List<CommandeReglable> m_Reglables = new();
        readonly InputAction m_Deplacer;
        readonly InputAction m_Souris;
        readonly InputAction m_Stick;
        readonly InputAction m_Molette;
        readonly InputAction m_Sauter;
        readonly InputAction m_Courir;
        readonly InputAction m_Accroupir;
        readonly InputAction m_Tirer;
        readonly InputAction m_Viser;
        readonly InputAction m_Recharger;
        readonly InputAction m_Utiliser;
        readonly InputAction m_Couteau;
        readonly InputAction m_Jeter;
        readonly InputAction m_Grenade;
        readonly InputAction m_Equipement;
        readonly InputAction m_Marquer;
        readonly InputAction m_Lampe;
        readonly InputAction m_ArmeSuivante;
        readonly InputAction[] m_Armes = new InputAction[3];
        bool m_CourseManette;
        bool m_Accroupi;
        bool m_Vise;

        public InputAction Scores { get; }
        public InputAction Pause { get; }

        /// <summary>Touches modifiables, dans l'ordre d'affichage.</summary>
        public IReadOnlyList<CommandeReglable> Reglables => m_Reglables;

        /// <summary>Vrai si le joueur s'est servi de la manette en dernier : l'aide montre alors ses boutons.</summary>
        public bool Manette { get; private set; }

        public Commandes(OptionsJeu options)
        {
            m_Deplacer = m_Carte.AddAction("Se déplacer", InputActionType.Value);
            m_Deplacer.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            m_Deplacer.AddBinding("<Gamepad>/leftStick");
            Reglable("Avancer", m_Deplacer, 1);
            Reglable("Reculer", m_Deplacer, 2);
            Reglable("Aller à gauche", m_Deplacer, 3);
            Reglable("Aller à droite", m_Deplacer, 4);
            m_Souris = m_Carte.AddAction("Regarder à la souris", InputActionType.PassThrough, "<Mouse>/delta");
            m_Stick = m_Carte.AddAction("Regarder à la manette", InputActionType.Value, "<Gamepad>/rightStick");
            m_Molette = m_Carte.AddAction("Molette", InputActionType.PassThrough, "<Mouse>/scroll/y");
            m_Tirer = Bouton("Tirer", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            m_Viser = Bouton("Viser", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            m_Recharger = Bouton(NomRecharger, "<Keyboard>/r", "<Gamepad>/buttonWest");
            m_Utiliser = Bouton(NomUtiliser, "<Keyboard>/e", "<Gamepad>/buttonWest");
            m_Couteau = Bouton("Couteau", "<Keyboard>/v", "<Gamepad>/rightShoulder");
            m_Sauter = Bouton("Sauter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            m_Courir = Bouton("Courir", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            m_Accroupir = Bouton("S'accroupir", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            m_ArmeSuivante = Bouton("Arme suivante", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            m_Jeter = Bouton("Jeter l'arme", "<Keyboard>/x", "<Gamepad>/dpad/down");
            m_Grenade = Bouton(NomGrenade, "<Keyboard>/g", "<Gamepad>/leftShoulder");
            m_Equipement = Bouton(NomEquipement, "<Keyboard>/t", "<Gamepad>/dpad/left");
            m_Marquer = Bouton("Marquer un endroit", "<Mouse>/middleButton", "<Gamepad>/dpad/up");
            m_Lampe = Bouton("Allumer ou éteindre la lampe", "<Keyboard>/f", "<Gamepad>/dpad/right");
            m_Armes[0] = Bouton("Première arme", "<Keyboard>/1");
            m_Armes[1] = Bouton("Deuxième arme", "<Keyboard>/2");
            m_Armes[2] = Bouton("Troisième arme", "<Keyboard>/3");
            Scores = Bouton(NomScores, "<Keyboard>/tab", "<Gamepad>/select");
            Pause = m_Carte.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");
            Pause.AddBinding("<XRController>/{MenuButton}");

            m_Carte.actionTriggered += Suivre;
            Reprendre(options.touches);
            m_Carte.Enable();
        }

        /// <summary>Lit ce que veut le joueur à cette image.</summary>
        public EntreesJoueur Lire(OptionsJeu options, float dt)
        {
            var manette = m_Stick.ReadValue<Vector2>();
            manette *= manette.magnitude; // précis au centre, rapide au bord
            var regard = m_Souris.ReadValue<Vector2>() * (k_DegresParPoint * options.sensibiliteSouris)
                         + manette * (k_DegresManette * options.sensibiliteManette * dt);
            if (options.inverserVertical)
                regard.y = -regard.y;

            var deplacement = Vector2.ClampMagnitude(m_Deplacer.ReadValue<Vector2>(), 1f);
            // Sur manette, un appui sur le stick suffit : la course dure tant qu'on avance.
            m_CourseManette = Manette && deplacement.y > 0.5f && (m_CourseManette || m_Courir.WasPressedThisFrame());
            var molette = m_Molette.ReadValue<float>();
            return new EntreesJoueur
            {
                Deplacement = deplacement,
                Regard = regard,
                Sauter = m_Sauter.WasPressedThisFrame(),
                Courir = m_CourseManette || !Manette && m_Courir.IsPressed(),
                Accroupi = m_Accroupi = Basculer(m_Accroupir, m_Accroupi, options.accroupirEnMaintenant && !Manette),
                Viser = m_Vise = Basculer(m_Viser, m_Vise, options.viserEnMaintenant || Manette),
                Tirer = m_Tirer.IsPressed(),
                DebutTir = m_Tirer.WasPressedThisFrame(),
                Recharger = m_Recharger.WasPressedThisFrame(),
                Couteau = m_Couteau.WasPressedThisFrame(),
                Jeter = m_Jeter.WasPressedThisFrame(),
                Grenade = m_Grenade.WasPressedThisFrame(),
                Equipement = m_Equipement.WasPressedThisFrame(),
                Marquer = m_Marquer.WasPressedThisFrame(),
                Lampe = m_Lampe.WasPressedThisFrame(),
                Utiliser = m_Utiliser.IsPressed(),
                DebutUtiliser = m_Utiliser.WasPressedThisFrame(),
                Arme = Array.FindIndex(m_Armes, a => a.WasPressedThisFrame()),
                ChangerArme = m_ArmeSuivante.WasPressedThisFrame() || molette < 0f ? 1 : molette > 0f ? -1 : 0
            };
        }

        /// <summary>Arrête l'écoute le temps de changer une touche.</summary>
        public void Activer(bool actif)
        {
            if (actif)
                m_Carte.Enable();
            else
                m_Carte.Disable();
        }

        /// <summary>
        /// Range les touches changées dans les options, une par ligne. Le format JSON de l'Input System ne convient pas :
        /// il désigne les liaisons par un identifiant qui change à chaque lancement pour des actions créées par le code.
        /// </summary>
        public void Retenir(OptionsJeu options)
        {
            var texte = new StringBuilder();
            foreach (var commande in m_Reglables)
            {
                var chemin = commande.Action.bindings[commande.Liaison].overridePath;
                if (chemin != null)
                    texte.Append(commande.Nom).Append(k_Separateur).Append(commande.Liaison).Append(k_Separateur).Append(chemin).Append('\n');
            }
            options.touches = texte.ToString();
        }

        public void RemettreOrigine(OptionsJeu options)
        {
            m_Carte.RemoveAllBindingOverrides();
            options.touches = string.Empty;
        }

        /// <summary>Touche à montrer dans l'aide, selon l'appareil utilisé en dernier. Null si l'appareil n'en a pas.</summary>
        public CommandeReglable Trouver(string nom)
        {
            foreach (var commande in m_Reglables)
            {
                if (commande.Manette == Manette && commande.Nom == nom)
                    return commande;
            }
            return null;
        }

        public void Dispose()
        {
            m_Carte.actionTriggered -= Suivre;
            m_Carte.Dispose();
        }

        /// <summary>Remet les touches changées. Une ligne illisible ou d'une commande disparue est ignorée.</summary>
        void Reprendre(string touches)
        {
            foreach (var ligne in touches.Split('\n'))
            {
                var parties = ligne.Split(k_Separateur);
                if (parties.Length != 3)
                    continue;
                var commande = m_Reglables.Find(c => c.Nom == parties[0] && c.Liaison.ToString() == parties[1]);
                commande?.Action.ApplyBindingOverride(commande.Liaison, parties[2]);
            }
        }

        static bool Basculer(InputAction action, bool actuel, bool maintenir) =>
            maintenir ? action.IsPressed() : action.WasPressedThisFrame() ? !actuel : actuel;

        InputAction Bouton(string nom, string clavier, string manette = null)
        {
            var action = m_Carte.AddAction(nom, InputActionType.Button, clavier);
            Reglable(nom, action, 0);
            if (manette != null)
            {
                action.AddBinding(manette);
                Reglable(nom, action, 1, true);
            }
            return action;
        }

        void Reglable(string nom, InputAction action, int liaison, bool manette = false) =>
            m_Reglables.Add(new CommandeReglable { Nom = nom, Action = action, Liaison = liaison, Manette = manette });

        void Suivre(InputAction.CallbackContext contexte) => Manette = contexte.control.device is Gamepad;
    }
}
