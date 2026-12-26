using UnityEngine;
using ZombieSurvivor.Maps;

namespace ZombieSurvivor.Editeur.Maps
{
    // Ce que l'équipe utilise dans le camp et la tranchée, et l'histoire racontée par les règles de la map.
    public static partial class GenerateurCampDeLaPlage
    {
        const string k_Depot = "depot";

        static void Machines(Plan p)
        {
            // Au sud du camp, un seul boyau reste ouvert : les autres sont condamnés par des planches.
            p.Objet(ObjetMap.Barricade, "barricade", "barricade-nord-ouest", -12.73f, 17f, k_Sud);
            p.Objet(ObjetMap.Barricade, "barricade", "barricade-ouest", -18.77f, -5f, k_Sud);
            p.Objet(ObjetMap.Barricade, "barricade", "barricade-sud-ouest", -14f, -18.77f, k_Est);
            p.Objet(ObjetMap.Barricade, "barricade", "barricade-sud-est", 2.77f, -14f, k_Nord);
            p.Objet(ObjetMap.Barricade, "barricade", "barricade-nord-est", 2.77f, 12f, k_Sud);

            // La fiole se vend sans courant. Les autres comptoirs attendent la lumière.
            Comptoir(p, "fiole", -19.38f, -14.2f, k_Est).courant = false;
            Comptoir(p, "semelles", -7.4f, 19.3f, k_Sud);
            Comptoir(p, "the-noir", 3.45f, 2.2f, k_Ouest);
            Comptoir(p, "cuirasse", 4.62f, 1f, k_Est, k_Fond);
            Comptoir(p, "doigts-agiles", 4.62f, 12.6f, k_Est, k_Fond);
            Comptoir(p, "oeil-bleu", 12.5f, 16.45f, k_Sud, k_Fond);
            Comptoir(p, "gilet", 19.25f, -11f, k_Ouest, k_Fond);

            // Assez loin du mur pour que le couvercle s'ouvre.
            Caisse(p, "caisse-plage", -19.05f, -11f, k_Est);
            Caisse(p, "caisse-nord", -17.3f, 16.05f, k_Sud);
            Caisse(p, "caisse-tranchee", 18.9f, -8.3f, k_Ouest, k_Fond);

            p.Objet(ObjetMap.Grenades, "caisse-grenades", "grenades", 0.2f, 0.75f, k_Sud);
            p.Objet(ObjetMap.Mortier, "mortier", "mortier", -15.6f, -1f, k_Est);
            p.Objet(ObjetMap.Marchand, "etal-marchand", "etal", -8.2f, 14.2f, k_Sud);

            var piege = p.Objet(ObjetMap.Piege, "piege-barbeles", "piege-passage", 9.6f, 2f, k_Est, k_Fond);
            piege.courant = true;
            piege.volume = Volume(8.4f, -1f, 0.3f, 10.8f, 1.5f, 3.7f);

            var cable = p.Objet(ObjetMap.Tyrolienne, "tyrolienne", "cable", 19.2f, 16.3f, 225f, k_Fond);
            cable.arrivee = new PointMap { x = Plan.Cases(-10f), z = Plan.Cases(-2.5f), rotation = 146f, zone = k_Camp };

            // Le leurre se fabrique dans le camp, les mines dans la tranchée.
            Etabli(p, "etabli-leurre", "leurre", 3.4f, 4.7f, k_Ouest, 0f, "piece-fusil", "piece-gamelles", "piece-ficelle");
            p.Objet(ObjetMap.Composant, "composant-fusil", "piece-fusil", -12.1f, -8.4f, 50f).nom = "fusil brisé";
            p.Objet(ObjetMap.Composant, "composant-gamelles", "piece-gamelles", -0.9f, -16.4f, 20f).nom = "gamelles";
            p.Objet(ObjetMap.Composant, "composant-ficelle", "piece-ficelle", -15.3f, 10.6f, 0f).nom = "bobine de ficelle";
            Etabli(p, "etabli-mines", "mine", 13.5f, 3.22f, k_Sud, k_Fond, "piece-bidon", "piece-poudre");
            p.Objet(ObjetMap.Composant, "composant-bidon", "piece-bidon", 17.1f, -1.7f, 0f, k_Fond).nom = "bidon de fer-blanc";
            p.Objet(ObjetMap.Composant, "composant-poudre", "piece-poudre", 5.2f, 15.5f, 0f, k_Fond).nom = "sac de poudre";

            // Le dépôt est derrière des débris qu'aucun point n'achète : il faut le courant, puis le treuil.
            p.Objet(ObjetMap.Interrupteur, "tableau-electrique", "tableau", 11f, -14.62f, k_Sud, k_Fond);
            p.Objet(ObjetMap.Levier, "levier-signal", "treuil", 16.68f, 7f, k_Est, k_Fond).courant = true;
            var debris = p.Objet(ObjetMap.Porte, "porte-debris", "debris-depot", 20f, 6f, k_Est, k_Fond);
            debris.verrouillee = true;
            debris.ouvre = new[] { k_Depot };
            p.Objet(ObjetMap.Forge, "forge", "forge", 23f, 5.9f, k_Ouest, k_Fond).courant = true;
            Comptoir(p, "sacoche", 23.25f, 8.9f, k_Ouest, k_Fond);

            p.Objet(ObjetMap.Levier, "levier-signal", "signal", -7.2f, -16.95f, k_Nord);

            p.Lampe(1.9f, -11.2f, k_Ouest);
            p.Lampe(-15.4f, 14.9f, k_Sud);
            p.Lampe(9.3f, 14.75f, k_Nord, k_Fond);
            p.Lampe(12.8f, -16.55f, k_Nord, k_Fond);
            p.Lampe(20.75f, 9.2f, k_Est, k_Fond);
        }

        /// <summary>Place possible de la caisse surprise, avec la lumière de sa lanterne.</summary>
        static void Caisse(Plan p, string id, float x, float z, float rotation, float y = 0f)
        {
            p.Objet(ObjetMap.Caisse, "caisse-surprise", id, x, z, rotation, y);
            var lanterne = Quaternion.Euler(0f, rotation, 0f) * PiecesMap.k_PiquetCaisse;
            p.Lumieres.Add(new LumiereMap
            {
                x = Plan.Cases(x + lanterne.x), y = Plan.Cases(y + lanterne.y + 0.2f), z = Plan.Cases(z + lanterne.z),
                couleur = "#FFB673", intensite = 4f, portee = 6f, vacille = true
            });
        }

        static ObjetMap Comptoir(Plan p, string atout, float x, float z, float rotation, float y = 0f)
        {
            var comptoir = p.Objet(ObjetMap.Atout, "comptoir-atout", $"comptoir-{atout}", x, z, rotation, y);
            comptoir.atout = atout;
            comptoir.courant = true;
            return comptoir;
        }

        static void Etabli(Plan p, string id, string fabrique, float x, float z, float rotation, float y, params string[] composants)
        {
            var etabli = p.Objet(ObjetMap.Etabli, "etabli", id, x, z, rotation, y);
            etabli.fabrique = fabrique;
            etabli.composants = composants;
        }

        static RegleMap[] Histoire() => new[]
        {
            Regle("treuil", EvenementMap.Objet, "treuil", EtatFait,
                Faire(ActionMap.Ouvrir, "debris-depot"), Dire("Le treuil dégage l'entrée du dépôt")),
            Regle("signal", EvenementMap.Objet, "signal", EtatFait, Dire("Signal envoyé. Tiens jusqu'à la fin du round")),
            Regle("reponse", EvenementMap.FinRound, null, 0, Dire("La flotte a vu ton signal"), Faire(ActionMap.Bonus, "ravitaillement"))
                .Si(ConditionMap.Objet, "signal", EtatFait),
            Regle("cent-morts", EvenementMap.Tues, null, 100, Dire("Cent morts. Le camp tient : 500 points pour chacun"), Faire(ActionMap.Points, null, 500)),
            Regle("brume", EvenementMap.Round, null, 5, Faire(ActionMap.Brouillard, null, 70)),
            Regle("canonnade", EvenementMap.Round, null, 7, Faire(ActionMap.Bombardement, null, 8))
        };

        /// <summary>État d'un levier abaissé.</summary>
        const int EtatFait = 1;

        static RegleMap Regle(string id, string evenement, string cible, int nombre, params ActionMap[] actions) => new()
        {
            id = id, quand = new EvenementMap { type = evenement, cible = cible, nombre = nombre }, alors = actions
        };

        static RegleMap Si(this RegleMap regle, string condition, string cible, int nombre)
        {
            regle.si = new[] { new ConditionMap { type = condition, cible = cible, nombre = nombre } };
            return regle;
        }

        static ActionMap Faire(string type, string cible, int nombre = 0) => new() { type = type, cible = cible, nombre = nombre };

        static ActionMap Dire(string texte) => new() { type = ActionMap.Message, texte = texte };
    }
}
