using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using ZombieSurvivor.Ennemis;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Editeur.Personnages
{
    /// <summary>
    /// Rejoue les animations humanoïdes du pack City Characters sur le corps du jeu et note la rotation de chaque os,
    /// pour <see cref="BanqueAnimations"/>.
    /// </summary>
    public static class CuissonAnimations
    {
        const string k_Dossier = "Assets/_Projet/Tiers/CityCharacters/";

        readonly struct Source
        {
            public readonly Mouvement mouvement;
            public readonly string fichier;
            public readonly bool pas;
            public readonly bool boucle;
            public readonly float debut;
            public readonly float fin;
            public readonly int cadence;

            Source(Mouvement mouvement, string fichier, bool pas, bool boucle, float debut, float fin, int cadence)
            {
                this.mouvement = mouvement;
                this.fichier = fichier;
                this.pas = pas;
                this.boucle = boucle;
                this.debut = debut;
                this.fin = fin;
                this.cadence = cadence;
            }

            /// <summary>Cycle de marche ou de course : avancée retirée, départ au même moment du pas.</summary>
            public static Source Pas(Mouvement m, string fichier) => new(m, fichier, true, true, 0f, 0f, 30);

            public static Source Boucle(Mouvement m, string fichier) => new(m, fichier, false, true, 0f, 0f, 12);

            /// <summary>Extrait joué une fois, entre deux instants en secondes. Une durée nulle donne une pose fixe.</summary>
            public static Source Extrait(Mouvement m, string fichier, float debut, float fin) => new(m, fichier, false, false, debut, fin, 30);
        }

        static readonly Source[] s_Sources =
        {
            Source.Boucle(Mouvement.Attente, "Idle_Breathing"),
            Source.Pas(Mouvement.Marche, "Walk_Forward"),
            Source.Pas(Mouvement.MarcheArriere, "Walk_Backward"),
            Source.Pas(Mouvement.PasGauche, "Strafe_Left"),
            Source.Pas(Mouvement.PasDroite, "Strafe_Right"),
            Source.Pas(Mouvement.Course, "Run_Forward"),
            Source.Pas(Mouvement.CourseArriere, "Run_Backward"),
            Source.Pas(Mouvement.CourseGauche, "Run_Left"),
            Source.Pas(Mouvement.CourseDroite, "Run_Right"),
            Source.Pas(Mouvement.AccroupiAvant, "Crouch_Walk_Forward"),
            Source.Pas(Mouvement.AccroupiArriere, "Crouch_Walk_Backward"),
            Source.Pas(Mouvement.AccroupiGauche, "Crouch_Walk_Left"),
            Source.Pas(Mouvement.AccroupiDroite, "Crouch_Walk_Right"),
            Source.Pas(Mouvement.MarcheLourde, "Adult_Walk"),
            Source.Pas(Mouvement.MarchePressee, "Adult_WalkFast"),
            Source.Extrait(Mouvement.Saut, "Jump_Loop", 0.4f, 0.4f),
            Source.Extrait(Mouvement.AssisAuSol, "Adult_SitGroundRelax", 1f, 1f),
            Source.Extrait(Mouvement.MortArriere, "Death_Backward", 0f, 3f),
            Source.Extrait(Mouvement.MortAvant, "Death_Forward", 0f, 2.87f)
        };

        /// <summary>Une image : rotation de chaque os depuis son repos, et positions utiles, dans le repère du personnage.</summary>
        sealed class Image
        {
            public readonly Quaternion[] rotations = new Quaternion[PoseHumaine.NombreOs];
            public Vector3 bassin;
            public Vector3 piedGauche;
            public Vector3 piedDroit;

            /// <summary>Hauteur des orteils les plus bas, par rapport à un pied posé à plat.</summary>
            public float orteils;
        }

        public static IEnumerable<string> Fichiers => s_Sources.Select(s => k_Dossier + s.fichier + ".anim");

        public static BanqueAnimations.Clip[] Cuire()
        {
            if (s_Sources.Where((s, i) => (int)s.mouvement != i).Any() || s_Sources.Length != Enum.GetValues(typeof(Mouvement)).Length)
                throw new InvalidOperationException("Les sources doivent suivre l'ordre de l'énumération Mouvement.");

            var objet = Object.Instantiate(SessionGeneration.Charger<GameObject>(ModelePersonnages.Corps));
            try
            {
                using var lecteur = new Lecteur(objet);
                return s_Sources.Select(s => Cuire(s, lecteur)).ToArray();
            }
            finally
            {
                Object.DestroyImmediate(objet);
            }
        }

        static BanqueAnimations.Clip Cuire(Source source, Lecteur lecteur)
        {
            var original = SessionGeneration.Charger<AnimationClip>(k_Dossier + source.fichier + ".anim");
            lecteur.Ouvrir(original);
            var duree = source.boucle ? original.length : source.fin - source.debut;
            var clip = new BanqueAnimations.Clip
            {
                nom = source.fichier,
                boucle = source.boucle,
                duree = Mathf.Max(duree, 0.01f),
                images = Mathf.Max(1, Mathf.RoundToInt(duree * source.cadence) + (source.boucle || duree <= 0f ? 0 : 1))
            };

            Vector3 vitesse = default, avancee = default;
            var decalage = source.debut;
            if (source.pas)
                Analyser(lecteur, duree, out vitesse, out avancee, out decalage);
            clip.vitesse = new Vector2(vitesse.x, vitesse.z);

            var images = new Image[clip.images];
            for (var i = 0; i < clip.images; i++)
            {
                var t = decalage + duree * i / (source.boucle ? clip.images : Mathf.Max(1, clip.images - 1));
                images[i] = source.boucle ? lecteur.Lire(Mathf.Repeat(t, duree), avancee * Mathf.Repeat(t, duree)) : lecteur.Lire(t, default);
            }

            if (source.pas)
            {
                // Certains pas d'origine flottent de quelques centimètres : le cycle est redescendu jusqu'au sol.
                var bas = images.Min(im => im.orteils);
                foreach (var image in images)
                    image.bassin.y -= bas;
            }

            clip.valeurs = new short[clip.images * BanqueAnimations.ValeursParImage];
            for (var i = 0; i < clip.images; i++)
                Ecrire(clip, i, images, vitesse, source.pas);
            return clip;
        }

        static void Ecrire(BanqueAnimations.Clip clip, int i, Image[] images, Vector3 vitesse, bool pas)
        {
            var v = clip.valeurs.AsSpan(i * BanqueAnimations.ValeursParImage, BanqueAnimations.ValeursParImage);
            static short Unite(float x) => (short)Mathf.RoundToInt(Mathf.Clamp(x, -1f, 1f) * short.MaxValue);
            for (var os = 0; os < PoseHumaine.NombreOs; os++)
            {
                var parent = SqueletteHumain.Parent(os);
                var q = images[i].rotations[os];
                if (parent >= 0)
                    q = Quaternion.Inverse(images[i].rotations[parent]) * q;
                if (q.w < 0f)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                v[os * 4] = Unite(q.x);
                v[os * 4 + 1] = Unite(q.y);
                v[os * 4 + 2] = Unite(q.z);
                v[os * 4 + 3] = Unite(q.w);
            }
            const int b = PoseHumaine.NombreOs * 4;
            for (var axe = 0; axe < 3; axe++)
                v[b + axe] = (short)Mathf.RoundToInt(Mathf.Clamp(images[i].bassin[axe] / BanqueAnimations.PasBassin, short.MinValue, short.MaxValue));

            if (!pas)
            {
                v[b + 3] = v[b + 4] = short.MaxValue;
                return;
            }
            var n = images.Length;
            var ecart = 2f * clip.duree / n;
            float Appui(Func<Image, Vector3> pied)
            {
                var d = (pied(images[(i + 1) % n]) - pied(images[(i + n - 1) % n])) / ecart + vitesse;
                var glisse = new Vector2(d.x, d.z).magnitude / Mathf.Max(vitesse.magnitude, 0.1f);
                return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, glisse));
            }
            v[b + 3] = Unite(Appui(im => im.piedGauche));
            v[b + 4] = Unite(Appui(im => im.piedDroit));
        }

        /// <summary>Trouve la vitesse au sol, celle à retirer du bassin, et l'instant où le pied gauche est au plus haut.</summary>
        static void Analyser(Lecteur lecteur, float duree, out Vector3 vitesse, out Vector3 avancee, out float instant)
        {
            const int n = 90;
            var images = Enumerable.Range(0, n + 1).Select(i => lecteur.Lire(duree * i / n * 0.99999f, default)).ToArray();
            avancee = (images[n].bassin - images[0].bassin) / duree;
            avancee.y = 0f;
            vitesse = avancee.magnitude > 0.2f ? avancee : VitesseSurPlace(images, duree);

            float cos = 0f, sin = 0f;
            for (var i = 0; i < n; i++)
            {
                var ecart = images[i].piedGauche.y - images[i].piedDroit.y;
                cos += ecart * Mathf.Cos(2f * Mathf.PI * i / n);
                sin += ecart * Mathf.Sin(2f * Mathf.PI * i / n);
            }
            instant = Mathf.Repeat(Mathf.Atan2(sin, cos) / (2f * Mathf.PI), 1f) * duree;
        }

        /// <summary>Animation sur place : le pied posé recule à la vitesse où le personnage devrait avancer.</summary>
        static Vector3 VitesseSurPlace(Image[] images, float duree)
        {
            var n = images.Length - 1;
            var reculs = new List<float>();
            foreach (var pied in new Func<Image, Vector3>[] { im => im.piedGauche, im => im.piedDroit })
            {
                var bas = images.Min(im => pied(im).y);
                var haut = images.Max(im => pied(im).y);
                for (var i = 1; i < n; i++)
                    if (pied(images[i]).y < bas + 0.18f * (haut - bas))
                        reculs.Add((pied(images[i - 1]).z - pied(images[i + 1]).z) * n / (2f * duree));
            }
            reculs.Sort();
            return new Vector3(0f, 0f, reculs[reculs.Count / 2]);
        }

        /// <summary>Joue un clip humanoïde sur le corps du pack, image par image.</summary>
        sealed class Lecteur : IDisposable
        {
            readonly GameObject m_Objet;
            readonly Animator m_Animateur;
            readonly Transform[] m_Os;
            readonly Quaternion[] m_Repos;
            readonly float m_OrteilsPoses;
            PlayableGraph m_Graphe;
            AnimationClipPlayable m_Lecture;
            AnimationClip m_Clip;

            public Lecteur(GameObject objet)
            {
                m_Objet = objet;
                objet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Animateur = objet.GetComponent<Animator>();
                m_Animateur.applyRootMotion = false;
                m_Animateur.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var tous = objet.GetComponentsInChildren<Transform>();
                m_Os = ModelePersonnages.NomsOs.Select(nom => tous.First(t => t.name == nom)).ToArray();
                m_Repos = m_Os.Select(t => Quaternion.Inverse(t.rotation)).ToArray();
                m_OrteilsPoses = Orteils();
            }

            float Orteils() => Mathf.Min(m_Os[(int)OsHumain.OrteilsGauche].position.y, m_Os[(int)OsHumain.OrteilsDroit].position.y);

            public void Ouvrir(AnimationClip original)
            {
                Dispose();
                // Copie réglée pour garder hauteur, orientation et déplacement tels que l'animateur les a posés.
                m_Clip = Object.Instantiate(original);
                var reglages = AnimationUtility.GetAnimationClipSettings(m_Clip);
                reglages.loopBlendOrientation = reglages.loopBlendPositionXZ = reglages.loopBlendPositionY = true;
                reglages.keepOriginalOrientation = reglages.keepOriginalPositionXZ = reglages.keepOriginalPositionY = true;
                reglages.heightFromFeet = false;
                AnimationUtility.SetAnimationClipSettings(m_Clip, reglages);

                m_Graphe = PlayableGraph.Create("Cuisson");
                m_Graphe.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                m_Lecture = AnimationClipPlayable.Create(m_Graphe, m_Clip);
                m_Lecture.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(m_Graphe, "Cuisson", m_Animateur).SetSourcePlayable(m_Lecture);
            }

            /// <param name="avancee">Déplacement à retirer.</param>
            public Image Lire(float temps, Vector3 avancee)
            {
                m_Objet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Lecture.SetTime(temps);
                m_Graphe.Evaluate(0f);
                var image = new Image
                {
                    bassin = m_Os[(int)OsHumain.Bassin].position - avancee,
                    piedGauche = m_Os[(int)OsHumain.PiedGauche].position - avancee,
                    piedDroit = m_Os[(int)OsHumain.PiedDroit].position - avancee,
                    orteils = Orteils() - m_OrteilsPoses
                };
                for (var i = 0; i < m_Os.Length; i++)
                    image.rotations[i] = m_Os[i].rotation * m_Repos[i];
                return image;
            }

            public void Dispose()
            {
                if (m_Graphe.IsValid())
                    m_Graphe.Destroy();
                if (m_Clip != null)
                    Object.DestroyImmediate(m_Clip);
            }
        }
    }
}
