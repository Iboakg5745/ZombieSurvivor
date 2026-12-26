using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Editeur.Maps
{
    /// <summary>
    /// Fabrique le décor des maps : matériaux, maillages, prefabs et catalogue. Les textures viennent de
    /// Outils/textures_maps.py. Relançable : les identifiants des fichiers existants sont gardés.
    /// </summary>
    public static class GenerateurPieces
    {
        public const string Catalogue = "Assets/_Projet/Donnees/Maps/CataloguePieces.asset";

        const string k_Textures = "Assets/_Projet/Modeles/Maps/Textures/";
        const string k_Modeles = "Assets/_Projet/Modeles/Maps/";
        const string k_Prefabs = "Assets/_Projet/Prefabs/Maps/";

        /// <summary>Dossier des petits objets : choses lancées, bonus.</summary>
        public const string Objets = "Assets/_Projet/Prefabs/Objets/";
        const string k_Materiaux = "Assets/_Projet/Materiaux/";

        sealed class Materiaux
        {
            public Material Decor;
            public Material Terre;
            public Material Lueur;
            public Material Flamme;
            public Material Ciel;
            public Material Cable;

            public Material Pour(Matiere matiere) => matiere switch
            {
                Matiere.Terre => Terre,
                Matiere.Lueur => Lueur,
                _ => Decor
            };
        }

        [MenuItem("Tools/Projet/Générer les pièces de map", priority = 24)]
        static void GenererDepuisMenu()
        {
            var fichiers = PiecesMap.Toutes().Select(piece => k_Prefabs + piece.Id + ".prefab")
                .Concat(PiecesMap.Objets().Concat(PiecesMap.Reperes().Select(repere => repere.Modele)).Select(objet => Objets + objet.Id + ".prefab"))
                .Concat(new[] { "MapDecor", "MapTerre", "MapLueur", "MapFlamme", "MapCiel", "MapCable" }
                    .Concat(PiecesMap.Reperes().Select(repere => repere.Modele.Id)).Select(nom => k_Materiaux + nom + ".mat"))
                .Append(Catalogue);
            var session = SessionGeneration.DepuisMenu(fichiers);
            if (session != null)
                Generer(session);
        }

        /// <summary>Pour la ligne de commande : les fichiers retouchés à la main sont gardés.</summary>
        public static void Generer() => Generer(new SessionGeneration());

        static void Generer(SessionGeneration session)
        {
            var materiaux = CreerMateriaux(session);
            var pieces = new List<PieceCatalogue>();
            foreach (var modele in PiecesMap.Toutes())
            {
                pieces.Add(new PieceCatalogue
                {
                    id = modele.Id,
                    nom = modele.Nom,
                    praticable = modele.Praticable,
                    prefab = CreerPrefab(modele, k_Prefabs, materiaux, session, out var triangles),
                    triangles = triangles
                });
            }
            foreach (var objet in PiecesMap.Objets())
                CreerPrefab(objet, Objets, materiaux, session, out _);
            foreach (var (modele, couleur, traverse) in PiecesMap.Reperes())
            {
                var unique = session.Materiau($"{k_Materiaux}{modele.Id}.mat", couleur, 0f, materiau =>
                    materiau.SetFloat("_ZTest", (float)(traverse ? CompareFunction.Always : CompareFunction.LessEqual)), "ZombieSurvivor/Repere");
                CreerPrefab(modele, Objets, new Materiaux { Decor = unique }, session, out _);
            }
            session.Donnees<CataloguePieces>(Catalogue, catalogue =>
            {
                catalogue.pieces = pieces.ToArray();
                catalogue.continus = new[] { materiaux.Terre };
                catalogue.ciel = materiaux.Ciel;
                catalogue.cable = materiaux.Cable;
            });
            Debug.Log($"{pieces.Count} pièces de map prêtes, {pieces.Sum(piece => piece.triangles)} triangles.");
        }

        static Materiaux CreerMateriaux(SessionGeneration session) => new()
        {
            // Le même shader et les mêmes textures ; « Terre » se raccorde d'une pièce à l'autre (TextureContinue).
            Decor = session.Materiau(k_Materiaux + "MapDecor.mat", Color.white, 0f, Matieres, "ZombieSurvivor/Decor"),
            Terre = session.Materiau(k_Materiaux + "MapTerre.mat", Color.white, 0f, Matieres, "ZombieSurvivor/Decor"),
            Lueur = session.Materiau(k_Materiaux + "MapLueur.mat", new Color(1.6f, 1.6f, 1.6f), 0f,
                materiau => materiau.SetTexture("_BaseMap", Texture("MapLueur")), "Universal Render Pipeline/Unlit"),
            Flamme = session.Materiau(k_Materiaux + "MapFlamme.mat", new Color(1.3f, 1.3f, 1.3f), 0f, materiau =>
            {
                materiau.SetTexture("_BaseMap", Texture("MapFlamme"));
                Additif(materiau);
            }, "Universal Render Pipeline/Particles/Unlit"),
            Ciel = session.Materiau(k_Materiaux + "MapCiel.mat", Color.white, 0f, null, "ZombieSurvivor/Ciel de nuit"),
            Cable = session.Materiau(k_Materiaux + "MapCable.mat", new Color(0.03f, 0.03f, 0.035f), 0f, null, "Universal Render Pipeline/Unlit")
        };

        static void Matieres(Material materiau)
        {
            materiau.SetTexture("_Surfaces", Tableau("Surfaces_Couleur", true));
            materiau.SetTexture("_Reliefs", Tableau("Surfaces_Relief", false));
        }

        /// <summary>Importe une planche de Outils/Matieres/surfaces.py comme un tableau de trente-deux textures.</summary>
        public static Texture2DArray Tableau(string nom, bool couleur)
        {
            var chemin = k_Textures + nom + ".png";
            if (AssetImporter.GetAtPath(chemin) is not TextureImporter import)
                throw new System.IO.FileNotFoundException($"Image introuvable : {chemin}. Lancer Outils/Matieres/surfaces.py.");
            var reglages = new TextureImporterSettings();
            import.ReadTextureSettings(reglages);
            var ordinateur = import.GetPlatformTextureSettings("Standalone");
            if (reglages.textureShape != TextureImporterShape.Texture2DArray || reglages.sRGBTexture != couleur || !ordinateur.overridden
                || reglages.flipbookRows != Surfaces.Nombre / 4)
            {
                reglages.textureType = TextureImporterType.Default;
                reglages.textureShape = TextureImporterShape.Texture2DArray;
                reglages.flipbookColumns = 4;
                reglages.flipbookRows = Surfaces.Nombre / 4;
                reglages.sRGBTexture = couleur;
                reglages.alphaSource = TextureImporterAlphaSource.FromInput;
                reglages.alphaIsTransparency = false;
                reglages.mipmapEnabled = true;
                reglages.streamingMipmaps = false;
                reglages.npotScale = TextureImporterNPOTScale.None;
                reglages.wrapMode = TextureWrapMode.Repeat;
                reglages.filterMode = FilterMode.Trilinear;
                reglages.aniso = 8;
                import.SetTextureSettings(reglages);
                import.maxTextureSize = 8192;
                ordinateur.overridden = true;
                ordinateur.maxTextureSize = 8192;
                ordinateur.format = TextureImporterFormat.BC7;
                import.SetPlatformTextureSettings(ordinateur);
                import.SaveAndReimport();
            }
            return SessionGeneration.Charger<Texture2DArray>(chemin);
        }

        /// <summary>Le feu ajoute sa lumière à ce qui est derrière lui.</summary>
        static void Additif(Material materiau)
        {
            materiau.SetFloat("_Surface", 1f);
            materiau.SetFloat("_Blend", 2f);
            materiau.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            materiau.SetFloat("_DstBlend", (float)BlendMode.One);
            materiau.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            materiau.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            materiau.SetFloat("_ZWrite", 0f);
            materiau.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            materiau.SetOverrideTag("RenderType", "Transparent");
            materiau.renderQueue = (int)RenderQueue.Transparent;
        }

        static Texture2D Texture(string nom, bool relief = false)
        {
            var chemin = k_Textures + nom + ".png";
            SessionGeneration.Charger<Texture2D>(chemin);
            var import = (TextureImporter)AssetImporter.GetAtPath(chemin);
            var type = relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (import.textureType != type || import.anisoLevel != 6 || import.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                import.textureType = type;
                import.wrapMode = TextureWrapMode.Repeat;
                import.anisoLevel = 6; // le sol est presque toujours vu de biais
                import.textureCompression = TextureImporterCompression.CompressedHQ;
                import.SaveAndReimport();
            }
            return SessionGeneration.Charger<Texture2D>(chemin);
        }

        static GameObject CreerPrefab(ModelePiece modele, string dossier, Materiaux materiaux, SessionGeneration session, out int triangles)
        {
            var racine = new GameObject(modele.Id) { layer = Couches.Map };
            Heurter(racine, modele.Collisions);

            triangles = 0;
            if (modele.Dessin != null)
                triangles += Montrer(Enfant("Visuel", racine.transform), modele, modele.Id, modele.Dessin, materiaux, session);

            if (modele.Porte != null)
            {
                var elements = new Transform[modele.Porte.Length];
                for (var i = 0; i < elements.Length; i++)
                {
                    var element = Enfant($"Élément {i + 1}", racine.transform);
                    triangles += Montrer(element, modele, $"{modele.Id}-{i + 1}", modele.Porte[i], materiaux, session);
                    elements[i] = element.transform;
                }
                Relier(racine.AddComponent<PorteMap>(), "m_Elements", elements);
            }

            if (modele.Arme is { } arme)
            {
                var ancre = Enfant("Ancre", racine.transform).transform;
                ancre.localPosition = arme.position;
                ancre.localRotation = arme.rotation;
                Relier(racine.AddComponent<SupportArme>(), "m_Ancre", ancre);
            }

            if (modele.Flamme is { } flamme)
                AllumerFlamme(Enfant("Flamme", racine.transform), flamme, materiaux.Flamme);
            if (modele.Machine != null)
                triangles += Animer(racine, modele, materiaux, session);
            return session.Prefab(racine, dossier + modele.Id + ".prefab");
        }

        static void Heurter(GameObject objet, Boite[] boites)
        {
            for (var i = 0; i < boites.Length; i++)
            {
                var boite = boites[i];
                var porteur = objet;
                if (boite.Angles != Vector3.zero)
                {
                    porteur = Enfant($"Collision {i + 1}", objet.transform);
                    porteur.transform.localRotation = Quaternion.Euler(boite.Angles);
                    porteur.transform.localPosition = boite.Centre;
                }
                var collision = porteur.AddComponent<BoxCollider>();
                collision.center = porteur == objet ? boite.Centre : Vector3.zero;
                collision.size = boite.Taille;
            }
        }

        /// <summary>Ajoute les parties qui bougent, s'allument ou disparaissent, et le composant qui les commande.</summary>
        static int Animer(GameObject racine, ModelePiece modele, Materiaux materiaux, SessionGeneration session)
        {
            var machine = modele.Machine;
            var anime = racine.AddComponent<ObjetAnime>();
            var triangles = 0;
            GameObject Partie(string nom, Transform parent, Vector3 place, System.Action<Sculpteur> dessin)
            {
                var partie = Enfant(nom, parent);
                partie.transform.localPosition = place;
                triangles += Montrer(partie, modele, $"{modele.Id}-{nom.ToLowerInvariant().Replace(' ', '-').Replace('é', 'e')}", dessin, materiaux, session);
                return partie;
            }

            var ancre = Enfant("Ancre", racine.transform).transform;
            ancre.localPosition = machine.Ancre;
            Relier(anime, "m_Ancre", ancre);

            var porteur = racine.transform;
            if (machine.Present != null)
            {
                var present = Partie("Présent", racine.transform, Vector3.zero, machine.Present);
                Heurter(present, machine.CollisionsPresent);
                Relier(anime, "m_Present", present);
                porteur = present.transform;
            }
            if (machine.Mobile != null)
                Relier(anime, "m_Mobile", Partie("Mobile", porteur, machine.Pivot, machine.Mobile).transform);
            if (machine.Lueur != null)
            {
                var lueur = Partie("Lueur", porteur, Vector3.zero, machine.Lueur);
                lueur.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (machine.Flamme is { } flamme)
                    AllumerFlamme(Enfant("Flamme", lueur.transform), flamme, materiaux.Flamme);
                Relier(anime, "m_Lueur", lueur);
            }
            Relier(anime, "m_Elements", machine.Elements.Select((element, i) =>
                (Object)Partie($"Élément {i + 1}", racine.transform, element.Place, element.Dessin).transform).ToArray());
            if (machine.Barrieres.Length > 0)
            {
                var barriere = Enfant("Barrière", racine.transform);
                barriere.layer = Couches.Barriere;
                Heurter(barriere, machine.Barrieres);
            }

            var champs = new SerializedObject(anime);
            champs.FindProperty("m_Angles").vector3Value = machine.Angles;
            champs.FindProperty("m_Course").vector3Value = machine.Course;
            champs.FindProperty("m_Duree").floatValue = machine.Duree;
            champs.FindProperty("m_Teinte").colorValue = machine.Teinte;
            champs.ApplyModifiedPropertiesWithoutUndo();
            return triangles;
        }

        static GameObject Enfant(string nom, Transform parent)
        {
            var enfant = new GameObject(nom) { layer = Couches.Map };
            enfant.transform.SetParent(parent, false);
            return enfant;
        }

        static int Montrer(GameObject objet, ModelePiece modele, string nom, System.Action<Sculpteur> dessin, Materiaux materiaux,
            SessionGeneration session)
        {
            var sculpteur = new Sculpteur(Graine(nom)) { Sol = modele.Sol };
            dessin(sculpteur);
            var chemin = k_Modeles + nom + ".asset";
            Resources.UnloadAsset(session.Maillage(sculpteur.Terminer(nom, modele.AuSol, out var matieres), chemin));
            // Rechargé : sinon, la carte graphique garde l'ancienne forme jusqu'au redémarrage de l'éditeur.
            var maillage = SessionGeneration.Charger<Mesh>(chemin);
            objet.AddComponent<MeshFilter>().sharedMesh = maillage;
            var rendu = objet.AddComponent<MeshRenderer>();
            rendu.sharedMaterials = matieres.Select(materiaux.Pour).ToArray();
            rendu.shadowCastingMode = modele.Ombre;
            return maillage.triangles.Length / 3;
        }

        /// <summary>Une graine par nom : ajouter une pièce ne redessine pas les autres.</summary>
        static int Graine(string nom)
        {
            var graine = 17;
            foreach (var lettre in nom)
                graine = unchecked(graine * 31 + lettre);
            return graine;
        }

        static void Relier(Component composant, string champ, params Object[] valeurs)
        {
            var objet = new SerializedObject(composant);
            var propriete = objet.FindProperty(champ);
            if (propriete.isArray)
            {
                propriete.arraySize = valeurs.Length;
                for (var i = 0; i < valeurs.Length; i++)
                    propriete.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
            }
            else
                propriete.objectReferenceValue = valeurs[0];
            objet.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AllumerFlamme(GameObject objet, Vector3 position, Material materiau)
        {
            objet.transform.localPosition = position;
            objet.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // les particules partent vers +Z

            var feu = objet.AddComponent<ParticleSystem>();
            var principal = feu.main;
            principal.duration = 2f;
            principal.prewarm = true;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.46f);
            principal.maxParticles = 24;

            var emission = feu.emission;
            emission.rateOverTime = 20f;

            var forme = feu.shape;
            forme.shapeType = ParticleSystemShapeType.Cone;
            forme.angle = 5f;
            forme.radius = 0.11f;

            var taille = feu.sizeOverLifetime;
            taille.enabled = true;
            taille.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.35f)));

            var couleur = feu.colorOverLifetime;
            couleur.enabled = true;
            var degrade = new Gradient();
            degrade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            couleur.color = degrade;

            var images = feu.textureSheetAnimation;
            images.enabled = true;
            images.numTilesX = 2;
            images.numTilesY = 2;
            images.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            images.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

            var rendu = objet.GetComponent<ParticleSystemRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
        }
    }
}
