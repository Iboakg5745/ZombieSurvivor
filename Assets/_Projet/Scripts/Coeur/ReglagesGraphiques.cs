using System;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>Niveaux tout faits, du plus léger au plus beau.</summary>
    public enum NiveauGraphique
    {
        Performance,
        Moyen,
        Eleve,
        Realiste,

        /// <summary>Au moins un réglage a été changé à la main.</summary>
        Personnalise
    }

    /// <summary>
    /// Qualité de l'image, propre à ce PC. L'écran plat et le casque ont chacun la leur. Rien ici ne change les
    /// collisions, les dégâts, le nombre de zombies ni la distance à laquelle on les voit dans le brouillard.
    /// </summary>
    [Serializable]
    public sealed class ReglagesGraphiques
    {
        /// <summary>Numéro d'un <see cref="NiveauGraphique"/>. Négatif : jamais choisi, le jeu en propose un selon le PC.</summary>
        public int niveau = -1;

        /// <summary>Part de la définition de l'écran ou du casque réellement calculée. Le reste est reconstruit.</summary>
        [Range(0.5f, 1.2f)] public float echelleRendu = 1f;

        /// <summary>Le jeu baisse seul la définition quand les images ralentissent.</summary>
        public bool definitionAdaptative = true;

        /// <summary>Contours lissés : 0 aucun, 1 rapide, 2 soigné.</summary>
        [Range(0f, 2f)] public float contours = 2f;

        /// <summary>Ombres : 0 simples, 1 moyennes, 2 hautes, 3 très hautes.</summary>
        [Range(0f, 3f)] public float ombres = 2f;

        /// <summary>Textures : 0 basses, 1 moyennes, 2 hautes.</summary>
        [Range(0f, 2f)] public float textures = 2f;

        /// <summary>Distance des petits détails du décor, de 0,4 à 1.</summary>
        [Range(0.4f, 1f)] public float distance = 1f;

        /// <summary>Brouillard : 0 simple, 1 éclairé par les lumières, 2 éclairé et fin.</summary>
        [Range(0f, 2f)] public float brouillard = 1f;

        /// <summary>Ombres de contact dans les creux : 0 aucune, 1 rapides, 2 fines.</summary>
        [Range(0f, 2f)] public float occlusion = 1f;

        /// <summary>Reflets du sol mouillé et de l'eau : 0 le ciel, 1 l'image, 2 l'image et un miroir pour l'eau.</summary>
        [Range(0f, 2f)] public float reflets = 1f;

        /// <summary>La lumière des lampes rebondit sur les murs. Calculée au chargement de la map.</summary>
        public bool rebonds;

        /// <summary>Relief dans la boue, peau translucide et usure fine.</summary>
        public bool detailsFins = true;

        /// <summary>Part des particules affichées.</summary>
        [Range(0.25f, 1f)] public float particules = 1f;

        /// <summary>Corps gardés au sol.</summary>
        [Range(4f, 40f)] public float cadavres = 24f;

        /// <summary>Quantité de sang, de 0 à 1.</summary>
        [Range(0f, 1f)] public float sang = 1f;

        /// <summary>Force des défauts d'une petite caméra portée : objectif large, grain, bords sombres. Écran plat seulement.</summary>
        [Range(0f, 1f)] public float cameraCorps = 0.7f;
        [Range(0f, 1f)] public float flouMouvement = 0.4f;

        public bool synchroVerticale = true;

        /// <summary>Images par seconde au plus. 0 : sans limite.</summary>
        [Range(0f, 240f)] public float imagesMaximum;

        public NiveauGraphique Niveau => (NiveauGraphique)Mathf.Clamp(niveau, 0, (int)NiveauGraphique.Personnalise);

        /// <summary>Applique un niveau tout fait. Les goûts du joueur (sang, caméra, limite d'images) ne bougent pas.</summary>
        public void Choisir(NiveauGraphique voulu, bool vr)
        {
            niveau = (int)voulu;
            if (voulu == NiveauGraphique.Personnalise)
                return;
            var n = (int)voulu;
            echelleRendu = vr ? Selon(n, 0.8f, 0.95f, 1f, 1.1f) : Selon(n, 0.67f, 0.8f, 1f, 1f);
            contours = Selon(n, 1f, 2f, 2f, 2f);
            ombres = n;
            textures = Selon(n, 1f, 2f, 2f, 2f);
            distance = Selon(n, 0.5f, 0.75f, 1f, 1f);
            brouillard = vr ? 0f : Selon(n, 0f, 1f, 1f, 2f);
            occlusion = vr ? Selon(n, 0f, 0f, 1f, 1f) : Selon(n, 0f, 1f, 2f, 2f);
            reflets = vr ? 0f : Selon(n, 0f, 0f, 1f, 2f);
            rebonds = n >= (vr ? 2 : 1);
            detailsFins = n >= (vr ? 2 : 1);
            particules = Selon(n, 0.45f, 0.75f, 1f, 1f);
            cadavres = Selon(n, 8f, 16f, 24f, 32f);
        }

        /// <summary>Niveau conseillé pour une carte graphique.</summary>
        /// <param name="memoireVideo">En mégaoctets.</param>
        /// <param name="integree">Puce graphique intégrée au processeur, qui n'a pas sa propre mémoire.</param>
        public static NiveauGraphique Conseiller(int memoireVideo, int coeurs, bool integree, bool vr)
        {
            var niveau = integree || memoireVideo < 3500 ? NiveauGraphique.Performance
                : memoireVideo < 7000 ? NiveauGraphique.Moyen
                : memoireVideo < 11000 ? NiveauGraphique.Eleve
                : NiveauGraphique.Realiste;
            if (coeurs < 6 && niveau > NiveauGraphique.Moyen)
                niveau = NiveauGraphique.Moyen;
            // Deux yeux à 90 images par seconde : la même carte tient un niveau de moins.
            return vr && niveau > NiveauGraphique.Performance ? niveau - 1 : niveau;
        }

        /// <summary>Choisit le niveau conseillé pour ce PC.</summary>
        public void Detecter(bool vr)
        {
            var nom = SystemInfo.graphicsDeviceName ?? string.Empty;
            var integree = nom.Contains("Intel", StringComparison.OrdinalIgnoreCase) && !nom.Contains("Arc", StringComparison.OrdinalIgnoreCase)
                           || nom.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
                           || nom.Contains("Vega", StringComparison.OrdinalIgnoreCase);
            Choisir(Conseiller(SystemInfo.graphicsMemorySize, SystemInfo.processorCount / 2, integree, vr), vr);
        }

        static float Selon(int niveau, float performance, float moyen, float eleve, float realiste) =>
            niveau switch { 0 => performance, 1 => moyen, 2 => eleve, _ => realiste };
    }
}
