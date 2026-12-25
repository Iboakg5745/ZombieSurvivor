using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Joue des sons courts sans rien allouer : un nombre fixe de sources, réutilisées. Quand toutes sont prises,
    /// la plus ancienne s'arrête.
    /// </summary>
    public sealed class LecteurSons : MonoBehaviour
    {
        [SerializeField, Range(8, 64)] int m_Voix = 32;

        AudioSource[] m_Sources;
        AudioSource m_Interface;
        int m_Prochaine;

        void Awake()
        {
            m_Sources = new AudioSource[m_Voix];
            for (var i = 0; i < m_Voix; i++)
            {
                m_Sources[i] = Creer($"Voix {i}");
                m_Sources[i].spatialBlend = 1f;
                m_Sources[i].dopplerLevel = 0f;
                m_Sources[i].rolloffMode = AudioRolloffMode.Linear;
                m_Sources[i].minDistance = 1.5f;
            }
            m_Interface = Creer("Interface");
        }

        /// <summary>Joue une variante au hasard à un endroit de la map.</summary>
        /// <param name="portee">Distance où le son devient inaudible, en mètres.</param>
        public void Jouer(AudioClip[] variantes, Vector3 position, float volume = 1f, float portee = 25f, float varierHauteur = 0.06f)
        {
            if (variantes != null && variantes.Length > 0)
                Jouer(variantes[Random.Range(0, variantes.Length)], position, volume, portee, varierHauteur);
        }

        public void Jouer(AudioClip son, Vector3 position, float volume = 1f, float portee = 25f, float varierHauteur = 0f)
        {
            if (son == null)
                return;

            var source = Prendre();
            source.transform.position = position;
            source.clip = son;
            source.volume = volume;
            source.maxDistance = portee;
            source.pitch = 1f + Random.Range(-varierHauteur, varierHauteur);
            source.Play();
        }

        /// <summary>Joue un son sans position : menus, achats, début de round.</summary>
        public void JouerInterface(AudioClip son, float volume = 1f)
        {
            if (son != null)
                m_Interface.PlayOneShot(son, volume);
        }

        AudioSource Prendre()
        {
            for (var i = 0; i < m_Voix; i++)
            {
                var source = m_Sources[(m_Prochaine + i) % m_Voix];
                if (source.isPlaying)
                    continue;
                m_Prochaine = (m_Prochaine + i + 1) % m_Voix;
                return source;
            }
            var ancienne = m_Sources[m_Prochaine];
            m_Prochaine = (m_Prochaine + 1) % m_Voix;
            return ancienne;
        }

        AudioSource Creer(string nom)
        {
            var objet = new GameObject(nom);
            objet.transform.SetParent(transform, false);
            var source = objet.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }
    }
}
