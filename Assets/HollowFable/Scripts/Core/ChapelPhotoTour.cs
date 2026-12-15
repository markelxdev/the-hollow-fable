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
                    be.transform.SetPositionAndRotation(new Vector3(140f, 0f, 292f), Quaternion.Euler(0f, 180f, 0f));
            }

            var player = PlayerController.Instance;
            var pCam = PlayerCamera.Instance;
            if (pCam != null) pCam.enabled = false;
            var cam = Camera.main;
            if (cam == null) { Application.Quit(); yield break; }

            // Vistas canónicas V2 (HF_P00_ARCH_2: 5 plantas y 22 zonas)
            var shots = new (string file, Vector3 playerPos, float playerYaw, Vector3 camPos, Vector3 lookAt)[]
            {
                ("01_C00_Cripta_Despertar",       new Vector3(106.6f, -10f, 15.0f),   8f, new Vector3(108.0f, -7.8f,   6.5f), new Vector3(108.0f, -8.8f, 24.0f)),
                ("02_C02_Claustro_DobleArcada",   new Vector3(114.0f,   0f,118.0f),  12f, new Vector3(112.0f,  2.4f, 112.0f), new Vector3(124.0f,  4.5f,154.0f)),
                ("03_CS1_Santuario_Claustro",     new Vector3( 49.5f,   0f,140.0f), 270f, new Vector3( 53.0f,  2.1f, 138.0f), new Vector3( 44.0f,  1.6f,140.5f)),
                ("04_C03_Osario_PozoYPuente",     new Vector3(228.0f,   0f,131.0f),   0f, new Vector3(228.0f,  2.4f, 125.0f), new Vector3(228.0f, -2.0f,160.0f)),
                ("05_C04_Sacristia_Y_Organo",     new Vector3( 25.0f,  16f,151.0f), 270f, new Vector3( 29.0f, 18.2f, 148.5f), new Vector3( 17.5f, 18.0f,151.0f)),
                ("06_C05_OsarioProfundo",         new Vector3(238.0f, -20f, 70.0f), 150f, new Vector3(234.0f,-17.5f,  75.0f), new Vector3(250.0f,-18.5f, 58.0f)),
                ("07_D1_Fosa_240Velas",           new Vector3(126.0f, -16f,118.0f),   0f, new Vector3(126.0f,-13.4f, 110.0f), new Vector3(126.0f,-15.5f,150.0f)),
                ("08_C06_GranCorredorVioleta",    new Vector3(196.0f,   0f,204.0f), 270f, new Vector3(202.0f,  2.2f, 203.2f), new Vector3(165.0f,  2.5f,204.5f)),
                ("09_C07_Catedral_32m",           new Vector3(140.0f,   0f,252.0f),   0f, new Vector3(140.0f,  2.6f, 246.5f), new Vector3(140.0f,  4.2f,292.0f)),
                ("10_T3_GaleriasColgantes",       new Vector3(103.5f,  16f,278.0f),  65f, new Vector3(102.5f, 18.2f, 275.0f), new Vector3(140.0f,  3.5f,292.0f)),
                ("11_H1_Campanario_Carillon",     new Vector3(239.0f,  34f,223.0f),   0f, new Vector3(237.0f, 36.2f, 219.5f), new Vector3(241.0f, 39.5f,246.0f)),
                ("12_H2_MiradorArbotantes",       new Vector3(150.0f,  44f,292.0f), 270f, new Vector3(156.0f, 46.2f, 291.5f), new Vector3( 95.0f, 45.0f,292.0f)),
                ("13_C08_C09_AltarYMarco",        new Vector3(140.0f,   4f,342.0f),   0f, new Vector3(140.0f,  6.2f, 336.0f), new Vector3(140.0f,  6.5f,398.0f)),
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

            // Vista del atajo C-S1 <-> L05 <-> C04 con el rastrillo levantado tras activar C_GATE_SHORTCUT
            GameSession.Instance?.SetFlag("C_GATE_SHORTCUT");
            yield return new WaitForSecondsRealtime(1.65f);
            if (player != null)
                player.Motor.Teleport(new Vector3(52.0f, 0f, 150.0f), Quaternion.Euler(0f, 270f, 0f));
            cam.transform.position = new Vector3(54.5f, 2.05f, 150.0f);
            cam.transform.rotation = Quaternion.LookRotation((new Vector3(46.0f, 2.2f, 150.0f) - cam.transform.position).normalized, Vector3.up);
            yield return Capture("15_Atajo_Abierto_CS1_L05", 0.25f);

            // Vista cenital ortográfica completa (280 x 400 m)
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
            cam.orthographicSize = 215f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 400f;
            cam.transform.position = new Vector3(140f, 220f, 200f);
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
