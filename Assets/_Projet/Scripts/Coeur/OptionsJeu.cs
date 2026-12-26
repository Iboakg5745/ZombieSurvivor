using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Choix du joueur, gardés d'un lancement à l'autre. Les champs sont lus à chaque utilisation : un changement
    /// dans le menu agit tout de suite. <see cref="Enregistrer"/> les écrit sur le disque.
    /// </summary>
    [Serializable]
    public sealed class OptionsJeu
    {
        const int k_AdressesMaximum = 5;

        [Header("Multijoueur")]
        public string pseudo = string.Empty;
        public int port = 7777;

        /// <summary>Dernières adresses rejointes, la plus récente en premier.</summary>
        public List<string> adresses = new();

        /// <summary>Quand ce PC héberge : zombies vivants en même temps, au plus. À baisser si le PC peine.</summary>
        [Range(16f, 64f)] public float zombiesMaximum = 64f;

        [Header("Écran plat")]
        [Range(0.1f, 5f)] public float sensibiliteSouris = 1f;
        [Range(0.1f, 5f)] public float sensibiliteManette = 1f;
        public bool inverserVertical;

        /// <summary>Champ de vision vertical, en degrés.</summary>
        [Range(50f, 90f)] public float champVision = 65f;

        /// <summary>Balancement de la caméra en marchant, de 0 à 1.</summary>
        [Range(0f, 1f)] public float balancement = 0.6f;
        public bool viserEnMaintenant = true;
        public bool accroupirEnMaintenant = true;

        /// <summary>Touches changées par le joueur, écrites et lues par Commandes. Vide : touches d'origine.</summary>
        public string touches = string.Empty;

        [Header("Image")]
        public ReglagesGraphiques imageEcran = new();

        /// <summary>Le casque a ses propres réglages : il demande bien plus au PC.</summary>
        public ReglagesGraphiques imageCasque = new();

        [Header("Son")]
        [Range(0f, 1f)] public float volume = 0.8f;
        [Range(0f, 1f)] public float volumeAmbiance = 0.7f;
        [Range(0f, 1f)] public float volumeInterface = 0.7f;
        [Range(0f, 1f)] public float volumeMusique = 0.6f;

        [Header("VR")]
        public bool rotationParCrans = true;
        [Range(15f, 90f)] public float angleCran = 45f;

        /// <summary>Rotation continue, en degrés par seconde.</summary>
        [Range(30f, 240f)] public float vitesseRotation = 120f;

        /// <summary>Vrai : on avance dans la direction de la main libre. Faux : dans celle du regard.</summary>
        public bool directionMain;

        /// <summary>Bords assombris pendant les déplacements au joystick, de 0 (jamais) à 1.</summary>
        [Range(0f, 1f)] public float vignette = 0.6f;

        /// <summary>Recul de l'arme dans les mains et marques de blessure, de 0 à 1. La caméra ne bouge jamais sans la tête.</summary>
        [Range(0f, 1f)] public float forceSecousses = 1f;
        public bool assis;

        /// <summary>Ajouté à la hauteur du casque, en mètres. Réglé par le recalibrage.</summary>
        [Range(-0.6f, 1f)] public float hauteurAjoutee;
        public bool gaucher;

        /// <summary>Vrai : garder la poignée serrée pour tenir une arme. Faux : un appui la prend, un autre la range.</summary>
        public bool serrerEnMaintenant = true;

        /// <summary>Angle de l'arme dans la main, en degrés, pour s'adapter à la forme de la manette.</summary>
        [Range(-40f, 40f)] public float angleArme;
        [Range(0f, 1f)] public float vibrations = 0.8f;

        /// <summary>Montre le prochain geste du rechargement sur l'arme.</summary>
        public bool aideRechargement = true;

        string m_Chemin;

        /// <summary>
        /// Lit les options de cette installation. Une identité forcée par -playerId a ses propres options : plusieurs
        /// jeux lancés sur le même PC ne s'écrasent pas.
        /// </summary>
        public static OptionsJeu Charger(string dossier, IdentiteJoueur identite)
        {
            var nom = identite.Origine == OrigineIdentite.Forcee ? $"options-{identite.Id.ToString("N")[..8]}.json" : "options.json";
            var options = new OptionsJeu { m_Chemin = Path.Combine(dossier, nom) };
            try
            {
                if (File.Exists(options.m_Chemin))
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(options.m_Chemin), options);
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Options illisibles, valeurs d'origine utilisées : {erreur.Message}");
            }
            options.Borner();
            return options;
        }

        public void Enregistrer()
        {
            Borner();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(m_Chemin));
                File.WriteAllText(m_Chemin, JsonUtility.ToJson(this, true));
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Options non enregistrées : {erreur.Message}");
            }
        }

        /// <summary>Met une adresse en tête de la liste des dernières utilisées.</summary>
        public void RetenirAdresse(string adresse)
        {
            adresses.RemoveAll(a => string.Equals(a, adresse, StringComparison.OrdinalIgnoreCase));
            adresses.Insert(0, adresse);
            if (adresses.Count > k_AdressesMaximum)
                adresses.RemoveRange(k_AdressesMaximum, adresses.Count - k_AdressesMaximum);
        }

        /// <summary>Réglages de l'image pour l'écran ou le casque. Choisis selon le PC la première fois.</summary>
        public ReglagesGraphiques Image(bool vr)
        {
            var image = vr ? imageCasque : imageEcran;
            if (image.niveau < 0)
                image.Detecter(vr);
            return image;
        }

        /// <summary>Le fichier peut avoir été changé à la main : aucune valeur ne doit rendre le jeu inutilisable.</summary>
        void Borner()
        {
            imageEcran ??= new ReglagesGraphiques();
            imageCasque ??= new ReglagesGraphiques();
            Borner(this);
            Borner(imageEcran);
            Borner(imageCasque);
            port = Mathf.Clamp(port, 1, ushort.MaxValue);
            pseudo ??= string.Empty;
            touches ??= string.Empty;
            adresses ??= new List<string>();
            adresses.RemoveAll(string.IsNullOrWhiteSpace);
        }

        static void Borner(object reglages)
        {
            foreach (var champ in reglages.GetType().GetFields())
            {
                if (champ.GetCustomAttributes(typeof(RangeAttribute), false) is not RangeAttribute[] { Length: 1 } limites)
                    continue;
                var valeur = (float)champ.GetValue(reglages);
                champ.SetValue(reglages, float.IsNaN(valeur) ? limites[0].min : Mathf.Clamp(valeur, limites[0].min, limites[0].max));
            }
        }
    }
}
