using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Contrôle une map avant de la charger. Les oublis sont expliqués à celui qui la construit, et tout ce qui
    /// pourrait planter ou figer le jeu est refusé : le fichier peut venir d'un inconnu.
    /// </summary>
    public static class ValidateurMap
    {
        /// <summary>Une partie accueille 8 joueurs : il faut autant de départs.</summary>
        public const int Places = 8;

        public const int ZonesMaximum = 64;
        public const int BoitesMaximum = 64;
        public const int PiecesMaximum = 12000;
        public const int DepartsMaximum = 32;
        public const int ApparitionsMaximum = 256;
        public const int ObjetsMaximum = 250;
        public const int LumieresMaximum = 64;
        public const int OmbresMaximum = 4;
        public const long TrianglesMaximum = 6_000_000;

        /// <summary>Pièces dans un même cube de 4 m : au-delà, les collisions ralentissent tout.</summary>
        public const int PiecesParCube = 200;

        public const int PrixMaximum = 1_000_000;

        public const int BarricadesMaximum = 32;
        public const int ReglesMaximum = 128;
        public const int EtapesParRegle = 8;
        public const int ComposantsMaximum = 16;

        /// <summary>Plus grand nombre permis dans une règle : points donnés, round, ennemis tués.</summary>
        public const int NombreMaximum = 100_000;
        const float k_VolumePiege = 20f;

        const int k_MessagesMaximum = 40;
        const int k_LongueurMessage = 200;
        const float k_Cube = 4f;
        const float k_LimiteCases = Compression.DemiCarte / MapDefinition.Case;

        /// <summary>Distance entre une porte et le bord d'une zone qu'elle touche.</summary>
        const float k_VoisinageDePorte = 2f;

        /// <summary>Un point posé au sol peut dépasser un peu de sa zone, à cause des arrondis.</summary>
        const float k_MargePoint = 0.1f;

        const float k_EcartDeparts = 0.7f;

        /// <summary>Problèmes de la map, en français. Vide : elle peut être chargée.</summary>
        /// <param name="noms">Noms d'armes, d'atouts, d'équipements et de bonus qui existent. Null : ils ne sont pas contrôlés.</param>
        public static List<string> Valider(MapDefinition map, CataloguePieces catalogue, NomsConnus noms)
        {
            noms ??= new NomsConnus();
            var messages = new List<string>();
            if (map == null)
            {
                messages.Add("La map est vide.");
                return messages;
            }

            // Quantités et nombres d'abord : le reste peut alors calculer sans risque.
            Quantites(map, messages);
            if (messages.Count == 0)
                Nombres(map, messages);
            if (messages.Count > 0)
                return Abreger(messages);

            Identite(map, messages);
            Ambiance(map.ambiance, messages);
            var zones = Zones(map, messages);
            Pieces(map, catalogue, messages);
            Objets(map, catalogue, noms, zones, messages);
            Regles(map, noms, zones, messages);
            Lumieres(map, messages);
            Departs(map, messages);
            Apparitions(map, zones, messages);
            Acces(map, messages);
            return Abreger(messages);
        }

        /// <summary>Les messages citent le fichier : un texte démesuré ou plein de balises ne doit pas gêner l'affichage.</summary>
        static List<string> Abreger(List<string> messages)
        {
            var reste = messages.Count - k_MessagesMaximum;
            if (reste > 0)
            {
                messages.RemoveRange(k_MessagesMaximum, reste);
                messages.Add($"… et {reste} autre(s) problème(s).");
            }
            for (var i = 0; i < messages.Count; i++)
            {
                if (messages[i].Length > k_LongueurMessage)
                    messages[i] = messages[i][..k_LongueurMessage] + "…";
                messages[i] = messages[i].Replace('<', ' ').Replace('>', ' ');
            }
            return messages;
        }

        static void Quantites(MapDefinition map, List<string> messages)
        {
            Compter(map.zones, ZonesMaximum, "zones", messages);
            Compter(map.pieces, PiecesMaximum, "pièces", messages);
            Compter(map.departs, DepartsMaximum, "départs", messages);
            Compter(map.apparitions, ApparitionsMaximum, "apparitions", messages);
            Compter(map.objets, ObjetsMaximum, "objets", messages);
            Compter(map.lumieres, LumieresMaximum, "lumières", messages);
            Compter(map.regles, ReglesMaximum, "règles", messages);
            if (map.ambiance == null)
                messages.Add("L'ambiance manque.");
            if (messages.Count > 0)
                return;

            foreach (var zone in map.zones)
                Compter(zone.boites, BoitesMaximum, $"volumes dans la zone « {zone.id} »", messages);
            foreach (var objet in map.objets)
            {
                Compter(objet.ouvre, ZonesMaximum, $"zones ouvertes par « {objet.id} »", messages);
                Compter(objet.composants, ComposantsMaximum, $"composants de « {objet.id} »", messages);
                if (objet.volume == null || objet.arrivee == null)
                    messages.Add($"Objet « {objet.id} » abîmé.");
            }
            foreach (var regle in map.regles)
            {
                Compter(regle.si, EtapesParRegle, $"conditions dans la règle « {regle.id} »", messages);
                Compter(regle.alors, EtapesParRegle, $"actions dans la règle « {regle.id} »", messages);
                if (regle.quand == null)
                    messages.Add($"Règle « {regle.id} » : elle n'a pas de déclencheur.");
            }
        }

        static void Compter<T>(T[] liste, int maximum, string nom, List<string> messages) where T : class
        {
            if (liste == null || Array.IndexOf(liste, null) >= 0)
                messages.Add($"Liste abîmée : {nom}.");
            else if (liste.Length > maximum)
                messages.Add($"Trop de {nom} : {liste.Length}, pour {maximum} au plus.");
        }

        static void Nombres(MapDefinition map, List<string> messages)
        {
            foreach (var zone in map.zones)
            {
                foreach (var b in zone.boites)
                {
                    Position(b.x, b.y, b.z, $"Zone « {zone.id} »", messages);
                    Position(b.x + b.largeur, b.y + b.hauteur, b.z + b.profondeur, $"Zone « {zone.id} »", messages);
                    if (!(b.largeur > 0f && b.hauteur > 0f && b.profondeur > 0f))
                        messages.Add($"Zone « {zone.id} » : un volume a une taille nulle ou négative.");
                }
            }
            for (var i = 0; i < map.pieces.Length; i++)
            {
                var piece = map.pieces[i];
                Position(piece.x, piece.y, piece.z, Nom(i, piece), messages);
                Fini(piece.rotation, Nom(i, piece), messages);
            }
            Points(map.departs, "Départ", messages);
            Points(map.apparitions, "Apparition", messages);
            foreach (var objet in map.objets)
            {
                Position(objet.x, objet.y, objet.z, $"Objet « {objet.id} »", messages);
                Fini(objet.rotation, $"Objet « {objet.id} »", messages);
                Position(objet.arrivee.x, objet.arrivee.y, objet.arrivee.z, $"Arrivée de « {objet.id} »", messages);
                Fini(objet.arrivee.rotation, $"Arrivée de « {objet.id} »", messages);
                var v = objet.volume;
                Position(v.x, v.y, v.z, $"Volume de « {objet.id} »", messages);
                Position(v.x + v.largeur, v.y + v.hauteur, v.z + v.profondeur, $"Volume de « {objet.id} »", messages);
            }
            for (var i = 0; i < map.lumieres.Length; i++)
                Position(map.lumieres[i].x, map.lumieres[i].y, map.lumieres[i].z, $"Lumière n° {i + 1}", messages);
        }

        static void Points(PointMap[] points, string nom, List<string> messages)
        {
            for (var i = 0; i < points.Length; i++)
            {
                Position(points[i].x, points[i].y, points[i].z, $"{nom} n° {i + 1}", messages);
                Fini(points[i].rotation, $"{nom} n° {i + 1}", messages);
            }
        }

        static void Position(float x, float y, float z, string nom, List<string> messages)
        {
            // Écrit à l'envers, le test refuse aussi NaN.
            if (!(Mathf.Abs(x) <= k_LimiteCases && Mathf.Abs(y) <= k_LimiteCases && Mathf.Abs(z) <= k_LimiteCases))
                messages.Add($"{nom} : hors de la map, qui va jusqu'à {Compression.DemiCarte:0} m du centre.");
        }

        static void Fini(float angle, string nom, List<string> messages)
        {
            if (float.IsNaN(angle) || float.IsInfinity(angle))
                messages.Add($"{nom} : rotation incorrecte.");
        }

        static void Identite(MapDefinition map, List<string> messages)
        {
            if (!BibliothequeMaps.IdValide(map.id))
                messages.Add("Identifiant de la map : minuscules sans accent, chiffres et tirets, "
                             + $"{BibliothequeMaps.LongueurId} caractères au plus.");
            if (map.format < 1 || map.format > MapDefinition.FormatActuel)
                messages.Add($"Format {map.format} inconnu.");
            if (map.version < 1)
                messages.Add("La version de la map doit être au moins 1.");
            Texte(map.nom, 60, true, "Nom de la map", messages);
            Texte(map.description, 1000, false, "Description de la map", messages);
        }

        /// <summary>Un nom est affiché tel quel chez tous les joueurs : ni balises de mise en forme ni caractères invisibles.</summary>
        static void Texte(string texte, int maximum, bool obligatoire, string nom, List<string> messages)
        {
            if (string.IsNullOrWhiteSpace(texte))
            {
                if (obligatoire)
                    messages.Add($"{nom} : il manque.");
            }
            else if (texte.Length > maximum)
                messages.Add($"{nom} : {maximum} caractères au plus.");
            else if (texte.Any(c => c is '<' or '>' || char.IsControl(c) && c != '\n'))
                messages.Add($"{nom} : caractère interdit.");
        }

        static void Ambiance(AmbianceMap ambiance, List<string> messages)
        {
            Couleur(ambiance.ciel, "du ciel", messages);
            Couleur(ambiance.ambiante, "ambiante", messages);
            Couleur(ambiance.brouillard, "du brouillard", messages);
            Couleur(ambiance.astre, "de la lune", messages);
            Entre(ambiance.densiteBrouillard, 0f, 0.5f, "Densité du brouillard", messages);
            Entre(ambiance.intensiteAstre, 0f, 10f, "Intensité de la lune", messages);
            Entre(ambiance.hauteurAstre, 0f, 90f, "Hauteur de la lune", messages);
            Entre(ambiance.directionAstre, -360f, 360f, "Direction de la lune", messages);
        }

        static void Couleur(string couleur, string nom, List<string> messages)
        {
            if (!AmbianceAppliquee.LireCouleur(couleur, out _))
                messages.Add($"Couleur {nom} incorrecte : il faut « #RRVVBB ».");
        }

        static void Entre(float valeur, float minimum, float maximum, string nom, List<string> messages)
        {
            if (!(valeur >= minimum && valeur <= maximum))
                messages.Add($"{nom} : il faut une valeur entre {minimum} et {maximum}.");
        }

        static HashSet<string> Zones(MapDefinition map, List<string> messages)
        {
            if (map.zones.Length == 0)
                messages.Add("Il faut au moins une zone.");
            else if (!map.zones.Any(z => z.ouverte))
                messages.Add("Aucune zone n'est ouverte au début de la partie.");

            var ids = new HashSet<string>();
            foreach (var zone in map.zones)
            {
                if (!BibliothequeMaps.IdValide(zone.id))
                    messages.Add($"Zone « {zone.id} » : identifiant incorrect.");
                else if (!ids.Add(zone.id))
                    messages.Add($"Zone « {zone.id} » en double.");
                if (zone.boites.Length == 0)
                    messages.Add($"Zone « {zone.id} » : elle n'a aucun volume.");
                Texte(zone.nom, 60, false, $"Nom de la zone « {zone.id} »", messages);
            }
            return ids;
        }

        static void Pieces(MapDefinition map, CataloguePieces catalogue, List<string> messages)
        {
            var parCube = new Dictionary<Vector3Int, int>();
            var triangles = 0L;
            for (var i = 0; i < map.pieces.Length; i++)
            {
                var piece = map.pieces[i];
                var modele = catalogue.Trouver(piece.piece);
                if (modele == null || modele.prefab == null)
                {
                    messages.Add($"{Nom(i, piece)} : pièce inconnue.");
                    continue;
                }

                triangles += modele.triangles;
                var cube = Vector3Int.FloorToInt(MapDefinition.Monde(piece.x, piece.y, piece.z) / k_Cube);
                parCube.TryGetValue(cube, out var nombre);
                parCube[cube] = nombre + 1;
                if (nombre == PiecesParCube)
                    messages.Add($"Trop de pièces au même endroit, autour de {Vector3.Scale(cube, Vector3.one * k_Cube)}.");
            }
            if (triangles > TrianglesMaximum)
                messages.Add($"Décor trop détaillé : {triangles / 1000} milliers de triangles, pour {TrianglesMaximum / 1000} au plus.");
        }

        static bool Connu(Func<string, bool> existe, string nom) => !string.IsNullOrEmpty(nom) && (existe == null || existe(nom));

        static void Objets(MapDefinition map, CataloguePieces catalogue, NomsConnus noms, HashSet<string> zones, List<string> messages)
        {
            var ids = new HashSet<string>();
            foreach (var objet in map.objets)
            {
                var nom = $"Objet « {objet.id} »";
                if (!BibliothequeMaps.IdValide(objet.id))
                    messages.Add($"{nom} : identifiant incorrect.");
                else if (!ids.Add(objet.id))
                    messages.Add($"{nom} en double.");
                if (objet.prix is < 0 or > PrixMaximum)
                    messages.Add($"{nom} : prix incorrect ({objet.prix}).");

                var modele = catalogue.Trouver(objet.piece);
                var prefab = modele != null ? modele.prefab : null;
                if (prefab == null)
                    messages.Add($"{nom} : pièce « {objet.piece} » inconnue.");

                switch (objet.type)
                {
                    case ObjetMap.Porte:
                        if (prefab != null && !prefab.TryGetComponent<PorteMap>(out _))
                            messages.Add($"{nom} : la pièce « {objet.piece} » n'est pas une porte.");
                        if (objet.ouvre.Length == 0)
                            messages.Add($"{nom} : cette porte n'ouvre aucune zone.");
                        foreach (var zone in objet.ouvre)
                        {
                            if (!zones.Contains(zone))
                                messages.Add($"{nom} : la zone « {zone} » n'existe pas.");
                        }
                        break;
                    case ObjetMap.ArmeMurale:
                        if (prefab != null && !prefab.TryGetComponent<SupportArme>(out _))
                            messages.Add($"{nom} : la pièce « {objet.piece} » ne peut pas porter une arme.");
                        if (!Connu(noms.Arme, objet.arme))
                            messages.Add($"{nom} : arme « {objet.arme} » inconnue.");
                        break;
                    case var type when Array.IndexOf(ObjetMap.Types, type) < 0:
                        messages.Add($"{nom} : type « {objet.type} » inconnu.");
                        break;
                    default:
                        if (prefab != null && !prefab.TryGetComponent<ObjetAnime>(out _))
                            messages.Add($"{nom} : la pièce « {objet.piece} » n'est pas une machine.");
                        Machine(map, objet, noms, nom, messages);
                        break;
                }
            }
            var barricades = map.objets.Count(o => o.type == ObjetMap.Barricade);
            if (barricades > BarricadesMaximum)
                messages.Add($"Trop de barricades : {barricades}, pour {BarricadesMaximum} au plus.");
        }

        static void Machine(MapDefinition map, ObjetMap objet, NomsConnus noms, string nom, List<string> messages)
        {
            switch (objet.type)
            {
                case ObjetMap.Atout when !Connu(noms.Atout, objet.atout):
                    messages.Add($"{nom} : atout « {objet.atout} » inconnu.");
                    break;
                case ObjetMap.Composant:
                    Texte(objet.nom, 40, true, $"Nom du composant « {objet.id} »", messages);
                    break;
                case ObjetMap.Etabli:
                    if (!Connu(noms.Equipement, objet.fabrique) && !Connu(noms.Arme, objet.fabrique))
                        messages.Add($"{nom} : « {objet.fabrique} » n'est ni un équipement ni une arme.");
                    foreach (var composant in objet.composants)
                    {
                        if (!map.objets.Any(o => o.type == ObjetMap.Composant && o.id == composant))
                            messages.Add($"{nom} : le composant « {composant} » n'existe pas.");
                    }
                    break;
                case ObjetMap.Piege:
                    var taille = MapDefinition.Monde(objet.volume.largeur, objet.volume.hauteur, objet.volume.profondeur);
                    if (!(taille.x > 0f && taille.y > 0f && taille.z > 0f && taille.x <= k_VolumePiege && taille.y <= k_VolumePiege && taille.z <= k_VolumePiege))
                        messages.Add($"{nom} : le volume du piège doit avoir des côtés de {k_VolumePiege:0} m au plus.");
                    break;
                case ObjetMap.Tyrolienne:
                    // Sinon, elle ferait passer derrière une porte sans la payer.
                    if (!map.zones.Any(z => z.ouverte && Contient(z, objet.arrivee.Monde, k_MargePoint)))
                        messages.Add($"{nom} : son arrivée doit être dans une zone ouverte dès le début.");
                    break;
            }
        }

        static void Regles(MapDefinition map, NomsConnus noms, HashSet<string> zones, List<string> messages)
        {
            var ids = new HashSet<string>();
            foreach (var regle in map.regles)
            {
                var nom = $"Règle « {regle.id} »";
                if (!BibliothequeMaps.IdValide(regle.id))
                    messages.Add($"{nom} : identifiant incorrect.");
                else if (!ids.Add(regle.id))
                    messages.Add($"{nom} en double.");
                if (regle.alors.Length == 0)
                    messages.Add($"{nom} : elle ne fait rien.");

                Type(EvenementMap.Types, regle.quand.type, $"{nom}, déclencheur", messages);
                Nombre(regle.quand.nombre, $"{nom}, déclencheur", messages);
                Cible(regle.quand.type, regle.quand.cible, $"{nom}, déclencheur");
                foreach (var condition in regle.si)
                {
                    Type(ConditionMap.Types, condition.type, $"{nom}, condition", messages);
                    Nombre(condition.nombre, $"{nom}, condition", messages);
                    Cible(condition.type, condition.cible, $"{nom}, condition");
                }
                foreach (var action in regle.alors)
                {
                    Type(ActionMap.Types, action.type, $"{nom}, action", messages);
                    Action(action, $"{nom}, action");
                }
            }

            // Les noms des types sont les mêmes pour un déclencheur et pour une condition.
            void Cible(string type, string cible, string nom)
            {
                if (type == EvenementMap.Objet && !map.objets.Any(o => o.id == cible))
                    messages.Add($"{nom} : l'objet « {cible} » n'existe pas.");
                else if (type is EvenementMap.Zone or ConditionMap.ZoneOuverte && !zones.Contains(cible))
                    messages.Add($"{nom} : la zone « {cible} » n'existe pas.");
                else if (type == EvenementMap.Compteur && !BibliothequeMaps.IdValide(cible))
                    messages.Add($"{nom} : nom de compteur incorrect.");
            }

            void Action(ActionMap action, string nom)
            {
                switch (action.type)
                {
                    case ActionMap.Ouvrir when !map.objets.Any(o => o.type == ObjetMap.Porte && o.id == action.cible):
                        messages.Add($"{nom} : la porte « {action.cible} » n'existe pas.");
                        break;
                    case ActionMap.Etat when !map.objets.Any(o => o.type == ObjetMap.Levier && o.id == action.cible) || action.nombre is < 0 or > 1:
                        messages.Add($"{nom} : il faut un levier qui existe et un état 0 ou 1.");
                        break;
                    case ActionMap.Message:
                        Texte(action.texte, 120, true, $"{nom}, message", messages);
                        break;
                    case ActionMap.Bonus when !Connu(noms.Bonus, action.cible):
                        messages.Add($"{nom} : bonus « {action.cible} » inconnu.");
                        break;
                    case ActionMap.Compteur when !BibliothequeMaps.IdValide(action.cible) || action.nombre is < -1000 or > 1000:
                        messages.Add($"{nom} : compteur incorrect.");
                        break;
                    case ActionMap.Points:
                        Nombre(action.nombre, nom, messages);
                        break;
                    case ActionMap.Brouillard:
                        Entre(action.nombre, 1f, 300f, $"{nom}, durée du brouillard", messages);
                        break;
                    case ActionMap.Bombardement:
                        Entre(action.nombre, 1f, 30f, $"{nom}, nombre d'obus", messages);
                        break;
                }
            }
        }

        static void Type(string[] types, string type, string nom, List<string> messages)
        {
            if (Array.IndexOf(types, type) < 0)
                messages.Add($"{nom} : type « {type} » inconnu.");
        }

        static void Nombre(int nombre, string nom, List<string> messages)
        {
            if (nombre is < 0 or > NombreMaximum)
                messages.Add($"{nom} : nombre incorrect ({nombre}).");
        }

        static void Lumieres(MapDefinition map, List<string> messages)
        {
            for (var i = 0; i < map.lumieres.Length; i++)
            {
                var lumiere = map.lumieres[i];
                var nom = $"Lumière n° {i + 1}";
                if (!AmbianceAppliquee.LireCouleur(lumiere.couleur, out _))
                    messages.Add($"{nom} : couleur incorrecte, il faut « #RRVVBB ».");
                Entre(lumiere.intensite, 0f, 100f, $"{nom}, intensité", messages);
                Entre(lumiere.portee, 0.1f, 40f, $"{nom}, portée", messages);
            }
            var ombres = map.lumieres.Count(l => l.ombres);
            if (ombres > OmbresMaximum)
                messages.Add($"Trop de lumières avec des ombres : {ombres}, pour {OmbresMaximum} au plus.");
        }

        static void Departs(MapDefinition map, List<string> messages)
        {
            if (map.departs.Length < Places)
                messages.Add($"Il faut {Places} départs, un par joueur : il y en a {map.departs.Length}.");

            for (var i = 0; i < map.departs.Length; i++)
            {
                if (!map.zones.Any(z => z.ouverte && Contient(z, map.departs[i].Monde, k_MargePoint)))
                    messages.Add($"Départ n° {i + 1} : il n'est pas dans une zone ouverte au début.");
                for (var j = 0; j < i; j++)
                {
                    if ((map.departs[i].Monde - map.departs[j].Monde).sqrMagnitude < k_EcartDeparts * k_EcartDeparts)
                        messages.Add($"Départs n° {j + 1} et {i + 1} : deux joueurs s'y chevaucheraient.");
                }
            }
        }

        static void Apparitions(MapDefinition map, HashSet<string> zones, List<string> messages)
        {
            for (var i = 0; i < map.apparitions.Length; i++)
            {
                var point = map.apparitions[i];
                if (!zones.Contains(point.zone))
                    messages.Add($"Apparition n° {i + 1} : la zone « {point.zone} » n'existe pas.");
                else if (!map.zones.Any(z => z.id == point.zone && Contient(z, point.Monde, k_MargePoint)))
                    messages.Add($"Apparition n° {i + 1} : elle n'est pas dans sa zone « {point.zone} ».");
            }
            foreach (var zone in zones)
            {
                if (!map.apparitions.Any(a => a.zone == zone))
                    messages.Add($"Zone « {zone} » : il faut au moins une apparition d'ennemis.");
            }
        }

        /// <summary>
        /// Part des zones ouvertes et achète toutes les portes que l'on peut toucher. Une zone jamais atteinte
        /// est une erreur : personne ne pourrait y aller. Le vrai trajet à pied est contrôlé une fois la map construite.
        /// </summary>
        static void Acces(MapDefinition map, List<string> messages)
        {
            var atteintes = new HashSet<string>(map.zones.Where(z => z.ouverte).Select(z => z.id));
            // Une porte verrouillée ne compte que si une règle peut l'ouvrir.
            var portes = map.objets.Where(o => o.type == ObjetMap.Porte && (!o.verrouillee || map.regles
                .Any(r => r.alors.Any(a => a.type == ActionMap.Ouvrir && a.cible == o.id)))).Select(o => (o.ouvre, Voisines: map.zones
                .Where(z => Contient(z, MapDefinition.Monde(o.x, o.y, o.z), k_VoisinageDePorte))
                .Select(z => z.id).ToArray())).ToArray();
            for (var avance = true; avance;)
            {
                avance = false;
                foreach (var (ouvre, voisines) in portes)
                {
                    if (ouvre.All(atteintes.Contains) || !voisines.Any(atteintes.Contains))
                        continue;
                    atteintes.UnionWith(ouvre);
                    avance = true;
                }
            }

            foreach (var zone in map.zones)
            {
                if (!atteintes.Contains(zone.id))
                    messages.Add($"Zone « {zone.id} » inaccessible : aucune porte ne l'ouvre depuis le départ.");
            }
        }

        static bool Contient(ZoneMap zone, Vector3 point, float marge)
        {
            foreach (var boite in zone.boites)
            {
                var volume = boite.Monde();
                volume.Expand(marge * 2f);
                if (volume.Contains(point))
                    return true;
            }
            return false;
        }

        static string Nom(int numero, PieceMap piece) => $"Pièce n° {numero + 1} (« {piece.piece} »)";
    }
}
