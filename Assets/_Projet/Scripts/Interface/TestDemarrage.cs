using System.Collections;
using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.VR;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Contrôle automatique d'un build, actif seulement avec l'argument -testDemarrage :
    /// attend, capture l'écran si demandé, puis quitte par le même chemin que le bouton Quitter.
    /// Code de sortie 0 si aucune erreur n'a été journalisée, 1 sinon.
    /// </summary>
    [RequireComponent(typeof(MenuPrincipal))]
    public sealed class TestDemarrage : MonoBehaviour
    {
        int m_Erreurs;

        IEnumerator Start()
        {
            var arguments = ArgumentsLancement.DuProcessus();
            if (!arguments.Contient(ArgumentsLancement.TestDemarrage))
                yield break;

            Application.logMessageReceived += Compter;
            var menu = GetComponent<MenuPrincipal>();
            yield return new WaitForSecondsRealtime(2f);

            if (arguments.Contient(ArgumentsLancement.TestVr))
            {
                menu.BasculerVr();
                while (menu.Session.Etat == EtatVr.Demarrage)
                    yield return null;
                Debug.Log($"[TestDemarrage] VR : {menu.Session.Etat}");
                yield return new WaitForSecondsRealtime(1f);
            }

            if (arguments.TryValeur(ArgumentsLancement.Capture, out var chemin))
            {
                ScreenCapture.CaptureScreenshot(chemin);
                yield return new WaitForSecondsRealtime(1f);
            }

            Application.logMessageReceived -= Compter;
            Debug.Log($"[TestDemarrage] Terminé, erreurs : {m_Erreurs}");
            menu.Quitter(m_Erreurs == 0 ? 0 : 1);
        }

        void OnDestroy() => Application.logMessageReceived -= Compter;

        void Compter(string message, string pile, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                m_Erreurs++;
        }
    }
}
