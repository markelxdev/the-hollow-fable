using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HollowFable.AI;
using HollowFable.Player;
using HollowFable.UI;
using HollowFable.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.Core
{
    /// <summary>
    /// Recorrido fotográfico in-engine real de P00 (SilentChapel) para auditoría visual.
    /// Solo se activa cuando se pasa <c>-hfChapelShots &lt;carpeta&gt;</c> por línea de comandos;
    /// no altera el juego normal ni <c>-hfCapture</c>.
    /// </summary>
    public sealed class ChapelPhotoTour : MonoBehaviour
    {
        static string _outDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            string raw = ReadArg("-hfChapelShots");
            _outDir = string.IsNullOrEmpty(raw) ? null : Path.GetFullPath(raw);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootIfRequested()
        {
            if (string.IsNullOrEmpty(_outDir)) return;
            if (FindAnyObjectByType<ChapelPhotoTour>() != null) return;
            var go = new GameObject("[ChapelPhotoTour]");
            DontDestroyOnLoad(go);
            go.AddComponent<ChapelPhotoTour>();
        }

        static string ReadArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        void Start()
        {
            Directory.CreateDirectory(_outDir);
            StartCoroutine(RunTour());
        }

        IEnumerator RunTour()
        {
            yield return new WaitForSecondsRealtime(0.4f);

            // Iniciar partida limpia y cargar SilentChapel directamente
            if (GameSession.Instance != null) GameSession.Instance.NewGame();
            SceneManager.LoadScene("SilentChapel");
            while (SceneManager.GetActiveScene().name != "SilentChapel")
                yield return null;
            yield return new WaitForSecondsRealtime(0.8f);

            // Silenciar HUD y mantener actores visibles en su posición canónica sin perseguir al fotógrafo
            foreach (var hud in ServiceBootstrap.Root != null
                         ? ServiceBootstrap.Root.GetComponents<MonoBehaviour>()
                         : Array.Empty<MonoBehaviour>())
            {
                if (hud is PlayerHUD || hud is ControlsHUD) hud.enabled = false;
            }
            var title = FindAnyObjectByType<TitleScreen>();
            if (title != null) title.enabled = false;
            var sceneTitle = FindAnyObjectByType<SceneTitle>();
            if (sceneTitle != null) sceneTitle.enabled = false;

            foreach (var b in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                b.enabled = false;
            foreach (var be in FindObjectsByType<BossEncounter>(FindObjectsSortMode.None))
            {
                be.enabled = false;
                if (be.fableId == "P00")
                    be.transform.SetPositionAndRotation(new Vector3(60f, 0f, 169f), Quaternion.Euler(0f, 180f, 0f));
            }

            var player = PlayerController.Instance;
            var pCam = PlayerCamera.Instance;
            if (pCam != null) pCam.enabled = false;
            var cam = Camera.main;
            if (cam == null) { Application.Quit(); yield break; }

            // 12 vistas canónicas equivalentes a Lamina_completa.jpg + pasillos/escaleras/atajo + detalle jefe
            var shots = new (string file, Vector3 playerPos, float playerYaw, Vector3 camPos, Vector3 lookAt)[]
            {
                ("01_C00_C01_Cripta_y_Umbral",    new Vector3(58.6f, -4f, 14.5f),   8f, new Vector3(60.0f, -1.85f,  6.3f), new Vector3(60.0f, -2.6f, 22.0f)),
                ("02_C02_Claustro",               new Vector3(55.4f,  0f, 49.4f),  12f, new Vector3(56.6f,  2.15f, 46.2f), new Vector3(60.0f,  2.1f, 62.0f)),
                ("03_CS1_Santuario",              new Vector3(29.2f,  0f, 53.4f), 332f, new Vector3(31.8f,  2.05f, 51.0f), new Vector3(25.8f,  1.7f, 59.0f)),
                ("04_C03_Osario",                 new Vector3(53.4f,  0f, 82.8f),  16f, new Vector3(52.2f,  2.25f, 79.2f), new Vector3(58.5f,  2.1f, 94.5f)),
                ("05_C04_Sacristia",              new Vector3(24.6f,  3f, 91.2f), 174f, new Vector3(24.2f,  5.15f, 96.4f), new Vector3(25.2f,  4.0f, 85.2f)),
                ("06_C05_Nicho",                  new Vector3(89.2f,  0f, 90.2f),  86f, new Vector3(86.0f,  2.05f, 89.3f), new Vector3(98.0f,  1.6f, 91.4f)),
                ("07_C06_Corredor",               new Vector3(60.6f,  0f,112.0f), 348f, new Vector3(61.8f,  2.15f,109.6f), new Vector3(56.5f,  2.6f,120.5f)),
                ("08_CS2_Antesala",               new Vector3(60.3f,  0f,131.6f), 352f, new Vector3(61.0f,  2.05f,128.8f), new Vector3(58.8f,  1.9f,139.2f)),
                ("09_C07_Catedral",               new Vector3(60.0f,  0f,147.0f),   0f, new Vector3(60.0f,  2.55f,143.4f), new Vector3(60.0f,  3.5f,169.0f)),
                ("09b_C07_Sacristan_Detalle",     new Vector3(58.4f,  0f,161.5f),  10f, new Vector3(59.4f,  2.25f,157.5f), new Vector3(60.0f,  2.6f,169.0f)),
                ("10_C08_Altar",                  new Vector3(59.1f,  1f,184.6f),   6f, new Vector3(59.6f,  3.05f,181.6f), new Vector3(60.0f,  2.8f,192.0f)),
                ("11_CS3_Sacristia_final",        new Vector3(90.0f,  1f,186.1f),  86f, new Vector3(87.5f,  3.05f,185.5f), new Vector3(95.5f,  2.7f,187.4f)),
                ("12_C09_Primer_marco",           new Vector3(59.2f,  1f,203.2f),   6f, new Vector3(59.8f,  3.05f,199.8f), new Vector3(60.0f,  3.4f,209.8f)),
                ("13_C01_Raices_y_Escudo",        new Vector3(59.4f, -3f, 31.4f),  20f, new Vector3(58.2f, -0.95f, 29.5f), new Vector3(62.0f, -1.8f, 36.8f)),
                ("14_Escalera_E04_C03_a_C04",     new Vector3(40.8f,  0f, 91.0f), 270f, new Vector3(43.8f,  2.05f, 91.0f), new Vector3(33.5f,  3.6f, 91.0f)),
            };

            cam.orthographic = false;
            cam.fieldOfView = 60f;

            foreach (var s in shots)
            {
                if (player != null)
                    player.Motor.Teleport(s.playerPos, Quaternion.Euler(0f, s.playerYaw, 0f));
                cam.transform.position = s.camPos;
                cam.transform.rotation = Quaternion.LookRotation((s.lookAt - s.camPos).normalized, Vector3.up);
                yield return Capture(s.file, 0.25f);
            }

            // 15) Vista del atajo C-S1 <-> E05 <-> C04 con el rastrillo levantado tras activar C_GATE_SHORTCUT
            GameSession.Instance?.SetFlag("C_GATE_SHORTCUT");
            yield return new WaitForSecondsRealtime(1.65f); // esperar animación suave de 1,5 s del rastrillo
            if (player != null)
                player.Motor.Teleport(new Vector3(26.0f, 0f, 64.5f), Quaternion.identity);
            cam.transform.position = new Vector3(26.0f, 2.05f, 60.8f);
            cam.transform.rotation = Quaternion.LookRotation((new Vector3(26.0f, 3.2f, 79.0f) - cam.transform.position).normalized, Vector3.up);
            yield return Capture("15_Atajo_Abierto_CS1_E05", 0.25f);

            // 16) Vista cenital ortográfica completa (comparación 1:1 contra plano maestro A00)
            var hiddenCeilings = new List<Renderer>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                string n = r.gameObject.name;
                string pn = r.transform.parent != null ? r.transform.parent.name : "";
                if (n.StartsWith("VaultRing_") || n.StartsWith("VaultTympanum") || n.StartsWith("VaultRibs_") ||
                    n.StartsWith("GalleryRoof_") || n.StartsWith("Vault_") || pn.StartsWith("Vault_"))
                {
                    r.enabled = false;
                    hiddenCeilings.Add(r);
                }
            }

            bool prevFog = RenderSettings.fog;
            RenderSettings.fog = false;
            cam.orthographic = true;
            cam.orthographicSize = 110f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 300f;
            cam.transform.position = new Vector3(60f, 150f, 108f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            yield return Capture("16_Cenital_Planta_A00", 0.3f);

            RenderSettings.fog = prevFog;
            foreach (var r in hiddenCeilings) if (r != null) r.enabled = true;

            File.WriteAllText(Path.Combine(_outDir, "done.txt"), "capturas: 17\n");
            Application.Quit();
        }

        IEnumerator Capture(string name, float settleSeconds)
        {
            yield return new WaitForSecondsRealtime(settleSeconds);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, name + ".png"));
            yield return null;
            yield return new WaitForSecondsRealtime(0.12f);
        }
    }
}
