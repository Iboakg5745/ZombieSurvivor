using System;
using UnityEditor;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>Réglages d'import des modèles et des textures des personnages. Ne réimporte que ce qui change.</summary>
    public static class ImportPersonnages
    {
        const string k_Dossier = "Assets/_Projet/Modeles/Personnages/";
        public const string Soldat = k_Dossier + "Personnage_Soldat.jpg";
        public const string Zombie = k_Dossier + "Personnage_Zombie.jpg";
        public const string Normales = k_Dossier + "Personnage_Normales.jpg";
        public const string Masque = k_Dossier + "Personnage_Masque.jpg";

        public static void Regler()
        {
            Modele(ModelePersonnages.Corps, ModelImporterAnimationType.Human);
            Modele(ModelePersonnages.Pieces, ModelImporterAnimationType.Generic);
            Texture(Soldat, TextureImporterType.Default, true);
            Texture(Zombie, TextureImporterType.Default, true);
            Texture(Normales, TextureImporterType.NormalMap, false);
            Texture(Masque, TextureImporterType.Default, false);
        }

        static void Modele(string chemin, ModelImporterAnimationType squelette) => Appliquer<ModelImporter>(chemin, import =>
        {
            import.animationType = squelette;
            import.materialImportMode = ModelImporterMaterialImportMode.None;
            import.importAnimation = false;
            import.importBlendShapes = false;
            import.importCameras = false;
            import.importLights = false;
            import.importNormals = ModelImporterNormals.Import;
            import.importTangents = ModelImporterTangents.None; // recalculées après la fusion
            import.isReadable = true; // lu par le générateur ; ces maillages ne partent pas dans le jeu
        });

        static void Texture(string chemin, TextureImporterType type, bool couleur) => Appliquer<TextureImporter>(chemin, import =>
        {
            import.textureType = type;
            import.sRGBTexture = couleur;
            import.maxTextureSize = 2048;
            import.mipmapEnabled = true;
            import.anisoLevel = 4;
            import.textureCompression = TextureImporterCompression.CompressedHQ;
        });

        static void Appliquer<T>(string chemin, Action<T> regler) where T : AssetImporter
        {
            var import = AssetImporter.GetAtPath(chemin) as T
                         ?? throw new InvalidOperationException($"Fichier absent ou d'un autre type : {chemin}");
            var avant = EditorJsonUtility.ToJson(import);
            regler(import);
            if (EditorJsonUtility.ToJson(import) != avant)
                import.SaveAndReimport();
        }
    }
}
