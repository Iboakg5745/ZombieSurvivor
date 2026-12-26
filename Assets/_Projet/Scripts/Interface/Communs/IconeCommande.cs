using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UIElements;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Dessin d'une touche de clavier, d'un bouton de souris ou d'un bouton de manette. Les symboles sont tracés ici :
    /// lettres et couleurs sur Xbox, formes sur PlayStation.
    /// </summary>
    public sealed class IconeCommande : VisualElement
    {
        enum Dessin
        {
            Texte,
            Souris,
            Croix,
            Rond,
            Carre,
            Triangle,
            Fleches
        }

        static readonly Color s_Clair = new(0.94f, 0.92f, 0.86f);
        static readonly Color s_Sombre = new(0.13f, 0.14f, 0.15f);
        static readonly Color s_Accent = new(0.88f, 0.45f, 0.3f);

        /// <summary>Touches dont le nom donné par Windows est long ou en anglais.</summary>
        static readonly Dictionary<string, string> s_Touches = new()
        {
            ["space"] = "Espace", ["leftShift"] = "Maj", ["rightShift"] = "Maj droite", ["leftCtrl"] = "Ctrl",
            ["rightCtrl"] = "Ctrl droite", ["leftAlt"] = "Alt", ["rightAlt"] = "Alt Gr", ["tab"] = "Tab",
            ["enter"] = "Entrée", ["numpadEnter"] = "Entrée num.", ["backspace"] = "Retour", ["escape"] = "Échap",
            ["capsLock"] = "Verr. maj", ["upArrow"] = "↑", ["downArrow"] = "↓", ["leftArrow"] = "←", ["rightArrow"] = "→",
            ["delete"] = "Suppr", ["insert"] = "Inser", ["home"] = "Début", ["end"] = "Fin", ["pageUp"] = "Page préc.",
            ["pageDown"] = "Page suiv."
        };

        readonly Label m_Texte = new() { pickingMode = PickingMode.Ignore };
        string m_Chemin;
        bool m_PlayStation;
        Dessin m_Dessin;
        string m_Bouton = string.Empty;

        public IconeCommande()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("touche");
            m_Texte.AddToClassList("touche__texte");
            Add(m_Texte);
            generateVisualContent += Dessiner;
        }

        /// <summary>Vrai si la manette utilisée est une manette PlayStation.</summary>
        public static bool PlayStation => Gamepad.current is DualShockGamepad;

        /// <summary>Montre la touche actuelle d'une commande. Sans effet si rien n'a changé.</summary>
        public void Montrer(CommandeReglable commande) =>
            Montrer(commande.Action.bindings[commande.Liaison].effectivePath, commande);

        /// <summary>Montre une touche fixe, par exemple « &lt;Keyboard&gt;/escape ».</summary>
        public void Montrer(string chemin) => Montrer(chemin, null);

        void Montrer(string chemin, CommandeReglable commande)
        {
            var playStation = PlayStation;
            if (chemin == m_Chemin && playStation == m_PlayStation)
                return;
            m_Chemin = chemin;
            m_PlayStation = playStation;
            m_Dessin = Dessin.Texte;
            m_Bouton = chemin[(chemin.LastIndexOf('/') + 1)..];
            var ronde = false;
            var gachette = false;
            var couleur = s_Clair;

            if (chemin.StartsWith("<Mouse>"))
            {
                m_Dessin = Dessin.Souris;
                m_Texte.text = m_Bouton switch { "forwardButton" => "5", "backButton" => "4", _ => string.Empty };
            }
            else if (chemin.StartsWith("<Keyboard>"))
                m_Texte.text = s_Touches.TryGetValue(m_Bouton, out var nom) ? nom : Nommer(commande);
            else if (chemin.Contains("/dpad/"))
                m_Dessin = Dessin.Fleches;
            else
            {
                (m_Texte.text, ronde, gachette) = m_Bouton switch
                {
                    "leftShoulder" => (playStation ? "L1" : "LB", false, true),
                    "rightShoulder" => (playStation ? "R1" : "RB", false, true),
                    "leftTrigger" or "leftTriggerButton" => (playStation ? "L2" : "LT", false, true),
                    "rightTrigger" or "rightTriggerButton" => (playStation ? "R2" : "RT", false, true),
                    "leftStickPress" => (playStation ? "L3" : "LS", true, false),
                    "rightStickPress" => (playStation ? "R3" : "RS", true, false),
                    "start" => (playStation ? "Options" : "Menu", false, false),
                    "select" => (playStation ? "Créer" : "Affichage", false, false),
                    "buttonSouth" => ("A", true, false),
                    "buttonEast" => ("B", true, false),
                    "buttonWest" => ("X", true, false),
                    "buttonNorth" => ("Y", true, false),
                    _ => (Nommer(commande), false, false)
                };
                if (m_Bouton is "buttonSouth" or "buttonEast" or "buttonWest" or "buttonNorth")
                {
                    if (playStation)
                    {
                        m_Texte.text = string.Empty;
                        m_Dessin = m_Bouton switch
                        {
                            "buttonSouth" => Dessin.Croix,
                            "buttonEast" => Dessin.Rond,
                            "buttonWest" => Dessin.Carre,
                            _ => Dessin.Triangle
                        };
                    }
                    else
                        couleur = m_Bouton switch
                        {
                            "buttonSouth" => new Color(0.55f, 0.82f, 0.4f),
                            "buttonEast" => new Color(0.94f, 0.42f, 0.36f),
                            "buttonWest" => new Color(0.45f, 0.68f, 0.96f),
                            _ => new Color(0.96f, 0.8f, 0.32f)
                        };
                }
            }

            m_Texte.style.color = couleur;
            EnableInClassList("touche--ronde", ronde);
            EnableInClassList("touche--gachette", gachette);
            EnableInClassList("touche--dessin", m_Dessin is Dessin.Souris or Dessin.Fleches);
            MarkDirtyRepaint();
        }

        /// <summary>Nom selon la disposition du clavier : la touche « w » s'appelle Z sur un clavier français.</summary>
        string Nommer(CommandeReglable commande)
        {
            var nom = commande?.Touche;
            return string.IsNullOrEmpty(nom) ? m_Bouton.ToUpperInvariant() : nom.ToUpperInvariant();
        }

        void Dessiner(MeshGenerationContext contexte)
        {
            if (m_Dessin == Dessin.Texte)
                return;
            var p = contexte.painter2D;
            var c = contentRect.center;
            p.lineWidth = 3.5f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.fillColor = s_Sombre;
            switch (m_Dessin)
            {
                case Dessin.Souris:
                    Souris(p, c);
                    break;
                case Dessin.Fleches:
                    DessinerFleches(p, c);
                    break;
                case Dessin.Croix:
                    p.strokeColor = new Color(0.55f, 0.7f, 0.95f);
                    Trait(p, c + new Vector2(-9f, -9f), c + new Vector2(9f, 9f));
                    Trait(p, c + new Vector2(9f, -9f), c + new Vector2(-9f, 9f));
                    break;
                case Dessin.Rond:
                    p.strokeColor = new Color(0.94f, 0.45f, 0.42f);
                    p.BeginPath();
                    p.Arc(c, 10f, 0f, 360f);
                    p.Stroke();
                    break;
                case Dessin.Carre:
                    p.strokeColor = new Color(0.93f, 0.6f, 0.82f);
                    Polygone(p, c + new Vector2(-9f, -9f), c + new Vector2(9f, -9f), c + new Vector2(9f, 9f), c + new Vector2(-9f, 9f));
                    p.Stroke();
                    break;
                case Dessin.Triangle:
                    p.strokeColor = new Color(0.45f, 0.85f, 0.7f);
                    Polygone(p, c + new Vector2(0f, -11f), c + new Vector2(11f, 8f), c + new Vector2(-11f, 8f));
                    p.Stroke();
                    break;
            }
        }

        void Souris(Painter2D p, Vector2 c)
        {
            const float l = 14f, h = 20f;
            p.strokeColor = s_Clair;
            p.lineWidth = 2.5f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-l, 0f));
            p.LineTo(c + new Vector2(-l, h - l));
            p.Arc(c + new Vector2(0f, h - l), l, 180f, 0f, ArcDirection.CounterClockwise);
            p.LineTo(c + new Vector2(l, l - h));
            p.Arc(c + new Vector2(0f, l - h), l, 0f, 180f, ArcDirection.CounterClockwise);
            p.ClosePath();
            p.Fill();
            p.fillColor = s_Accent;
            if (m_Bouton is "leftButton" or "rightButton")
            {
                var gauche = m_Bouton == "leftButton";
                p.BeginPath();
                p.MoveTo(c + new Vector2(0f, -h));
                p.Arc(c + new Vector2(0f, l - h), l, 270f, gauche ? 180f : 0f, gauche ? ArcDirection.CounterClockwise : ArcDirection.Clockwise);
                p.LineTo(c + new Vector2(gauche ? -l : l, -1f));
                p.LineTo(c + new Vector2(0f, -1f));
                p.ClosePath();
                p.Fill();
            }
            p.BeginPath();
            p.MoveTo(c + new Vector2(-l, 0f));
            p.LineTo(c + new Vector2(-l, h - l));
            p.Arc(c + new Vector2(0f, h - l), l, 180f, 0f, ArcDirection.CounterClockwise);
            p.LineTo(c + new Vector2(l, l - h));
            p.Arc(c + new Vector2(0f, l - h), l, 0f, 180f, ArcDirection.CounterClockwise);
            p.ClosePath();
            p.Stroke();
            if (m_Bouton is "leftButton" or "rightButton")
            {
                Trait(p, c + new Vector2(-l, 0f), c + new Vector2(l, 0f));
                Trait(p, c + new Vector2(0f, -h), c);
            }
            else if (m_Bouton == "middleButton")
            {
                p.strokeColor = s_Accent;
                p.lineWidth = 6f;
                Trait(p, c + new Vector2(0f, -12f), c + new Vector2(0f, -4f));
            }
        }

        void DessinerFleches(Painter2D p, Vector2 c)
        {
            foreach (var (nom, sens) in new[]
                         { ("up", Vector2.down), ("down", Vector2.up), ("left", Vector2.left), ("right", Vector2.right) })
            {
                var cote = new Vector2(-sens.y, sens.x) * 6.5f;
                p.fillColor = nom == m_Bouton ? s_Accent : new Color(0.45f, 0.43f, 0.38f);
                Polygone(p, c + sens * 4f, c + sens * 9f + cote, c + sens * 20f + cote, c + sens * 20f - cote, c + sens * 9f - cote);
                p.Fill();
            }
        }

        static void Trait(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void Polygone(Painter2D p, params Vector2[] points)
        {
            p.BeginPath();
            p.MoveTo(points[0]);
            for (var i = 1; i < points.Length; i++)
                p.LineTo(points[i]);
            p.ClosePath();
        }
    }
}
