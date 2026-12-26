using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using ZombieSurvivor.Coeur;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Illumination globale calculée au chargement, sans rien préparer dans l'éditeur : une map écrite par un joueur y a
    /// droit aussi. Un volume de points couvre la map ; chacun lance des rayons sur les collisions du décor. On en tire la
    /// part du ciel visible (les tunnels et les coins sont sombres) et la lumière des lampes renvoyée par les murs.
    /// Les shaders du projet la lisent dans des textures 3D : Materiaux/Shaders/Eclairage.hlsl.
    /// </summary>
    sealed class EclairageIndirect
    {
        public readonly struct Lampe
        {
            public readonly float3 Position;
            public readonly float3 Couleur;
            public readonly float Portee;
            public readonly bool Courant;

            public Lampe(Vector3 position, Color couleur, float intensite, float portee, bool courant)
            {
                Position = position;
                var lineaire = couleur.linear * intensite;
                Couleur = new float3(lineaire.r, lineaire.g, lineaire.b);
                Portee = portee;
                Courant = courant;
            }
        }

        const float k_Pas = 1.25f;
        const float k_PasHaut = 1f;
        const int k_PointsMaximum = 70000;
        const int k_Rayons = 40;
        const int k_PointsParLot = 4096;
        const float k_Portee = 60f;
        const int k_Rebonds = 3;
        const float k_LumiereMinimale = 0.0035f;

        static readonly int k_VolumeCiel = Shader.PropertyToID("_VolumeCiel");
        static readonly int k_VolumeLampes = Shader.PropertyToID("_VolumeLampes");
        static readonly int k_VolumeCourant = Shader.PropertyToID("_VolumeCourant");
        static readonly int k_Origine = Shader.PropertyToID("_VolumeOrigine");
        static readonly int k_Echelle = Shader.PropertyToID("_VolumeEchelle");
        static readonly int k_CourantForce = Shader.PropertyToID("_VolumeCourantForce");

        readonly List<IDisposable> m_Memoire = new();
        readonly List<Texture3D> m_Textures = new();
        JobHandle m_EnCours;
        Grille m_Grille;

        struct Grille
        {
            public float3 Coin;
            public float3 Pas;
            public int3 Taille;

            public readonly int Nombre => Taille.x * Taille.y * Taille.z;

            public readonly float3 Position(int i) =>
                Coin + (new float3(i % Taille.x, i / Taille.x % Taille.y, i / (Taille.x * Taille.y)) + 0.5f) * Pas;

            public readonly int Case(int3 p) => p.x + Taille.x * (p.y + Taille.y * p.z);

            /// <summary>Point utilisable le plus proche, ou -1.</summary>
            public readonly int Proche(float3 position, NativeArray<bool> pleins)
            {
                var place = (position - Coin) / Pas - 0.5f;
                var bas = (int3)math.floor(place);
                var meilleur = -1;
                var distance = float.MaxValue;
                for (var k = 0; k < 8; k++)
                {
                    var p = bas + new int3(k & 1, k >> 1 & 1, k >> 2);
                    if (math.any(p < 0) || math.any(p >= Taille))
                        continue;
                    var i = Case(p);
                    var d = math.distancesq(p, place);
                    if (pleins[i] || d >= distance)
                        continue;
                    (meilleur, distance) = (i, d);
                }
                return meilleur;
            }
        }

        [BurstCompile]
        struct Viser : IJobParallelFor
        {
            public Grille Grille;
            public int Premier;
            public PhysicsScene Scene;
            public QueryParameters Reglages;
            [ReadOnly] public NativeArray<float3> Directions;
            [WriteOnly] public NativeArray<RaycastCommand> Rayons;

            public void Execute(int i) => Rayons[i] = new RaycastCommand(Scene, Grille.Position(Premier + i / k_Rayons),
                Directions[i % k_Rayons], Reglages, k_Portee);
        }

        [BurstCompile]
        struct Relever : IJobParallelFor
        {
            public Grille Grille;
            [ReadOnly] public NativeArray<float3> Directions;
            [ReadOnly] public NativeArray<RaycastHit> Impacts;
            [ReadOnly] public NativeArray<bool> Pleins;
            [NativeDisableParallelForRestriction] [WriteOnly] public NativeArray<int> Touches;
            public int Premier;

            public void Execute(int i)
            {
                var impact = Impacts[i];
                float3 normale = impact.normal;
                var touche = -1; // le ciel
                if (math.lengthsq(normale) > 0.01f)
                {
                    touche = Grille.Proche((float3)impact.point + normale * 0.4f - Directions[i % k_Rayons] * 0.2f, Pleins);
                    if (touche < 0)
                        touche = -2; // hors du volume : un relief lointain, éclairé par le ciel
                }
                Touches[Premier * k_Rayons + i] = touche;
            }
        }

        /// <summary>Part du ciel reçue par chaque point, y compris après plusieurs rebonds sur le décor.</summary>
        [BurstCompile]
        struct VoirLeCiel : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Directions;
            [ReadOnly] public NativeArray<int> Touches;
            [ReadOnly] public NativeArray<float4> Avant;
            [WriteOnly] public NativeArray<float4> Apres;

            public void Execute(int i)
            {
                float moyenne = 0f;
                float3 sens = 0f;
                for (var r = 0; r < k_Rayons; r++)
                {
                    var direction = Directions[r];
                    var touche = Touches[i * k_Rayons + r];
                    var clarte = 1f;
                    if (touche >= 0)
                    {
                        var la = Avant[touche];
                        // Un mur renvoie un tiers de ce qu'il reçoit. Vers le bas, la couleur du sol est déjà dans celle du ciel.
                        clarte = math.saturate(la.x - math.dot(la.yzw, direction)) * math.lerp(0.32f, 1f, math.saturate(-direction.y * 2f));
                    }
                    moyenne += clarte;
                    sens += clarte * direction;
                }
                Apres[i] = new float4(moyenne, sens * 2f) / k_Rayons;
            }
        }

        /// <summary>Lumière renvoyée par le décor vers chaque point.</summary>
        [BurstCompile]
        struct Renvoyer : IJobParallelFor
        {
            [ReadOnly] public NativeArray<int> Touches;
            [ReadOnly] public NativeArray<float3> Directe;
            [ReadOnly] public NativeArray<float3> Avant;
            [WriteOnly] public NativeArray<float3> Apres;

            public void Execute(int i)
            {
                float3 somme = 0f;
                for (var r = 0; r < k_Rayons; r++)
                {
                    var touche = Touches[i * k_Rayons + r];
                    if (touche >= 0)
                        somme += Directe[touche] + Avant[touche];
                }
                Apres[i] = somme * (0.30f / k_Rayons);
            }
        }

        /// <summary>Un point enfermé dans un mur prend la moyenne de ses voisins : la lumière ne s'y perd pas.</summary>
        [BurstCompile]
        struct Reboucher : IJobParallelFor
        {
            public Grille Grille;
            [ReadOnly] public NativeArray<bool> Pleins;
            [ReadOnly] public NativeArray<float4> Entree;
            [WriteOnly] public NativeArray<half4> Sortie;

            public void Execute(int i)
            {
                if (!Pleins[i])
                {
                    Sortie[i] = (half4)Entree[i];
                    return;
                }
                var ici = new int3(i % Grille.Taille.x, i / Grille.Taille.x % Grille.Taille.y, i / (Grille.Taille.x * Grille.Taille.y));
                for (var rayon = 1; rayon <= 2; rayon++)
                {
                    float4 somme = 0f;
                    var poids = 0f;
                    for (var z = -rayon; z <= rayon; z++)
                    for (var y = -rayon; y <= rayon; y++)
                    for (var x = -rayon; x <= rayon; x++)
                    {
                        var p = ici + new int3(x, y, z);
                        if (math.any(p < 0) || math.any(p >= Grille.Taille) || Pleins[Grille.Case(p)])
                            continue;
                        var part = 1f / (1f + math.lengthsq(new float3(x, y, z)));
                        somme += Entree[Grille.Case(p)] * part;
                        poids += part;
                    }
                    if (poids <= 0f)
                        continue;
                    Sortie[i] = (half4)(somme / poids);
                    return;
                }
                Sortie[i] = (half4)Entree[i];
            }
        }

        NativeArray<T> Reserver<T>(int taille) where T : struct
        {
            var tableau = new NativeArray<T>(taille, Allocator.Persistent);
            m_Memoire.Add(tableau);
            return tableau;
        }

        /// <param name="limites">Partie jouable de la map.</param>
        /// <param name="versAstre">Direction de la lune.</param>
        public IEnumerator Calculer(Bounds limites, List<Lampe> lampes, Vector3 versAstre, Color astre, Action<float> progression)
        {
            limites.Expand(new Vector3(6f, 0f, 6f));
            var pas = new float3(k_Pas, k_PasHaut, k_Pas);
            float3 taille = limites.size;
            var trop = math.csum(math.log(taille / pas)) - math.log((float)k_PointsMaximum);
            if (trop > 0f)
                pas *= math.exp(trop / 3f); // une map immense reçoit un volume plus lâche
            m_Grille = new Grille { Coin = limites.min, Pas = pas, Taille = math.max((int3)math.ceil(taille / pas), 2) };
            var points = m_Grille.Nombre;

            var directions = Reserver<float3>(k_Rayons);
            for (var i = 0; i < k_Rayons; i++)
            {
                var y = 1f - 2f * (i + 0.5f) / k_Rayons;
                math.sincos(i * 2.3999632f, out var sin, out var cos);
                var r = math.sqrt(1f - y * y);
                directions[i] = new float3(cos * r, y, sin * r);
            }

            var scene = Physics.defaultPhysicsScene;
            var reglages = new QueryParameters(1 << Couches.Map, false, QueryTriggerInteraction.Ignore, false);

            // Points enfermés dans une collision.
            var pleins = Reserver<bool>(points);
            var spheres = Reserver<OverlapSphereCommand>(points);
            var contacts = Reserver<ColliderHit>(points);
            for (var i = 0; i < points; i++)
                spheres[i] = new OverlapSphereCommand(scene, m_Grille.Position(i), 0.05f, reglages);
            m_EnCours = OverlapSphereCommand.ScheduleBatch(spheres, contacts, 256, 1);
            while (!m_EnCours.IsCompleted)
                yield return null;
            m_EnCours.Complete();
            for (var i = 0; i < points; i++)
                pleins[i] = contacts[i].entityId != default;

            var touches = Reserver<int>(points * k_Rayons);
            var rayons = Reserver<RaycastCommand>(k_PointsParLot * k_Rayons);
            var impacts = Reserver<RaycastHit>(k_PointsParLot * k_Rayons);
            for (var premier = 0; premier < points; premier += k_PointsParLot)
            {
                var nombre = Mathf.Min(k_PointsParLot, points - premier) * k_Rayons;
                var visee = new Viser { Grille = m_Grille, Premier = premier, Scene = scene, Reglages = reglages, Directions = directions, Rayons = rayons }
                    .Schedule(nombre, 512);
                var tir = RaycastCommand.ScheduleBatch(rayons.GetSubArray(0, nombre), impacts.GetSubArray(0, nombre), 256, 1, visee);
                m_EnCours = new Relever { Grille = m_Grille, Premier = premier, Directions = directions, Impacts = impacts, Pleins = pleins, Touches = touches }
                    .Schedule(nombre, 512, tir);
                JobHandle.ScheduleBatchedJobs();
                while (!m_EnCours.IsCompleted)
                    yield return null;
                m_EnCours.Complete();
                progression(0.8f * (premier + k_PointsParLot) / points);
            }

            // Ciel : on part d'un ciel entier, chaque passage ajoute un rebond.
            var ciel = Reserver<float4>(points);
            var suivant = Reserver<float4>(points);
            for (var i = 0; i < points; i++)
                ciel[i] = new float4(1f, 0f, 0f, 0f);
            for (var i = 0; i <= k_Rebonds; i++)
            {
                m_EnCours = new VoirLeCiel { Directions = directions, Touches = touches, Avant = ciel, Apres = suivant }.Schedule(points, 64);
                m_EnCours.Complete();
                (ciel, suivant) = (suivant, ciel);
            }
            Publier(k_VolumeCiel, "Ciel visible", ciel, pleins);
            yield return null;

            var astreLineaire = astre.linear;
            var lune = new float3(astreLineaire.r, astreLineaire.g, astreLineaire.b) * 0.5f;
            var directe = Reserver<float3>(points);
            var directeCourant = Reserver<float3>(points);
            foreach (var attente in EclairerDirectement(lampes, versAstre, lune, scene, reglages, pleins, directe, directeCourant))
                yield return attente;
            Rebondir(k_VolumeLampes, "Rebonds des lampes", directe, touches, pleins);
            Rebondir(k_VolumeCourant, "Rebonds électriques", directeCourant, touches, pleins);

            var volume = (float3)m_Grille.Taille * pas;
            Shader.SetGlobalVector(k_Origine, new Vector4(m_Grille.Coin.x, m_Grille.Coin.y, m_Grille.Coin.z, 1f));
            Shader.SetGlobalVector(k_Echelle, new Vector4(1f / volume.x, 1f / volume.y, 1f / volume.z, 1f));
            Alimenter(false);
            Oublier();
            progression(1f);
        }

        /// <summary>Lumière directe en chaque point, sans tenir compte de l'angle : elle ne sert qu'aux rebonds.</summary>
        IEnumerable EclairerDirectement(List<Lampe> lampes, float3 versAstre, float3 lune, PhysicsScene scene, QueryParameters reglages,
            NativeArray<bool> pleins, NativeArray<float3> directe, NativeArray<float3> directeCourant)
        {
            var points = m_Grille.Nombre;
            var paires = new List<(int Point, int Lampe)>();
            var tirs = new List<RaycastCommand>();
            for (var i = 0; i < points; i++)
            {
                if (pleins[i])
                    continue;
                paires.Add((i, -1));
                tirs.Add(new RaycastCommand(scene, m_Grille.Position(i), versAstre, reglages, k_Portee));
            }
            for (var l = 0; l < lampes.Count; l++)
            {
                var lampe = lampes[l];
                var bas = math.max((int3)math.floor((lampe.Position - lampe.Portee - m_Grille.Coin) / m_Grille.Pas), 0);
                var haut = math.min((int3)math.ceil((lampe.Position + lampe.Portee - m_Grille.Coin) / m_Grille.Pas), m_Grille.Taille - 1);
                for (var z = bas.z; z <= haut.z; z++)
                for (var y = bas.y; y <= haut.y; y++)
                for (var x = bas.x; x <= haut.x; x++)
                {
                    var i = m_Grille.Case(new int3(x, y, z));
                    var vers = lampe.Position - m_Grille.Position(i);
                    var distance = math.length(vers);
                    if (pleins[i] || distance >= lampe.Portee || distance < 0.01f)
                        continue;
                    paires.Add((i, l));
                    // La lanterne elle-même ne cache pas sa flamme.
                    tirs.Add(new RaycastCommand(scene, m_Grille.Position(i), vers / distance, reglages, math.max(distance - 0.4f, 0.01f)));
                }
            }
            yield return null;

            var rayons = Reserver<RaycastCommand>(tirs.Count);
            var impacts = Reserver<RaycastHit>(tirs.Count);
            for (var i = 0; i < tirs.Count; i++)
                rayons[i] = tirs[i];
            m_EnCours = RaycastCommand.ScheduleBatch(rayons, impacts, 256, 1);
            while (!m_EnCours.IsCompleted)
                yield return null;
            m_EnCours.Complete();
            for (var i = 0; i < paires.Count; i++)
            {
                if (impacts[i].normal != Vector3.zero)
                    continue;
                var (point, l) = paires[i];
                if (l < 0)
                {
                    directe[point] += lune;
                    continue;
                }
                var lampe = lampes[l];
                var distance = math.distance(lampe.Position, m_Grille.Position(point));
                var reste = math.saturate(1f - math.pow(distance / lampe.Portee, 4f));
                var recue = lampe.Couleur * (0.6f * reste * reste / math.max(distance * distance, 0.8f));
                if (lampe.Courant)
                    directeCourant[point] += recue;
                else
                    directe[point] += recue;
            }
        }

        void Rebondir(int nom, string titre, NativeArray<float3> directe, NativeArray<int> touches, NativeArray<bool> pleins)
        {
            var points = m_Grille.Nombre;
            var lumiere = Reserver<float3>(points);
            var suivante = Reserver<float3>(points);
            for (var i = 0; i < k_Rebonds; i++)
            {
                m_EnCours = new Renvoyer { Touches = touches, Directe = directe, Avant = lumiere, Apres = suivante }.Schedule(points, 64);
                m_EnCours.Complete();
                (lumiere, suivante) = (suivante, lumiere);
            }
            var valeurs = Reserver<float4>(points);
            for (var i = 0; i < points; i++)
                valeurs[i] = new float4(lumiere[i], 1f);
            Publier(nom, titre, valeurs, pleins);
        }

        void Publier(int nom, string titre, NativeArray<float4> valeurs, NativeArray<bool> pleins)
        {
            var pixels = Reserver<half4>(valeurs.Length);
            m_EnCours = new Reboucher { Grille = m_Grille, Pleins = pleins, Entree = valeurs, Sortie = pixels }.Schedule(valeurs.Length, 64);
            m_EnCours.Complete();
            var texture = new Texture3D(m_Grille.Taille.x, m_Grille.Taille.y, m_Grille.Taille.z, TextureFormat.RGBAHalf, false)
                { name = titre, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            m_Textures.Add(texture);
            Shader.SetGlobalTexture(nom, texture);
        }

        public void Alimenter(bool courant) =>
            Shader.SetGlobalVector(k_CourantForce, new Vector4(courant ? 1f : 0f, k_LumiereMinimale, 0f, 0f));

        void Oublier()
        {
            m_EnCours.Complete();
            foreach (var tableau in m_Memoire)
                tableau.Dispose();
            m_Memoire.Clear();
        }

        public void Liberer()
        {
            Oublier();
            Shader.SetGlobalVector(k_Origine, Vector4.zero);
            foreach (var texture in m_Textures)
                Object.Destroy(texture);
            m_Textures.Clear();
        }
    }
}
