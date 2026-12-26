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
        public const string CheminCatalogue = k_Donnees + "/CatalogueArmes.asset";
        const string k_Materiaux = "Assets/_Projet/Materiaux";
        const string k_Donnees = "Assets/_Projet/Donnees/Armes";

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
            GenerateurSons.Generer(session);
            Donnees(session);
            Debug.Log("Armes, effets et sons générés.");
        }

        /// <summary>Tout ce que ce générateur écrit. Les réglages d'import sont dans les .meta.</summary>
        static IEnumerable<string> FichiersGeneres()
        {
            var reglages = new[] { k_Materiaux, DossierModeles }.Where(Directory.Exists).SelectMany(Directory.GetFiles)
                .Where(f => !f.EndsWith(".meta")).Concat(GenerateurSons.Fichiers())
                .Select(f => f.Replace('\\', '/')).Where(ReglagesImport.DejaRegle).Select(f => f + ".meta");
            var assets = new[] { k_Materiaux, DossierPrefabs, k_Donnees }.Where(Directory.Exists).SelectMany(Directory.GetFiles)
                .Select(f => f.Replace('\\', '/')).Where(f => !f.EndsWith(".meta"))
                .Append(GenerateurEffets.CheminPrefab).Append(GenerateurSons.CheminCatalogue);
            return reglages.Concat(assets);
        }

        /// <summary>
        /// Équilibre de départ : un zombie a 100 points de vie au round 1, puis 75 de plus par round. Le Browning tue d'une
        /// balle dans la tête au round 1, le Mauser d'une balle au torse jusqu'au round 3 et dans la tête jusqu'au round 8.
        /// </summary>
        static void Donnees(SessionGeneration session)
        {
            var browning = session.Donnees<DonneesArme>($"{k_Donnees}/BrowningM1903.asset", a =>
            {
                a.id = "browning-m1903";
                a.nom = "FN Browning M1903";
                a.description = "Pistolet belge des officiers ottomans. Précis, rapide, et utilisable à terre.";
                a.categorie = CategorieArme.Classique;
                a.famille = FamilleArme.Pistolet;
                a.mecanisme = Mecanisme.ChargeurAmovible;
                a.degats = 34f;
                a.multiplicateurTete = 3f;
                a.multiplicateurMembres = 0.7f;
                a.penetration = 1;
                a.portee = 60f;
                a.porteeEfficace = 20f;
                a.degatsAuLoin = 0.5f;
                a.cadence = 330f;
                a.dispersionVisee = 0.2f;
                a.dispersionHanche = 1.8f;
                a.recul = new Vector2(2.2f, 0.6f);
                a.capacite = 7;
                a.reserveDepart = 42;
                a.reserveMaximale = 84;
                a.dureeGeste = 0.5f;
                a.dureeVerrou = 0.4f;
                a.dureeSortie = 0.3f;
                a.zoomVisee = 0.82f;
                a.prix = 200;
                a.prixMunitions = 100;
                Presenter(a, "BrowningM1903", "Browning");
            });
            var mauser = session.Donnees<DonneesArme>($"{k_Donnees}/MauserM1903.asset", a =>
            {
                a.id = "mauser-m1903";
                a.nom = "Mauser M1903";
                a.description = "Fusil à verrou de l'infanterie ottomane. Une balle traverse plusieurs corps, mais il faut manœuvrer après chaque tir.";
                a.categorie = CategorieArme.Classique;
                a.famille = FamilleArme.Fusil;
                a.mecanisme = Mecanisme.VerrouLameChargeur;
                a.degats = 260f;
                a.multiplicateurTete = 2.5f;
                a.multiplicateurMembres = 0.6f;
                a.penetration = 3;
                a.portee = 150f;
                a.porteeEfficace = 70f;
                a.degatsAuLoin = 0.7f;
                a.cadence = 48f;
                a.dispersionVisee = 0.04f;
                a.dispersionHanche = 3.2f;
                a.recul = new Vector2(5.5f, 1.2f);
                a.capacite = 5;
                a.cartouchesParLame = 5;
                a.reserveDepart = 30;
                a.reserveMaximale = 60;
                a.dureeGeste = 0.6f;
                a.dureeVerrou = 1.05f;
                a.dureeSortie = 0.55f;
                a.zoomVisee = 0.62f;
                a.prix = 750;
                a.prixMunitions = 300;
                Presenter(a, "MauserM1903", "Mauser");
            });
            session.Donnees<CatalogueArmes>(CheminCatalogue, c =>
            {
                c.armes = new[] { browning, mauser }; // l'ordre part sur le réseau : ajouter à la fin
                c.armeDepart = browning;
            });
        }

        static void Presenter(DonneesArme arme, string prefab, string sons)
        {
            arme.prefab = SessionGeneration.Charger<GameObject>($"{DossierPrefabs}/{prefab}.prefab").GetComponent<ModeleArme>();
            arme.sonTir = GenerateurSons.Son($"Armes/{sons}Tir");
            arme.sonVide = GenerateurSons.Son($"Armes/{sons}Vide");
            // Un magasin fixe ne s'éjecte pas : ce champ reste vide pour un fusil à lame-chargeur.
            arme.sonEjection = arme.mecanisme == Mecanisme.ChargeurAmovible ? GenerateurSons.Son($"Armes/{sons}Ejection") : null;
            arme.sonInsertion = GenerateurSons.Son($"Armes/{sons}Insertion");
            arme.sonOuverture = GenerateurSons.Son($"Armes/{sons}Ouverture");
            arme.sonFermeture = GenerateurSons.Son($"Armes/{sons}Fermeture");
        }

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
            }, "ZombieSurvivor/Objet");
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
