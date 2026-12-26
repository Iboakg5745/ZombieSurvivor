using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Toutes les options, rangées par onglets. Chaque changement agit tout de suite dans <see cref="OptionsJeu"/> ;
    /// le fichier est écrit en quittant l'écran.
    /// </summary>
    public sealed class EcranOptions : Ecran
    {
        const float k_AttenteTouche = 10f;

        sealed class Onglet
        {
            public Button Bouton;
            public Action Remplir;
        }

        static readonly OptionsJeu s_Origine = new();
        static readonly string[] s_Niveaux = { "Performance", "Moyenne", "Élevée", "Réaliste", "Personnalisée" };

        readonly List<Onglet> m_Onglets = new();
        readonly List<Reglage> m_Reglages = new();

        /// <summary>Champs d'<see cref="OptionsJeu"/> réglés par l'onglet ouvert.</summary>
        readonly List<string> m_Champs = new();
        readonly VisualElement m_BarreOnglets;
        readonly ScrollView m_Liste;
        readonly Label m_Note;
        InputActionRebindingExtensions.RebindingOperation m_Capture;
        int m_Onglet;

        protected override VisualElement Premier => m_Onglets[m_Onglet].Bouton;

        /// <summary>Le jeu attend la nouvelle touche d'une commande.</summary>
        public bool EnCapture => m_Capture != null;

        /// <summary>Champs réglables dans l'onglet ouvert.</summary>
        public IReadOnlyList<string> Champs => m_Champs;
        public int NombreOnglets => m_Onglets.Count;

        OptionsJeu Options => Jeu.Options;

        public EcranOptions(Menus menus) : base(menus, "ecranOptions")
        {
            m_BarreOnglets = Trouver<VisualElement>("onglets");
            m_Liste = Trouver<ScrollView>("liste");
            m_Liste.focusable = false;
            m_Liste.verticalScroller.slider.focusable = false;
            m_Note = Trouver<Label>("noteOptions");
            Bouton("retourOptions", Retour);
            Bouton("origine", RemettreOrigine);

            Ajouter("Jeu", RemplirJeu);
            Ajouter("Image", RemplirImage);
            Ajouter("Commandes", RemplirCommandes);
            Ajouter("Son", RemplirSon);
            Ajouter("VR", RemplirVr);
            Ajouter("Multijoueur", RemplirMultijoueur);
        }

        protected override void Ouvrir() => Choisir(0);

        public override void Quitter()
        {
            m_Capture?.Cancel();
            Options.Enregistrer();
        }

        public override void Retour()
        {
            if (!EnCapture)
                Menus.Revenir();
        }

        public void Choisir(int onglet)
        {
            m_Onglet = onglet;
            for (var i = 0; i < m_Onglets.Count; i++)
                m_Onglets[i].Bouton.EnableInClassList("onglet--choisi", i == onglet);
            m_Liste.Clear();
            m_Reglages.Clear();
            m_Champs.Clear();
            m_Note.text = string.Empty;
            m_Liste.scrollOffset = Vector2.zero;
            m_Onglets[onglet].Remplir();
        }

        /// <summary>Garde visible la ligne choisie au clavier ou à la manette.</summary>
        public void Suivre(VisualElement element)
        {
            if (Visible && element != null && m_Liste.contentContainer.Contains(element))
                m_Liste.ScrollTo(element);
        }

        void Ajouter(string nom, Action remplir)
        {
            var numero = m_Onglets.Count;
            var bouton = new Button(() => Choisir(numero)) { text = nom };
            bouton.AddToClassList("bouton");
            bouton.AddToClassList("onglet");
            m_BarreOnglets.Add(bouton);
            m_Onglets.Add(new Onglet { Bouton = bouton, Remplir = remplir });
        }

        void RemplirJeu()
        {
            Nombre(nameof(OptionsJeu.champVision), "Champ de vision", "Vertical. Plus il est grand, plus on voit sur les côtés.",
                1f, v => $"{v:0}°");
            Pourcent(nameof(OptionsJeu.balancement), "Balancement de la vue", "Mouvement de la caméra et de l'arme en marchant.");
        }

        /// <summary>L'écran et le casque ont chacun leurs réglages : l'onglet montre ceux de l'appareil utilisé.</summary>
        void RemplirImage()
        {
            m_Champs.Add(nameof(OptionsJeu.imageEcran));
            m_Champs.Add(nameof(OptionsJeu.imageCasque));
            var vr = Jeu.Origine.EnVr;
            var image = Options.Image(vr);

            Section(vr ? "Dans le casque" : "Sur l'écran");
            Ligne(new ReglageNombre("Qualité", "« Performance » vise un PC portable, « Réaliste » une grosse carte graphique.",
                0f, (float)NiveauGraphique.Realiste, 1f, () => (float)image.Niveau, v =>
                {
                    image.Choisir((NiveauGraphique)Mathf.RoundToInt(v), vr);
                    AppliquerImage();
                }, v => s_Niveaux[Mathf.RoundToInt(v)]));
            Action("Choisir selon mon PC", $"Carte graphique : {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize / 1024f:0} Go.", () =>
            {
                image.Detecter(vr);
                AppliquerImage();
                m_Note.text = $"Niveau conseillé : {s_Niveaux[(int)image.Niveau]}.";
            });
            Action("Réglage sûr", "Le plus léger, si l'image saccade.", () =>
            {
                image.Choisir(NiveauGraphique.Performance, vr);
                image.definitionAdaptative = true;
                AppliquerImage();
                m_Note.text = "Réglage le plus léger appliqué.";
            });

            Section("Détail de la qualité");
            PourcentImage(nameof(ReglagesGraphiques.echelleRendu), "Définition", "Le réglage qui change le plus la vitesse.");
            if (!vr)
                ChoixImage(nameof(ReglagesGraphiques.definitionAdaptative), "Définition automatique", "Baisse seule quand les images ralentissent.");
            CranImage(nameof(ReglagesGraphiques.contours), "Contours lissés", null, "Aucun", "Rapide", "Soigné");
            CranImage(nameof(ReglagesGraphiques.ombres), "Ombres", null, "Simples", "Moyennes", "Hautes", "Très hautes");
            CranImage(nameof(ReglagesGraphiques.textures), "Textures", "Dépend de la mémoire de la carte graphique.", "Basses", "Moyennes", "Hautes");
            PourcentImage(nameof(ReglagesGraphiques.distance), "Distance des détails", "Les zombies, eux, se voient toujours d'aussi loin.");
            CranImage(nameof(ReglagesGraphiques.occlusion), "Ombres dans les creux", null, "Aucune", "Rapides", "Fines");
            if (!vr)
            {
                CranImage(nameof(ReglagesGraphiques.brouillard), "Brouillard", "Éclairé par les lampes. On voit aussi loin à chaque niveau.", "Simple", "Éclairé", "Éclairé et fin");
                CranImage(nameof(ReglagesGraphiques.reflets), "Reflets", "Sol mouillé et eau.", "Ciel", "Image", "Image et miroir");
            }
            ChoixImage(nameof(ReglagesGraphiques.rebonds), "Lumière qui rebondit", "Les lampes éclairent aussi par les murs et le sol.");
            ChoixImage(nameof(ReglagesGraphiques.detailsFins), "Relief et détails fins", null);
            PourcentImage(nameof(ReglagesGraphiques.particules), "Particules", null);
            NombreImage(nameof(ReglagesGraphiques.cadavres), "Corps gardés au sol", null, 4f, v => $"{v:0}", true);

            Section("À ton goût");
            NombreImage(nameof(ReglagesGraphiques.sang), "Sang", null, 0.05f, EnPourcent, false);
            if (vr)
                return;
            NombreImage(nameof(ReglagesGraphiques.cameraCorps), "Caméra-corps", "Mouvements, objectif large et grain. À 0 %, l'image est nette et stable.", 0.05f, EnPourcent, false);
            NombreImage(nameof(ReglagesGraphiques.flouMouvement), "Flou de mouvement", null, 0.05f, EnPourcent, false);
            ChoixImage(nameof(ReglagesGraphiques.synchroVerticale), "Synchronisation verticale", null, false);
            NombreImage(nameof(ReglagesGraphiques.imagesMaximum), "Images par seconde, au plus", null, 10f, v => v < 20f ? "Sans limite" : $"{v:0}", false);
        }

        void AppliquerImage()
        {
            Jeu.AppliquerImage();
            m_Reglages.ForEach(r => r.Relire());
        }

        static string EnPourcent(float v) => $"{Mathf.RoundToInt(v * 100f)} %";

        void PourcentImage(string champ, string nom, string aide) => NombreImage(champ, nom, aide, 0.05f, EnPourcent, true);

        void CranImage(string champ, string nom, string aide, params string[] crans) =>
            NombreImage(champ, nom, aide, 1f, v => crans[Mathf.Clamp(Mathf.RoundToInt(v), 0, crans.Length - 1)], true);

        /// <param name="niveau">Ce réglage fait partie du niveau : le changer rend la qualité « Personnalisée ».</param>
        void NombreImage(string champ, string nom, string aide, float pas, Func<float, string> format, bool niveau)
        {
            var image = Options.Image(Jeu.Origine.EnVr);
            var valeur = typeof(ReglagesGraphiques).GetField(champ);
            var limites = valeur.GetCustomAttribute<RangeAttribute>();
            Ligne(new ReglageNombre(nom, aide, limites.min, limites.max, pas, () => (float)valeur.GetValue(image), v =>
            {
                if (Mathf.Approximately(v, (float)valeur.GetValue(image)))
                    return;
                valeur.SetValue(image, v);
                if (niveau)
                    image.niveau = (int)NiveauGraphique.Personnalise;
                AppliquerImage();
            }, format));
        }

        void ChoixImage(string champ, string nom, string aide, bool niveau = true)
        {
            var image = Options.Image(Jeu.Origine.EnVr);
            var valeur = typeof(ReglagesGraphiques).GetField(champ);
            Ligne(new ReglageChoix(nom, aide, "Oui", "Non", () => (bool)valeur.GetValue(image), v =>
            {
                if (v == (bool)valeur.GetValue(image))
                    return;
                valeur.SetValue(image, v);
                if (niveau)
                    image.niveau = (int)NiveauGraphique.Personnalise;
                AppliquerImage();
            }));
        }

        void RemplirCommandes()
        {
            Nombre(nameof(OptionsJeu.sensibiliteSouris), "Sensibilité de la souris", null, 0.05f, v => Textes.Nombre(v, "0.00"));
            Nombre(nameof(OptionsJeu.sensibiliteManette), "Sensibilité de la manette", null, 0.05f, v => Textes.Nombre(v, "0.00"));
            Choix(nameof(OptionsJeu.inverserVertical), "Regard vertical", null, "Inversé", "Normal");
            Choix(nameof(OptionsJeu.viserEnMaintenant), "Viser au clavier et à la souris", null, "Maintenir", "Appuyer");
            Choix(nameof(OptionsJeu.accroupirEnMaintenant), "S'accroupir au clavier", null, "Maintenir", "Appuyer");

            m_Champs.Add(nameof(OptionsJeu.touches));
            m_Note.text = "Choisis une ligne, valide, puis appuie sur la nouvelle touche.";
            Touches("Clavier et souris", false);
            Touches("Manette", true);
            Comparer();
        }

        void RemplirSon()
        {
            Pourcent(nameof(OptionsJeu.volume), "Volume général", null);
            Pourcent(nameof(OptionsJeu.volumeAmbiance), "Ambiance", "Vent, mer et combats au loin.");
            Pourcent(nameof(OptionsJeu.volumeMusique), "Musique", "Elle monte avec le danger.");
            Pourcent(nameof(OptionsJeu.volumeInterface), "Interface et annonces", "Menus, achats et rounds.");
        }

        void RemplirVr()
        {
            Section("Déplacement et confort");
            Choix(nameof(OptionsJeu.rotationParCrans), "Rotation au joystick", "Par crans, l'image ne glisse pas : plus confortable.", "Par crans", "Continue");
            Nombre(nameof(OptionsJeu.angleCran), "Angle d'un cran", null, 5f, v => $"{v:0}°");
            Nombre(nameof(OptionsJeu.vitesseRotation), "Vitesse de la rotation continue", null, 10f, v => $"{v:0}°/s");
            Choix(nameof(OptionsJeu.directionMain), "Avancer dans la direction", null, "De la main", "Du regard");
            Pourcent(nameof(OptionsJeu.vignette), "Bords assombris en bougeant", "Réduit le mal des transports.");
            Pourcent(nameof(OptionsJeu.forceSecousses), "Secousses", "Recul de l'arme dans tes mains et marques de blessure. La vue, elle, ne bouge jamais sans ta tête.");

            Section("Position");
            Choix(nameof(OptionsJeu.assis), "Tu joues", "S'accroupir passe alors par un bouton.", "Assis", "Debout");
            Nombre(nameof(OptionsJeu.hauteurAjoutee), "Hauteur ajoutée", "Réglée toute seule par le bouton ci-dessous.", 0.01f,
                v => $"{Textes.Nombre(v * 100f, "+0;-0;0")} cm");
            Action("Régler ma hauteur", "Mets le casque, tiens-toi comme pour jouer, regarde devant toi, puis valide.", Recalibrer);

            Section("Mains et armes");
            Choix(nameof(OptionsJeu.gaucher), "Main qui tient l'arme", null, "Gauche", "Droite");
            Choix(nameof(OptionsJeu.serrerEnMaintenant), "Tenir un objet", "Poignée serrée tout le temps, ou un appui pour prendre et un autre pour ranger.", "Maintenir", "Appuyer");
            Nombre(nameof(OptionsJeu.angleArme), "Angle de l'arme dans la main", "Pour viser droit sans plier le poignet.", 1f, v => $"{Textes.Nombre(v, "+0;-0;0")}°");
            Pourcent(nameof(OptionsJeu.vibrations), "Vibrations", null);
            Choix(nameof(OptionsJeu.aideRechargement), "Aide au rechargement", "Montre le prochain geste sur l'arme.", "Oui", "Non");
        }

        void RemplirMultijoueur()
        {
            m_Champs.Add(nameof(OptionsJeu.pseudo));
            m_Champs.Add(nameof(OptionsJeu.port));
            m_Champs.Add(nameof(OptionsJeu.adresses));
            var pseudo = Saisie("Pseudo", DemandeConnexion.PseudoMaximum, Options.pseudo);
            pseudo.RegisterValueChangedCallback(e => Options.pseudo = DemandeConnexion.Nettoyer(e.newValue));
            var port = Saisie("Port UDP", 5, Options.port.ToString(CultureInfo.InvariantCulture));
            port.RegisterValueChangedCallback(e =>
            {
                var correct = Textes.LirePort(e.newValue, out var numero);
                if (correct)
                    Options.port = numero;
                m_Note.text = correct ? string.Empty : Textes.PortInvalide;
            });
            Nombre(nameof(OptionsJeu.zombiesMaximum), "Zombies en même temps, au plus",
                "Quand tu héberges ou joues seul. Baisse ce nombre si ton PC ralentit : il en vient toujours autant par round, mais moins vite.", 4f, v => $"{v:0}");
            Action("Oublier les dernières adresses", $"{Textes.Compter(Options.adresses.Count, "adresse retenue", "adresses retenues")}.", () =>
            {
                Options.adresses.Clear();
                Choisir(m_Onglet);
                m_Note.text = "Adresses oubliées.";
            });
            var info = new Label("Le nouveau pseudo sert à la prochaine partie.");
            info.AddToClassList("section");
            m_Liste.Add(info);
        }

        void Recalibrer()
        {
            if (!Jeu.Origine.EnVr)
            {
                m_Note.text = "Passe d'abord en VR : la hauteur se mesure avec le casque.";
                return;
            }
            Jeu.Origine.Recalibrer(Options, Jeu.Contenu.joueur.yeux);
            m_Reglages.ForEach(r => r.Relire());
            m_Note.text = "Hauteur réglée.";
        }

        /// <summary>Remet les valeurs d'origine de l'onglet ouvert, sans toucher aux autres.</summary>
        void RemettreOrigine()
        {
            foreach (var nom in m_Champs)
            {
                if (nom == nameof(OptionsJeu.touches))
                    Jeu.Commandes.RemettreOrigine(Options);
                else if (nom is nameof(OptionsJeu.imageEcran) or nameof(OptionsJeu.imageCasque))
                {
                    // Seulement l'appareil utilisé. Le niveau est de nouveau choisi d'après le PC.
                    if (nom == nameof(OptionsJeu.imageCasque) != Jeu.Origine.EnVr)
                        continue;
                    Champ(nom).SetValue(Options, new ReglagesGraphiques());
                    Jeu.AppliquerImage();
                }
                else if (nom is not (nameof(OptionsJeu.pseudo) or nameof(OptionsJeu.adresses)))
                    Champ(nom).SetValue(Options, Champ(nom).GetValue(s_Origine));
            }
            Choisir(m_Onglet);
            m_Note.text = "Valeurs d'origine remises.";
        }

        void Touches(string titre, bool manette)
        {
            Section(titre);
            foreach (var commande in Jeu.Commandes.Reglables)
            {
                if (commande.Manette == manette)
                    Ligne(new ReglageTouche(commande, ChangerTouche));
            }
        }

        void ChangerTouche(ReglageTouche ligne)
        {
            if (EnCapture)
                return;
            var commandes = Jeu.Commandes;
            var commande = ligne.Commande;
            commandes.Activer(false);
            ligne.Attendre(true);
            var capture = commande.Action.PerformInteractiveRebinding(commande.Liaison)
                .WithExpectedControlType("Button")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithControlsExcluding("<Pointer>/press")
                .WithControlsExcluding("<Gamepad>/start")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithTimeout(k_AttenteTouche)
                .OnComplete(_ => Finir(ligne, true))
                .OnCancel(_ => Finir(ligne, false));
            if (commande.Manette)
                capture.WithControlsHavingToMatchPath("<Gamepad>");
            else
                capture.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
            m_Capture = capture.Start();
        }

        void Finir(ReglageTouche ligne, bool changee)
        {
            m_Capture.Dispose();
            m_Capture = null;
            Menus.Reposer();
            Jeu.Commandes.Activer(true);
            if (changee)
                Jeu.Commandes.Retenir(Options);
            ligne.Attendre(false);
            ligne.Relire();
            Comparer();
        }

        void Comparer()
        {
            foreach (var reglage in m_Reglages)
                (reglage as ReglageTouche)?.Comparer(Jeu.Commandes.Reglables);
        }

        void Pourcent(string champ, string nom, string aide) =>
            Nombre(champ, nom, aide, 0.05f, v => $"{Mathf.RoundToInt(v * 100f)} %");

        void Nombre(string champ, string nom, string aide, float pas, Func<float, string> format)
        {
            m_Champs.Add(champ);
            var valeur = Champ(champ);
            var limites = valeur.GetCustomAttribute<RangeAttribute>();
            Ligne(new ReglageNombre(nom, aide, limites.min, limites.max, pas,
                () => (float)valeur.GetValue(Options), v => valeur.SetValue(Options, v), format));
        }

        void Choix(string champ, string nom, string aide, string vrai, string faux)
        {
            m_Champs.Add(champ);
            var valeur = Champ(champ);
            Ligne(new ReglageChoix(nom, aide, vrai, faux, () => (bool)valeur.GetValue(Options), v => valeur.SetValue(Options, v)));
        }

        TextField Saisie(string nom, int longueur, string valeur)
        {
            var champ = new TextField(nom) { maxLength = longueur, value = valeur, selectAllOnMouseUp = false };
            champ.AddToClassList("champ");
            champ.RegisterCallback<PointerDownEvent>(_ =>
            {
                if (Menus.ClavierAffiche)
                    Menus.Ecrire(champ);
            }, TrickleDown.TrickleDown);
            m_Liste.Add(champ);
            return champ;
        }

        void Action(string nom, string aide, Action action)
        {
            var bouton = new Button(action) { text = nom };
            bouton.AddToClassList("bouton");
            m_Liste.Add(bouton);
            var texte = new Label(aide);
            texte.AddToClassList("reglage__aide");
            m_Liste.Add(texte);
        }

        void Section(string titre)
        {
            var etiquette = new Label(titre);
            etiquette.AddToClassList("section");
            m_Liste.Add(etiquette);
        }

        void Ligne(Reglage reglage)
        {
            m_Reglages.Add(reglage);
            m_Liste.Add(reglage);
        }

        static FieldInfo Champ(string nom) => typeof(OptionsJeu).GetField(nom);
    }
}
