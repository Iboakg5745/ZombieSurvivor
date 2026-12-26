using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Jeu;
using ZombieSurvivor.VR;
using Debug = UnityEngine.Debug;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Contrôle automatique d'un build, actif seulement avec l'argument -testDemarrage : vérifie le menu,
    /// essaie la VR et capture l'écran si demandé, puis quitte par le même chemin que le bouton Quitter.
    /// Code de sortie 0 si aucune erreur n'a été journalisée depuis l'ouverture du menu, 1 sinon.
    /// </summary>
    [RequireComponent(typeof(MenuPrincipal))]
    [DefaultExecutionOrder(-1000)] // avant le menu : une erreur à son ouverture doit compter
    public sealed class TestDemarrage : MonoBehaviour
    {
        const float k_DelaiMaximal = 60f;

        ArgumentsLancement m_Arguments;
        int m_Erreurs;

        void Awake()
        {
            m_Arguments = ArgumentsLancement.DuProcessus();
            if (!m_Arguments.Contient(ArgumentsLancement.TestDemarrage))
            {
                enabled = false;
                return;
            }

            Application.logMessageReceivedThreaded += Compter;
            Invoke(nameof(Expirer), k_DelaiMaximal);
        }

        IEnumerator Start()
        {
            var jeu = FindAnyObjectByType<MaitreDuJeu>();
            yield return new WaitForSecondsRealtime(2f);
            VerifierMenu();
            VerifierOpenXrAbsent();

            if (m_Arguments.Contient(ArgumentsLancement.TestVr))
            {
                jeu.BasculerVr();
                while (jeu.Session.Etat == EtatVr.Demarrage)
                    yield return null;
                Debug.Log($"[TestDemarrage] VR : {jeu.Session.Etat}");
                if (m_Arguments.TryValeur(ArgumentsLancement.TestVr, out var attendu)
                    && !attendu.Equals(jeu.Session.Etat.ToString(), StringComparison.OrdinalIgnoreCase))
                    Debug.LogError($"[TestDemarrage] État VR attendu : {attendu}");
                yield return new WaitForSecondsRealtime(1f);
            }

            if (m_Arguments.TryValeur(ArgumentsLancement.Capture, out var chemin))
            {
                if (File.Exists(chemin))
                    File.Delete(chemin); // une ancienne capture ferait croire que celle-ci a réussi
                ScreenCapture.CaptureScreenshot(chemin);
                yield return new WaitForSecondsRealtime(1f);
                if (!File.Exists(chemin))
                    Debug.LogError($"[TestDemarrage] Capture absente : {chemin}");
            }

            jeu.Session.Arreter();
            yield return null;
            Application.logMessageReceivedThreaded -= Compter;
            Debug.Log($"[TestDemarrage] Terminé, erreurs : {m_Erreurs}");
            jeu.QuitterLeJeu(m_Erreurs == 0 ? 0 : 1);
        }

        void OnDestroy() => Application.logMessageReceivedThreaded -= Compter;

        /// <summary>Un contrôle interrompu par une exception doit quand même se terminer.</summary>
        void Expirer()
        {
            Debug.LogError($"[TestDemarrage] Pas terminé après {k_DelaiMaximal} s.");
            FindAnyObjectByType<MaitreDuJeu>().QuitterLeJeu(1);
        }

        void VerifierMenu()
        {
            var racine = GetComponent<UIDocument>().rootVisualElement;
            foreach (var nom in new[] { "boutonVr", "boutonQuitter", "etat", "version", "identite" })
            {
                var element = racine.Q<TextElement>(nom);
                if (element == null || string.IsNullOrEmpty(element.text))
                    Debug.LogError($"[TestDemarrage] Absent ou vide dans le menu : {nom}");
                else if (!racine.worldBound.Contains(element.worldBound.min) || !racine.worldBound.Contains(element.worldBound.max))
                    Debug.LogError($"[TestDemarrage] Hors de l'écran : {nom} {element.worldBound}");
            }
        }

        /// <summary>Avant tout choix de la VR, le jeu ne doit pas avoir contacté le système VR.</summary>
        static void VerifierOpenXrAbsent()
        {
            var modules = Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Select(m => m.ModuleName).ToArray();
            Debug.Log($"[TestDemarrage] {modules.Length} bibliothèques chargées");
            if (modules.Any(m => m.StartsWith("openxr_loader", StringComparison.OrdinalIgnoreCase)))
                Debug.LogError("[TestDemarrage] OpenXR est chargé alors que la VR n'a pas été choisie.");
        }

        void Compter(string message, string pile, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                Interlocked.Increment(ref m_Erreurs);
        }
    }
}
