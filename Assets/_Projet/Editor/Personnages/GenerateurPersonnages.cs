using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>
    /// Fabrique les joueurs et les zombies à partir des modèles et des animations importés. Les modèles et les
    /// textures viennent des scripts de Outils/Personnages.
    /// </summary>
    public static class GenerateurPersonnages
    {
        const string k_Materiaux = "Assets/_Projet/Materiaux/";
        const string k_Maillages = "Assets/_Projet/Modeles/Personnages/Maillages/";
        const string k_Prefabs = "Assets/_Projet/Prefabs/Personnages/";
        const string k_Donnees = "Assets/_Projet/Donnees/Ennemis/";

        const string k_Animations = k_Donnees + "Animations.asset";
        const string k_MateriauZombie = k_Materiaux + "Personnage Zombie.mat";
        const string k_MateriauSoldat = k_Materiaux + "Personnage Soldat.mat";
        const string k_Zombie = k_Prefabs + "Zombie.prefab";
        const string k_Joueur = k_Prefabs + "Joueur.prefab";
        const string k_DonneesZombie = k_Donnees + "Zombie.asset";
        const string k_Catalogue = k_Donnees + "CatalogueEnnemis.asset";

        static IEnumerable<string> Fichiers
        {
            get
            {
                foreach (var chemin in new[] { k_Animations, k_MateriauZombie, k_MateriauSoldat, k_Zombie, k_Joueur, k_DonneesZombie, k_Catalogue })
                    yield return chemin;
                if (AssetDatabase.IsValidFolder(k_Maillages.TrimEnd('/')))
                    foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { k_Maillages.TrimEnd('/') }))
                        yield return AssetDatabase.GUIDToAssetPath(guid);
            }
        }

        [MenuItem("Tools/Projet/Générer/Personnages")]
        static void Menu()
        {
            var session = SessionGeneration.DepuisMenu(Fichiers.Distinct().ToArray());
            if (session != null)
                Generer(session);
        }

        /// <summary>Utilisable en ligne de commande. Garde les fichiers modifiés à la main.</summary>
        public static void Generer() => Generer(new SessionGeneration());

        static void Generer(SessionGeneration session)
        {
            ImportPersonnages.Regler();
            var modele = new ModelePersonnages();
            var animations = session.Donnees<BanqueAnimations>(k_Animations, banque => banque.Definir(CuissonAnimations.Cuire()));
            Zombies(session, modele, animations);
            Joueurs(session, modele, animations);
            AssetDatabase.SaveAssets();
            RechargerMaillages();
        }

        /// <summary>
        /// Un maillage remplacé garde ses anciens poids côté affichage jusqu'à son prochain chargement : les manches
        /// paraîtraient déchirées dans l'éditeur.
        /// </summary>
        static void RechargerMaillages()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { k_Maillages.TrimEnd('/') }))
                Resources.UnloadAsset(AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid)));
        }

        static void Zombies(SessionGeneration session, ModelePersonnages modele, BanqueAnimations animations)
        {
            var assemblage = new AssemblageZombie(modele);
            var materiau = Materiau(session, k_MateriauZombie, ImportPersonnages.Zombie);
            var maillages = assemblage.Maillages(m => session.Maillage(m, k_Maillages + m.name + ".asset"));
            var donnees = session.Donnees<DonneesEnnemi>(k_DonneesZombie, d =>
            {
                d.id = "zombie";
                d.nom = "Zombie";
            });
            var prefab = session.Prefab(assemblage.Prefab(materiau, maillages, animations, donnees), k_Zombie);
            session.Donnees<DonneesEnnemi>(k_DonneesZombie, d => d.prefab = prefab.GetComponent<CorpsEnnemi>());
            session.Donnees<CatalogueEnnemis>(k_Catalogue, c => c.ennemis = new[] { donnees });
        }

        static void Joueurs(SessionGeneration session, ModelePersonnages modele, BanqueAnimations animations)
        {
            var assemblage = new AssemblageJoueur(modele);
            Mesh Garder(Mesh m) => session.Maillage(m, k_Maillages + m.name + ".asset");
            var materiau = Materiau(session, k_MateriauSoldat, ImportPersonnages.Soldat);
            session.Prefab(assemblage.Prefab(materiau, Garder(assemblage.Corps()), assemblage.Tetes(Garder), animations), k_Joueur);
        }

        static Material Materiau(SessionGeneration session, string chemin, string couleur) =>
            session.Materiau(chemin, Color.white, 0f, m =>
            {
                m.SetFloat("_Metallic", couleur == ImportPersonnages.Zombie ? 1f : 0f); // peau morte ou vivante
                m.SetTexture("_Surfaces", Maps.GenerateurPieces.Tableau("Surfaces_Couleur", true));
                m.SetTexture("_Reliefs", Maps.GenerateurPieces.Tableau("Surfaces_Relief", false));
                m.SetTexture("_BaseMap", SessionGeneration.Charger<Texture2D>(couleur));
                m.SetTexture("_BumpMap", SessionGeneration.Charger<Texture2D>(ImportPersonnages.Normales));
                m.SetTexture("_MasquePersonnage", SessionGeneration.Charger<Texture2D>(ImportPersonnages.Masque));
                m.EnableKeyword("_NORMALMAP");
            }, "ZombieSurvivor/Personnage");
    }
}
