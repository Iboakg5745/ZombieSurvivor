using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Regroupe les maillages du décor par secteur et par matériau : quelques dizaines d'objets à dessiner au lieu
    /// de plusieurs centaines. Les pièces posées ne gardent que leurs collisions.
    /// </summary>
    sealed class FusionDecor
    {
        /// <summary>Côté d'un secteur, en mètres. Plus petit : moins de décor caché dessiné, mais plus d'objets.</summary>
        const float k_Secteur = 16f;

        const int k_SommetsSur16Bits = 65535;

        readonly Dictionary<(int X, int Z, Material Materiau, ShadowCastingMode Ombre), List<CombineInstance>> m_Groupes = new();
        readonly List<MeshFilter> m_Filtres = new();
        readonly List<Material> m_Materiaux = new();
        readonly List<Mesh> m_Maillages = new();

        /// <summary>Prend les maillages d'une pièce posée et lui retire son rendu.</summary>
        public void Prendre(GameObject piece)
        {
            piece.GetComponentsInChildren(m_Filtres);
            foreach (var filtre in m_Filtres)
            {
                if (!filtre.TryGetComponent<MeshRenderer>(out var rendu))
                    continue;

                var maillage = filtre.sharedMesh;
                var pose = filtre.transform.localToWorldMatrix;
                rendu.GetSharedMaterials(m_Materiaux);
                for (var i = 0; i < maillage.subMeshCount; i++)
                {
                    var cle = (Mathf.FloorToInt(pose.m03 / k_Secteur), Mathf.FloorToInt(pose.m23 / k_Secteur),
                        m_Materiaux[i], rendu.shadowCastingMode);
                    if (!m_Groupes.TryGetValue(cle, out var groupe))
                        m_Groupes[cle] = groupe = new List<CombineInstance>();
                    groupe.Add(new CombineInstance { mesh = maillage, subMeshIndex = i, transform = pose });
                }

                // Un objet qui ne servait qu'au rendu disparaît en entier.
                if (filtre.gameObject != piece && filtre.transform.childCount == 0 && filtre.gameObject.GetComponentCount() == 3)
                {
                    Object.Destroy(filtre.gameObject);
                    continue;
                }
                Object.Destroy(rendu);
                Object.Destroy(filtre);
            }
        }

        /// <param name="continus">Matériaux dont la texture suit la position dans la map.</param>
        public IEnumerator Construire(Transform parent, Material[] continus, BudgetImage budget, Action<float> progression)
        {
            var faits = 0;
            foreach (var (cle, instances) in m_Groupes)
            {
                var sommets = 0;
                foreach (var instance in instances)
                    sommets += instance.mesh.GetSubMesh(instance.subMeshIndex).vertexCount;

                var maillage = new Mesh
                {
                    name = $"{cle.Materiau.name} {cle.X} {cle.Z}",
                    indexFormat = sommets > k_SommetsSur16Bits ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                m_Maillages.Add(maillage);
                maillage.CombineMeshes(instances.ToArray(), true, true, false);
                if (Array.IndexOf(continus, cle.Materiau) >= 0)
                    TextureContinue.Placer(maillage);
                maillage.UploadMeshData(true); // la copie en mémoire centrale ne sert plus

                var objet = new GameObject(maillage.name);
                objet.transform.SetParent(parent, false);
                objet.AddComponent<MeshFilter>().sharedMesh = maillage;
                var rendu = objet.AddComponent<MeshRenderer>();
                rendu.sharedMaterial = cle.Materiau;
                rendu.shadowCastingMode = cle.Ombre;
                rendu.lightProbeUsage = LightProbeUsage.Off;
                rendu.reflectionProbeUsage = ReflectionProbeUsage.Off;

                progression(++faits / (float)m_Groupes.Count);
                if (!budget.Epuise)
                    continue;
                yield return null;
                budget.Reprendre();
            }
            m_Groupes.Clear();
        }

        /// <summary>Les maillages créés pendant le jeu ne sont pas libérés avec les objets qui les montrent.</summary>
        public void Liberer()
        {
            foreach (var maillage in m_Maillages)
                Object.Destroy(maillage);
            m_Maillages.Clear();
        }
    }
}
