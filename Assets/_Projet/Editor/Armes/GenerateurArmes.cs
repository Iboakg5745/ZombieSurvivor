using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Armes;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Assemble les armes dans Unity : réglages d'import, matériaux, prefabs et données. Les modèles et les textures
    /// viennent de Outils/Armes/fabriquer.py.
    /// </summary>
    public static class GenerateurArmes
    {
        public const string DossierModeles = "Assets/_Projet/Modeles/Armes";
        public const string DossierPrefabs = "Assets/_Projet/Prefabs/Armes";
        const string k_Materiaux = "Assets/_Projet/Materiaux";

        [MenuItem("Tools/Projet/Générer les armes, les effets et les sons", priority = 41)]
        static void GenererDepuisMenu()
        {
            var session = SessionGeneration.DepuisMenu(FichiersGeneres());
            if (session != null)
                Generer(session);
        }

        /// <summary>Génération sans question : les fichiers retouchés à la main sont gardés.</summary>
        public static void Generer() => Generer(new SessionGeneration());

        static void Generer(SessionGeneration session)
        {
            Prefabs(session);
            GenerateurEffets.Generer(session);
            Debug.Log("Armes, effets et sons générés.");
        }

        static IEnumerable<string> FichiersGeneres() => new[] { "Assets/_Projet/Materiaux", DossierModeles, DossierPrefabs }
            .Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d)).Select(f => f.Replace('\\', '/'))
            .Where(f => f.EndsWith(".meta") ? ReglagesImport.DejaRegle(f[..^5]) : f.EndsWith(".mat") || f.EndsWith(".prefab"));

        static void Prefabs(SessionGeneration session)
        {
            foreach (var modele in new[] { "Munitions", "BrowningM1903", "MauserM1903", "Couteau" })
                Importer(session, modele);

            var munitions = new AtelierArme("Munitions");
            var laiton = Materiau(session, "ArmeMunitions", "Munitions");
            Browning(session, munitions, laiton);
            Mauser(session, munitions, laiton);
            Couteau(session);
        }

        static void Importer(SessionGeneration session, string modele)
        {
            var fichier = $"{DossierModeles}/{modele}";
            ReglagesImport.Modele(session, $"{fichier}.fbx");
            ReglagesImport.Couleur(session, $"{fichier}_Couleur.jpg");
            ReglagesImport.Masque(session, $"{fichier}_Masque.png");
            ReglagesImport.Normale(session, $"{fichier}_Normale.png");
        }

        static Material Materiau(SessionGeneration session, string nom, string modele)
        {
            var fichier = $"{DossierModeles}/{modele}";
            return session.Materiau($"{k_Materiaux}/{nom}.mat", Color.white, 1f, m =>
            {
                m.SetTexture("_BaseMap", SessionGeneration.Charger<Texture2D>($"{fichier}_Couleur.jpg"));
                var masque = SessionGeneration.Charger<Texture2D>($"{fichier}_Masque.png");
                m.SetTexture("_MetallicGlossMap", masque);
                m.SetTexture("_OcclusionMap", masque);
                m.SetTexture("_BumpMap", SessionGeneration.Charger<Texture2D>($"{fichier}_Normale.png"));
                m.SetFloat("_Metallic", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
                m.EnableKeyword("_NORMALMAP");
            });
        }

        static void Browning(SessionGeneration session, AtelierArme munitions, Material laiton)
        {
            var atelier = new AtelierArme("BrowningM1903");
            var acier = Materiau(session, "ArmeBrowning", "BrowningM1903");
            var modele = atelier.Commencer("BrowningM1903").gameObject.AddComponent<ModeleArme>();

            atelier.Piece("Corps", acier);
            modele.culasse = atelier.Piece("Culasse", acier);
            modele.detente = atelier.Piece("Detente", acier, null, false);
            modele.chargeur = atelier.Piece("Chargeur", acier);
            modele.cartouchesMagasin = atelier.Ajouter("Cartouches", munitions.Maillage("ColonneBrowning"), laiton,
                modele.chargeur, "magasin").gameObject;
            Chambre(modele, atelier, munitions, laiton, "Cartouche9", "Douille9");
            atelier.Niveaux(acier, 0.05f, 0.006f);

            Reperes(modele, atelier);
            session.Prefab(modele.gameObject, $"{DossierPrefabs}/BrowningM1903.prefab");
        }

        static void Mauser(SessionGeneration session, AtelierArme munitions, Material laiton)
        {
            var atelier = new AtelierArme("MauserM1903");
            var bois = Materiau(session, "ArmeMauser", "MauserM1903");
            var modele = atelier.Commencer("MauserM1903").gameObject.AddComponent<ModeleArme>();

            atelier.Piece("Corps", bois);
            modele.culasse = atelier.Piece("Verrou", bois);
            modele.relevageLevier = 90f;
            modele.culasseSansRotation = atelier.Piece("Noix", bois);
            modele.detente = atelier.Piece("Detente", bois, null, false);
            modele.chargeur = atelier.Ajouter("Lame-chargeur", munitions.Maillage("LameGarnie"), laiton, atelier.Racine, "lame");
            modele.chargeur.gameObject.SetActive(false);
            modele.cartouchesMagasin = atelier.Ajouter("Cartouches", munitions.Maillage("MagasinMauser"), laiton,
                atelier.Racine, "magasin").gameObject;
            Chambre(modele, atelier, munitions, laiton, "Cartouche765", "Douille765");
            atelier.Niveaux(bois, 0.13f, 0.012f);

            Reperes(modele, atelier);
            session.Prefab(modele.gameObject, $"{DossierPrefabs}/MauserM1903.prefab");
        }

        static void Couteau(SessionGeneration session)
        {
            var atelier = new AtelierArme("Couteau");
            var acier = Materiau(session, "ArmeCouteau", "Couteau");
            var modele = atelier.Commencer("Couteau").gameObject.AddComponent<ModeleCouteau>();
            atelier.Piece("Corps", acier);
            atelier.Niveaux(acier, 0.06f, 0.008f);
            modele.prise = atelier.Reperer("Prise", "prise");
            modele.pointe = atelier.Reperer("Pointe", "pointe");
            modele.baseLame = atelier.Reperer("Base de la lame", "baseLame");
            session.Prefab(modele.gameObject, $"{DossierPrefabs}/Couteau.prefab");
        }

        static void Chambre(ModeleArme modele, AtelierArme atelier, AtelierArme munitions, Material laiton, string cartouche,
            string douille)
        {
            modele.cartouche = atelier.Ajouter("Cartouche", munitions.Maillage(cartouche), laiton, modele.culasse, "cartouche").gameObject;
            var etui = atelier.Ajouter("Douille", munitions.Maillage(douille), laiton, modele.culasse, "cartouche").gameObject;
            etui.SetActive(false);
            modele.douille = etui.GetComponent<MeshRenderer>();
        }

        static void Reperes(ModeleArme modele, AtelierArme atelier)
        {
            modele.prise = atelier.Reperer("Prise", "prise");
            modele.priseAvant = atelier.Reperer("Prise avant", "priseAvant");
            modele.bouche = atelier.Reperer("Bouche", "bouche");
            modele.visee = atelier.Reperer("Visée", "visee");
            modele.ejection = atelier.Reperer("Éjection", "ejection");
            modele.priseCulasse = atelier.Reperer("Prise culasse", "priseCulasse", modele.culasse);
            modele.courseCulasse = atelier.Point("courseCulasse");
            modele.sortieChargeur = atelier.Point("sortieChargeur").normalized;
        }
    }
}
