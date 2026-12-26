using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Musique d'angoisse en trois couches jouées ensemble : une nappe grave, des cordes qui se tendent avec les rounds
    /// et les zombies proches, et un battement quand ça tourne mal. Elles ne démarrent ni ne s'arrêtent : elles montent.
    /// </summary>
    public sealed class Musique
    {
        const float k_Periode = 0.25f;
        const float k_Proche = 9f;

        readonly MondePartie m_Monde;
        readonly AudioSource m_Nappe;
        readonly AudioSource m_Tension;
        readonly AudioSource m_Traque;
        float m_Prochaine;
        float m_Menace;
        float m_Danger;

        /// <summary>De 0 à 1 : rounds passés et zombies autour du joueur.</summary>
        public float Menace => m_Menace;

        /// <summary>De 0 à 1 : le joueur est blessé, à terre ou encerclé.</summary>
        public float Danger => m_Danger;

        public Musique(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            var sons = monde.Contenu.sons;
            m_Nappe = Couche(racine, sons.musiqueNappe);
            m_Tension = Couche(racine, sons.musiqueTension);
            m_Traque = Couche(racine, sons.musiqueTraque);
        }

        static AudioSource Couche(Transform racine, AudioClip son)
        {
            var source = racine.gameObject.AddComponent<AudioSource>();
            source.clip = son;
            source.loop = true;
            source.volume = 0f;
            source.priority = 8;
            if (son != null)
                source.Play();
            return source;
        }

        public void Avancer(Vector3 oreille, double heure, float dt)
        {
            m_Prochaine -= dt;
            if (m_Prochaine <= 0f)
            {
                m_Prochaine = k_Periode;
                Mesurer(oreille, heure);
            }

            var volume = m_Monde.Options.volumeMusique;
            Monter(m_Nappe, volume * (0.55f + 0.25f * m_Menace), 0.12f * dt);
            Monter(m_Tension, volume * 0.55f * m_Menace * m_Menace, (m_Tension.volume < volume * m_Menace ? 0.10f : 0.05f) * dt);
            Monter(m_Traque, volume * 0.85f * m_Danger, (m_Danger > 0.1f ? 0.5f : 0.14f) * dt);
        }

        static void Monter(AudioSource source, float volume, float pas) => source.volume = Mathf.MoveTowards(source.volume, volume, pas);

        void Mesurer(Vector3 oreille, double heure)
        {
            var client = m_Monde.Client;
            var moi = client.Moi;
            var round = client.Round;
            if (round.Phase == PhaseRound.Termine)
            {
                m_Menace = m_Danger = 0f;
                return;
            }

            var proches = 0;
            var instant = client.HeureEnnemis(heure);
            for (var id = 0; id < EnnemisVus.Maximum; id++)
            {
                if (client.Ennemis.Lire(id, instant, out var etat) && (etat.Position - oreille).sqrMagnitude < k_Proche * k_Proche)
                    proches++;
            }
            var enCours = round.Phase == PhaseRound.EnCours;
            m_Menace = Mathf.Clamp01((enCours ? 0.18f : 0.05f) + 0.045f * (round.Numero - 1) + 0.11f * proches);
            var blessure = moi.EnVie ? 1f - Mathf.Clamp01(moi.Vie / (float)Mathf.Max(1, moi.VieMaximale)) : 1f;
            m_Danger = Mathf.Clamp01(Mathf.InverseLerp(0.35f, 0.8f, blessure) + Mathf.InverseLerp(4f, 9f, proches));
        }
    }
}
