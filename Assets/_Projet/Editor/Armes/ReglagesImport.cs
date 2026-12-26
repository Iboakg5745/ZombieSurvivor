using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Réglages d'import des fichiers fabriqués par les scripts de Outils/. Un réglage changé ensuite à la main
    /// dans l'inspecteur est gardé, comme pour les autres fichiers générés.
    /// </summary>
    static class ReglagesImport
    {
        /// <summary>Distingue un fichier déjà réglé d'un fichier qu'Unity vient d'importer avec ses valeurs par défaut.</summary>
        const string k_Marque = "regle-par-tools-projet";

        public static bool DejaRegle(string chemin)
        {
            var importeur = AssetImporter.GetAtPath(chemin);
            return importeur != null && importeur.userData == k_Marque;
        }

        public static void Modele(SessionGeneration session, string chemin) => Appliquer<ModelImporter>(session, chemin, m =>
        {
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk; // comme Blender au moment de la cuisson
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importBlendShapes = false;
            m.importCameras = false;
            m.importLights = false;
            m.importVisibility = false;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = false;
            m.generateSecondaryUV = false;
        });

        public static void Couleur(SessionGeneration session, string chemin, int taille = 2048) => Texture(session, chemin, taille, true);

        /// <summary>Texture de valeurs : métal en rouge, occlusion en vert, lissage en alpha.</summary>
        public static void Masque(SessionGeneration session, string chemin, int taille = 1024) => Texture(session, chemin, taille, false);

        public static void Normale(SessionGeneration session, string chemin, int taille = 2048) =>
            Texture(session, chemin, taille, false, TextureImporterType.NormalMap);

        static void Texture(SessionGeneration session, string chemin, int taille, bool srgb,
            TextureImporterType type = TextureImporterType.Default) => Appliquer<TextureImporter>(session, chemin, t =>
        {
            t.textureType = type;
            t.sRGBTexture = srgb;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;
            t.mipmapEnabled = true;
            t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.anisoLevel = 6;
            t.maxTextureSize = taille;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        });

        /// <summary>
        /// Les sons courts restent prêts en mémoire : un tir ne doit pas attendre. Les voix, plus longues et souvent
        /// superposées, gardent une compression très légère à lire. Seule la boucle d'ambiance est vraiment compressée.
        /// </summary>
        public static void Son(SessionGeneration session, string chemin) => Appliquer<AudioImporter>(session, chemin, a =>
        {
            var duree = AssetDatabase.LoadAssetAtPath<AudioClip>(chemin).length;
            a.forceToMono = false; // les fichiers ont déjà le bon nombre de voies
            a.loadInBackground = duree > 10f;
            a.ambisonic = false;
            a.defaultSampleSettings = new AudioImporterSampleSettings
            {
                preloadAudioData = duree <= 20f,
                loadType = duree < 1.5f ? AudioClipLoadType.DecompressOnLoad
                    : duree > 20f ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory,
                compressionFormat = duree < 1.5f ? AudioCompressionFormat.PCM
                    : duree < 4f ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis,
                quality = 0.7f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate
            };
        });

        public static void Appliquer<T>(SessionGeneration session, string chemin, Action<T> regler) where T : AssetImporter
        {
            var importeur = AssetImporter.GetAtPath(chemin) as T;
            if (importeur == null)
                throw new FileNotFoundException($"Fichier absent ou non importé : {chemin}. Relance les scripts de Outils/.");

            var meta = chemin + ".meta";
            if (importeur.userData == k_Marque && !session.PeutEcrire(meta))
                return;

            var avant = File.ReadAllText(meta);
            regler(importeur);
            importeur.userData = k_Marque;
            EditorUtility.SetDirty(importeur);
            AssetDatabase.WriteImportSettingsIfDirty(chemin);
            if (File.ReadAllText(meta) != avant)
                AssetDatabase.ImportAsset(chemin, ImportAssetOptions.ForceUpdate);
            session.Noter(meta);
        }
    }
}
