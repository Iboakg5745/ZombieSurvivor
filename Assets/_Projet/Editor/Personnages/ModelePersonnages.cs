using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieSurvivor.Ennemis;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>
    /// Squelette et pièces du modèle, lus une fois dans les fichiers importés et ramenés dans le repère du
    /// personnage : en mètres, debout sur l'origine, tourné vers +Z, indépendamment de l'échelle des FBX.
    /// </summary>
    public sealed class ModelePersonnages
    {
        public const string Corps = "Assets/_Projet/Tiers/NpcCasualSet00/npc_hmn_01m.fbx";
        public const string Pieces = "Assets/_Projet/Modeles/Personnages/Personnage_Pieces.fbx";

        /// <summary>Noms des os du pack, dans l'ordre de <see cref="OsHumain"/>.</summary>
        public static readonly string[] NomsOs =
        {
            "Hips", "Spine", "Spine1", "Neck", "Head",
            "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
            "RightShoulder", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
            "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase"
        };

        public static readonly string[] NomsDoigts = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        /// <summary>Morceau de maillage pesé, dans le repère du personnage.</summary>
        public sealed class Piece
        {
            public Vector3[] sommets;
            public Vector3[] normales;
            public Vector2[] uv;
            public int[] triangles;
            public BoneWeight[] poids;
            public string[] os;
        }

        readonly Dictionary<string, Vector3> m_Repos = new();
        readonly Dictionary<string, Piece> m_Pieces = new();

        public ModelePersonnages()
        {
            var pieces = Object.Instantiate(SessionGeneration.Charger<GameObject>(Pieces));
            try
            {
                pieces.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var rendu in pieces.GetComponentsInChildren<SkinnedMeshRenderer>())
                    m_Pieces.Add(rendu.name, Lire(rendu));
            }
            finally
            {
                Object.DestroyImmediate(pieces);
            }
        }

        /// <summary>Position d'un os du pack au repos.</summary>
        public Vector3 Repos(string os) => m_Repos[os];

        public Vector3 Repos(OsHumain os) => m_Repos[NomsOs[(int)os]];

        public Piece this[string nom] =>
            m_Pieces.TryGetValue(nom, out var piece) ? piece : throw new KeyNotFoundException($"Pièce absente de {Pieces} : {nom}");

        Piece Lire(SkinnedMeshRenderer rendu)
        {
            var maillage = rendu.sharedMesh;
            var liaisons = maillage.bindposes;
            for (var i = 0; i < liaisons.Length; i++)
                m_Repos[rendu.bones[i].name] = (rendu.transform.localToWorldMatrix * liaisons[i].inverse).GetPosition();

            // En pose de liaison, le maillage est déjà à sa place : seul le repère de l'objet compte.
            var monde = rendu.transform.localToWorldMatrix;
            return new Piece
            {
                sommets = maillage.vertices.Select(v => monde.MultiplyPoint3x4(v)).ToArray(),
                normales = maillage.normals.Select(n => monde.MultiplyVector(n).normalized).ToArray(),
                uv = maillage.uv,
                triangles = maillage.triangles,
                poids = maillage.boneWeights,
                os = rendu.bones.Select(b => b.name).ToArray()
            };
        }

        /// <summary>
        /// Repère de la paume, selon la convention de PoseJoueur : +Z dans l'axe du canon tenu, +Y côté pouce, la
        /// paume tournée vers l'intérieur. Position : centre d'une poignée serrée dans la main.
        /// </summary>
        public Pose Paume(bool gauche)
        {
            var cote = gauche ? "Left" : "Right";
            Vector3 Os(string nom) => m_Repos[cote + "Hand" + nom];
            var poignet = Os("");
            var avant = ((Os("Index1") + Os("Middle1")) * 0.5f - poignet).normalized;
            var pouce = Os("Index1") - Os("Pinky1");
            pouce = (pouce - avant * Vector3.Dot(pouce, avant)).normalized;
            var rotation = Quaternion.LookRotation(avant, pouce);
            // L'intérieur de la main gauche regarde vers +X, celui de la droite vers -X.
            var interieur = rotation * (gauche ? Vector3.right : Vector3.left);
            var jointures = (Os("Index1") + Os("Middle1") + Os("Ring1") + Os("Pinky1")) * 0.25f;
            return new Pose(Vector3.Lerp(poignet, jointures, 0.80f) + interieur * 0.030f, rotation);
        }

        /// <summary>Axe autour duquel une phalange se ferme dans la paume, dans le repère du personnage.</summary>
        public Vector3 AxeDoigt(bool gauche, string doigt, int phalange)
        {
            var paume = Paume(gauche);
            var cote = gauche ? "Left" : "Right";
            var debut = m_Repos[$"{cote}Hand{doigt}{Math.Min(phalange, 2)}"];
            var fin = m_Repos[$"{cote}Hand{doigt}{Math.Min(phalange, 2) + 1}"];
            var axe = (fin - debut).normalized;
            var interieur = paume.rotation * (gauche ? Vector3.right : Vector3.left);
            if (doigt == "Thumb") // le pouce se rabat vers l'avant de la paume, en travers des autres doigts
                interieur = (interieur + paume.rotation * new Vector3(0f, -0.9f, 0.15f)).normalized;
            return Vector3.Cross(axe, interieur).normalized;
        }
    }
}
