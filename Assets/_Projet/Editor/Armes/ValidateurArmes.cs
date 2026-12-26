using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Cherche les oublis dans les données d'armes et de sons : identifiants en double, références absentes, valeurs
    /// incohérentes, repères mal orientés. À lancer après avoir ajouté une arme ou changé un modèle.
    /// </summary>
    public static class ValidateurArmes
    {
        static readonly Regex k_Identifiant = new("^[a-z0-9]+(-[a-z0-9]+)*$");

        [MenuItem("Tools/Projet/Vérifier les armes et les sons", priority = 60)]
        static void VerifierDepuisMenu()
        {
            var problemes = Verifier();
            foreach (var probleme in problemes)
                Debug.LogError(probleme);
            EditorUtility.DisplayDialog("Armes et sons", problemes.Count == 0
                ? "Tout est en ordre."
                : $"{problemes.Count} problème(s) :\n\n- {string.Join("\n- ", problemes.Take(12))}", "Fermer");
        }

        /// <summary>Vérifie les catalogues du projet. La liste est vide quand tout va bien.</summary>
        public static List<string> Verifier()
        {
            var problemes = new List<string>();
            Verifier(AssetDatabase.LoadAssetAtPath<CatalogueArmes>(GenerateurArmes.CheminCatalogue), problemes);
            Verifier(AssetDatabase.LoadAssetAtPath<CatalogueSons>(GenerateurSons.CheminCatalogue), problemes);
            return problemes;
        }

        public static void Verifier(CatalogueArmes catalogue, List<string> problemes)
        {
            if (catalogue == null)
            {
                problemes.Add("Catalogue des armes absent.");
                return;
            }
            if (catalogue.armes.Length == 0)
                problemes.Add("Le catalogue des armes est vide.");
            if (catalogue.armes.Length >= byte.MaxValue)
                problemes.Add("Trop d'armes : leur numéro part sur un octet.");

            for (var i = 0; i < catalogue.armes.Length; i++)
                if (catalogue.armes[i] == null)
                    problemes.Add($"Arme {i} absente du catalogue.");
            foreach (var groupe in catalogue.armes.Where(a => a != null).GroupBy(a => a.id).Where(g => g.Count() > 1))
                problemes.Add($"Identifiant en double : « {groupe.Key} » ({string.Join(", ", groupe.Select(a => a.name))}).");

            if (catalogue.armeDepart == null)
                problemes.Add("Aucune arme de départ.");
            else if (catalogue.Numero(catalogue.armeDepart) < 0)
                problemes.Add($"L'arme de départ {catalogue.armeDepart.name} n'est pas dans le catalogue.");
            else if (catalogue.armeDepart.famille != FamilleArme.Pistolet)
                problemes.Add("L'arme de départ doit être un pistolet : c'est la seule famille utilisable à terre.");

            foreach (var arme in catalogue.armes.Where(a => a != null))
                Verifier(arme, problemes);
        }

        public static void Verifier(DonneesArme arme, List<string> problemes)
        {
            void Exiger(bool correct, string message)
            {
                if (!correct)
                    problemes.Add($"{arme.name} : {message}.");
            }

            Exiger(!string.IsNullOrEmpty(arme.id) && k_Identifiant.IsMatch(arme.id),
                $"identifiant « {arme.id} » invalide, attendu des minuscules, des chiffres et des tirets");
            Exiger(!string.IsNullOrWhiteSpace(arme.nom), "nom vide");
            Exiger(arme.degats > 0f, "dégâts nuls");
            Exiger(arme.porteeEfficace <= arme.portee, "portée efficace plus grande que la portée");
            Exiger(arme.dispersionVisee <= arme.dispersionHanche, "moins précise en visant que sans viser");
            Exiger(arme.capacite is >= 1 and <= byte.MaxValue, "capacité hors limites, de 1 à 255");
            Exiger(arme.reserveDepart <= arme.reserveMaximale, "réserve de départ plus grande que la réserve maximale");
            Exiger(arme.reserveMaximale <= ushort.MaxValue, "réserve maximale trop grande pour le réseau");
            Exiger(arme.prixMunitions <= arme.prix, "munitions plus chères que l'arme");
            var verrou = arme.mecanisme == Mecanisme.VerrouLameChargeur;
            Exiger(!verrou || arme.dureeVerrou <= arme.IntervalleTir, "le verrou n'a pas le temps d'être manœuvré entre deux tirs");

            Exiger(arme.sonTir != null, "son de tir absent");
            Exiger(arme.sonVide != null, "son de percussion à vide absent");
            Exiger(arme.sonInsertion != null, "son d'insertion absent");
            Exiger(arme.sonOuverture != null, "son d'ouverture absent");
            Exiger(arme.sonFermeture != null, "son de fermeture absent");
            Exiger(verrou || arme.sonEjection != null, "son d'éjection du chargeur absent");
            foreach (var son in new[] { arme.sonTir, arme.sonVide, arme.sonInsertion, arme.sonOuverture, arme.sonFermeture, arme.sonEjection })
                Exiger(son == null || son.channels == 1, $"{(son == null ? "" : son.name)} doit être en mono pour être placé dans l'espace");

            if (arme.prefab == null)
                Exiger(false, "modèle absent");
            else
                Verifier(arme.prefab, arme.mecanisme, Exiger);
        }

        static void Verifier(ModeleArme modele, Mecanisme mecanisme, System.Action<bool, string> exiger)
        {
            var complet = true;
            foreach (var (nom, repere) in new[]
                     {
                         ("prise", modele.prise), ("prise avant", modele.priseAvant), ("bouche", modele.bouche), ("visée", modele.visee),
                         ("éjection", modele.ejection), ("détente", modele.detente), ("chargeur", modele.chargeur),
                         ("culasse", modele.culasse), ("prise de culasse", modele.priseCulasse)
                     })
            {
                exiger(repere != null, $"repère « {nom} » absent du modèle");
                complet &= repere != null;
            }
            if (!complet)
                return;

            var racine = modele.transform;
            var bouche = racine.InverseTransformPoint(modele.bouche.position);
            var visee = racine.InverseTransformPoint(modele.visee.position);
            exiger(Vector3.Angle(modele.bouche.forward, racine.forward) < 0.5f, "la bouche ne regarde pas vers +Z");
            exiger(Vector3.Angle(modele.visee.forward, modele.bouche.forward) < 1.5f, "la visée n'est pas parallèle au canon");
            exiger(visee.z < bouche.z && visee.y > bouche.y, "l'œil doit être derrière la bouche et au-dessus du canon");
            exiger(Mathf.Abs(visee.x - bouche.x) < 0.01f, "la visée est décalée sur le côté");
            exiger(modele.courseCulasse.z < -0.005f, "la culasse ne recule pas");
            exiger(modele.sortieChargeur.sqrMagnitude > 0.5f, "direction de sortie du chargeur absente");
            exiger(modele.priseCulasse.IsChildOf(modele.culasse), "la prise de culasse doit suivre la culasse");
            exiger(modele.douille != null && modele.douille.TryGetComponent(out MeshFilter etui) && etui.sharedMesh != null, "douille sans maillage");
            exiger(mecanisme != Mecanisme.VerrouLameChargeur || modele.relevageLevier != 0f, "le levier du verrou ne se relève pas");
            exiger(mecanisme != Mecanisme.VerrouLameChargeur || !modele.chargeur.gameObject.activeSelf, "la lame-chargeur doit être cachée au repos");
        }

        /// <summary>Passe tous les champs du catalogue, y compris ceux qui seront ajoutés plus tard.</summary>
        public static void Verifier(CatalogueSons catalogue, List<string> problemes)
        {
            if (catalogue == null)
            {
                problemes.Add("Catalogue des sons absent.");
                return;
            }
            foreach (var champ in typeof(CatalogueSons).GetFields())
            {
                var sons = champ.GetValue(catalogue) switch
                {
                    AudioClip[] plusieurs => plusieurs,
                    AudioClip seul => new[] { seul },
                    _ => System.Array.Empty<AudioClip>()
                };
                if (sons.Length == 0 || sons.Any(s => s == null))
                    problemes.Add($"Catalogue des sons : « {champ.Name} » est vide ou incomplet.");
            }
        }
    }
}
