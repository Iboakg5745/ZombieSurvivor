using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>Assemble des pièces en un seul maillage pesé, à un seul matériau, avec ses niveaux de détail.</summary>
    public sealed class FusionMaillages
    {
        readonly ModelePersonnages m_Modele;
        readonly string[] m_Os;
        readonly Func<Vector3, string, float, IEnumerable<(string os, float poids)>> m_Repartir;
        readonly Matrix4x4[] m_Liaisons;

        /// <param name="os">Os du maillage produit, avec leur position de repos.</param>
        /// <param name="repartir">
        /// Pour un sommet, un os du pack et son poids : les os du maillage produit qui le portent.
        /// </param>
        public FusionMaillages(ModelePersonnages modele, IReadOnlyList<(string nom, Vector3 repos)> os,
            Func<Vector3, string, float, IEnumerable<(string os, float poids)>> repartir)
        {
            m_Modele = modele;
            m_Os = os.Select(o => o.nom).ToArray();
            m_Repartir = repartir;
            // Au repos les os ont les axes du personnage : la liaison n'est qu'une translation.
            m_Liaisons = os.Select(o => Matrix4x4.Translate(-o.repos)).ToArray();
        }

        /// <param name="poser">Déforme un sommet avant la fusion, d'après ses poids d'origine. Peut être nul.</param>
        public Mesh Fusionner(string nom, IEnumerable<string> pieces,
            Func<Vector3, BoneWeight, string[], bool, Vector3> poser = null)
        {
            var sommets = new List<Vector3>();
            var normales = new List<Vector3>();
            var uv = new List<Vector2>();
            var poids = new List<BoneWeight>();
            var triangles = new List<int>();
            foreach (var piece in pieces.Select(p => m_Modele[p]))
            {
                var debut = sommets.Count;
                for (var i = 0; i < piece.sommets.Length; i++)
                {
                    var p = piece.sommets[i];
                    var n = piece.normales[i];
                    poids.Add(Peser(p, piece.poids[i], piece.os));
                    sommets.Add(poser?.Invoke(p, piece.poids[i], piece.os, false) ?? p);
                    normales.Add((poser?.Invoke(n, piece.poids[i], piece.os, true) ?? n).normalized);
                }
                uv.AddRange(piece.uv);
                triangles.AddRange(piece.triangles.Select(t => t + debut));
            }

            var maillage = new Mesh { name = nom };
            maillage.SetVertices(sommets);
            maillage.SetNormals(normales);
            maillage.SetUVs(0, uv);
            maillage.SetTriangles(triangles, 0);
            maillage.boneWeights = poids.ToArray();
            maillage.bindposes = m_Liaisons;
            maillage.RecalculateTangents();
            maillage.RecalculateBounds();
            MeshUtility.Optimize(maillage);
            MeshLodUtility.GenerateMeshLods(maillage, 3);
            maillage.UploadMeshData(false);
            return maillage;
        }

        BoneWeight Peser(Vector3 p, BoneWeight w, string[] os)
        {
            var total = new Dictionary<string, float>();
            foreach (var (indice, part) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) })
            {
                if (part <= 0f)
                    continue;
                foreach (var (nom, k) in m_Repartir(p, os[indice], part))
                    total[nom] = total.GetValueOrDefault(nom) + k;
            }
            var forts = total.Where(t => t.Value > 0.002f).OrderByDescending(t => t.Value).ThenBy(t => t.Key).Take(4).ToArray();
            var somme = forts.Sum(t => t.Value);
            int Indice(int i) => i < forts.Length ? Array.IndexOf(m_Os, forts[i].Key) : 0;
            float Part(int i) => i < forts.Length ? forts[i].Value / somme : 0f;
            return new BoneWeight
            {
                boneIndex0 = Indice(0), weight0 = Part(0), boneIndex1 = Indice(1), weight1 = Part(1),
                boneIndex2 = Indice(2), weight2 = Part(2), boneIndex3 = Indice(3), weight3 = Part(3)
            };
        }
    }
}
