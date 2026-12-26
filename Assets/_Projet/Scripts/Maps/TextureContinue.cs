using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Place une matière d'après la position des sommets. Deux surfaces voisines se raccordent ainsi, même si elles
    /// viennent de pièces différentes ou tournées. Le numéro de la matière et la saleté (z et w) sont gardés.
    /// </summary>
    public static class TextureContinue
    {
        /// <summary>Une surface plus plate que cela reçoit sa texture par le dessus, les autres par le côté.</summary>
        const float k_Plat = 0.6f;

        /// <summary>
        /// Remplace les textures et les tangentes d'un maillage d'un seul morceau. Un sommet partagé par des triangles
        /// tournés vers des côtés différents est dédoublé : sinon, la texture s'étirerait entre eux.
        /// </summary>
        public static void Placer(Mesh maillage)
        {
            var positions = maillage.vertices;
            var normales = maillage.normals;
            var triangles = maillage.triangles;
            var matieres = new List<Vector4>();
            var aretes = new List<Vector4>();
            var couleurs = new List<Color>();
            maillage.GetUVs(0, matieres);
            maillage.GetUVs(1, aretes);
            maillage.GetColors(couleurs);

            var copies = new int[positions.Length * 3]; // 0 : pas encore de copie pour ce côté
            var sommets = new List<Vector3>(positions.Length);
            var directions = new List<Vector3>(positions.Length);
            var textures = new List<Vector4>(positions.Length);
            var bords = new List<Vector4>(positions.Length);
            var teintes = new List<Color>(positions.Length);
            var tangentes = new List<Vector4>(positions.Length);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var cote = Cote(normales[triangles[i]] + normales[triangles[i + 1]] + normales[triangles[i + 2]]);
                for (var j = i; j < i + 3; j++)
                {
                    var sommet = triangles[j];
                    ref var copie = ref copies[sommet * 3 + cote];
                    if (copie == 0)
                    {
                        Placer(positions[sommet], normales[sommet], cote, out var texture, out var tangente);
                        sommets.Add(positions[sommet]);
                        directions.Add(normales[sommet]);
                        var matiere = matieres[sommet];
                        texture /= Surfaces.Metres(matiere.z);
                        textures.Add(new Vector4(texture.x, texture.y, matiere.z, matiere.w));
                        bords.Add(aretes[sommet]);
                        teintes.Add(couleurs[sommet]);
                        tangentes.Add(tangente);
                        copie = sommets.Count;
                    }
                    triangles[j] = copie - 1;
                }
            }

            var format = maillage.indexFormat;
            maillage.Clear();
            maillage.indexFormat = sommets.Count > ushort.MaxValue ? UnityEngine.Rendering.IndexFormat.UInt32 : format;
            maillage.SetVertices(sommets);
            maillage.SetNormals(directions);
            maillage.SetUVs(0, textures);
            maillage.SetUVs(1, bords);
            maillage.SetColors(teintes);
            maillage.SetTangents(tangentes);
            maillage.SetTriangles(triangles, 0);
        }

        /// <summary>0 : dessus ou dessous. 1 : face tournée vers X. 2 : face tournée vers Z.</summary>
        static int Cote(Vector3 normale)
        {
            normale.Normalize();
            if (Mathf.Abs(normale.y) >= k_Plat)
                return 0;
            // La petite marge évite qu'une face à 45° change de côté d'un triangle à l'autre.
            return Mathf.Abs(normale.x) * 1.05f > Mathf.Abs(normale.z) ? 1 : 2;
        }

        static void Placer(Vector3 position, Vector3 normale, int cote, out Vector2 texture, out Vector4 tangente)
        {
            var droite = cote == 1 ? Vector3.forward : Vector3.right;
            var haut = cote == 0 ? Vector3.forward : Vector3.up;
            texture = new Vector2(Vector3.Dot(position, droite), Vector3.Dot(position, haut));
            var axe = (droite - normale * Vector3.Dot(droite, normale)).normalized;
            tangente = new Vector4(axe.x, axe.y, axe.z, Mathf.Sign(Vector3.Dot(Vector3.Cross(normale, axe), haut)));
        }
    }
}
