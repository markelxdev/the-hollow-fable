using System;
using System.Collections;
using System.IO;
using System.Text;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.UI;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Prueba visual automática. Sólo se activa con el argumento de línea de comandos
    /// <c>-hfCapture &lt;carpeta&gt;</c>: recorre título, arena, prompt, menú de santuario,
    /// iluminación nocturna de la arena y la capilla, guarda capturas y un log, y cierra el juego.
    /// Usa un guardado temporal en esa carpeta (no toca la partida real).
    /// </summary>
    public sealed class AutoCapture : MonoBehaviour
    {
        public static string Directory { get; private set; }

        readonly StringBuilder _log = new StringBuilder();
        int _errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Directory = ReadArg("-hfCapture");

        static string ReadArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        IDisposable _anyButton;
        float _nextStickLog;

        void Start()
        {
            if (string.IsNullOrEmpty(Directory)) { enabled = false; return; }
            System.IO.Directory.CreateDirectory(Directory);
            Application.logMessageReceived += OnLog;
            // Registra cualquier input real durante la prueba (para detectar mandos con drift).
            _anyButton = UnityEngine.InputSystem.Utilities.Observable.Call(UnityEngine.InputSystem.InputSystem.onAnyButtonPress,
                c => _log.AppendLine("  [input] t=" + Time.unscaledTime.ToString("0.0") + " " + c.path));
            StartCoroutine(Run());
        }

        void Update()
        {
            if (Time.unscaledTime < _nextStickLog) return;
            foreach (var pad in UnityEngine.InputSystem.Gamepad.all)
            {
                Vector2 l = pad.leftStick.ReadValue(), r = pad.rightStick.ReadValue();
                if (l.magnitude > 0.3f || r.magnitude > 0.3f)
                {
                    _log.AppendLine("  [stick] t=" + Time.unscaledTime.ToString("0.0") + " L=" + l + " R=" + r);
                    _nextStickLog = Time.unscaledTime + 1f;
                }
            }
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            _anyButton?.Dispose();
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors++;
                _log.AppendLine("[" + type + "] " + msg + "\n" + stack);
            }
        }

        IEnumerator Shot(string name, float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(Directory, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            _log.AppendLine("captura: " + name);
            yield return null;
            yield return null;
        }

        void DumpDevices(string when)
        {
            _log.AppendLine("--- dispositivos (" + when + "), esquema: " + InputDeviceTracker.Current);
            foreach (var d in UnityEngine.InputSystem.InputSystem.devices)
            {
                _log.AppendLine("  " + d.layout + " | " + d.displayName + " | " + d.description.interfaceName + " | " + d.description.product);
                foreach (var c in d.allControls)
                {
                    if (c.noisy || c.synthetic || c.children.Count > 0) continue;
                    if (c is UnityEngine.InputSystem.Controls.AxisControl a)
                    {
                        float v = a.ReadValue();
                        if (Mathf.Abs(v) > 0.2f) _log.AppendLine("      ACTIVO " + c.path + " = " + v.ToString("0.00"));
                    }
                }
            }
            _log.AppendLine("  Navigate=" + InputRouter.Navigate.ReadValue<Vector2>() + " Move=" + InputRouter.Move.ReadValue<Vector2>()
                            + " activo: " + (InputRouter.Navigate.activeControl != null ? InputRouter.Navigate.activeControl.path : "-"));
        }

        /// <summary>
        /// QA de la progresión (canon V3, Parte IV): cuatro filas con su efecto, coste común por nivel total,
        /// compra fallida sin gasto y conservación de niveles al guardar y cargar. Un fallo cuenta como error.
        /// </summary>
        void CheckProgression(PlayerController player)
        {
            var s = GameSession.Instance;
            var p = s.Progression;
            void Expect(bool ok, string what)
            {
                _log.AppendLine("  QA " + (ok ? "OK    " : "FALLO ") + what);
                if (!ok) Debug.LogError("[QA progresión] " + what);
            }
            _log.AppendLine("--- QA progresión");
            Expect(p.level == 1 && p.PointsBought == 0, "partida nueva a nivel 1 sin puntos");
            Expect(Mathf.Approximately(player.Vitals.maxHealth, 100f) && Mathf.Approximately(player.Stamina.max, 100f)
                   && Mathf.Approximately(player.Mana.max, 60f), "base 100 HP / 100 estamina / 60 maná");
            s.AddEchoes(1000 - s.Echoes);

            Expect(PlayerProgressionService.NextCost(p) == 100, "coste del primer punto = 100");
            Expect(PlayerProgressionService.TryUpgrade(PlayerAttribute.Life) && s.Echoes == 900 && p.lifeRank == 1
                   && Mathf.Approximately(player.Vitals.maxHealth, 110f), "Vida: −100 ecos, HP 100 → 110");
            Expect(PlayerProgressionService.NextCost(p) == 150 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Strength)
                   && s.Echoes == 750 && Mathf.Approximately(player.Hitbox.damageMultiplier, 1.03f), "Fuerza: −150 ecos, daño ×1,03");
            Expect(PlayerProgressionService.NextCost(p) == 200 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Endurance)
                   && s.Echoes == 550 && Mathf.Approximately(player.Stamina.max, 105f), "Resistencia: −200 ecos, estamina 100 → 105");
            Expect(PlayerProgressionService.NextCost(p) == 250 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Magic)
                   && s.Echoes == 300 && Mathf.Approximately(player.Mana.max, 65f)
                   && Mathf.Approximately(PlayerProgressionService.SpellPower(p), 1.03f), "Magia: −250 ecos, maná 60 → 65, potencia ×1,03");
            Expect(p.level == 5, "nivel total = 1 + 4 puntos");

            s.AddEchoes(-s.Echoes + 299);
            Expect(!PlayerProgressionService.TryUpgrade(PlayerAttribute.Life) && s.Echoes == 299 && p.lifeRank == 1 && p.level == 5,
                   "compra fallida (299 < 300) no gasta ni sube");

            s.Save();
            bool loaded = SaveService.TryLoad(out var d);
            Expect(loaded && d.version == SaveData.CurrentVersion && d.progression.lifeRank == 1 && d.progression.strengthRank == 1
                   && d.progression.enduranceRank == 1 && d.progression.magicRank == 1 && d.progression.level == 5
                   && d.progression.echoes == 299, "guardar y cargar conserva rangos, nivel y ecos");
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            DumpDevices("título");
            yield return Shot("01_titulo", 1.5f);

            GameSession.Instance.NewGame();
            SceneTransition.Load("PrototypeArena", "default");
            yield return Shot("02_arena_teclado", 3.5f);
            DumpDevices("arena");

            InputDeviceTracker.DebugForce(ControlScheme.Gamepad);
            yield return Shot("03_arena_mando_ps4", 0.8f);

            // Delante del santuario: prompt "△ Arrodillarse".
            var shrine = FindAnyObjectByType<Shrine>();
            var player = PlayerController.Instance;
            if (shrine != null && player != null)
            {
                // A 1,9 m del santuario, mirándolo.
                var sp = SpawnPoint.Find(shrine.shrineId);
                Vector3 dir = sp != null ? sp.transform.position - shrine.transform.position : shrine.transform.forward;
                dir.y = 0f;
                dir = dir.normalized;
                player.Motor.Teleport(shrine.transform.position + dir * 1.9f, Quaternion.LookRotation(-dir));
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("04_prompt_santuario", 1.2f);
                shrine.Interact(player);
                yield return Shot("05_menu_santuario", 0.8f);
                CheckProgression(player);
                GameSession.Instance.AddEchoes(500);
                ShrineMenu.ShowUpgrade();
                yield return Shot("05a_mejorar_atributos", 0.8f);
                ShrineMenu.Close();
            }
            else _log.AppendLine("AVISO: no hay santuario o jugador en la arena");

            // Caseta del boticario: prompt, tienda y el caballero visto de frente.
            var merchant = FindAnyObjectByType<Merchant>();
            if (merchant != null && player != null)
            {
                Vector3 f = merchant.transform.forward;
                player.Motor.Teleport(merchant.InteractionPoint + f * 1.6f, Quaternion.LookRotation(-f));
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("05b_caseta_mercader", 1.5f);
                GameSession.Instance.AddEchoes(300);
                merchant.Interact(player);
                yield return Shot("05c_tienda", 0.8f);
                ShopMenu.Close();
                player.Motor.Teleport(player.transform.position, Quaternion.LookRotation(f));
                yield return Shot("05d_caballero_frente", 0.6f);

                // Primeros planos con la cámara libre.
                var pcam = PlayerCamera.Instance;
                var cam = pcam != null ? pcam.transform : null;
                if (cam != null)
                {
                    pcam.enabled = false;
                    Vector3 mh = merchant.transform.position + Vector3.up * 1.45f - f * 0.45f;
                    cam.position = merchant.transform.position + f * 2.2f + Vector3.up * 1.6f + merchant.transform.right * 0.4f;
                    cam.rotation = Quaternion.LookRotation(mh - cam.position);
                    yield return Shot("05e_duende_cerca", 0.8f);
                    Vector3 pc = player.transform.position + Vector3.up * 1.05f;
                    cam.position = pc + f * 2.6f + Vector3.up * 0.25f - merchant.transform.right * 0.8f;
                    cam.rotation = Quaternion.LookRotation(pc - cam.position);
                    yield return Shot("05f_caballero_cerca", 0.5f);
                    pcam.enabled = true;
                    pcam.SnapBehindTarget();
                }
            }
            else _log.AppendLine("AVISO: no hay caseta del mercader en la arena");

            // Iluminación nocturna: plaza con pilares y braseros, y la grieta junto a la charca.
            if (player != null)
            {
                player.Motor.Teleport(new Vector3(0f, 0f, -9f), Quaternion.identity);
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("06_plaza_noche", 1.5f);
                Vector3 from = new Vector3(19f, 0f, 9f), to = new Vector3(24f, 0f, 22f);
                player.Motor.Teleport(from, Quaternion.LookRotation(to - from));
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("07_grieta_charca", 1.5f);
                player.Motor.Teleport(new Vector3(-12f, 0f, -14f), Quaternion.LookRotation(new Vector3(0.6f, 0f, 1f)));
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("08_plaza_braseros", 1.5f);
            }

            SceneTransition.Load("SilentChapel", "default");
            yield return Shot("09_capilla_silenciosa", 4.5f);

            InputDeviceTracker.DebugForce(ControlScheme.KeyboardMouse);
            yield return Shot("10_capilla_teclado", 0.8f);

            _log.Insert(0, "errores: " + _errors + "\n");
            File.WriteAllText(Path.Combine(Directory, "log.txt"), _log.ToString());
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
