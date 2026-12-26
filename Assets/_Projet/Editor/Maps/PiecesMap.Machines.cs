using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static ZombieSurvivor.Editeur.Maps.Sculpteur;

namespace ZombieSurvivor.Editeur.Maps
{
    // Machines utilisables par les joueurs. Leur avant, où se place le joueur, regarde vers +Z.
    static partial class PiecesMap
    {
        static readonly Color k_Electrique = new(0.55f, 0.85f, 1.6f);

        /// <summary>Haut du piquet qui porte une lanterne, à côté de la caisse surprise : elle se retrouve de loin, même la nuit.</summary>
        public static readonly Vector3 k_PiquetCaisse = new(-1.02f, 1.5f, -0.25f);

        static ModelePiece[] Machines() => new ModelePiece[]
        {
            new("tableau-electrique", "Tableau électrique", TableauElectrique, Boite.AuSol(1.4f, 1.9f, 0.4f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0f, 1.4f, 0.3f), Mobile = Manette, Pivot = new Vector3(0f, 1.38f, 0.17f), Angles = new Vector3(115f, 0f, 0f),
                    Lueur = s => Globe(s, new Vector3(0.42f, 1.78f, 0.17f), 0.05f), Teinte = new Color(0.7f, 1.5f, 0.6f)
                }
            },
            new("levier-signal", "Levier de signal", LevierSignal, Boite.AuSol(0.4f, 1.5f, 0.4f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0.16f, 1.15f, 0.12f), Mobile = Levier, Pivot = new Vector3(0.12f, 1.0f, 0f), Angles = new Vector3(80f, 0f, 0f),
                    Lueur = s => Globe(s, new Vector3(0f, 1.52f, 0.02f), 0.075f), Teinte = new Color(1.6f, 0.7f, 0.4f)
                }
            },
            new("caisse-surprise", "Caisse surprise", Palette, new Boite(k_PiquetCaisse.x, 0.75f, k_PiquetCaisse.z, 0.08f, 1.5f, 0.08f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0f, 1.15f, 0f), Present = CaisseSurprise, CollisionsPresent = new[] { Boite.AuSol(1.6f, 0.66f, 0.74f) },
                    Mobile = Couvercle, Pivot = new Vector3(0f, 0.64f, -0.35f), Angles = new Vector3(-112f, 0f, 0f), Duree = 0.6f,
                    Lueur = s => Plateau(s, 1.4f, 0.58f, 0.42f)
                }
            },
            new("comptoir-atout", "Comptoir d'atout", ComptoirAtout, Boite.AuSol(1.4f, 1.05f, 0.62f))
            {
                Machine = new ModeleMachine { Ancre = new Vector3(0f, 1.24f, 0.12f), Lueur = s => VerreLanterne(s, Pose(0.55f, 1.06f, 0.02f)) }
            },
            new("forge", "Forge de campagne", Forge, Boite.AuSol(0.95f, 1f, 0.95f), new Boite(0.92f, 0.36f, 0.05f, 0.6f, 0.72f, 0.45f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0f, 1.12f, 0.15f), Lueur = Braises, Flamme = new Vector3(0f, 0.92f, 0f)
                }
            },
            new("piege-barbeles", "Barbelés électriques", Piege, new Boite(-1.42f, 0.7f, 0f, 0.3f, 1.4f, 0.3f), new Boite(1.42f, 0.7f, 0f, 0.3f, 1.4f, 0.3f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(-1.36f, 1.05f, 0.24f), Mobile = Levier, Pivot = new Vector3(-1.36f, 1.02f, 0.2f), Angles = new Vector3(70f, 0f, 0f),
                    Lueur = Eclairs, Teinte = k_Electrique
                }
            },
            new("barricade", "Barricade", CadreBarricade)
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0f, 1.25f, 0.2f), Barrieres = new[] { new Boite(0f, 1.4f, 0f, 2.6f, 2.8f, 0.24f) },
                    Elements = PlanchesBarricade()
                }
            },
            new("etabli", "Établi", Etabli, Boite.AuSol(1.76f, 0.92f, 0.72f))
            {
                Machine = new ModeleMachine { Ancre = new Vector3(0.05f, 1.0f, 0.08f), Lueur = s => VerreLanterne(s, Pose(-0.68f, 0.91f, -0.18f)) }
            },
            Composant("composant-fusil", "Fusil brisé", FusilBrise),
            Composant("composant-gamelles", "Gamelles", Gamelles),
            Composant("composant-ficelle", "Bobine de ficelle", Bobine),
            Composant("composant-bidon", "Bidon de fer-blanc", Bidon),
            Composant("composant-poudre", "Sac de poudre", SacDePoudre),
            new("caisse-grenades", "Caisse de grenades", CaisseGrenades, Boite.AuSol(0.78f, 0.36f, 0.52f))
            {
                Machine = new ModeleMachine { Ancre = new Vector3(0f, 0.42f, 0f) }
            },
            new("mortier", "Mortier de tranchée", Mortier, Boite.AuSol(1.7f, 0.42f, 1.5f), new Boite(0f, 0.6f, -0.15f, 0.35f, 1.2f, 0.7f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0f, 0.95f, 0.1f), Mobile = TubeMortier, Pivot = new Vector3(0f, 0.12f, 0.1f),
                    Course = new Vector3(0f, -0.07f, 0.03f), Duree = 0.12f
                }
            },
            new("tyrolienne", "Câble de ravitaillement", DepartCable, new Boite(0f, 3.2f, 0f, 0.3f, 6.4f, 0.3f))
            {
                Machine = new ModeleMachine { Ancre = new Vector3(0f, 1.7f, 0.34f), Elements = new (Vector3, System.Action<Sculpteur>)[] { (new Vector3(0f, 6.3f, 0f), Poulie) } }
            },
            new("tyrolienne-arrivee", "Mât d'arrivée du câble", ArriveeCable, new Boite(0f, 2.7f, 0f, 0.3f, 5.4f, 0.3f), Boite.AuSol(0.8f, 0.3f, 0.8f)),
            new("etal-marchand", "Étal du marchand", Etal, Boite.AuSol(1.7f, 0.86f, 0.8f))
            {
                Machine = new ModeleMachine
                {
                    Ancre = new Vector3(0.1f, 1.1f, 0.12f), Present = Marchand,
                    // Plus haut que lui : on ne doit pas pouvoir monter sur sa tête.
                    CollisionsPresent = new[] { new Boite(0f, 1.2f, -0.75f, 0.6f, 2.4f, 0.5f) },
                    Lueur = s => VerreLanterne(s, Pose(-0.66f, 0.86f, 0.1f))
                }
            },
            new("lampe-electrique", "Lampe électrique", LampeElectrique, new Boite(0f, 1.6f, 0f, 0.16f, 3.2f, 0.16f))
        };

        /// <summary>Petits objets hors du catalogue des maps : choses lancées et bonus.</summary>
        public static ModelePiece[] Objets() => new ModelePiece[]
        {
            new("grenade", "Grenade", Grenade),
            new("leurre", "Leurre à eau", Leurre),
            new("mine", "Mine de tranchée", Mine),
            new("obus", "Obus", Obus),
            new("flacon", "Flacon d'atout", Flacon) { Machine = new ModeleMachine { Lueur = LiquideFlacon } },
            Bonus("bonus-ravitaillement", "Ravitaillement", BonusRavitaillement, new Color(0.6f, 1.4f, 0.5f)),
            Bonus("bonus-colere", "Colère du détroit", BonusColere, new Color(1.7f, 0.35f, 0.25f)),
            Bonus("bonus-double-solde", "Double solde", BonusSolde, new Color(1.6f, 1.2f, 0.4f)),
            Bonus("bonus-salve", "Salve navale", BonusSalve, new Color(0.5f, 0.8f, 1.7f)),
            Bonus("bonus-planches", "Planches neuves", BonusPlanches, new Color(1.3f, 0.9f, 0.6f)),
            Bonus("bonus-trousse", "Trousse de campagne", BonusTrousse, new Color(1.2f, 1.5f, 1.5f))
        };

        static ModelePiece Composant(string id, string nom, System.Action<Sculpteur> dessin) => new(id, nom, null)
            { Machine = new ModeleMachine { Ancre = new Vector3(0f, 0.2f, 0f), Present = dessin } };

        static ModelePiece Bonus(string id, string nom, System.Action<Sculpteur> dessin, Color teinte) => new(id, nom, dessin)
            { Ombre = ShadowCastingMode.Off, Machine = new ModeleMachine { Lueur = Halo, Teinte = teinte } };

        // ---------------------------------------------------------------- Formes communes

        /// <summary>Boule de verre allumée, ou d'une autre matière.</summary>
        static void Globe(Sculpteur s, Vector3 centre, float rayon, Rect? matiere = null, float hauteur = 1f, int cotes = 10)
        {
            var zone = matiere ?? Atlas.Verre;
            var large = matiere is { width: >= 1f } ? 0.12f : 1f;
            s.Surface(cotes, cotes / 2 + 1, (u, v) =>
            {
                float angle = u * 2f * Mathf.PI, h = (v - 0.5f) * Mathf.PI;
                return centre + new Vector3(Mathf.Cos(angle) * Mathf.Cos(h), Mathf.Sin(h) * hauteur, Mathf.Sin(angle) * Mathf.Cos(h)) * rayon;
            }, (u, v) => Dans(zone, u * large, v), 1, matiere == null ? Matiere.Lueur : Matiere.Decor);
        }

        /// <summary>Le verre d'une lanterne seul, à la même place que celui de <see cref="Lanterne"/>.</summary>
        static void VerreLanterne(Sculpteur s, Matrix4x4 pose)
        {
            s.Repere = pose;
            Globe(s, new Vector3(0f, 0.13f, 0f), 0.05f, null, 1.5f);
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Lanterne éteinte : la même, sans son verre qui brille.</summary>
        static void LanterneEteinte(Sculpteur s, Matrix4x4 pose)
        {
            s.Repere = pose;
            s.Tour(new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.078f, 0.045f), new Vector2(0.045f, 0.062f) }, 10, _ => Atlas.Metal);
            s.Tour(new[] { new Vector2(0.052f, 0.195f), new Vector2(0.060f, 0.205f), new Vector2(0.034f, 0.245f), new Vector2(0.030f, 0.27f), new Vector2(0.001f, 0.275f) }, 10, _ => Atlas.Metal);
            foreach (var x in new[] { -0.078f, 0.078f })
                s.Tube(new[] { new Vector3(x, 0.03f, 0f), new Vector3(x * 1.05f, 0.13f, 0f), new Vector3(x * 0.75f, 0.225f, 0f) }, 0.006f, 4, Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Surface plate qui brille : fond d'une caisse ouverte.</summary>
        static void Plateau(Sculpteur s, float largeur, float profondeur, float y) => s.Surface(4, 2,
            (u, v) => new Vector3((u - 0.5f) * largeur, y, (v - 0.5f) * profondeur), (u, v) => Dans(Atlas.Verre, u, v), 1, Matiere.Lueur);

        /// <summary>Caisse ouverte : quatre côtés et un fond, en planches épaisses.</summary>
        static void Bac(Sculpteur s, float largeur, float hauteur, float profondeur, Rect? matiere = null)
        {
            var rangs = Mathf.Max(1, Mathf.RoundToInt(hauteur / 0.2f));
            var h = hauteur / rangs;
            for (var i = 0; i < rangs; i++)
            {
                var y = (i + 0.5f) * h;
                foreach (var cote in new[] { -1f, 1f })
                {
                    s.Planche(Pose(0f, y, cote * (profondeur / 2f - 0.015f), 90f, 0f, 0f), largeur, h - 0.006f, 0.03f, 0, 0.004f, matiere);
                    s.Planche(Pose(cote * (largeur / 2f - 0.015f), y, 0f, 90f, 90f, 0f), profondeur - 0.06f, h - 0.006f, 0.03f, 1, 0.004f, matiere);
                }
            }
            s.Planche(Pose(0f, 0.03f, 0f), largeur - 0.04f, profondeur - 0.04f, 0.02f, 3, 0f);
            foreach (var x in new[] { -1f, 1f })
            {
                foreach (var z in new[] { -1f, 1f })
                    s.Planche(Pose(x * (largeur / 2f - 0.05f), hauteur / 2f, z * (profondeur / 2f + 0.012f), 0f, 90f, 90f), hauteur, 0.08f, 0.022f, 1, 0.003f);
            }
        }

        /// <summary>Toile tendue entre quatre coins, un peu creusée. Visible des deux côtés.</summary>
        static void Toile(Sculpteur s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float creux)
        {
            foreach (var sens in new[] { 1, -1 })
                s.Surface(8, 5, (u, v) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v)
                        + Vector3.down * (creux * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) + 0.012f * Mathf.Sin(u * 22f) * v),
                    (u, v) => Dans(Atlas.Toile, u * 0.4f, v), sens);
        }

        // ---------------------------------------------------------------- Électricité

        static void TableauElectrique(Sculpteur s)
        {
            foreach (var x in new[] { -0.62f, 0.62f })
                s.Rondin(new Vector3(x, -0.1f, 0f), new Vector3(x, 2.0f, 0f), 0.06f, 0.055f, 7, 2);
            for (var i = 0; i < 5; i++)
                s.Planche(Pose(0f, 0.98f + i * 0.2f, 0.075f, 90f, 0f, s.Entre(-0.3f, 0.3f)), 1.42f, 0.194f, 0.03f);
            s.Planche(Pose(0f, 1.42f, 0.115f, 90f, 0f, 0f), 0.58f, 0.62f, 0.06f, 0, 0.008f, Atlas.Metal);
            foreach (var x in new[] { -0.09f, 0.09f })
            {
                Globe(s, new Vector3(x, 1.38f, 0.16f), 0.03f, Atlas.Metal, 1f, 8);
                s.Planche(Pose(x, 1.62f, 0.155f, 90f, 0f, 0f), 0.045f, 0.12f, 0.03f, 0, 0.003f, Atlas.Metal);
            }
            // Câbles vers la dynamo, puis vers le reste du camp.
            s.Tube(new[] { new Vector3(-0.2f, 1.12f, 0.14f), new Vector3(-0.3f, 0.9f, 0.15f), new Vector3(-0.34f, 0.5f, 0.12f), new Vector3(-0.3f, 0.36f, 0.05f) }, 0.014f, 5, Atlas.Metal);
            s.Tube(new[] { new Vector3(0.2f, 1.72f, 0.14f), new Vector3(0.36f, 1.95f, 0.1f), new Vector3(0.6f, 1.98f, 0.04f) }, 0.012f, 5, Atlas.Metal);
            s.Tour(new[] { new Vector2(0.02f, 0f), new Vector2(0.06f, 0.01f), new Vector2(0.06f, 0.03f), new Vector2(0.02f, 0.05f) }, 8, _ => Atlas.Metal);
            s.Repere = Pose(0.42f, 1.70f, 0.1f, 90f, 0f, 0f);
            s.Tour(new[] { new Vector2(0.06f, 0f), new Vector2(0.065f, 0.03f), new Vector2(0.045f, 0.05f) }, 10, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
            Dynamo(s);
        }

        /// <summary>Dynamo couchée sur deux traverses, au pied du tableau.</summary>
        static void Dynamo(Sculpteur s)
        {
            foreach (var x in new[] { -0.36f, 0.02f })
                s.Planche(Pose(x, 0.05f, 0f, 0f, 90f, 0f), 0.4f, 0.1f, 0.1f, 1);
            s.Repere = Pose(-0.45f, 0.29f, 0f, 0f, 0f, -90f);
            s.Tour(new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.14f, 0f), new Vector2(0.19f, 0.04f), new Vector2(0.19f, 0.46f), new Vector2(0.14f, 0.5f),
                new Vector2(0.04f, 0.51f), new Vector2(0.04f, 0.62f), new Vector2(0.001f, 0.62f)
            }, 14, _ => Atlas.Metal);
            s.Tour(new[] { new Vector2(0.03f, 0.62f), new Vector2(0.17f, 0.62f), new Vector2(0.17f, 0.67f), new Vector2(0.03f, 0.67f) }, 14, _ => Atlas.Metal);
            foreach (var y in new[] { 0.12f, 0.25f, 0.38f })
                s.Tour(new[] { new Vector2(0.185f, y - 0.02f), new Vector2(0.205f, y - 0.015f), new Vector2(0.205f, y + 0.015f), new Vector2(0.185f, y + 0.02f) }, 14, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Double lame de cuivre avec sa poignée de bois, relevée au repos.</summary>
        static void Manette(Sculpteur s)
        {
            foreach (var x in new[] { -0.09f, 0.09f })
                s.Tube(new[] { new Vector3(x, 0f, 0f), new Vector3(x, 0.24f, 0.03f), new Vector3(x, 0.33f, 0.07f) }, 0.012f, 5, Atlas.Metal);
            s.Rondin(new Vector3(-0.15f, 0.33f, 0.07f), new Vector3(0.15f, 0.33f, 0.07f), 0.024f, 0.024f, 8, 1, 0f, 0f, Atlas.Planche(3));
        }

        static void Levier(Sculpteur s)
        {
            Globe(s, Vector3.zero, 0.028f, Atlas.Metal, 1f, 8);
            s.Tube(new[] { Vector3.zero, new Vector3(0f, 0.2f, 0.02f), new Vector3(0f, 0.27f, 0.03f) }, 0.011f, 5, Atlas.Metal);
            Globe(s, new Vector3(0f, 0.29f, 0.032f), 0.034f, Atlas.Planche(3), 1f, 8);
        }

        static void LevierSignal(Sculpteur s)
        {
            s.Planche(Pose(0f, 0.68f, 0f, 0f, 0f, 90f), 1.5f, 0.14f, 0.14f, 0);
            s.Planche(Pose(0f, 0.03f, 0f), 0.5f, 0.14f, 0.06f, 1);
            s.Planche(Pose(0f, 0.03f, 0f, 0f, 90f, 0f), 0.5f, 0.14f, 0.06f, 1);
            s.Planche(Pose(0.08f, 1.0f, 0f, 0f, 0f, 90f), 0.2f, 0.1f, 0.03f, 0, 0.004f, Atlas.Metal);
            // Boîte de fer ouverte vers l'avant, où brille le feu de signal.
            s.Planche(Pose(0f, 1.43f, 0f), 0.24f, 0.22f, 0.02f, 0, 0.003f, Atlas.Metal);
            s.Planche(Pose(0f, 1.66f, 0f), 0.28f, 0.26f, 0.02f, 0, 0.003f, Atlas.Metal);
            s.Planche(Pose(0f, 1.545f, -0.1f, 90f, 0f, 0f), 0.24f, 0.22f, 0.015f, 0, 0.002f, Atlas.Metal);
            foreach (var x in new[] { -0.115f, 0.115f })
                s.Planche(Pose(x, 1.545f, 0f, 90f, 90f, 0f), 0.22f, 0.22f, 0.012f, 0, 0.002f, Atlas.Metal);
        }

        static void LampeElectrique(Sculpteur s)
        {
            s.Rondin(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 3.15f, 0f), 0.07f, 0.055f, 8, 3);
            s.Tube(new[] { new Vector3(0f, 2.95f, 0f), new Vector3(0.18f, 3.12f, 0f), new Vector3(0.42f, 3.1f, 0f), new Vector3(0.5f, 2.98f, 0f) }, 0.016f, 6, Atlas.Metal);
            s.Repere = Pose(0.5f, 2.74f, 0f);
            foreach (var epaisseur in new[] { 0f, 0.008f })
                s.Tour(epaisseur > 0f
                    ? new[] { new Vector2(0.21f, 0f), new Vector2(0.16f, 0.1f), new Vector2(0.05f, 0.17f), new Vector2(0.035f, 0.24f), new Vector2(0.001f, 0.25f) }
                    : new[] { new Vector2(0.001f, 0.16f), new Vector2(0.05f, 0.15f), new Vector2(0.15f, 0.09f), new Vector2(0.205f, 0f) }, 14, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
            s.Tube(new[] { new Vector3(0.055f, 2.95f, 0.03f), new Vector3(0.07f, 1.5f, 0.05f), new Vector3(0.075f, 0f, 0.05f) }, 0.009f, 4, Atlas.Metal);
            Cale(s);
        }

        // ---------------------------------------------------------------- Caisse surprise

        static void Palette(Sculpteur s)
        {
            s.Rondin(new Vector3(k_PiquetCaisse.x, -0.1f, k_PiquetCaisse.z), k_PiquetCaisse, 0.04f, 0.034f, 6, 2);
            LanterneEteinte(s, Pose(k_PiquetCaisse.x, k_PiquetCaisse.y, k_PiquetCaisse.z));
            VerreLanterne(s, Pose(k_PiquetCaisse.x, k_PiquetCaisse.y, k_PiquetCaisse.z));
            foreach (var x in new[] { -0.6f, 0f, 0.6f })
                s.Planche(Pose(x, 0.03f, 0f, 0f, 90f, 0f), 0.86f, 0.09f, 0.07f, 1);
            for (var i = 0; i < 4; i++)
                s.Planche(Pose(0f, 0.075f, -0.33f + i * 0.22f, 0f, s.Entre(-0.6f, 0.6f), 0f), 1.72f, 0.19f, 0.028f);
        }

        static void CaisseSurprise(Sculpteur s)
        {
            s.Repere = Pose(0f, 0.09f, 0f);
            Bac(s, 1.56f, 0.54f, 0.7f, Atlas.Peinture);
            foreach (var x in new[] { -0.79f, 0.79f })
                s.Tube(new[] { new Vector3(x, 0.4f, -0.14f), new Vector3(x * 1.06f, 0.32f, -0.09f), new Vector3(x * 1.06f, 0.32f, 0.09f), new Vector3(x, 0.4f, 0.14f) }, 0.014f, 5, Atlas.Corde);
            foreach (var x in new[] { -0.45f, 0.45f })
                s.Planche(Pose(x, 0.44f, 0.365f, 90f, 0f, 0f), 0.1f, 0.12f, 0.016f, 0, 0.003f, Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Couvercle, dessiné vers l'avant à partir de ses charnières.</summary>
        static void Couvercle(Sculpteur s)
        {
            for (var i = 0; i < 4; i++)
                s.Planche(Pose(0f, 0.015f, 0.09f + i * 0.178f), 1.6f, 0.172f, 0.028f, 0, 0.005f, Atlas.Peinture);
            foreach (var x in new[] { -0.6f, 0.6f })
                s.Planche(Pose(x, 0.04f, 0.355f, 0f, 90f, 0f), 0.7f, 0.08f, 0.024f, 1, 0.004f);
            foreach (var x in new[] { -0.4f, 0.4f })
                s.Planche(Pose(x, 0.0f, 0.02f, 90f, 0f, 0f), 0.12f, 0.06f, 0.02f, 0, 0.003f, Atlas.Metal);
        }

        // ---------------------------------------------------------------- Atouts

        static void ComptoirAtout(Sculpteur s)
        {
            for (var i = 0; i < 5; i++)
                s.Planche(Pose(0f, 0.1f + i * 0.195f, 0.25f, 90f, 0f, s.Entre(-0.3f, 0.3f)), 1.32f, 0.188f, 0.03f);
            foreach (var x in new[] { -0.66f, 0.66f })
            {
                for (var i = 0; i < 5; i++)
                    s.Planche(Pose(x, 0.1f + i * 0.195f, 0f, 90f, 90f, 0f), 0.5f, 0.188f, 0.03f);
                s.Rondin(new Vector3(x * 1.02f, -0.05f, -0.24f), new Vector3(x * 1.02f, 2.25f, -0.26f), 0.038f, 0.034f, 6, 2);
                s.Rondin(new Vector3(x * 1.02f, 1.0f, 0.24f), new Vector3(x * 1.02f, 1.98f, 0.5f), 0.03f, 0.028f, 6, 1);
            }
            s.Planche(Pose(0f, 1.035f, 0.02f), 1.46f, 0.64f, 0.04f, 1);
            Toile(s, new Vector3(-0.76f, 2.26f, -0.3f), new Vector3(0.76f, 2.26f, -0.3f), new Vector3(0.8f, 1.96f, 0.62f), new Vector3(-0.8f, 1.96f, 0.62f), 0.09f);
            Samovar(s, Pose(-0.45f, 1.055f, -0.04f));
            LanterneEteinte(s, Pose(0.55f, 1.06f, 0.02f));
            // Petits verres à thé.
            for (var i = 0; i < 3; i++)
            {
                s.Repere = Pose(-0.2f + i * 0.09f, 1.056f, 0.2f);
                s.Tour(new[] { new Vector2(0.001f, 0f), new Vector2(0.022f, 0f), new Vector2(0.017f, 0.03f), new Vector2(0.026f, 0.065f) }, 8, _ => Atlas.Metal);
            }
            s.Repere = Matrix4x4.identity;
        }

        static void Samovar(Sculpteur s, Matrix4x4 pose)
        {
            s.Repere = pose;
            s.Tour(new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.11f, 0f), new Vector2(0.1f, 0.03f), new Vector2(0.055f, 0.06f), new Vector2(0.06f, 0.09f), new Vector2(0.115f, 0.15f),
                new Vector2(0.135f, 0.26f), new Vector2(0.12f, 0.34f), new Vector2(0.13f, 0.36f), new Vector2(0.06f, 0.39f), new Vector2(0.045f, 0.46f), new Vector2(0.001f, 0.47f)
            }, 14, _ => Atlas.Metal);
            foreach (var x in new[] { -1f, 1f })
                s.Tube(new[] { new Vector3(x * 0.125f, 0.3f, 0f), new Vector3(x * 0.18f, 0.29f, 0f), new Vector3(x * 0.18f, 0.22f, 0f), new Vector3(x * 0.13f, 0.21f, 0f) }, 0.009f, 5, Atlas.Metal);
            s.Tube(new[] { new Vector3(0f, 0.14f, 0.11f), new Vector3(0f, 0.13f, 0.17f), new Vector3(0f, 0.1f, 0.18f) }, 0.011f, 5, Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        static void Flacon(Sculpteur s)
        {
            s.Tour(new[] { new Vector2(0.03f, 0.2f), new Vector2(0.032f, 0.21f), new Vector2(0.032f, 0.235f), new Vector2(0.024f, 0.25f), new Vector2(0.024f, 0.29f), new Vector2(0.001f, 0.292f) },
                10, i => Atlas.Planche(5));
            s.Tour(new[] { new Vector2(0.001f, -0.004f), new Vector2(0.06f, -0.004f), new Vector2(0.072f, 0.012f), new Vector2(0.072f, 0.02f) }, 12, _ => Atlas.Metal);
        }

        /// <summary>Le verre du flacon, à la couleur de l'atout.</summary>
        static void LiquideFlacon(Sculpteur s) => s.Surface(12, 8, (u, v) =>
        {
            var angle = u * 2f * Mathf.PI;
            var r = Mathf.Lerp(0.068f, 0.028f, Mathf.SmoothStep(0f, 1f, (v - 0.5f) * 2f));
            return new Vector3(Mathf.Cos(angle) * r, 0.01f + v * 0.2f, Mathf.Sin(angle) * r);
        }, (u, v) => Dans(Atlas.Verre, u, v), 1, Matiere.Lueur);

        // ---------------------------------------------------------------- Forge

        static void Forge(Sculpteur s)
        {
            s.Tour(new[] { new Vector2(0.05f, 0.70f), new Vector2(0.38f, 0.74f), new Vector2(0.45f, 0.86f), new Vector2(0.43f, 0.865f), new Vector2(0.37f, 0.78f), new Vector2(0.001f, 0.76f) },
                16, _ => Atlas.Metal);
            for (var i = 0; i < 4; i++)
            {
                var angle = (i + 0.5f) * Mathf.PI / 2f;
                var haut = new Vector3(Mathf.Cos(angle) * 0.32f, 0.74f, Mathf.Sin(angle) * 0.32f);
                s.Tube(new[] { haut, new Vector3(Mathf.Cos(angle) * 0.42f, -0.02f, Mathf.Sin(angle) * 0.42f) }, 0.02f, 6, Atlas.Metal);
            }
            // Hotte, à l'arrière, et son tuyau.
            foreach (var sens in new[] { 1, -1 })
                s.Surface(12, 3, (u, v) =>
                {
                    var angle = Mathf.Lerp(Mathf.PI * 0.95f, Mathf.PI * 2.05f, u);
                    var r = Mathf.Lerp(0.42f, 0.1f, v * v);
                    return new Vector3(Mathf.Cos(angle) * r, 0.88f + v * 0.72f, Mathf.Sin(angle) * r);
                }, (u, v) => Dans(Atlas.Metal, u * 0.3f, v), sens);
            s.Repere = Pose(0f, 1.52f, -0.06f);
            s.Tour(new[] { new Vector2(0.085f, 0f), new Vector2(0.085f, 0.75f), new Vector2(0.13f, 0.78f), new Vector2(0.001f, 0.86f) }, 10, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
            // Soufflet, à gauche.
            foreach (var (y, angle) in new[] { (0.5f, -4f), (0.66f, 14f) })
                s.Planche(Pose(-0.66f, y, 0.05f, 0f, 0f, angle), 0.5f, 0.3f, 0.025f, 3);
            Toile(s, new Vector3(-0.88f, 0.5f, 0.18f), new Vector3(-0.44f, 0.52f, 0.18f), new Vector3(-0.44f, 0.72f, 0.18f), new Vector3(-0.88f, 0.61f, 0.18f), 0.02f);
            // Enclume sur son billot, et son marteau.
            s.Rondin(new Vector3(0.92f, -0.02f, 0.05f), new Vector3(0.92f, 0.5f, 0.05f), 0.2f, 0.18f, 10, 1);
            s.Planche(Pose(0.92f, 0.53f, 0.05f), 0.26f, 0.16f, 0.06f, 0, 0.012f, Atlas.Metal);
            s.Planche(Pose(0.92f, 0.60f, 0.05f), 0.16f, 0.09f, 0.1f, 0, 0.012f, Atlas.Metal);
            s.Planche(Pose(0.9f, 0.68f, 0.05f), 0.36f, 0.12f, 0.075f, 0, 0.01f, Atlas.Metal);
            s.Rondin(new Vector3(1.06f, 0.685f, 0.05f), new Vector3(1.3f, 0.7f, 0.05f), 0.045f, 0.03f, 8, 1, 0.12f, 0f, Atlas.Metal);
            s.Planche(Pose(0.86f, 0.74f, 0.05f, 0f, 35f, 0f), 0.13f, 0.045f, 0.045f, 0, 0.006f, Atlas.Metal);
            s.Rondin(new Vector3(0.86f, 0.74f, 0.05f), new Vector3(0.7f, 0.73f, 0.27f), 0.013f, 0.015f, 6, 1, 0f, 0f, Atlas.Planche(3));
        }

        static void Braises(Sculpteur s) => s.Surface(12, 4, (u, v) =>
        {
            var angle = u * 2f * Mathf.PI;
            var r = Mathf.Lerp(0.02f, 0.37f, v);
            return new Vector3(Mathf.Cos(angle) * r, Mathf.Lerp(0.88f, 0.79f, v * v) + 0.05f * Bruit(Mathf.Cos(angle) * r * 14f, 3f, Mathf.Sin(angle) * r * 14f),
                Mathf.Sin(angle) * r);
        }, (u, v) => Dans(Atlas.Braises, u * 2f, v), -1, Matiere.Lueur);

        // ---------------------------------------------------------------- Piège et barricade

        static void Piege(Sculpteur s)
        {
            foreach (var x in new[] { -1.42f, 1.42f })
            {
                s.Rondin(new Vector3(x, -0.1f, 0f), new Vector3(x, 1.45f, 0f), 0.085f, 0.075f, 8, 2, 0.12f);
                for (var i = 0; i < 3; i++)
                {
                    var y = 0.18f + i * 0.09f;
                    Globe(s, new Vector3(x - Mathf.Sign(x) * 0.1f, y, 0f), 0.03f, Atlas.Toile, 0.8f, 8);
                }
            }
            // Fils tendus au ras du sol : on marche dessus sans les voir, sauf quand ils brillent.
            foreach (var z in new[] { -0.75f, -0.45f, -0.15f, 0.15f, 0.45f, 0.75f })
                s.Tube(Fil(s, z), 0.006f, 4, Atlas.Metal);
            foreach (var x in new[] { -1.3f, 0f, 1.3f })
                s.Planche(Pose(x, 0.015f, 0f, 0f, 90f, 0f), 1.8f, 0.07f, 0.03f, 1);
            s.Planche(Pose(-1.36f, 1.02f, 0.13f, 90f, 0f, 0f), 0.2f, 0.32f, 0.08f, 0, 0.006f, Atlas.Metal);
            s.Tube(new[] { new Vector3(-1.36f, 0.88f, 0.12f), new Vector3(-1.34f, 0.5f, 0.1f), new Vector3(-1.32f, 0.2f, 0.03f) }, 0.012f, 5, Atlas.Metal);
        }

        static List<Vector3> Fil(Sculpteur s, float z)
        {
            var points = new List<Vector3>();
            for (var i = 0; i <= 10; i++)
                points.Add(new Vector3(-1.34f + i * 0.268f, 0.05f + s.Entre(-0.01f, 0.015f), z + s.Entre(-0.05f, 0.05f)));
            return points;
        }

        static void Eclairs(Sculpteur s)
        {
            s.Peindre(Matiere.Lueur);
            for (var brin = 0; brin < 7; brin++)
            {
                var points = new List<Vector3>();
                var z = -0.75f + brin * 0.25f;
                for (var i = 0; i <= 14; i++)
                    points.Add(new Vector3(-1.34f + i * 0.1914f, s.Entre(0.05f, brin % 3 == 0 ? 0.5f : 0.22f), z + s.Entre(-0.12f, 0.12f)));
                s.Tube(points, 0.007f, 3, Atlas.Verre);
            }
            s.Peindre(Matiere.Decor);
        }

        static void CadreBarricade(Sculpteur s)
        {
            foreach (var x in new[] { -1.16f, 1.16f })
                s.Rondin(new Vector3(x, -0.1f, 0f), new Vector3(x + s.Entre(-0.03f, 0.03f), 2.7f, 0f), 0.1f, 0.09f, 8, 3);
            s.Rondin(new Vector3(-1.3f, 2.62f, 0.03f), new Vector3(1.3f, 2.66f, 0.03f), 0.085f, 0.08f, 8, 2);
            // Restes de clous et de planches arrachées, sur les côtés.
            foreach (var x in new[] { -1.02f, 1.02f })
                s.Planche(Pose(x, 1.05f, 0.11f, 90f, 0f, x * 12f), 0.24f, 0.17f, 0.03f, 4);
        }

        /// <summary>Cinq planches. Les premières sont les dernières arrachées.</summary>
        static (Vector3, System.Action<Sculpteur>)[] PlanchesBarricade()
        {
            var hauteurs = new[] { 1.28f, 0.42f, 1.74f, 0.85f, 2.18f };
            var elements = new (Vector3, System.Action<Sculpteur>)[hauteurs.Length];
            for (var i = 0; i < hauteurs.Length; i++)
            {
                var angle = new[] { 4f, -5f, -7f, 6f, 3f }[i];
                elements[i] = (new Vector3(0f, hauteurs[i], 0.12f), s =>
                {
                    s.Planche(Pose(0f, 0f, 0f, 90f, 0f, angle), 2.56f, 0.26f, 0.045f);
                    foreach (var x in new[] { -1.16f, 1.16f })
                        Globe(s, Quaternion.Euler(0f, 0f, angle) * new Vector3(x, 0.05f, 0.024f), 0.012f, Atlas.Metal, 1f, 6);
                });
            }
            return elements;
        }

        // ---------------------------------------------------------------- Établi et composants

        static void Etabli(Sculpteur s)
        {
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, 0.88f, -0.23f + i * 0.23f, 0f, s.Entre(-0.3f, 0.3f), 0f), 1.76f, 0.225f, 0.05f);
            foreach (var x in new[] { -0.76f, 0.76f })
            {
                foreach (var z in new[] { -0.27f, 0.27f })
                    s.Planche(Pose(x, 0.43f, z, 0f, 0f, 90f), 0.86f, 0.09f, 0.09f, 0);
                s.Planche(Pose(x, 0.25f, 0f, 90f, 90f, 0f), 0.6f, 0.1f, 0.035f, 1);
            }
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, 0.3f, -0.18f + i * 0.18f), 1.5f, 0.165f, 0.025f);
            // Étau.
            s.Planche(Pose(0.6f, 0.95f, 0.22f), 0.12f, 0.16f, 0.09f, 0, 0.01f, Atlas.Metal);
            s.Planche(Pose(0.6f, 1.02f, 0.3f), 0.15f, 0.05f, 0.09f, 0, 0.008f, Atlas.Metal);
            s.Planche(Pose(0.6f, 1.02f, 0.37f), 0.15f, 0.04f, 0.09f, 0, 0.008f, Atlas.Metal);
            s.Tube(new[] { new Vector3(0.6f, 0.99f, 0.37f), new Vector3(0.6f, 0.99f, 0.47f) }, 0.014f, 6, Atlas.Metal);
            s.Tube(new[] { new Vector3(0.52f, 0.99f, 0.46f), new Vector3(0.68f, 0.99f, 0.46f) }, 0.007f, 5, Atlas.Metal);
            // Planche à outils, au fond : marteau, scie, pince.
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, 1.18f + i * 0.2f, -0.36f, 90f, 0f, s.Entre(-0.3f, 0.3f)), 1.5f, 0.19f, 0.025f);
            foreach (var x in new[] { -0.62f, 0.62f })
                s.Planche(Pose(x, 1.2f, -0.385f, 0f, 90f, 90f), 0.7f, 0.07f, 0.03f, 1);
            s.Rondin(new Vector3(-0.3f, 1.2f, -0.335f), new Vector3(-0.3f, 1.48f, -0.335f), 0.013f, 0.011f, 6, 1, 0f, 0f, Atlas.Planche(3));
            s.Planche(Pose(-0.3f, 1.49f, -0.33f), 0.13f, 0.035f, 0.035f, 0, 0.004f, Atlas.Metal);
            s.Planche(Pose(0.12f, 1.38f, -0.34f, 90f, 0f, 14f), 0.46f, 0.1f, 0.006f, 0, 0.001f, Atlas.Metal);
            s.Planche(Pose(0.38f, 1.44f, -0.335f, 90f, 0f, 14f), 0.1f, 0.12f, 0.02f, 3, 0.004f);
            LanterneEteinte(s, Pose(-0.68f, 0.91f, -0.18f));
            Caisse(s, Pose(-0.45f, 0.315f, 0f, 0f, 6f, 0f), 0.42f, 0.26f, 0.36f, 2);
        }

        static void FusilBrise(Sculpteur s)
        {
            s.Repere = Pose(0f, 0.05f, 0f, 0f, 20f, 0f);
            s.Planche(Pose(-0.28f, 0f, 0f, 0f, 0f, 6f), 0.36f, 0.12f, 0.04f, 3, 0.012f);
            s.Planche(Pose(-0.02f, 0.01f, 0.01f, 0f, 4f, 0f), 0.3f, 0.055f, 0.04f, 3, 0.01f);
            s.Tube(new[] { new Vector3(-0.1f, 0.03f, 0.01f), new Vector3(0.25f, 0.03f, 0.015f), new Vector3(0.5f, 0.025f, 0.03f) }, 0.012f, 8, Atlas.Metal);
            s.Tube(new[] { new Vector3(-0.1f, 0.035f, 0.01f), new Vector3(-0.08f, 0.05f, 0.06f), new Vector3(-0.08f, 0.055f, 0.09f) }, 0.008f, 5, Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        static void Gamelle(Sculpteur s, Matrix4x4 pose, float rayon = 0.075f, float hauteur = 0.13f)
        {
            var avant = s.Repere;
            s.Repere *= pose;
            s.Tour(new[]
            {
                new Vector2(0.001f, 0f), new Vector2(rayon, 0f), new Vector2(rayon + 0.004f, hauteur * 0.5f), new Vector2(rayon, hauteur),
                new Vector2(rayon - 0.006f, hauteur), new Vector2(rayon - 0.006f, 0.012f), new Vector2(0.001f, 0.012f)
            }, 12, _ => Atlas.Metal, true);
            s.Tube(new[] { new Vector3(-rayon, hauteur * 0.9f, 0f), new Vector3(-rayon * 0.6f, hauteur * 1.5f, 0f), new Vector3(rayon * 0.6f, hauteur * 1.5f, 0f), new Vector3(rayon, hauteur * 0.9f, 0f) },
                0.004f, 4, Atlas.Metal);
            s.Repere = avant;
        }

        static void Gamelles(Sculpteur s)
        {
            Gamelle(s, Pose(-0.09f, 0f, 0f, 0f, 20f, 0f));
            Gamelle(s, Pose(0.1f, 0.08f, 0.03f, 0f, 70f, 90f));
        }

        static void Bobine(Sculpteur s)
        {
            s.Repere = Pose(0f, 0.075f, -0.07f, 90f, 0f, 0f);
            foreach (var y in new[] { 0f, 0.13f })
                s.Tour(new[] { new Vector2(0.001f, y), new Vector2(0.075f, y), new Vector2(0.075f, y + 0.015f), new Vector2(0.001f, y + 0.015f) }, 12, _ => Atlas.Planche(3), false);
            s.Tour(new[] { new Vector2(0.045f, 0.015f), new Vector2(0.06f, 0.04f), new Vector2(0.06f, 0.1f), new Vector2(0.045f, 0.13f) }, 12, _ => Atlas.Corde);
            s.Repere = Matrix4x4.identity;
            s.Tube(new[] { new Vector3(0.05f, 0.03f, 0f), new Vector3(0.12f, 0.01f, 0.06f), new Vector3(0.2f, 0.008f, 0.02f), new Vector3(0.24f, 0.008f, 0.1f) }, 0.006f, 4, Atlas.Corde);
        }

        static void Bidon(Sculpteur s) => Gamelle(s, Pose(0f, 0f, 0f), 0.11f, 0.24f);

        static void SacDePoudre(Sculpteur s)
        {
            s.Sac(Pose(0f, 0f, 0f, 0f, 25f, 0f), 0.4f, 0.2f, 0.27f, false);
            s.Tube(new[] { new Vector3(-0.02f, 0.02f, -0.14f), new Vector3(0f, 0.21f, -0.02f), new Vector3(0.03f, 0.02f, 0.14f) }, 0.01f, 5, Atlas.Corde);
        }

        // ---------------------------------------------------------------- Grenades, mortier, câble

        static void CaisseGrenades(Sculpteur s)
        {
            Bac(s, 0.74f, 0.3f, 0.46f);
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    s.Repere = Pose(-0.24f + i * 0.16f, 0.2f + s.Entre(-0.01f, 0.02f), -0.13f + j * 0.13f, s.Entre(-20f, 20f), s.Entre(0f, 360f), s.Entre(-20f, 20f));
                    Grenade(s);
                }
            }
            s.Repere = Matrix4x4.identity;
            s.Planche(Pose(0.02f, 0.2f, -0.31f, 74f, 0f, 3f), 0.76f, 0.44f, 0.028f, 1);
        }

        static void Mortier(Sculpteur s)
        {
            s.Planche(Pose(0f, 0.05f, 0.1f), 0.56f, 0.44f, 0.05f, 0, 0.012f, Atlas.Metal);
            foreach (var x in new[] { -1f, 1f })
                s.Tube(new[] { new Vector3(x * 0.05f, 0.78f, -0.27f), new Vector3(x * 0.32f, 0f, -0.52f) }, 0.016f, 6, Atlas.Metal);
            s.Tube(new[] { new Vector3(-0.2f, 0.35f, -0.41f), new Vector3(0.2f, 0.35f, -0.41f) }, 0.01f, 5, Atlas.Metal);
            // Ceinture de sacs, ouverte du côté du servant.
            for (var rang = 0; rang < 2; rang++)
            {
                for (var i = 0; i < 6; i++)
                {
                    var angle = Mathf.Deg2Rad * (180f + (i + (rang == 0 ? 0.5f : 0.25f)) * 180f / 6f);
                    s.Sac(Pose(Mathf.Cos(angle) * 0.72f, rang * k_Rang - 0.02f, Mathf.Sin(angle) * 0.62f, 0f, -angle * Mathf.Rad2Deg + 90f, 0f), 0.46f, k_Rang + 0.03f, 0.3f);
                }
            }
            for (var i = 0; i < 3; i++)
            {
                s.Repere = Pose(0.52f + i * 0.1f, 0.0f, 0.42f + (i % 2) * 0.1f);
                Obus(s);
            }
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Tube pointé vers l'arrière de la pièce, loin du servant.</summary>
        static void TubeMortier(Sculpteur s)
        {
            s.Repere = Pose(0f, 0f, 0f, -28f, 0f, 0f);
            s.Tour(new[]
            {
                new Vector2(0.001f, -0.02f), new Vector2(0.06f, 0f), new Vector2(0.085f, 0.05f), new Vector2(0.075f, 0.12f), new Vector2(0.07f, 0.95f), new Vector2(0.08f, 0.96f),
                new Vector2(0.08f, 1.02f), new Vector2(0.056f, 1.02f), new Vector2(0.054f, 0.7f)
            }, 14, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        static void DepartCable(Sculpteur s)
        {
            s.Rondin(new Vector3(0f, -0.1f, 0f), new Vector3(0.02f, 6.55f, 0f), 0.13f, 0.1f, 10, 4);
            s.Rondin(new Vector3(-0.55f, 6.2f, 0f), new Vector3(0.55f, 6.24f, 0f), 0.055f, 0.05f, 7, 1);
            foreach (var x in new[] { -0.45f, 0.45f })
                s.Rondin(new Vector3(x, 6.2f, 0f), new Vector3(0f, 5.6f, 0f), 0.035f, 0.035f, 6, 1);
            Cercler(s, 5.55f, 0.115f);
            // Poignée suspendue, à portée de main.
            s.Tube(new[] { new Vector3(0f, 6.2f, 0.12f), new Vector3(0f, 4f, 0.3f), new Vector3(0f, 1.95f, 0.34f) }, 0.012f, 5, Atlas.Corde);
            foreach (var x in new[] { -0.17f, 0.17f })
                s.Tube(new[] { new Vector3(0f, 1.95f, 0.34f), new Vector3(x, 1.72f, 0.34f) }, 0.009f, 5, Atlas.Corde);
            s.Rondin(new Vector3(-0.23f, 1.7f, 0.34f), new Vector3(0.23f, 1.7f, 0.34f), 0.022f, 0.022f, 8, 1, 0f, 0f, Atlas.Planche(3));
            Cale(s);
        }

        static void Poulie(Sculpteur s)
        {
            s.Repere = Pose(0f, 0f, 0.02f, 90f, 0f, 0f);
            s.Tour(new[] { new Vector2(0.001f, -0.03f), new Vector2(0.09f, -0.03f), new Vector2(0.07f, 0f), new Vector2(0.09f, 0.03f), new Vector2(0.001f, 0.03f) }, 12, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }

        static void ArriveeCable(Sculpteur s)
        {
            s.Rondin(new Vector3(0f, -0.1f, 0f), new Vector3(-0.02f, 5.5f, 0f), 0.12f, 0.09f, 10, 4);
            s.Rondin(new Vector3(-0.4f, 5.25f, 0f), new Vector3(0.4f, 5.28f, 0f), 0.05f, 0.045f, 7, 1);
            s.Repere = Pose(0f, 5.3f, 0f);
            Poulie(s);
            s.Repere = Matrix4x4.identity;
            Cercler(s, 4.9f, 0.105f);
            Cale(s);
        }

        // ---------------------------------------------------------------- Marchand

        static void Etal(Sculpteur s)
        {
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, 0.83f, -0.24f + i * 0.24f), 1.7f, 0.235f, 0.04f, 3);
            foreach (var x in new[] { -0.74f, 0.74f })
            {
                foreach (var z in new[] { -0.3f, 0.3f })
                    s.Rondin(new Vector3(x, -0.05f, z), new Vector3(x, z < 0f ? 2.3f : 0.82f, z), 0.04f, 0.035f, 7, 2);
                s.Rondin(new Vector3(x, 0.8f, 0.3f), new Vector3(x * 1.1f, 2.02f, 0.62f), 0.028f, 0.026f, 6, 1);
            }
            Toile(s, new Vector3(-0.9f, 2.32f, -0.36f), new Vector3(0.9f, 2.32f, -0.36f), new Vector3(0.95f, 1.98f, 0.76f), new Vector3(-0.95f, 1.98f, 0.76f), 0.12f);
            // Tapis qui pend devant la table.
            Toile(s, new Vector3(-0.72f, 0.86f, 0.375f), new Vector3(0.72f, 0.86f, 0.375f), new Vector3(0.70f, 0.18f, 0.4f), new Vector3(-0.70f, 0.18f, 0.4f), 0f);
            LanterneEteinte(s, Pose(-0.66f, 0.86f, 0.1f));
            Tonneau(s, Pose(1.12f, 0f, -0.35f, 0f, 40f, 0f));
        }

        /// <summary>Silhouette encapuchonnée, sans visage : deux points brillent dans l'ombre du capuchon.</summary>
        static void Marchand(Sculpteur s)
        {
            s.Repere = Pose(0f, 0f, -0.75f);
            s.Tour(new[]
            {
                new Vector2(0.36f, 0f), new Vector2(0.34f, 0.2f), new Vector2(0.27f, 0.8f), new Vector2(0.27f, 1.1f), new Vector2(0.24f, 1.32f), new Vector2(0.1f, 1.46f)
            }, 14, _ => Atlas.Toile);
            // Capuchon ouvert vers l'avant, puis le vide à l'intérieur.
            foreach (var sens in new[] { 1, -1 })
                s.Surface(12, 7, (u, v) =>
                {
                    float angle = Mathf.Lerp(Mathf.PI * 0.72f, Mathf.PI * 2.28f, u), h = (v - 0.42f) * Mathf.PI * 0.92f;
                    var rayon = 0.165f - (sens < 0 ? 0.012f : 0f);
                    return new Vector3(Mathf.Cos(angle) * Mathf.Cos(h) * rayon, 1.6f + Mathf.Sin(h) * rayon * 1.3f, Mathf.Sin(angle) * Mathf.Cos(h) * rayon * 1.15f);
                }, (u, v) => sens > 0 ? Dans(Atlas.Toile, u * 0.2f, v * 0.7f) : Dans(Atlas.Metal, 0.5f, 0.5f), sens);
            foreach (var x in new[] { -0.045f, 0.045f })
                Globe(s, new Vector3(x, 1.61f, 0.05f), 0.011f, null, 1f, 6);
            foreach (var x in new[] { -1f, 1f })
                s.Tube(new[] { new Vector3(x * 0.2f, 1.3f, 0f), new Vector3(x * 0.32f, 1.12f, 0.16f), new Vector3(x * 0.26f, 0.98f, 0.42f) }, 0.07f, 8, Atlas.Toile);
            s.Repere = Matrix4x4.identity;
        }

        // ---------------------------------------------------------------- Choses lancées

        /// <summary>Boule de fonte à mèche, de la taille d'une balle de cricket. Origine au centre.</summary>
        static void Grenade(Sculpteur s)
        {
            Globe(s, Vector3.zero, 0.04f, Atlas.Metal, 1f, 12);
            var repere = s.Repere;
            s.Repere *= Pose(0f, 0.036f, 0f);
            s.Tour(new[] { new Vector2(0.013f, 0f), new Vector2(0.013f, 0.014f), new Vector2(0.007f, 0.018f), new Vector2(0.001f, 0.018f) }, 8, _ => Atlas.Metal);
            s.Tube(new[] { new Vector3(0f, 0.016f, 0f), new Vector3(0.004f, 0.034f, 0.002f), new Vector3(0.012f, 0.046f, 0.004f) }, 0.003f, 4, Atlas.Corde);
            s.Repere = repere;
        }

        /// <summary>Fusil calé sur une fourche, et deux gamelles : l'eau qui goutte de l'une remplit l'autre, qui tire la détente.</summary>
        static void Leurre(Sculpteur s)
        {
            s.Rondin(new Vector3(0f, 0f, 0.18f), new Vector3(0f, 0.3f, 0.18f), 0.014f, 0.012f, 6, 1);
            s.Rondin(new Vector3(0.09f, 0f, -0.2f), new Vector3(-0.06f, 0.34f, -0.2f), 0.012f, 0.011f, 6, 1);
            s.Rondin(new Vector3(-0.09f, 0f, -0.2f), new Vector3(0.06f, 0.34f, -0.2f), 0.012f, 0.011f, 6, 1);
            s.Planche(Pose(0f, 0.31f, -0.2f, 0f, 90f, 0f), 0.44f, 0.045f, 0.045f, 3, 0.01f);
            s.Planche(Pose(0f, 0.28f, -0.46f, 0f, 90f, 8f), 0.2f, 0.04f, 0.1f, 3, 0.01f);
            s.Tube(new[] { new Vector3(0f, 0.325f, -0.05f), new Vector3(0f, 0.325f, 0.5f) }, 0.011f, 8, Atlas.Metal);
            Gamelle(s, Pose(0f, 0.17f, -0.25f), 0.04f, 0.07f);
            Gamelle(s, Pose(0f, 0.05f, -0.25f), 0.045f, 0.07f);
            s.Tube(new[] { new Vector3(0.045f, 0.11f, -0.25f), new Vector3(0.02f, 0.26f, -0.27f) }, 0.003f, 4, Atlas.Corde);
        }

        static void Mine(Sculpteur s)
        {
            s.Tour(new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.13f, 0f), new Vector2(0.135f, 0.07f), new Vector2(0.11f, 0.085f), new Vector2(0.06f, 0.09f), new Vector2(0.06f, 0.105f), new Vector2(0.001f, 0.108f)
            }, 14, _ => Atlas.Metal);
            for (var i = 0; i < 4; i++)
            {
                var angle = i * Mathf.PI / 2f + 0.4f;
                s.Tube(new[] { new Vector3(Mathf.Cos(angle) * 0.05f, 0.1f, Mathf.Sin(angle) * 0.05f), new Vector3(Mathf.Cos(angle) * 0.1f, 0.12f, Mathf.Sin(angle) * 0.1f), new Vector3(Mathf.Cos(angle) * 0.17f, 0.1f, Mathf.Sin(angle) * 0.17f) },
                    0.005f, 5, Atlas.Metal);
            }
        }

        /// <summary>Debout sur sa base, la pointe en haut.</summary>
        static void Obus(Sculpteur s)
        {
            s.Tour(new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.048f, 0f), new Vector2(0.05f, 0.02f), new Vector2(0.05f, 0.2f), new Vector2(0.043f, 0.27f), new Vector2(0.026f, 0.33f), new Vector2(0.012f, 0.35f), new Vector2(0.001f, 0.365f)
            }, 12, _ => Atlas.Metal);
            s.Tour(new[] { new Vector2(0.049f, 0.05f), new Vector2(0.054f, 0.055f), new Vector2(0.054f, 0.075f), new Vector2(0.049f, 0.08f) }, 12, _ => Atlas.Metal);
        }

        // ---------------------------------------------------------------- Bonus

        /// <summary>Anneau lumineux au sol, qui montre un bonus de loin.</summary>
        static void Halo(Sculpteur s) => s.Surface(24, 1, (u, v) =>
        {
            var angle = u * 2f * Mathf.PI;
            var r = Mathf.Lerp(0.3f, 0.36f, v);
            return new Vector3(Mathf.Cos(angle) * r, -0.32f, Mathf.Sin(angle) * r);
        }, (u, v) => Dans(Atlas.Verre, u, v), -1, Matiere.Lueur);

        static void BonusRavitaillement(Sculpteur s)
        {
            s.Repere = Pose(0f, -0.14f, 0f);
            Bac(s, 0.4f, 0.2f, 0.26f, Atlas.Peinture);
            for (var i = 0; i < 9; i++)
            {
                s.Repere = Pose(-0.13f + i % 5 * 0.065f, 0f, i / 5 * 0.09f - 0.045f);
                s.Tour(new[] { new Vector2(0.018f, 0f), new Vector2(0.018f, 0.1f), new Vector2(0.012f, 0.12f), new Vector2(0.01f, 0.15f), new Vector2(0.001f, 0.18f) }, 8, _ => Atlas.Metal);
            }
            s.Repere = Matrix4x4.identity;
        }

        /// <summary>Sabre courbe, la pointe en haut.</summary>
        static void BonusColere(Sculpteur s)
        {
            var lame = new List<Vector3>();
            for (var i = 0; i <= 8; i++)
                lame.Add(new Vector3(0.09f * Mathf.Pow(i / 8f, 2f) - 0.03f, -0.1f + i * 0.045f, 0f));
            s.Tube(lame, 0.014f, 4, Atlas.Metal);
            s.Tube(new[] { new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.05f, -0.1f, 0f) }, 0.012f, 6, Atlas.Metal);
            s.Rondin(new Vector3(-0.03f, -0.1f, 0f), new Vector3(-0.045f, -0.23f, 0f), 0.017f, 0.02f, 8, 1, 0f, 0f, Atlas.Planche(3));
        }

        static void BonusSolde(Sculpteur s)
        {
            for (var pile = 0; pile < 3; pile++)
            {
                var angle = pile * 2f * Mathf.PI / 3f;
                for (var i = 0; i < 4 + pile * 2; i++)
                {
                    s.Repere = Pose(Mathf.Cos(angle) * 0.075f + s.Entre(-0.004f, 0.004f), -0.14f + i * 0.022f, Mathf.Sin(angle) * 0.075f + s.Entre(-0.004f, 0.004f));
                    s.Tour(new[] { new Vector2(0.001f, 0f), new Vector2(0.06f, 0f), new Vector2(0.06f, 0.018f), new Vector2(0.001f, 0.018f) }, 14, _ => Atlas.Metal, false);
                }
            }
            s.Repere = Matrix4x4.identity;
        }

        static void BonusSalve(Sculpteur s)
        {
            s.Repere = Pose(0f, -0.2f, 0f) * Matrix4x4.Scale(Vector3.one * 1.25f);
            Obus(s);
            s.Repere = Matrix4x4.identity;
        }

        static void BonusPlanches(Sculpteur s)
        {
            for (var i = 0; i < 3; i++)
                s.Planche(Pose(0f, -0.05f + i * 0.045f, 0f, 0f, i * 16f - 16f, 0f), 0.46f, 0.13f, 0.035f, i);
            s.Tube(new[] { new Vector3(0f, -0.08f, -0.09f), new Vector3(0f, 0.07f, -0.08f), new Vector3(0f, 0.07f, 0.08f), new Vector3(0f, -0.08f, 0.09f), new Vector3(0f, -0.08f, -0.09f) }, 0.01f, 5, Atlas.Corde);
        }

        static void BonusTrousse(Sculpteur s)
        {
            s.Planche(Pose(0f, -0.04f, 0f), 0.34f, 0.16f, 0.22f, 0, 0.03f, Atlas.Toile);
            s.Planche(Pose(0f, 0.03f, 0.085f, 78f, 0f, 0f), 0.35f, 0.15f, 0.014f, 0, 0.005f, Atlas.Toile);
            s.Tube(new[] { new Vector3(-0.16f, 0.06f, 0f), new Vector3(-0.1f, 0.2f, 0f), new Vector3(0.1f, 0.2f, 0f), new Vector3(0.16f, 0.06f, 0f) }, 0.012f, 5, Atlas.Corde);
            s.Repere = Pose(0.1f, 0.08f, 0f, 0f, 0f, 12f);
            s.Tour(new[] { new Vector2(0.001f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.06f), new Vector2(0.012f, 0.08f), new Vector2(0.012f, 0.1f), new Vector2(0.001f, 0.1f) }, 10, _ => Atlas.Metal);
            s.Repere = Matrix4x4.identity;
        }
    }
}
