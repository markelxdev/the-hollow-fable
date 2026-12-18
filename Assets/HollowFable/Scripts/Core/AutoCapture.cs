using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HollowFable.Combat;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.UI;
using HollowFable.World;
using UnityEngine;
using UnityEngine.SceneManagement;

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
            Expect(PlayerProgressionService.NextCost(p) == 160 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Strength)
                   && s.Echoes == 740 && Mathf.Approximately(player.Hitbox.damageMultiplier, 1.005f * GearService.WeaponFactor(s.Data.gear)), "Fuerza: −160 ecos, daño ×1,005");
            Expect(PlayerProgressionService.NextCost(p) == 240 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Endurance)
                   && s.Echoes == 500 && Mathf.Approximately(player.Stamina.max, 105f), "Resistencia: −240 ecos, estamina 100 → 105");
            Expect(PlayerProgressionService.NextCost(p) == 340 && PlayerProgressionService.TryUpgrade(PlayerAttribute.Magic)
                   && s.Echoes == 160 && Mathf.Approximately(player.Mana.max, 65f)
                   && Mathf.Approximately(PlayerProgressionService.SpellPower(p), 1.03f), "Magia: −340 ecos, maná 60 → 65, potencia ×1,03");
            Expect(p.level == 5, "nivel total = 1 + 4 puntos");

            s.AddEchoes(-s.Echoes + 459);
            Expect(!PlayerProgressionService.TryUpgrade(PlayerAttribute.Life) && s.Echoes == 459 && p.lifeRank == 1 && p.level == 5,
                   "compra fallida (459 < 460) no gasta ni sube");

            s.Save();
            bool loaded = SaveService.TryLoad(out var d);
            Expect(loaded && d.version == SaveData.CurrentVersion && d.progression.lifeRank == 1 && d.progression.strengthRank == 1
                   && d.progression.enduranceRank == 1 && d.progression.magicRank == 1 && d.progression.level == 5
                   && d.progression.echoes == 459, "guardar y cargar conserva rangos, nivel y ecos");
        }

        /// <summary>Pase 5: menú principal (escaparate), paneles, idioma inglés y deriva de cámara.</summary>
        IEnumerator MenuStudy()
        {
            var menu = FindAnyObjectByType<TitleScreen>();
            Expect(menu != null && Active == "MainMenu", "la partida arranca en la escena MainMenu");
            if (menu == null) yield break;
            Expect(!TitleScreen.ContinueEnabled, "Continuar deshabilitado sin partida guardada");
            Expect(UITheme.Serif != null, "tipografía serif del sistema disponible para el título");
            var music = menu.GetComponent<AudioSource>();
            Expect(music != null && music.isPlaying && music.clip != null && music.clip.length >= 30f, "música del menú en bucle (32 s)");
            var cam = Camera.main != null ? Camera.main.transform : null;
            Vector3 p0 = cam != null ? cam.position : Vector3.zero;
            yield return new WaitForSecondsRealtime(1.5f);
            Expect(cam != null && (cam.position - p0).sqrMagnitude > 1e-5f, "la cámara del menú deriva lentamente");
            menu.ShowPanel(2);
            yield return Shot("01b_menu_cargar", 0.5f);
            menu.ShowPanel(3);
            yield return Shot("01c_menu_creditos", 0.5f);
            menu.ShowPanel(1);
            yield return Shot("01d_menu_opciones", 0.5f);
            menu.ShowPanel(0);
            menu.PlayIntro(false);
            yield return Shot("01g_prologo_procesion", 5f);
            Expect(TitleScreen.IntroPlaying, "el prólogo se reproduce desde el menú");
            menu.EndIntro();
            yield return null;
            Expect(!TitleScreen.IntroPlaying && Active == "MainMenu", "saltar el prólogo desde el menú vuelve al menú");
            string lang = GameSettings.Language;
            GameSettings.Language = "en";
            yield return Shot("01e_menu_en", 0.5f);
            Expect(Loc.T("Un mundo que olvidó cómo terminar") == "A world that forgot how to end" && Loc.T("Cargar partida") == "Load Game",
                   "menú principal traducido al inglés");
            GameSettings.Language = lang;
            if (cam != null)
            {
                // Primer plano del Desnombrado y la campana en el umbral.
                var menuCam = Camera.main;
                menu.enabled = false;
                var knight = GameObject.Find("Desnombrado");
                if (knight != null)
                {
                    Vector3 k = knight.transform.position;
                    cam.position = k + new Vector3(-2.6f, 1.6f, -3.4f);
                    cam.rotation = Quaternion.LookRotation(k + Vector3.up * 2.6f + Vector3.forward * 2f - cam.position);
                    yield return Shot("01f_menu_umbral", 0.8f);
                }
                menu.enabled = true;
            }
        }

        /// <summary>Pase 4: tema 9-slice, pausa, opciones, interfaz en inglés y pantalla de muerte.</summary>
        IEnumerator UiStudy(PlayerController player)
        {
            player.Motor.Teleport(Studio + new Vector3(0f, 0f, -9f), Quaternion.identity);
            PlayerCamera.Instance?.SnapBehindTarget();
            yield return new WaitForSecondsRealtime(0.5f);

            PauseMenu.Open();
            Expect(PauseMenu.IsOpen && Time.timeScale == 0f && !InputRouter.GameplayEnabled, "pausa: detiene el tiempo y bloquea el control");
            yield return Shot("35_ui_pausa", 0.6f);
            PauseMenu.Close();
            Expect(!PauseMenu.IsOpen && Time.timeScale == 1f && InputRouter.GameplayEnabled, "pausa: al cerrar restaura tiempo y control");

            // Pausa → pestaña → volver → cerrar: antes dejaba al caballero sin control.
            PauseMenu.Open();
            PauseMenu.OpenTab(CharacterMenu.TabEquip);
            CharacterMenu.Close(back: true);
            Expect(PauseMenu.IsOpen, "menú de personaje: Volver regresa a la pausa");
            PauseMenu.Close();
            Expect(Time.timeScale == 1f && InputRouter.GameplayEnabled, "pausa tras pestaña: al cerrar restaura tiempo y control");

            string lang = GameSettings.Language;
            GameSettings.Language = "en";
            PauseMenu.Open(true);
            yield return Shot("36_ui_opciones_en", 0.6f);
            PauseMenu.Close();

            string[] keys =
            {
                "Continuar", "Nueva partida", "Opciones", "Salir", "Reanudar", "Volver al título", "Idioma", "Temblor de cámara",
                "Volumen general", "ECOS", "TU FÁBULA AÚN NO HA TERMINADO", "Descansar", "Mejorar atributos", "Arrodillarse",
                "Comerciar", "Nivel {0} · Ecos {1} · Frascos {2}/{3}", "Capilla del Silencio", "Santuario del Patio",
            };
            int missing = 0;
            foreach (var k in keys) if (!Loc.Has(k)) { missing++; _log.AppendLine("  falta traducción: " + k); }
            Expect(missing == 0 && Loc.T("Reanudar") == "Resume" && Loc.F("Entrar: {0}", "X") == "Enter: X",
                   "idioma inglés: tabla cargada y textos clave traducidos");

            var shrine = FindAnyObjectByType<Shrine>();
            if (shrine != null)
            {
                shrine.Interact(player);
                yield return Shot("37_ui_santuario_en", 0.8f);
                ShrineMenu.Close();
            }
            HUDMessages.ShowDeath();
            yield return Shot("38_ui_muerte_en", 2f);
            HUDMessages.ClearDeath();
            GameSettings.Language = lang;
            Expect(Loc.T("Reanudar") == (lang == "en" ? "Resume" : "Reanudar"), "idioma restaurado tras la prueba");

            int vol = GameSettings.GetVolume("SFX");
            GameSettings.SetVolume("SFX", vol - 3);
            bool changed = GameSettings.GetVolume("SFX") == Mathf.Clamp(vol - 3, 0, 10);
            GameSettings.SetVolume("SFX", vol);
            Expect(changed && GameSettings.GetVolume("SFX") == vol, "volumen de efectos se guarda y se restaura");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        void Expect(bool ok, string what)
        {
            _log.AppendLine("  QA " + (ok ? "OK    " : "FALLO ") + what);
            if (!ok) Debug.LogError("[QA] " + what);
        }

        static string Active => SceneManager.GetActiveScene().name;

        IEnumerator Travel(Action go, float seconds = 4.5f)
        {
            float t0 = Time.unscaledTime;
            go();
            yield return new WaitForSecondsRealtime(0.2f);
            while (SceneTransition.IsBusy) yield return null; // la pantalla de carga dura lo que haga falta para leerla
            float left = seconds - (Time.unscaledTime - t0);
            if (left > 0f) yield return new WaitForSecondsRealtime(left);
        }

        /// <summary>V3.3 fase B: casos de la sección F con datos de prueba (validación pura, sin escena).</summary>
        void GearStudy()
        {
            Expect(GearCatalog.Errors().Count == 0, "catálogo de armas sin errores de datos (F2 ≤ F1, pesos en su rango)");
            var g = new GearSave();
            string starter = g.AddWeapon(GearCatalog.StarterSword), fine = g.AddWeapon("ESTOQUE_GASTADO"), gold = g.AddWeapon("ESTOQUE_DORADO"),
                   upgraded = g.AddWeapon("ESTOQUE_GASTADO", 3), col = g.AddWeapon("MANDOBLE_RUDIMENTARIO"),
                   colA = g.AddWeapon("MANDOBLE_CAMPANA"), colB = g.AddWeapon("MANDOBLE_CAMPANA"),
                   d1 = g.AddWeapon("DAGA_CEREMONIAL"), d2 = g.AddWeapon("DAGA_CEREMONIAL");
            g.AddItem(GearCatalog.Shield);
            g.AddItem(GearCatalog.MinorFlame);
            GearEvaluation Ev(string r, string l, bool two, int f, bool busy = false, int armor = GearCatalog.ArmorWeight) =>
                GearValidator.Evaluate(new GearProposal { right = r, left = l, twoHand = two }, f, g, busy, armor);
            bool Ok(string r, string l, bool two, int f) => Ev(r, l, two, f).IsValid;

            Expect(!Ok(fine, "-", false, 9) && Ok(fine, "-", false, 10) && !Ok(fine, "-", true, 5) && Ok(fine, "-", true, 6), "espada fina: F1 10 y F2 6 en el umbral");
            Expect(!Ok(col, "-", true, 29) && Ok(col, "-", true, 30), "colosal a dos manos: F29 no, F30 sí");
            Expect(!Ok(col, "-", false, 39) && Ok(col, "-", false, 40) && Ok(col, GearCatalog.MinorFlame, false, 40), "colosal a una mano: F39 no, F40 sí, también con hechizo");
            var e24 = Ev(fine, gold, false, 24);
            var e25 = Ev(fine, gold, false, 25);
            Expect(e24.Reasons.Contains(GearReason.StrengthDual) && e24.RequiredStrength == 25 && e25.IsValid, "dos espadas finas: F24 no (requiere 25), F25 sí");
            Expect(e25.Weight == 22 && e25.Capacity2 == 132 && e25.Tier == MobilityTier.Light, "dos finas a F25: carga 22 / 66, ligera");
            Expect(!Ok(col, fine, false, 62) && Ok(col, fine, false, 63), "colosal + espada fina: F62 no, F63 sí");
            var e99 = Ev(colA, colB, false, 99);
            var e100 = Ev(colA, colB, false, 100);
            Expect(!e99.IsValid && e100.IsValid && e100.Weight == 90 && e100.Capacity2 == 357 && e100.Tier == MobilityTier.Medium,
                   "dos colosales: F99 no, F100 sí con carga 90 / 178,5 (media)");
            Expect(!Ok(d1, d2, false, 2) && Ok(d1, d2, false, 3), "doble daga: requiere Fuerza 3");
            Expect(GearValidator.DualRequirement(10, 10) == 25 && GearValidator.DualRequirement(40, 10) == 63
                   && GearValidator.DualRequirement(40, 40) == 100 && GearValidator.DualRequirement(1, 1) == 3, "requisito de pareja máx(F1d, F1i, techo(1,25·suma))");
            var worn = GearCatalog.Def("ESTOQUE_GASTADO");
            var ritual = GearCatalog.Def("ESTOQUE_DORADO");
            Expect(GearCatalog.F1(worn) == GearCatalog.F1(ritual) && GearCatalog.F2(worn) == GearCatalog.F2(ritual) && worn.weight == ritual.weight
                   && worn.rarity != ritual.rarity, "estoque gastado y dorado: mismos requisitos y peso, distinta rareza");
            var plain = Ev(fine, "-", false, 10);
            var plus3 = Ev(upgraded, "-", false, 10);
            Expect(plain.Weight == plus3.Weight && plain.RequiredStrength == plus3.RequiredStrength && plus3.IsValid, "+3 no cambia peso ni requisitos");
            var twoHand = Ev(col, fine, true, 30);
            Expect(twoHand.IsValid && twoHand.Weight == 48 && twoHand.Tier == MobilityTier.Medium, "a dos manos el arma pesa una vez y la izquierda guardada no cuenta (48 / 73,5)");
            Expect(Ev(fine, fine, false, 99).Reasons.Contains(GearReason.DuplicateInstance), "la misma arma no puede ocupar las dos manos");
            Expect(Ev(GearCatalog.Shield, "-", false, 5).Reasons.Contains(GearReason.InvalidHand), "el escudo no va en la mano derecha");
            var withShield = Ev(starter, GearCatalog.Shield, false, 1);
            Expect(withShield.IsValid && withShield.RequiredStrength == 1, "espada corta + escudo a F1: el escudo no es doble arma");
            Expect(Ev(starter, "-", false, 1, busy: true).Reasons.Contains(GearReason.Busy), "no se cambia de equipo en mitad de una acción");
            // Límites de carga con F5 (C = 36): 18 = 50 %, 27 = 75 %, 36 = 100 %. La espada corta pesa 5.
            MobilityTier T(int p) => Ev(starter, "-", false, 5, armor: p - 5).Tier;
            Expect(T(18) == MobilityTier.Light && T(19) == MobilityTier.Medium && T(27) == MobilityTier.Medium && T(28) == MobilityTier.Heavy
                   && T(36) == MobilityTier.Heavy && Ev(starter, "-", false, 5, armor: 31).IsValid
                   && Ev(starter, "-", false, 5, armor: 32).Reasons.Contains(GearReason.OverCapacity), "carga en 50 / 75 / 100 % y sobrecarga");
            bool monotonic = true;
            foreach (var (r, l, two) in new[] { (fine, "-", false), (col, "-", true), (colA, colB, false), (fine, gold, false), (starter, GearCatalog.Shield, false) })
            {
                int last = int.MaxValue;
                for (int f = 1; f <= 160; f++)
                {
                    int t = (int)Ev(r, l, two, f).Tier;
                    if (t > last) monotonic = false;
                    last = t;
                }
            }
            Expect(monotonic, "subir Fuerza con el mismo equipo nunca empeora la movilidad");

            // Cambios atómicos con la cruceta.
            var h = new GearSave();
            string hs = h.AddWeapon(GearCatalog.StarterSword), hc = h.AddWeapon("MANDOBLE_RUDIMENTARIO"), hf = h.AddWeapon("ESTOQUE_GASTADO");
            h.right[0] = hs; h.right[1] = hc;
            h.left[0] = GearSave.Empty; h.left[1] = hf;
            Expect(!GearService.CycleRight(h, 1) && h.rightIndex == 0 && !h.twoHand, "rueda sin candidatos válidos: no cambia y no entra en bucle");
            h.leftIndex = 1;
            Expect(GearService.CycleRight(h, 30) && h.rightIndex == 1 && h.twoHand && h.leftIndex == 1,
                   "colosal a F30 con la izquierda ocupada: pasa a dos manos y guarda la izquierda");
            Expect(!GearService.ToggleGrip(h, 30) && h.twoHand && h.rightIndex == 1 && GearService.Notice.Contains("63"),
                   "volver a una mano con la izquierda inválida: rechazado sin cambios y con el requisito (63)");
            Expect(!GearService.CycleLeft(h, 30) && h.leftIndex == 1, "en dos manos la cruceta izquierda no cambia nada");
            h.right[2] = GearSave.Empty;
            Expect(GearService.CycleRight(h, 30) && h.rightIndex == 2 && !h.twoHand && h.leftIndex == 1, "vaciar la derecha en dos manos recupera la izquierda válida");
            var k = new GearSave();
            string ks = k.AddWeapon(GearCatalog.StarterSword), kc = k.AddWeapon("MANDOBLE_RUDIMENTARIO");
            k.right[0] = ks;
            Expect(GearService.AssignSlot(k, 1, true, 1, kc) && k.right[1] == kc, "asignar un arma bloqueada a una ranura inactiva se permite");
            Expect(!GearService.AssignSlot(k, 1, true, 0, kc) && k.right[0] == ks && k.weapons.Count == 2, "activar un arma bloqueada no: nada cambia y no se pierde nada");
            Expect(GearSave.NewGame().IsRightEmpty && GearSave.NewGame().weapons.Count == 0
                   && GearSave.LegacyStarter().right[0] != GearSave.LegacyStarter().right[0], "partida nueva desarmada; cada instancia de arma tiene su propio GUID");

            // Fase D: curva de nivel, daño y perfiles de carga.
            Expect(PlayerProgressionService.Cost(0) == 100 && PlayerProgressionService.Cost(4) == 460 && PlayerProgressionService.Cost(9) == 1360
                   && PlayerProgressionService.Cost(19) == 4660 && PlayerProgressionService.Cost(29) == 9960 && PlayerProgressionService.Cost(100000) == int.MaxValue,
                   "coste E(n) = 100 + 50n + 10n²: 100 / 460 / 1.360 / 4.660 / 9.960, sin desbordar");
            var dmg = new GearSave();
            string d0 = dmg.AddWeapon(GearCatalog.StarterSword), d3 = dmg.AddWeapon(GearCatalog.StarterSword, 3);
            float Phys(int f, string w)
            {
                dmg.right[0] = w; dmg.rightIndex = 0;
                return 100f * GearService.WeaponFactor(dmg) * PlayerProgressionService.PhysicalMultiplier(new PlayerProgression { strengthRank = f - 1 });
            }
            Expect(Mathf.Approximately(Phys(1, d0), 100f) && Mathf.Approximately(Phys(21, d0), 110f) && Mathf.Approximately(Phys(1, d3), 145f)
                   && Mathf.Approximately(Phys(21, d3), 159.5f) && Mathf.Approximately(Phys(99, d0), 115f), "daño base 100: F1 100, F21 110, +3 145, F21 +3 159,5; Fuerza topa en +15 %");
            dmg.right[0] = GearSave.Empty;
            Expect(Mathf.Approximately(GearService.WeaponFactor(dmg), GearService.Unarmed), "sin arma derecha: ataque desarmado");
            Expect(MovementProfile.For(MobilityTier.Light).jumpHeight > MovementProfile.For(MobilityTier.Medium).jumpHeight
                   && MovementProfile.For(MobilityTier.Medium).walk > MovementProfile.For(MobilityTier.Heavy).walk
                   && MovementProfile.Heavy.dodgeCost == 25f && Mathf.Approximately(MovementProfile.Light.DoubleJumpHeight, 1.1625f),
                   "perfiles ligero / medio / pesado ordenados; doble salto al 75 %");

            // Fase E: Fragmentos de Fábula y árbol (datos puros, sin escena).
            var sd = SaveData.NewGame();
            Expect(SkillTree.Nodes.Length == 12 && SkillTree.Blocker(sd, SkillTree.PasoLigero, true) != null, "doce nodos; sin FF no se compra");
            Expect(SkillTree.GrantShards(sd, "FF_QA", 3) && !SkillTree.GrantShards(sd, "FF_QA", 3) && sd.fableShards == 3, "una recompensa de FF solo se entrega una vez");
            Expect(!SkillTree.TryBuy(sd, SkillTree.CarreraFluida, true) && sd.fableShards == 3, "un nodo sin su previo no se compra ni cobra");
            Expect(!SkillTree.TryBuy(sd, SkillTree.PasoLigero, false) && sd.fableShards == 3, "en combate o en el aire no se compra");
            Expect(SkillTree.TryBuy(sd, SkillTree.PasoLigero, true) && sd.fableShards == 2 && SkillTree.Has(sd, SkillTree.PasoLigero)
                   && !SkillTree.TryBuy(sd, SkillTree.PasoLigero, true) && sd.fableShards == 2, "comprar Paso Ligero: −1 FF, una sola vez");
            sd.flags.Add(SkillTree.Flag(SkillTree.Reserva)); sd.flags.Add(SkillTree.Flag(SkillTree.Canalizacion)); sd.fableShards = 9;
            Expect(!SkillTree.TryBuy(sd, SkillTree.LlamaII, true) && sd.gear.items.Count == 0, "Llama II requiere tener Llama Menor");
            sd.gear.AddItem(GearCatalog.MinorFlame);
            Expect(SkillTree.TryBuy(sd, SkillTree.LlamaII, true) && sd.fableShards == 6, "con Llama Menor, Llama II por 3 FF");

            // Fase E: herrería atómica con materiales (en v10 la partida nueva empieza sin armas ni poción de maná).
            Expect(sd.maxFlasks == 0 && sd.maxManaFlasks == 0 && sd.gear.weapons.Count == 0, "partida nueva v10: sin armas ni frascos preotorgados");
            string swGuid = sd.gear.AddWeapon(GearCatalog.StarterSword);
            sd.gear.right[0] = swGuid;
            var sw = sd.gear.Weapon(swGuid);
            sd.progression.echoes = 1000;
            Expect(!Smithing.TryUpgrade(sd, sw) && sw.upgrade == 0 && sd.progression.echoes == 1000, "sin hierro no se forja ni se cobra");
            Smithing.GrantMaterials(sd, "MAT_QA1", Smithing.Iron, 5);
            Expect(!Smithing.GrantMaterials(sd, "MAT_QA1", Smithing.Iron, 5) && Smithing.Count(sd, Smithing.Iron) == 5, "los materiales de una recompensa no se repiten");
            Expect(Smithing.TryUpgrade(sd, sw) && sw.upgrade == 1 && Smithing.Count(sd, Smithing.Iron) == 3 && sd.progression.echoes == 850, "+0 → +1: 2 hierros y 150 ecos");
            Expect(!Smithing.TryUpgrade(sd, sw) && sw.upgrade == 1 && Smithing.Count(sd, Smithing.Iron) == 3 && sd.progression.echoes == 850, "+1 → +2 sin piedra: nada cambia");
            Smithing.GrantMaterials(sd, "MAT_QA2", Smithing.Stone, 3);
            Smithing.GrantMaterials(sd, "MAT_QA3", Smithing.Core, 1);
            Expect(Smithing.TryUpgrade(sd, sw) && sw.upgrade == 2 && sd.progression.echoes == 550 && !Smithing.TryUpgrade(sd, sw) && sw.upgrade == 2,
                   "+1 → +2: 3 hierros, 1 piedra y 300 ecos; +2 → +3 con 550 ecos no se paga");
            sd.progression.echoes = 600;
            Expect(Smithing.TryUpgrade(sd, sw) && sw.upgrade == 3 && sd.progression.echoes == 0 && Smithing.Count(sd, Smithing.Core) == 0
                   && !Smithing.TryUpgrade(sd, sw) && sw.upgrade == 3, "+2 → +3: 2 piedras, 1 núcleo y 600 ecos; +3 es el máximo");
            var swDef = GearCatalog.Def(sw.defId);
            Expect(GearCatalog.F1(swDef) == 1 && swDef.weight == 5, "la mejora no cambia peso ni requisitos");
            var rt = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sd));
            Expect(rt.fableShards == sd.fableShards && rt.rewards.Count == sd.rewards.Count && rt.materials.Count == sd.materials.Count
                   && rt.gear.Weapon(sw.guid).upgrade == 3 && rt.flags.Contains(SkillTree.Flag(SkillTree.LlamaII)) && rt.maxManaFlasks == 0,
                   "guardar y cargar conserva FF, nodos, materiales, recompensas y mejoras (cero poción de maná en Nueva Partida)");

            // Fase F: equipo ilegal al cargar (requisitos recalculados, inventario y ranuras intactos).
            var rp = new GearSave();
            string rc = rp.AddWeapon("MANDOBLE_RUDIMENTARIO"), rs = rp.AddWeapon(GearCatalog.StarterSword);
            rp.right[0] = rc; rp.right[1] = rs; rp.left[0] = GearSave.Empty;
            Expect(GearService.Repair(rp, 30) && rp.twoHand && rp.rightIndex == 0 && rp.right[0] == rc, "colosal a una mano con F30: pasa a dos manos con aviso");
            rp.twoHand = false;
            Expect(GearService.Repair(rp, 1) && GearService.Evaluate(rp, 1).IsValid && rp.right[0] == rc && rp.weapons.Count == 2 && rp.RightEntry == rs,
                   "colosal con F1: se equipa otra ranura válida y el colosal sigue en su ranura e inventario");
            var rq = new GearSave();
            string rq1 = rq.AddWeapon("MANDOBLE_CAMPANA");
            for (int i = 0; i < 3; i++) rq.right[i] = rq1;
            Expect(GearService.Repair(rq, 1) && GearService.Evaluate(rq, 1).IsValid && rq.weapons.Count == 1, "si nada vale: manos vacías y el arma conservada");

            // Fase F: migrar una partida V3.2 (v5) sin perder nada y con los hallazgos ya conseguidos.
            string path = SaveService.FilePath;
            byte[] keep = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string legacy = ("{'version':5,'sceneName':'Atrium','shrineId':'SANT_H_00','progression':{'level':4,'lifeRank':1,'strengthRank':2,"
                + "'enduranceRank':0,'magicRank':0,'echoes':777,'hpCurrent':-1,'staminaCurrent':-1,'manaCurrent':-1},'hubUnlocked':true,"
                + "'bosses':['boss_sacristan'],'maxFlasks':4,'flasks':2,'flags':['C_SHIELD','C_ELITE_DEFEATED','WEAPON_+1']}").Replace('\'', '"');
            File.WriteAllText(path, legacy);
            bool migrated = SaveService.TryLoad(out var mg);
            Expect(migrated && mg.version == SaveData.CurrentVersion && mg.progression.echoes == 777 && mg.progression.strengthRank == 2 && mg.progression.level == 4
                   && mg.maxFlasks == 4 && mg.flags.Count == 3 && mg.bosses.Count == 1 && mg.hubUnlocked,
                   "v5 → actual: conserva Ecos, nivel, atributos, frascos, flags y jefes");
            Expect(migrated && mg.gear.items.Contains(GearCatalog.Shield) && mg.gear.Weapon(mg.gear.RightEntry).upgrade == 1 && mg.manaFlasks == 1
                   && mg.fableShards == 2 && Smithing.Count(mg, Smithing.Iron) == 2 && GearService.Evaluate(mg.gear, 3).IsValid,
                   "v5 → actual: espada inicial +1, escudo, poción de maná, FF del élite y del Sacristán, hierro y equipo válido");
            Expect(migrated && File.Exists(path + ".v5.bak"), "la migración deja copia de la partida antigua");
            foreach (var f in System.IO.Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".v*.bak")) File.Delete(f);
            if (keep != null) File.WriteAllBytes(path, keep); else File.Delete(path);

            // Fase C: pulsar / mantener ◯ con el umbral de 0,18 s, sin depender de los fotogramas.
            var th = new TapHold();
            th.Step(true, false, true, 10f);
            bool tap = th.Step(false, true, false, 10.17f);
            th.Step(true, false, true, 20f);
            th.Step(false, false, true, 20.18f);
            bool held = th.Holding, tapAfterHold = th.Step(false, true, false, 20.5f);
            Expect(tap && held && !tapAfterHold && !th.Holding, "◯: soltar antes de 0,18 s esquiva; mantener corre y al soltar no rueda");

            // Fase C: qué hace L2 con cada configuración (sin acción de respaldo).
            var q = new GearSave();
            string qs = q.AddWeapon(GearCatalog.StarterSword), qd = q.AddWeapon("DAGA_CEREMONIAL"), qe = q.AddWeapon("ESPADON_VIGILIA");
            q.AddItem(GearCatalog.Shield); q.AddItem(GearCatalog.MinorFlame);
            SpecialAction L2(string r, string l, bool two, int f = 99) { q.right[0] = r; q.left[0] = l; q.twoHand = two; q.rightIndex = q.leftIndex = 0; return SpecialResolver.Resolve(q, f); }
            var spell = L2(qs, GearCatalog.MinorFlame, false);
            Expect(spell.kind == SpecialKind.Spell && spell.manaCost == 12, "L2: espada + Llama Menor lanza el hechizo (12 de maná)");
            Expect(L2(GearSave.Empty, GearCatalog.MinorFlame, false).kind == SpecialKind.None, "L2: hechizo sin arma derecha no hace nada");
            Expect(L2(qs, GearCatalog.Shield, false).kind == SpecialKind.None && L2(qs, GearSave.Empty, false).kind == SpecialKind.None,
                   "L2: con escudo o mano vacía no hay acción de respaldo");
            var syn = L2(qs, qd, false);
            Expect(syn.kind == SpecialKind.Synergy && syn.id == SpecialResolver.CrossCut, "L2: espada corta + daga da el Corte Cruzado");
            var art = L2(qd, GearSave.Empty, true);
            Expect(art.kind == SpecialKind.Art && art.id == "PASO_HENDIDO", "L2: daga a dos manos usa su arte");
            Expect(L2(qe, GearSave.Empty, true).kind == SpecialKind.None, "L2: arma sin arte a dos manos no hace nada");
            string qc = q.AddWeapon("MANDOBLE_RUDIMENTARIO");
            Expect(L2(qc, GearCatalog.MinorFlame, false, 1).kind == SpecialKind.None && L2(qc, GearCatalog.MinorFlame, false).kind == SpecialKind.Spell,
                   "L2: con equipo inválido no hay acción; con válido sí");
        }

        /// <summary>Texto armado con piezas que ya pasaron por Loc (otra cadena vista dentro, o un formato «{0}» rellenado).</summary>
        static bool Composed(string s)
        {
            foreach (var piece in Loc.Seen)
            {
                if (piece == s || piece.Length < 4) continue;
                if (piece.Contains("{0}"))
                {
                    string rx = "^" + System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Escape(piece), @"\\\{\d\}", ".+?") + "$";
                    if (System.Text.RegularExpressions.Regex.IsMatch(s, rx)) return true;
                }
                else if (s.Contains(piece)) return true;
            }
            return false;
        }

        /// <summary>Bloque G: FPS medidos durante 3 s quietos (media y peor fotograma), sin aprobar ni suspender.</summary>
        IEnumerator Fps(string where)
        {
            int frames = 0;
            float worst = 0f, t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 3f)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            _log.AppendLine("FPS " + where + ": media " + (frames / (Time.unscaledTime - t0)).ToString("0.0")
                            + ", peor fotograma " + (worst * 1000f).ToString("0") + " ms");
        }

        static void Face(PlayerController p, Vector3 pos, Vector3 lookAt)
        {
            Vector3 d = lookAt - pos;
            d.y = 0f;
            p.Motor.Teleport(pos, Quaternion.LookRotation(d));
            PlayerCamera.Instance?.SnapBehindTarget();
        }

        static T Find<T>(Predicate<T> match) where T : UnityEngine.Object
        {
            foreach (var o in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (match(o)) return o;
            return null;
        }

        /// <summary>
        /// Recorrido y QA del incremento D (canon V3, Parte IV): orden P00 → P09, jefe separado de la reparación,
        /// acceso directo bloqueado, Atrio con ida y vuelta, cuadros sellados y revisita sin sellos duplicados.
        /// </summary>
        // ------------------------------------------------------------ estudio de animación

        Vector3 _studyVel;

        IEnumerator Mover(PlayerController p, Func<bool> active)
        {
            while (active())
            {
                p.transform.position += _studyVel * Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>
        /// El caballero andando, corriendo, en reposo, atacando y rodando, con la cámara libre de lado y de espaldas,
        /// para revisar el esqueleto, la capa con física y la naturalidad del paso.
        /// </summary>
        IEnumerator AnimStudy(PlayerController player)
        {
            var rig = player.rig;
            var pcam = PlayerCamera.Instance;
            if (rig == null || pcam == null) yield break;
            var cam = pcam.transform;
            var motor = player.Motor;
            player.enabled = false;
            motor.enabled = false;
            pcam.enabled = false;
            bool moving = true;
            Vector3 dir = Vector3.right;
            player.transform.SetPositionAndRotation(Studio + new Vector3(-8f, 0f, -3f), Quaternion.LookRotation(dir));
            StartCoroutine(Mover(player, () => moving));
            void Frame(Vector3 offset, float lookY = 0.95f)
            {
                Vector3 c = player.transform.position + Vector3.up * lookY;
                cam.position = c + offset;
                cam.rotation = Quaternion.LookRotation(c - cam.position);
            }
            Vector3 side = Vector3.forward * -3.2f + Vector3.up * 0.15f;   // lado izquierdo del caballero
            Vector3 back = -dir * 3.4f + Vector3.forward * -1.2f + Vector3.up * 0.6f;

            rig.Pose = RigPose.Locomotion;
            rig.Speed01 = 0.5f;
            _studyVel = dir * 2.6f;
            yield return new WaitForSecondsRealtime(1.2f);
            for (int i = 0; i < 2; i++)
            {
                Frame(side);
                yield return Shot("21_andar_lado_" + i, 0.11f + i * 0.07f);
            }
            rig.Speed01 = 1f;
            _studyVel = dir * 6f;
            yield return new WaitForSecondsRealtime(0.9f);
            for (int i = 0; i < 2; i++)
            {
                Frame(side);
                yield return Shot("22_correr_lado_" + i, 0.08f + i * 0.05f);
            }
            Frame(back);
            yield return Shot("23_correr_espalda", 0.05f);
            Frame(-dir * 2.6f + Vector3.forward * 2.2f + Vector3.up * 0.3f);
            yield return Shot("23b_correr_frente", 0.07f);
            yield return FeetStudy(player, cam, dir);

            // Frena: la capa sigue un instante por inercia.
            rig.Speed01 = 0f;
            _studyVel = Vector3.zero;
            Frame(back * 0.9f);
            yield return Shot("24_frenada_capa", 0.25f);
            Frame(new Vector3(0.6f, 0.2f, -2.6f));
            yield return Shot("25_reposo", 1.6f);

            // Tajo pesado: carga y golpe.
            rig.Heavy = true;
            rig.Mirror = false;
            rig.Pose = RigPose.Windup;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.5f) { rig.PoseT = t; yield return null; }
            rig.PoseT = 1f;
            Frame(new Vector3(-1.2f, 0.4f, -2.8f));
            yield return Shot("26_carga", 0.05f);
            rig.Pose = RigPose.Strike;
            rig.PoseT = 0.85f;
            yield return Shot("27_golpe", 0.05f);
            rig.Pose = RigPose.Dodge;
            rig.PoseT = 0.3f;
            Frame(side);
            yield return Shot("28_voltereta", 0.05f);

            yield return ClipSheets(player, rig, cam, dir);
            yield return VfxStudy(player, rig, Frame);

            rig.Pose = RigPose.Locomotion;
            rig.Heavy = false;
            moving = false;
            yield return null;
            motor.enabled = true;
            player.enabled = true;
            pcam.enabled = true;
            pcam.SnapBehindTarget();
        }

        // ------------------------------------------------------------------ efectos y sensación de golpe (Pase 3)

        IEnumerator VfxStudy(PlayerController player, CharacterRig rig, Action<Vector3, float> frame)
        {
            _log.AppendLine("--- QA efectos");
            rig.Pose = RigPose.Locomotion;
            _studyVel = Vector3.zero;
            Vector3 front = player.transform.forward;
            Vector3 hitPos = player.transform.position + front * 1.1f + Vector3.up * 1.25f;
            Vector3 cut = Vector3.Cross(Vector3.up, front) * -2.6f - front * 0.6f + Vector3.up * 0.3f;

            int before = VfxService.Emitted;
            frame(cut, 1.1f);
            VfxService.Hit(hitPos, front, true);
            yield return Shot("32_vfx_impacto", 0.04f);
            Expect(VfxService.Emitted > before, "impacto: chispas, icor y destello emitidos");

            // Hitstop: el tiempo se congela y vuelve solo en tiempo real.
            HitStop.Freeze(HitStop.Heavy);
            bool frozen = Time.timeScale < 0.1f;
            yield return new WaitForSecondsRealtime(0.12f);
            Expect(frozen && Mathf.Approximately(Time.timeScale, 1f), "hitstop pesado: congela y restaura (" + (HitStop.Heavy * 1000f) + " ms)");

            frame(cut, 1.1f);
            VfxService.Parry(hitPos);
            yield return Shot("33_vfx_parry", 0.05f);

            frame(cut + Vector3.up * 0.4f, 1.1f);
            VfxService.Heal(player.transform.position, 1.70f);
            yield return Shot("34_vfx_curar", 0.45f);

            bool shake = GameSettings.CameraShake;
            GameSettings.CameraShake = false;
            bool off = !GameSettings.CameraShake;
            GameSettings.CameraShake = shake;
            Expect(off && GameSettings.CameraShake == shake, "opción de temblor de cámara se guarda y se restaura");
            yield return new WaitForSecondsRealtime(1f);
        }

        // ------------------------------------------------------------------ hojas de estudio de animación

        Texture2D _sheet;
        int _sheetRows;
        const int CellW = 320, CellH = 360, SheetCols = 4;

        void BeginSheet(int rows)
        {
            _sheetRows = rows;
            _sheet = new Texture2D(CellW * SheetCols, CellH * rows, TextureFormat.RGB24, false);
            var fill = new Color[_sheet.width * _sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = Color.black;
            _sheet.SetPixels(fill);
        }

        /// <summary>Recorta el centro de la pantalla (640x720), lo reduce a la mitad y lo pone en la celda.</summary>
        IEnumerator Cell(int row, int col)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            int cw = Mathf.Min(CellW * 2, tex.width), ch = Mathf.Min(CellH * 2, tex.height);
            int x0 = (tex.width - cw) / 2, y0 = (tex.height - ch) / 2;
            Color[] src = tex.GetPixels(x0, y0, cw, ch);
            var dst = new Color[CellW * CellH];
            for (int y = 0; y < CellH; y++)
            for (int x = 0; x < CellW; x++)
            {
                int sx = Mathf.Min(x * 2, cw - 2), sy = Mathf.Min(y * 2, ch - 2);
                dst[y * CellW + x] = (src[sy * cw + sx] + src[sy * cw + sx + 1] + src[(sy + 1) * cw + sx] + src[(sy + 1) * cw + sx + 1]) * 0.25f;
            }
            _sheet.SetPixels(col * CellW, (_sheetRows - 1 - row) * CellH, CellW, CellH, dst);
            Destroy(tex);
        }

        void SaveSheet(string name)
        {
            _sheet.Apply();
            File.WriteAllBytes(Path.Combine(Directory, name + ".png"), _sheet.EncodeToPNG());
            Destroy(_sheet);
            _log.AppendLine("hoja: " + name);
        }

        /// <summary>
        /// Pies al correr: torsión de espinillas y giro de cada pie apoyado respecto a la marcha, durante un
        /// segundo, y una hoja de primeros planos de los pies de lado y de frente. Con un avatar de origen mal
        /// definido la espinilla se torsiona y el pie se ve torcido; aquí queda medido.
        /// </summary>
        IEnumerator FeetStudy(PlayerController player, Transform cam, Vector3 dir)
        {
            var clip = player.GetComponent<ClipRig>();
            var anim = clip != null ? clip.animator : null;
            if (anim == null || !anim.isHuman) yield break;
            var legs = new[]
            {
                (anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg), anim.GetBoneTransform(HumanBodyBones.LeftFoot), anim.GetBoneTransform(HumanBodyBones.LeftToes), "izq"),
                (anim.GetBoneTransform(HumanBodyBones.RightLowerLeg), anim.GetBoneTransform(HumanBodyBones.RightFoot), anim.GetBoneTransform(HumanBodyBones.RightToes), "der"),
            };
            // Torsión de la espinilla sobre su eje (rotación local; el reposo es identidad).
            static float Twist(Quaternion q, Vector3 axis)
            {
                float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg;
                return Mathf.Repeat(a + 180f, 360f) - 180f;
            }
            var twist = new float[2];
            var yaw = new float[2];
            var roll = new float[2];
            var yawN = new int[2];
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < 2; i++)
                {
                    var (shin, foot, toe, _) = legs[i];
                    if (shin == null || foot == null) continue;
                    twist[i] = Mathf.Max(twist[i], Mathf.Abs(Twist(shin.localRotation, foot.localPosition.normalized)));
                    if (toe == null || foot.position.y - player.transform.position.y > 0.24f) continue; // apoyado: 0,3 m a 2,12 m de altura, ahora 1,70 m
                    Vector3 f = Vector3.ProjectOnPlane(toe.position - foot.position, Vector3.up);
                    if (f.sqrMagnitude < 1e-4f) continue;
                    yaw[i] += Vector3.SignedAngle(player.transform.forward, f, Vector3.up);
                    yawN[i]++;
                    roll[i] = Mathf.Max(roll[i], Mathf.Abs(Mathf.Asin(Mathf.Clamp(Vector3.Dot(foot.right, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg));
                }
                yield return null;
            }
            bool straight = true;
            for (int i = 0; i < 2; i++)
            {
                float y = yawN[i] > 0 ? yaw[i] / yawN[i] : 0f;
                _log.AppendLine("pie " + legs[i].Item4 + " al correr: torsión máx de la espinilla " + twist[i].ToString("0") + "°, giro medio apoyado " +
                                y.ToString("0") + "°, alabeo máx " + roll[i].ToString("0") + "°");
                straight &= twist[i] < 20f && Mathf.Abs(y) < 15f && roll[i] < 20f;
            }
            Expect(straight, "pies rectos al correr (sin torsión de espinilla)");

            Vector3 left = Vector3.Cross(dir, Vector3.up).normalized;
            BeginSheet(2);
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < SheetCols; c++)
                {
                    Vector3 lowC = player.transform.position + Vector3.up * 0.35f;
                    cam.position = lowC + (r == 0 ? -left * 1.6f : dir * 1.8f - left * 0.3f) + Vector3.up * 0.1f;
                    cam.rotation = Quaternion.LookRotation(lowC - cam.position);
                    yield return Cell(r, c);
                    yield return new WaitForSecondsRealtime(0.07f);
                }
            SaveSheet("22b_hoja_pies");
        }

        /// <summary>Cada clip de Mixamo en cuatro momentos, con cámara fija de tres cuartos.</summary>
        IEnumerator ClipSheets(PlayerController player, CharacterRig rig, Transform cam, Vector3 dir)
        {
            // Sin interrupciones: enemigos quietos y el caballero con la vida llena.
            var brains = FindObjectsByType<HollowFable.AI.EnemyBrain>(FindObjectsSortMode.None);
            foreach (var b in brains) b.enabled = false;
            var health = player.GetComponent<HollowFable.Combat.Damageable>();
            if (health != null) health.Heal(9999f);
            Vector3 left = Vector3.Cross(dir, Vector3.up).normalized;   // izquierda del caballero
            void Frame3q()
            {
                Vector3 c = player.transform.position + Vector3.up * 0.9f;
                cam.position = c + dir * 1.9f - left * 2.1f + Vector3.up * 0.25f;
                cam.rotation = Quaternion.LookRotation(c - cam.position);
            }
            void Side()
            {
                Vector3 c = player.transform.position + Vector3.up * 0.9f;
                cam.position = c - left * 3.0f + Vector3.up * 0.2f;
                cam.rotation = Quaternion.LookRotation(c - cam.position);
            }

            // Locomoción: andar, correr, reposo y desplazamientos con objetivo fijado.
            BeginSheet(4);
            rig.Pose = RigPose.Locomotion;
            player.transform.SetPositionAndRotation(Studio + new Vector3(-12f, 0f, -6f), Quaternion.LookRotation(dir));
            Vector3[] vel = { dir * 1.6f, dir * 5.8f };
            for (int r = 0; r < 2; r++)
            {
                _studyVel = vel[r];
                yield return new WaitForSecondsRealtime(0.8f);
                for (int c = 0; c < SheetCols; c++)
                {
                    Side();
                    yield return Cell(r, c);
                    yield return new WaitForSecondsRealtime(r == 0 ? 0.18f : 0.09f);
                }
                var clipRig = player.GetComponent<ClipRig>();
                if (clipRig != null) _log.AppendLine((r == 0 ? "andar" : "correr") + ": desvío medio de la cabeza " + clipRig.HeadYawBias.ToString("0.0") + "° (corregido)");
                player.transform.position = Studio + new Vector3(-12f, 0f, -6f);
            }
            _studyVel = Vector3.zero;
            yield return new WaitForSecondsRealtime(0.6f);
            for (int c = 0; c < SheetCols; c++)
            {
                Frame3q();
                yield return Cell(2, c);
                yield return new WaitForSecondsRealtime(0.45f);
            }
            Vector3[] strafe = { left * 2.5f, -left * 2.5f, -dir * 1.4f, -dir * 3.2f };
            for (int c = 0; c < SheetCols; c++)
            {
                player.transform.position = Studio + new Vector3(-12f, 0f, -6f);
                _studyVel = strafe[c];
                yield return new WaitForSecondsRealtime(0.7f);
                Frame3q();
                yield return Cell(3, c);
            }
            _studyVel = Vector3.zero;
            SaveSheet("29_hoja_locomocion");

            player.transform.position = Studio + new Vector3(-12f, 0f, -6f);
            (RigPose pose, float t)[] slash =
                { (RigPose.Windup, 0.5f), (RigPose.Windup, 1f), (RigPose.Strike, 0.7f), (RigPose.Recover, 0.4f) };
            (RigPose pose, float t)[] four(RigPose p, float a, float b, float c, float d) =>
                new[] { (p, a), (p, b), (p, c), (p, d) };
            var rows = new (string name, bool heavy, int combo, (RigPose pose, float t)[] cells)[]
            {
                ("tajo1", false, 0, slash),
                ("tajo2", false, 1, slash),
                ("tajo3", false, 2, slash),
                ("pesado", true, 0, slash),
                ("parry", false, 0, four(RigPose.Parry, 0.1f, 0.25f, 0.45f, 0.7f)),
                ("voltereta", false, 0, four(RigPose.Dodge, 0.12f, 0.38f, 0.62f, 0.88f)),
                ("pasoatras", false, 0, four(RigPose.Backstep, 0.15f, 0.4f, 0.65f, 0.9f)),
                ("curar", false, 0, four(RigPose.Heal, 0.2f, 0.45f, 0.7f, 0.9f)),
                ("impacto", false, 0, four(RigPose.Stagger, 0.1f, 0.35f, 0.6f, 0.85f)),
                ("muerte", false, 0, four(RigPose.Dead, 0.3f, 0.9f, 1.5f, 2.6f)),
            };
            for (int sheet = 0; sheet < 2; sheet++)
            {
                int from = sheet == 0 ? 0 : 4, count = sheet == 0 ? 4 : 6;
                BeginSheet(count);
                for (int r = 0; r < count; r++)
                {
                    var row = rows[from + r];
                    rig.Heavy = row.heavy;
                    rig.Mirror = row.combo == 1;
                    rig.Combo = row.combo;
                    for (int c = 0; c < SheetCols; c++)
                    {
                        rig.Pose = row.cells[c].pose;
                        rig.PoseT = row.cells[c].t;
                        yield return new WaitForSecondsRealtime(0.25f);
                        Frame3q();
                        yield return Cell(r, c);
                    }
                    rig.Pose = RigPose.Locomotion;
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                SaveSheet(sheet == 0 ? "30_hoja_ataques" : "31_hoja_acciones");
            }
            rig.Heavy = false;
            rig.Mirror = false;
            rig.Combo = 0;
            foreach (var b in brains) if (b != null) b.enabled = true;
        }

        /// <summary>Posición de un marcador del layout (zona o ancla) por ID en la escena activa.</summary>
        static Vector3 Marker(string id)
        {
            var m = Find<LevelMarker>(x => x.id == id);
            if (m == null) Debug.LogError("[QA capítulo] falta el marcador " + id);
            return m != null ? m.transform.position : Vector3.zero;
        }

        static readonly Vector3 Studio = new Vector3(124f, 0f, 144f); // C02 V2, Claustro inundado: 104 × 80 m planos

        /// <summary>
        /// QA del capítulo I (bloques A–C) sobre la geometría del layout: guardián, escudo, campana menor y su reja,
        /// atajo, élite único, Sacristán (derrota aparte del rito), campana funeraria, salida al Atrio, cuadros,
        /// ida y vuelta a P01, revisita sin duplicados y la presentación única de P02.
        /// </summary>
        IEnumerator FableTour()
        {
            _log.AppendLine("--- QA capítulo I");
            var cat = FableCatalog.Current;
            bool order = cat.fables.Length == 10;
            for (int i = 0; order && i < 10; i++) order = cat.fables[i] != null && cat.fables[i].id == "P0" + i;
            Expect(order, "catálogo con P00…P09 en orden");
            Expect(FableProgressionService.IsUnlocked("P00") && !FableProgressionService.HubUnlocked, "partida nueva: P00 abierto, Atrio cerrado");
            bool noneOpen = true;
            for (int i = 1; i < 10; i++) noneOpen &= !FableProgressionService.IsUnlocked("P0" + i);
            Expect(noneOpen, "P01…P09 sellados al empezar");
            Expect(!FableProgressionService.ActConclusion("P00") && !FableProgressionService.CommitResolution("P00"),
                   "sin vencer al jefe no hay conclusión ni reparación");
            Expect(!FableProgressionService.MarkBossResolved("P01", "boss_pilgrim_king"), "no se registra un jefe de un cuadro sellado");

            yield return Travel(() => SceneTransition.Load("ValleDeLasCampanas", "from_atrium"), 6f);
            Expect(Active == "SilentChapel", "acceso directo a P01 sellado → devuelto a la Capilla (" + Active + ")");
            var player = PlayerController.Instance;
            var s = GameSession.Instance;
            if (player == null) yield break;

            // Despertar en C00 (v10): finalizar/saltar si sigue en curso y comprobar inicio desarmado + LOOT_C00_SWORD + C_SHIELD.
            CryptAwakening.Instance?.FinalizeAwakening();
            Expect(s.Data.awakeningComplete && s.Data.lidOpened && s.Data.gear.IsRightEmpty && s.MaxFlasks == 0,
                   "tras despertar en C00: manos vacías y 0 frascos");

            var c00Sword = Find<WorldPickup>(w => w.pickupId == "LOOT_C00_SWORD");
            Expect(c00Sword != null && !c00Sword.IsCollected, "LOOT_C00_SWORD presente junto al cadáver de C00");
            if (c00Sword != null)
            {
                c00Sword.CommitCollect(player);
                Expect(c00Sword.IsCollected && !s.Data.gear.IsRightEmpty, "recoger LOOT_C00_SWORD con manos vacías equipa la espada corta");
            }

            // Escudo + Frasco de vida (C01): paquete atómico en el cadáver de C_SHIELD.
            var shield = Find<WorldPickup>(r => r.pickupId == "C_SHIELD");
            Expect(shield != null && !shield.IsCollected && !s.HasFlag("C_SHIELD"), "escudo y frasco en C01, aún sin recoger");
            if (shield != null)
            {
                Face(player, Marker("C_SHIELD") + new Vector3(-2f, 0f, -1.5f), Marker("C_SHIELD"));
                yield return Shot("11_escudo", 1f);
                shield.CommitCollect(player);
                Expect(s.HasFlag("C_SHIELD") && shield.IsCollected && s.HasLifeFlask && s.MaxFlasks == 3 && s.Flasks == 3,
                       "recoger C_SHIELD entrega escudo y Frasco de vida (3/3)");
                var gear = s.Data.gear;
                Expect(gear.items.Contains(GearCatalog.Shield) && gear.left.Contains(GearCatalog.Shield)
                       && GearService.Evaluate(gear, GearService.Strength).IsValid, "el escudo pasa al inventario y a una ranura izquierda");

                // Fase C en juego (arnés sintético del sistema L2): Llama Menor cobra el maná una sola vez al comprometer.
                int li = gear.leftIndex;
                string prevLeft = gear.left[li];
                gear.AddItem(GearCatalog.MinorFlame);
                gear.left[li] = GearCatalog.MinorFlame;
                player.Mana.Set(5f);
                player.RequestSpecial();
                yield return new WaitForSeconds(0.2f);
                Expect(player.Machine.Current is LocomotionState && Mathf.Approximately(player.Mana.Value, 5f), "L2 sin maná suficiente: no lanza y no gasta");
                player.Mana.Refill();
                float m0 = player.Mana.Value;
                int fired = SpellBolt.Fired;
                player.RequestSpecial();
                yield return new WaitForSeconds(0.2f);
                Expect(player.Machine.Current is SpellState && Mathf.Approximately(player.Mana.Value, m0), "L2 empieza el hechizo sin cobrar todavía");
                yield return new WaitForSeconds(1f);
                Expect(Mathf.Approximately(player.Mana.Value, m0 - 12f) && SpellBolt.Fired == fired + 1 && player.Machine.Current is LocomotionState,
                       "Llama Menor: un proyectil y 12 de maná, una sola vez");
                player.Mana.Refill();
                gear.left[li] = prevLeft;
                gear.items.Remove(GearCatalog.MinorFlame);

                // Altura del Desnombrado: 1,70 m de pie con los cuernos; en guardia (QA) la cadera baja ~9 cm.
                float top = float.MinValue;
                var baked = new Mesh();
                foreach (var r in player.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.BakeMesh(baked, false);
                    foreach (var v in baked.vertices) top = Mathf.Max(top, (r.transform.position + r.transform.rotation * v).y);
                }
                Destroy(baked);
                float tall = top - player.transform.position.y;
                _log.AppendLine("  prota: " + tall.ToString("0.00") + " m");
                Expect(tall > 1.5f && tall < 1.75f, "el Desnombrado mide 1,70 m (algo menos en guardia)");

                // Fase D en juego: salto con el perfil ligero, sin doble salto hasta tener el nodo.
                Expect(player.Profile.tier == MobilityTier.Light && Mathf.Approximately(player.Profile.walk, 4.8f), "espada inicial y escudo: perfil ligero (4,8 m/s)");
                float y0 = player.transform.position.y;
                player.RequestJump();
                yield return new WaitForSeconds(0.3f);
                var air = player.Machine.Current as JumpState;
                float rise = player.transform.position.y - y0;
                Expect(air != null && rise > 1.1f && rise < 1.6f && !air.TryDoubleJump(), "✕ salta (~1,55 m) y sin el nodo no hay doble salto");
                yield return new WaitForSeconds(1f);
                Expect(player.Machine.Current is LocomotionState && player.Motor.Grounded, "aterriza y vuelve a moverse");
                s.SetFlag("SK_" + JumpState.DoubleJumpSkill);
                player.RequestJump();
                yield return new WaitForSeconds(0.3f);
                air = player.Machine.Current as JumpState;
                Expect(air != null && air.TryDoubleJump() && !air.TryDoubleJump(), "con Doble Salto: un impulso aéreo y solo uno");
                yield return new WaitForSeconds(1.4f);
                Expect(player.Machine.Current is LocomotionState, "tras el doble salto aterriza");
                s.Data.flags.Remove("SK_" + JumpState.DoubleJumpSkill);

                // Saltos con clip propio: la velocidad al despegar elige parado, andando o corriendo.
                var jumpClips = player.GetComponent<ClipRig>();
                Expect(jumpClips != null && jumpClips.jumpStand != null && jumpClips.jumpWalk != null && jumpClips.jumpRun != null,
                       "clips de salto parado, andando y corriendo");
                foreach (var (sp01, kind, want) in new[] { (0f, "parado", 0), (0.69f, "andando", 1), (1f, "corriendo", 2) })
                {
                    if (PlayerCamera.Instance != null) player.Motor.FaceInstant(PlayerCamera.Instance.transform.right);
                    player.Machine.Change(new JumpState(player, sp01));
                    yield return new WaitForSeconds(0.3f);
                    Expect(jumpClips != null && jumpClips.JumpClip == want && player.rig.Pose == RigPose.Jump, "salto " + kind + ": su propio clip en el aire");
                    Time.timeScale = 0f;
                    yield return Shot("11_salto_" + kind, 0.15f);
                    Time.timeScale = 1f;
                    yield return new WaitForSeconds(1.2f);
                    Expect(player.Machine.Current is LocomotionState && (jumpClips == null || jumpClips.JumpClip == -1), "salto " + kind + ": aterriza y termina la recepción");
                }

                // Consumibles en P00 (cero poción de maná en P00): Frasco de vida (+45 HP, 0,65 s) y Venda de lino (+25 HP, 0,80 s, finita).
                var bandagePickup = Find<WorldPickup>(w => w.pickupId == "C02_CONSUMABLE");
                if (bandagePickup != null) bandagePickup.CommitCollect(player);
                s.RefillFlasks();
                s.Data.selectedConsumable = 0;
                player.Vitals.ResetVitals();
                int f0 = s.Flasks;
                player.RequestHeal();
                yield return new WaitForSeconds(0.2f);
                Expect(!(player.Machine.Current is HealState) && s.Flasks == f0, "□ con la vida llena: no bebe ni gasta");
                player.Vitals.SetHealth(30f);
                player.RequestHeal();
                yield return new WaitForSeconds(0.3f);
                Expect(player.Machine.Current is HealState && s.Flasks == f0, "beber: antes del compromiso no se gasta");
                player.Machine.Change(new StaggerState(player, 0.2f));
                yield return new WaitForSeconds(0.6f);
                Expect(s.Flasks == f0 && Mathf.Approximately(player.Vitals.Health, 30f), "interrumpido antes de 0,65 s: ni cura ni gasta");
                player.RequestHeal();
                yield return new WaitForSeconds(1.3f);
                Expect(s.Flasks == f0 - 1 && Mathf.Approximately(player.Vitals.Health, 75f), "frasco de vida: +45 HP y una carga");
                PlayerController.CycleConsumable(s);
                player.Vitals.SetHealth(50f);
                player.RequestHeal();
                yield return new WaitForSeconds(1.45f);
                Expect(s.Data.ConsumableCount(ItemCatalog.LinenBandage) == 0 && Mathf.Approximately(player.Vitals.Health, 75f),
                       "↓ elige la Venda de lino funerario: +25 HP y se consume sin reponerse");
                s.RefillFlasks();
                Expect(s.Data.ConsumableCount(ItemCatalog.LinenBandage) == 0 && s.Flasks == s.MaxFlasks,
                       "descansar repone el Frasco de vida pero no la venda finita");
                player.Vitals.ResetVitals();
                player.Mana.Refill();

                // Fase E: los nodos se aplican una vez sobre las bases y se pueden retirar sin dejar rastro.
                float mana0 = player.Mana.max, poise0 = player.Vitals.maxPoise;
                s.Data.flags.Add(SkillTree.Flag(SkillTree.Reserva));
                s.Data.flags.Add(SkillTree.Flag(SkillTree.Temple));
                player.ApplySkills();
                player.ApplySkills();
                Expect(Mathf.Approximately(player.Mana.max, mana0 + 10f) && Mathf.Approximately(player.Vitals.maxPoise, poise0 + 10f), "Reserva +10 maná y Temple +10 postura, sin acumularse");
                s.Data.flags.Remove(SkillTree.Flag(SkillTree.Reserva));
                s.Data.flags.Remove(SkillTree.Flag(SkillTree.Temple));
                player.ApplySkills();
                player.Mana.Refill();
            }

            // Campana menor (C03) → reja hacia el corredor violeta.
            var bellGate = Find<FlagGate>(g => g.gateId == "C_GATE_BELL");
            var minorBell = Find<FlagSwitch>(w => w.flagId == "C_GATE_BELL");
            Expect(bellGate != null && bellGate.blocker.activeSelf && minorBell != null, "reja C03→C06 cerrada y campana menor en el osario");
            if (bellGate != null && minorBell != null)
            {
                Face(player, Marker("C_BELL") + new Vector3(0f, 0f, -2f), Marker("C_BELL"));
                yield return Shot("12_campana_menor", 1f);
                minorBell.Interact(player);
                yield return new WaitForSecondsRealtime(0.3f);
                Expect(!bellGate.blocker.activeSelf && SaveService.TryLoad(out var dBell) && dBell.flags.Contains("C_GATE_BELL"),
                       "tocar la campana abre la reja y se guarda al momento");
                Expect(!minorBell.CanInteract(player), "la campana menor no se vuelve a accionar");
            }

            // Atajo de la sacristía (C04 → S1): cerrado hasta tirar de la palanca, que está en el lado de C04.
            var shortcut = Find<FlagGate>(g => g.gateId == "C_GATE_SHORTCUT");
            var lever = Find<FlagSwitch>(w => w.flagId == "C_GATE_SHORTCUT");
            Expect(shortcut != null && shortcut.blocker.activeSelf && lever != null, "atajo C04→S1 cerrado con su palanca en la sacristía");
            if (shortcut != null && lever != null)
            {
                var z = Find<LevelMarker>(m => m.id == "C04");
                Expect(z != null && Mathf.Abs(lever.transform.position.x - z.transform.position.x) < z.size.x / 2f
                       && Mathf.Abs(lever.transform.position.z - z.transform.position.z) < z.size.z / 2f, "la palanca está dentro de C04 (lado lejano)");
                lever.Interact(player);
                yield return new WaitForSecondsRealtime(0.3f);
                Expect(!shortcut.blocker.activeSelf && s.HasFlag("C_GATE_SHORTCUT"), "la palanca abre el atajo para siempre");
            }

            // Élite opcional (C05): único + desbloqueo de LOOT_C05_FRAGMENT.
            var c05Loot = Find<WorldPickup>(w => w.pickupId == "LOOT_C05_FRAGMENT");
            Expect(c05Loot != null && !c05Loot.IsUnlocked, "LOOT_C05_FRAGMENT bloqueado antes de vencer a SEP_01");
            var elite = Find<UniqueEnemy>(u => u.flagId == "C_ELITE_DEFEATED");
            Expect(elite != null && elite.gameObject.activeSelf, "élite CAP05 en el nicho de los párpados");
            if (elite != null)
            {
                Face(player, Marker("C05") + new Vector3(-6f, 0f, 0f), elite.transform.position);
                yield return Shot("13_elite_nicho", 1.2f);
                elite.GetComponent<Combat.Damageable>().Kill();
                yield return new WaitForSecondsRealtime(0.6f);
                AI.EnemyBrain.ResetAll();
                Expect(s.HasFlag("C_ELITE_DEFEATED") && (!elite.gameObject.activeSelf || elite.GetComponent<Combat.Damageable>().IsDead),
                       "élite vencido: C_ELITE_DEFEATED guardado y no reaparece al descansar");
                Expect(s.Data.fableShards == 1 && s.Data.rewards.Contains("C_ELITE_DEFEATED") && c05Loot != null && c05Loot.IsUnlocked,
                       "élite de C05: +1 Fragmento de Fábula y habilita LOOT_C05_FRAGMENT");
                if (c05Loot != null) c05Loot.CommitCollect(player);
                Expect(Smithing.Count(s.Data, ItemCatalog.CalcifiedFragment) == 1, "LOOT_C05_FRAGMENT entrega Fragmento calcificado ×1");
            }

            // Overlay Loot_P00 restante (escama sonora, daga de vigilia, estoque de vigilia y 2 fragmentos de hierro funerario; cero magia).
            var gp = s.Data.gear;
            int w0 = gp.weapons.Count;
            foreach (var id in new[] { "LOOT_C02_MOTH_SCALE", "LOOT_C03_DAGGER", "LOOT_C03_IRON", "LOOT_C04_RAPIER", "LOOT_CS3_IRON" })
            {
                var wp = Find<WorldPickup>(x => x.pickupId == id);
                Expect(wp != null && !wp.IsCollected, "pickup " + id + " presente en Loot_P00");
                if (wp != null) wp.CommitCollect(player);
            }
            Expect(gp.weapons.Count == w0 + 2 && !gp.items.Contains(GearCatalog.MinorFlame)
                   && Smithing.Count(s.Data, Smithing.Iron) == 2 && Smithing.Count(s.Data, ItemCatalog.ResonantScale) == 1,
                   "Loot_P00 entrega daga, estoque bloqueado, escama sonora y 2 hierros funerarios (cero magia en P00)");
            var rapier = gp.weapons.Find(w => w.defId == GearCatalog.VigilRapier);
            Expect(rapier != null && GearService.AssignSlot(gp, GearService.Strength, true, 1, rapier.guid) && !GearService.AssignSlot(gp, GearService.Strength, true, 0, rapier.guid)
                   && GearService.Notice.Contains("10"), "el estoque de vigilia se guarda en una ranura y muestra su requisito (Fuerza 10) sin obligar a cumplirlo");
            gp.right[1] = GearSave.Unassigned;
            int wBefore = gp.weapons.Count;
            Expect(!PickupService.TryCollect(s.Data, "LOOT_C04_RAPIER", new[] { new PickupGrant { itemId = GearCatalog.VigilRapier, quantity = 1 } }, false, out _) && gp.weapons.Count == wBefore,
                   "un pickup de mundo no se entrega dos veces");

            // Sacristán Ciego (C07): la derrota abre C07→C08, no el rito.
            var bossGate = Find<FlagGate>(g => g.gateId == "C_BOSS_DEFEATED");
            var riteGate = Find<FlagGate>(g => g.gateId == "C_RITE_DONE");
            var boss = Find<BossEncounter>(b => b.fableId == "P00");
            Expect(boss != null && boss.gameObject.activeSelf && bossGate != null && bossGate.blocker.activeSelf && riteGate != null && riteGate.blocker.activeSelf,
                   "Sacristán en la catedral; salidas C07→C08 y C08→C09 cerradas");
            if (boss == null || bossGate == null || riteGate == null) yield break;
            Face(player, Marker("C07") + new Vector3(0f, 0f, -12f), boss.transform.position);
            // B01 con su modelo: la base de la corona a 3,66 m (punta a 4,2 m), hombros a 1,59 m y clips propios.
            // EnemyBrain escala el cuerpo por sizeScale al aparecer: las medidas esperadas se escalan igual.
            var bossBrain = boss.GetComponent<AI.EnemyBrain>();
            float bossK = bossBrain != null ? bossBrain.sizeScale : 1f;
            var b01 = boss.GetComponent<BossClips>();
            var bones = boss.GetComponentsInChildren<Transform>(true);
            var crown = Array.Find(bones, t => t.name == "Crown");
            var shL = Array.Find(bones, t => t.name == "UpperArm.L");
            var shR = Array.Find(bones, t => t.name == "UpperArm.R");
            float crownY = crown != null ? crown.position.y - boss.transform.position.y : 0f;
            float shoulders = shL != null && shR != null ? Vector3.Distance(shL.position, shR.position) : 0f;
            _log.AppendLine("  B01: corona " + crownY.ToString("0.00") + " m, hombros " + shoulders.ToString("0.00") + " m");
            Expect(b01 != null && b01.idle != null && b01.light != null && b01.heavy != null && b01.death != null
                   && Mathf.Abs(crownY - 3.66f * bossK) < 0.2f * bossK && Mathf.Abs(shoulders - 1.59f * bossK) < 0.1f * bossK,
                   "Sacristán con el modelo B01: escala original × sizeScale (corona y hombros) y sus clips");
            yield return Shot("14_sacristan_ciego", 1.4f);
            Expect(b01 != null && (b01.Dominant == b01.idle || b01.Dominant == b01.walk), "B01 en reposo o andando con sus propios clips");
            var b01Skin = b01 != null ? b01.body : null;
            var mat1 = b01Skin != null ? b01Skin.sharedMaterial : null;
            boss.GetComponent<Combat.Damageable>().SetHealth(boss.GetComponent<Combat.Damageable>().maxHealth * 0.45f);
            yield return new WaitForSecondsRealtime(0.3f);
            Expect(b01Skin != null && b01Skin.sharedMaterial == b01.phaseTwoMaterial && mat1 != b01.phaseTwoMaterial,
                   "fase II del Sacristán: máscara agrietada");
            yield return Shot("14b_sacristan_fase2", 0.6f);
            boss.GetComponent<Combat.Damageable>().Kill();
            yield return new WaitForSecondsRealtime(1f);
            var st = FableProgressionService.State("P00");
            Expect(st.bossResolved && !st.conclusionActed && !st.resolutionCommitted && !FableProgressionService.IsUnlocked("P01"),
                   "jefe vencido: bossResolved sin reparar; P01 sigue sellado");
            Expect(!bossGate.blocker.activeSelf && riteGate.blocker.activeSelf, "vencer abre C07→C08; C08→C09 sigue cerrado hasta el rito");
            Expect(SaveService.TryLoad(out var afterBoss) && afterBoss.fables.Exists(f => f.id == "P00" && f.bossResolved && !f.resolutionCommitted)
                   && afterBoss.bosses.Contains("boss_sacristan"), "la derrota se guarda al momento, aparte de la reparación");
            Expect(afterBoss.fableShards == 2 && afterBoss.rewards.Contains("FF_boss_sacristan"), "Sacristán: +1 Fragmento de Fábula, guardado");
            AI.EnemyBrain.ResetAll();
            Expect(!boss.gameObject.activeSelf || boss.GetComponent<Combat.Damageable>().IsDead, "el jefe no reaparece al descansar");

            var bell = FindAnyObjectByType<FableBell>();
            Expect(bell != null, "campana funeraria en el altar (C08)");
            if (bell == null) yield break;
            Face(player, bell.transform.position + new Vector3(0.4f, 0f, -1.8f), bell.transform.position);
            yield return Shot("15_campana_funeraria", 1f);
            bell.Interact(player);
            yield return new WaitForSecondsRealtime(0.5f);
            Expect(st.conclusionActed && !st.resolutionCommitted && !FableProgressionService.IsUnlocked("P01") && !riteGate.blocker.activeSelf,
                   "campana tocada: C09 abierto, reparación aún sin confirmar");

            var exit = Find<FramePortal>(f => f.kind == FramePortal.Kind.ConclusionExit);
            Expect(exit != null && exit.gameObject.activeInHierarchy, "marco de salida visible en C09 tras la campana");
            if (exit == null) yield break;
            Face(player, exit.transform.position + exit.transform.forward * 2.6f, exit.transform.position);
            yield return Shot("16_marco_salida", 1f);
            yield return Travel(() => exit.Interact(player), 6f);
            Expect(Active == FableCatalog.AtriumScene, "cruzar el marco lleva al Atrio (" + Active + ")");
            Expect(st.resolutionCommitted && FableProgressionService.HubUnlocked, "P00 reparado y Atrio desbloqueado");
            Expect(FableProgressionService.IsUnlocked("P01") && !FableProgressionService.IsUnlocked("P02"), "se abre exactamente P01");
            Expect(FableProgressionService.FrameStateOf("P00") == FrameState.Repaired && FableProgressionService.FrameStateOf("P01") == FrameState.Open
                   && FableProgressionService.FrameStateOf("P02") == FrameState.Sealed, "estados de marco: P00 reparado, P01 abierto, P02 sellado");
            player = PlayerController.Instance;
            Expect(player != null && Vector3.Distance(player.transform.position, new Vector3(22f, 0f, 35f)) < 0.6f,
                   "llegada al Atrio en ARRIVAL_P00 (22, 0, 35)");
            yield return Shot("17_atrio_llegada", 6f); yield return Fps("atrio");
            yield return AtriumServices(player, s);

            var p02 = Find<FramePortal>(f => f.kind == FramePortal.Kind.AtriumFrame && f.fableId == "P02");
            p02.Interact(player);
            yield return new WaitForSecondsRealtime(2f);
            Expect(Active == FableCatalog.AtriumScene, "el cuadro sellado P02 no se puede cruzar");

            var p01 = Find<FramePortal>(f => f.kind == FramePortal.Kind.AtriumFrame && f.fableId == "P01");
            Face(player, p01.transform.position + p01.transform.forward * 2.4f, p01.transform.position);
            p01.Interact(player);
            Expect(ChoiceMenu.IsOpen && ChoiceMenu.Body == "Un camino que no llega a su fin.", "inspeccionar P01: «Un camino que no llega a su fin» con la opción Entrar");
            yield return Shot("18_galeria_tierra", 1f);
            ChoiceMenu.Pick(1);
            Expect(Active == FableCatalog.AtriumScene && !ChoiceMenu.IsOpen, "apartarse no cruza");
            yield return Travel(() => { p01.Interact(player); ChoiceMenu.Pick(0); }, 6f);
            player = PlayerController.Instance;
            Expect(Active == "ValleDeLasCampanas" && FableProgressionService.FrameStateOf("P01") == FrameState.InProgress
                   && player != null && Vector3.Distance(player.transform.position, new Vector3(50f, 0f, 25f)) < 0.6f,
                   "entrar en P01: Valle en V00 (50, 0, 25), estado EN CURSO");
            yield return Shot("19_valle_llegada", 1.5f); yield return Fps("valle");
            yield return ValleyLow(player, s);
            player = PlayerController.Instance;
            Expect(!FableProgressionService.CommitResolution("P01") && !FableProgressionService.IsUnlocked("P02"),
                   "P01 sin jefe ni cuerda no se repara; P02 sigue sellado");

            var ret = Find<FramePortal>(f => f.kind == FramePortal.Kind.ReturnThreshold);
            yield return Travel(() => ret.Interact(player), 6f);
            player = PlayerController.Instance;
            Expect(Active == FableCatalog.AtriumScene && player != null && Vector3.Distance(player.transform.position, new Vector3(72f, 0f, 29f)) < 0.6f,
                   "umbral de retorno: Atrio en ARRIVAL_P01 (72, 0, 29)");

            // Revisitar P00: aparece en C09, el jefe sigue vencido y salir de nuevo no duplica el sello.
            var p00 = Find<FramePortal>(f => f.kind == FramePortal.Kind.AtriumFrame && f.fableId == "P00");
            yield return Travel(() => { p00.Interact(player); ChoiceMenu.Pick(0); }, 6f);
            player = PlayerController.Instance;
            var bossAgain = Find<BossEncounter>(b => b.fableId == "P00");
            Expect(Active == "SilentChapel" && (bossAgain == null || !bossAgain.gameObject.activeSelf), "revisitar la Capilla: el jefe no vuelve");
            Expect(player != null && Vector3.Distance(player.transform.position, new Vector3(140f, 4f, 380f)) < 0.6f, "revisita: llegada en C09 (140, 4, 380)");
            yield return Shot("20_capilla_revisitada", 1f);
            var exit2 = Find<FramePortal>(f => f.kind == FramePortal.Kind.ConclusionExit);
            yield return Travel(() => exit2.Interact(player), 6f);
            var d = GameSession.Instance.Data;
            Expect(Active == FableCatalog.AtriumScene && d.fables.FindAll(f => f.id == "P00").Count == 1
                   && d.bosses.FindAll(b => b == "boss_sacristan").Count == 1 && !FableProgressionService.IsUnlocked("P02"),
                   "volver a salir de P00 no duplica sello ni jefe ni abre P02");
            Expect(SaveService.TryLoad(out var saved) && saved.version == SaveData.CurrentVersion && saved.hubUnlocked
                   && saved.fables.Exists(f => f.id == "P00" && f.resolutionCommitted), "guardar y cargar conserva Atrio y reparación");

            // Bloque F: P01 de verdad (torre, Rey, cuerda, marco final); luego P02 se presenta una sola vez y no se cruza.
            player = PlayerController.Instance;
            var p01b = Find<FramePortal>(f => f.kind == FramePortal.Kind.AtriumFrame && f.fableId == "P01");
            yield return Travel(() => { p01b.Interact(player); ChoiceMenu.Pick(0); }, 6f);
            player = PlayerController.Instance;
            if (player == null || Active != "ValleDeLasCampanas") { Expect(false, "volver a entrar en P01"); yield break; }
            yield return ValleyHigh(player, s);
            Expect(FableProgressionService.PendingPresentation("P02"), "P02 elegible tras P01, presentación pendiente");
            var finalFrame = Find<FramePortal>(f => f.kind == FramePortal.Kind.ReturnThreshold && Vector3.Distance(f.transform.position, Marker("V_RETURN_FINAL")) < 3f);
            Expect(finalFrame != null, "marco final de P01 en V12");
            if (finalFrame == null) yield break;
            Face(player, finalFrame.transform.position + finalFrame.transform.forward * 2.4f, finalFrame.transform.position);
            yield return Shot("43_marco_final", 1f);
            yield return Travel(() => finalFrame.Interact(player), 9f);
            player = PlayerController.Instance;
            Expect(Active == FableCatalog.AtriumScene && player != null && Vector3.Distance(player.transform.position, new Vector3(72f, 0f, 29f)) < 0.6f,
                   "marco final → Atrio en ARRIVAL_P01 (72, 0, 29)");
            int osrics = 0;
            foreach (var n in FindObjectsByType<DialogueNPC>(FindObjectsSortMode.None)) if (n.displayName == "Osric") osrics++;
            Expect(osrics == 1, "Osric invitado aparece en el patio del Atrio, una sola vez");
            Expect(!FableProgressionService.PendingPresentation("P02") && FableProgressionService.State("P02").presentationShown,
                   "al llegar al Atrio se presenta la apertura de P02");
            Expect(GameObject.Find("VelaNueva") != null, "con P01 reparado se enciende una vela nueva en la mesa");
            var maevraBack = FindAnyObjectByType<Maevra>();
            player = PlayerController.Instance;
            if (maevraBack != null && player != null)
            {
                maevraBack.Interact(player);
                bool r1 = ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("Has vuelto");
                ChoiceMenu.Pick(0);
                Expect(r1 && ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("árboles"), "Maevra al volver de P01: «Has vuelto…» y «…lo que dicen los árboles»");
                ChoiceMenu.Pick(2);
            }
            var bookBack = FindAnyObjectByType<MarginBook>();
            Expect(bookBack != null && MarginBook.Page(4).Contains("¿Quién dio la orden?") && MarginBook.Page(0).Contains("P01 · Valle de las Campanas — reparada"),
                   "libro tras P01: sello de P01 y la pregunta «¿Quién dio la orden?» sin respuesta");
            p02 = Find<FramePortal>(f => f.kind == FramePortal.Kind.AtriumFrame && f.fableId == "P02");
            player = PlayerController.Instance;
            p02.Interact(player);
            yield return Shot("21_p02_fin_capitulo", 1.2f);
            Expect(Active == FableCatalog.AtriumScene, "P02 abierto muestra «Fin del capítulo disponible» y no se cruza");
        }

        /// <summary>Bloque D: Maevra, libro de la Mesa, forja sin herrero, Nym y el muñeco del patio.</summary>
        IEnumerator AtriumServices(PlayerController player, GameSession s)
        {
            Expect(GameObject.Find("VelaNueva") == null, "vela nueva apagada antes de reparar P01");
            var maevra = FindAnyObjectByType<Maevra>();
            Expect(maevra != null && !s.HasFlag(Maevra.Greeted), "Maevra junto a la mesa, aún sin hablar");
            if (maevra != null)
            {
                Face(player, maevra.transform.position + new Vector3(-1.5f, 0f, -3.5f), maevra.transform.position);
                yield return new WaitForSecondsRealtime(0.6f);
                Expect(s.HasFlag(Maevra.Greeted), "a menos de 5 m Maevra dice su primera línea");
                yield return Shot("17a_maevra", 0.6f);
                maevra.Interact(player);
                Expect(ChoiceMenu.IsOpen && ChoiceMenu.Options.Length == 3, "Interactuar: tres respuestas silenciosas");
                yield return Shot("17b_maevra_opciones", 0.6f);
                ChoiceMenu.Pick(-1);
                Expect(!ChoiceMenu.IsOpen && InputRouter.GameplayEnabled && !s.HasFlag(Maevra.PortalsReal), "cerrar el diálogo no encierra; la línea esencial se repite");
                maevra.Interact(player);
                ChoiceMenu.Pick(2);
                Expect(ChoiceMenu.IsOpen && s.HasFlag(Maevra.PortalsReal), "cualquier respuesta lleva a M02 y registra K_PORTALS_REAL");
                ChoiceMenu.Pick(0);
                ChoiceMenu.Pick(0);
                Expect(ChoiceMenu.IsOpen && ChoiceMenu.Body.Contains("pertenece"), "pregunta opcional: «¿Mi nombre?»");
                ChoiceMenu.Pick(2);
                Expect(!ChoiceMenu.IsOpen, "despedirse cierra el diálogo");
            }

            var log = Find<Inscription>(i => i.title == "Libro de testimonios");
            if (log != null) log.Interact(player);
            var book = FindAnyObjectByType<MarginBook>();
            Expect(book != null, "libro en la Mesa");
            if (book != null)
            {
                Face(player, book.transform.position + new Vector3(-1.7f, -1.1f, 0f), book.transform.position);
                book.Interact(player);
                string page = ChoiceMenu.Body ?? "";
                Expect(page.Contains("P00 · Capilla del Silencio — reparada") && page.Contains("P01 · Valle de las Campanas — abierta")
                       && page.Contains("P02–P09") && !page.Contains("Bosque"), "libro · Fábulas: P00 reparada, P01 abierta, P02–P09 sellados sin nombre");
                yield return Shot("17c_libro", 0.6f);
                ChoiceMenu.Pick(1);
                Expect(ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("Libro de testimonios") && !ChoiceMenu.Body.Contains("Códice"),
                       "libro · Testimonios: solo los registros leídos");
                ChoiceMenu.Pick(2);
                Expect(ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("Sacristán Ciego") && ChoiceMenu.Body.Contains("párpados"), "libro · Criaturas: jefe y élite vencidos");
                ChoiceMenu.Pick(5);
            }

            var forge = FindAnyObjectByType<Forge>();
            Expect(forge != null, "forja menor sin herrero");
            if (forge != null)
            {
                if (s.Echoes < forge.cost) s.AddEchoes(forge.cost);
                if (Smithing.Count(s.Data, Smithing.Iron) < 2) Smithing.GrantMaterials(s.Data, "QA_FORJA", Smithing.Iron, 2);
                int before = s.Echoes;
                float mul = player.Hitbox.damageMultiplier;
                Face(player, forge.transform.position + new Vector3(-1.8f, 0f, -0.6f), forge.transform.position);
                forge.Interact(player);
                yield return Shot("17d_forja", 0.6f);
                ChoiceMenu.Pick(0);
                Expect(s.HasFlag(Forge.WeaponPlusOne) && s.Echoes == before - forge.cost && Mathf.Approximately(player.Hitbox.damageMultiplier, mul * Forge.Bonus),
                       "forjar +1: −150 ecos y daño ×1,15 (mejora del arma derecha)");
                forge.Interact(player);
                Expect(ChoiceMenu.IsOpen && ChoiceMenu.Body.Contains("+2") && ChoiceMenu.Body.Contains("tienes 0"), "la forja ofrece +2 con su receta y lo que falta");
                int echoesNow = s.Echoes;
                ChoiceMenu.Pick(0);
                Expect(s.Data.gear.Weapon(s.Data.gear.RightEntry).upgrade == 1 && s.Echoes == echoesNow, "sin materiales, +2 no se forja ni cobra");
            }

            var nym = Find<Merchant>(m => m.displayName == "Nym");
            Expect(nym != null && Vector3.Distance(nym.transform.position, Marker("NYM")) < 3f, "Nym en la forja menor");

            var dummy = FindAnyObjectByType<TrainingDummy>();
            Expect(dummy != null, "muñeco en el patio");
            if (dummy != null)
            {
                var dmg = dummy.GetComponent<Combat.Damageable>();
                int e0 = s.Echoes;
                dmg.ApplyDamage(new Combat.DamageInfo { Amount = 500f, Direction = Vector3.forward, HitPoint = dmg.Center });
                Expect(!dmg.IsDead && dmg.Health01 >= 0.999f && s.Echoes == e0, "muñeco del patio: aguanta y no da ecos");
            }
        }

        /// <summary>Bloque E: título, Osric, insignia y aldeana, ciclo de la procesión y campanillas, campos, ovejas y puente.</summary>
        IEnumerator ValleyLow(PlayerController player, GameSession s)
        {
            Expect(s.HasFlag("V_INTRO"), "título «Valle de las Campanas» en la primera llegada");

            var osric = Find<DialogueNPC>(n => n.displayName == "Osric");
            Expect(osric != null, "Osric junto al mojón (V01)");
            if (osric != null)
            {
                Face(player, osric.transform.position + osric.transform.forward * 2f, osric.transform.position);
                osric.Interact(player);
                Expect(ChoiceMenu.IsOpen && ChoiceMenu.Options.Length == 4 && s.HasFlag("OSRIC_MET"), "Osric: O01 y tres preguntas");
                yield return Shot("19a_osric", 0.6f);
                ChoiceMenu.Pick(0);
                Expect(ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("rey prometió") && s.HasFlag("K_OSRIC_ROAD"), "«¿La campana?» → O02 y testimonio K_OSRIC_ROAD");
                ChoiceMenu.Pick(3);
                Expect(!ChoiceMenu.IsOpen, "despedirse de Osric");
            }

            // Fase F: hallazgos de P01 (cofre de V04, colosal y piedra de la torre, núcleo y nido de la serpiente).
            int ff0 = s.Data.fableShards;
            foreach (var id in new[] { "V_CHEST_V04", "F_P01_COLOSSAL", "F_P01_CORE", "F_P01_NEST" })
            {
                var r = Find<Relic>(x => x.relicId == id);
                Expect(r != null, "hallazgo " + id + " en P01");
                if (r != null) r.Interact(player);
            }
            Expect(s.Data.fableShards == ff0 + 2 && Smithing.Count(s.Data, Smithing.Stone) == 3 && Smithing.Count(s.Data, Smithing.Core) == 1
                   && s.Data.gear.weapons.Exists(w => w.defId == "MANDOBLE_RUDIMENTARIO"),
                   "P01 entrega 2 FF (cofre y nido), 3 piedras, el núcleo y un colosal bloqueado");

            var token = Find<Relic>(r => r.relicId == "V_TOKEN_PICKED");
            var villager = Find<DialogueNPC>(n => n.displayName == "Aldeana");
            Expect(token != null && villager != null, "insignia en V03 y aldeana en la plaza");
            if (token != null && villager != null)
            {
                villager.Interact(player);
                Expect(ChoiceMenu.Options.Length == 3, "sin la insignia no se puede mencionar la marca");
                ChoiceMenu.Pick(-1);
                token.Interact(player);
                int e0 = s.Echoes;
                villager.Interact(player);
                Expect(ChoiceMenu.Options.Length == 4, "con la insignia aparece «He visto una marca igual»");
                ChoiceMenu.Pick(1);
                Expect(s.HasFlag("V_TOKEN_SHOWN") && s.Echoes == e0 + 60 && ChoiceMenu.Options.Length == 3, "mostrarla: A04, 60 ecos una sola vez");
                ChoiceMenu.Pick(-1);
            }

            var proc = FindAnyObjectByType<Procession>();
            var gateBell = Find<LocalBell>(b => b.flagId == "V_GATE_FIELD");
            var fieldGate = Find<FlagGate>(g => g.gateId == "V_GATE_FIELD");
            Expect(proc != null && gateBell != null && fieldGate != null && fieldGate.blocker.activeSelf, "procesión en V03, campanilla y reja de los campos cerrada");
            if (proc != null && gateBell != null && fieldGate != null)
            {
                var hostile = proc.pilgrims[0];
                Expect(!proc.Active && hostile.Held, "antes de llegar, los peregrinos rezan");
                Face(player, new Vector3(117, 3, 106), hostile.transform.position); // tramo protegido, ya dentro de V03
                yield return new WaitForSecondsRealtime(0.4f);
                Expect(proc.Active && proc.Current == Procession.Phase.Prayer, "al entrar empieza el ciclo en ORACIÓN");
                yield return Shot("19b_procesion_oracion", 1.3f);
                Expect(proc.Current == Procession.Phase.Warn, "toque de demostración: AVISO");
                yield return new WaitForSecondsRealtime(1.4f);
                Expect(proc.Current == Procession.Phase.March && !hostile.Held, "MARCHA: los hostiles vuelven a cazar");
                gateBell.Ring();
                Expect(proc.Current == Procession.Phase.Prayer && hostile.Held && s.HasFlag("V_GATE_FIELD"), "campanilla: fuerza ORACIÓN y abre la reja para siempre");
                yield return new WaitForSecondsRealtime(0.2f);
                Expect(!fieldGate.blocker.activeSelf, "reja de los campos abierta");
                Expect(!gateBell.CanInteract(player), "la campanilla tiene enfriamiento");
            }

            var fieldBell = Find<LocalBell>(b => b.movers.Length == 2);
            Expect(fieldBell != null, "campana de campo en V04");
            if (fieldBell != null)
            {
                var serpent = fieldBell.movers[1];
                float d0 = Vector3.Distance(serpent.transform.position, fieldBell.moveTo[1]);
                fieldBell.Ring();
                Expect(fieldBell.movers[0].Held && serpent.Held, "campana de campo: atrae al peregrino y retira a la serpiente");
                yield return new WaitForSecondsRealtime(1.5f);
                Expect(Vector3.Distance(serpent.transform.position, fieldBell.moveTo[1]) < d0 - 1f, "la serpiente camina hacia su nido");
            }

            var pastoral = Find<LocalBell>(b => b.callsSheep);
            Expect(pastoral != null && Sheep.All.Count == 3, "campana pastoral y tres ovejas");
            if (pastoral != null)
            {
                int e1 = s.Echoes;
                foreach (var sh in Sheep.All) sh.speed = 30f; // acelera la caminata solo para la prueba
                Face(player, new Vector3(70, 3, 158), new Vector3(70, 3, 165));
                pastoral.Ring();
                yield return Shot("19c_ovejas", 2.5f);
                Expect(Sheep.All.TrueForAll(sh => sh.Home) && s.HasFlag(Sheep.Reunited) && s.Echoes == e1 + 100, "las tres ovejas en el cercado: 100 ecos y SHEEP_REUNITED");
                yield return new WaitForSecondsRealtime(3.2f);
                pastoral.Ring();
                yield return new WaitForSecondsRealtime(0.3f);
                Expect(s.Echoes == e1 + 100, "volver a tocar no repite el premio");
            }

            var bridgeLever = Find<FlagSwitch>(w => w.flagId == "V_BRIDGE_OPEN");
            var bridge = Find<FlagGate>(g => g.gateId == "V_BRIDGE_OPEN");
            Expect(bridgeLever != null && bridge != null && bridge.blocker.activeSelf, "puente V06 cerrado con su palanca en el molino");
            if (bridgeLever != null && bridge != null)
            {
                bridgeLever.Interact(player);
                yield return new WaitForSecondsRealtime(0.2f);
                Expect(!bridge.blocker.activeSelf, "la palanca baja el puente al refugio");
            }
            Expect(PlayerController.Instance != null && !PlayerController.Instance.Vitals.IsDead && !HUDMessages.DeathShown, "el recorrido del Valle no mata al jugador");
            Expect(MarginBook.Page(3).Contains("Osric") && MarginBook.Page(1).Contains("Osric"), "el libro registra a Osric y su testimonio");
            AI.EnemyBrain.ResetAll();
        }

        /// <summary>Bloque F: campana de T2, ascensor, archivo, Rey con su llamada y las campanas, cuerda, mecanismo menor y revisita.</summary>
        IEnumerator ValleyHigh(PlayerController player, GameSession s)
        {
            var towerBell = Find<LocalBell>(b => b.flagId == "V_TOWER_GATE");
            var towerGate = Find<FlagGate>(g => g.gateId == "V_TOWER_GATE");
            Expect(towerBell != null && towerGate != null && towerGate.blocker.activeSelf, "campana de T2 y pasarela T3→V09 cerrada");
            if (towerBell != null && towerGate != null)
            {
                Face(player, towerBell.transform.position + new Vector3(-1.8f, 0f, 0.6f), towerBell.transform.position);
                yield return Shot("40_torre_t2", 1f);
                towerBell.Ring();
                yield return new WaitForSecondsRealtime(0.2f);
                Expect(s.HasFlag("V_TOWER_GATE") && !towerGate.blocker.activeSelf, "la campana de T2 abre la pasarela para siempre");
            }
            var liftLever = Find<FlagSwitch>(w => w.flagId == "V_LIFT_OPEN");
            Expect(liftLever != null && FindAnyObjectByType<Lift>() != null && !s.HasFlag("V_LIFT_OPEN"), "ascensor detenido con su palanca en T3");
            if (liftLever != null)
            {
                liftLever.Interact(player);
                Expect(s.HasFlag("V_LIFT_OPEN"), "la palanca de T3 habilita el ascensor");
            }
            var crown = Find<Inscription>(i => i.title == "Orden de la corona");
            if (crown != null) crown.Interact(player);
            Expect(crown != null && MarginBook.Page(0).Contains("la corona exige"), "P01-L01 en T1 y el hecho en el libro");

            var king = Find<BossEncounter>(b => b.fableId == "P01");
            var rite = king != null ? king.GetComponent<KingRite>() : null;
            var bossGate = Find<FlagGate>(g => g.gateId == "V_BOSS_DEFEATED");
            var rope = Find<FableBell>(b => b.fableId == "P01");
            var ropeGate = Find<FlagGate>(g => g.gateId == "V_ROPE_RELEASED");
            Expect(king != null && rite != null && bossGate != null && rope != null && ropeGate != null && bossGate.blocker.activeSelf && ropeGate.blocker.activeSelf,
                   "Rey en el Patio de la Corona; cuerda y marco final cerrados");
            if (king == null || rite == null || bossGate == null || rope == null || ropeGate == null) yield break;
            rope.Interact(player);
            Expect(!FableProgressionService.State("P01").conclusionActed, "la cuerda no se suelta con el Rey en pie");
            Face(player, new Vector3(304, 12, 282), king.transform.position);
            yield return new WaitForSecondsRealtime(0.5f);
            Expect(BossEncounter.Engaged == king, "entrar en el patio inicia el encuentro");
            yield return Shot("41_rey_peregrinos", 1f);
            if (!rite.Calling) rite.BeginCall();
            Expect(rite.Calling, "KING_CALL: la corona tintinea");
            var bellA = Find<KingBell>(b => Vector3.Distance(b.transform.position, Marker("BELL_A")) < 1f);
            Expect(bellA != null, "campana BELL_A junto al patio");
            if (bellA != null) bellA.Interact(player);
            Expect(!rite.Calling && rite.ActiveAdds == 0 && !rite.BellReady, "BELL_A durante la llamada la cancela y tambalea al Rey; las campanas esperan");
            rite.BeginCall();
            yield return new WaitForSecondsRealtime(1.8f);
            Expect(rite.ActiveAdds == 2, "llamada sin interrumpir: dos peregrinos convocados");
            king.GetComponent<Combat.Damageable>().Kill();
            yield return new WaitForSecondsRealtime(1f);
            var st = FableProgressionService.State("P01");
            Expect(st.bossResolved && !st.resolutionCommitted && rite.ActiveAdds == 0 && !bossGate.blocker.activeSelf && ropeGate.blocker.activeSelf,
                   "Rey vencido: los convocados se retiran, se abre el paso a la cuerda; P01 aún sin reparar");
            Expect(s.Data.rewards.Contains("FF_boss_pilgrim_king") && s.Data.fableShards >= 2, "Rey: +2 Fragmentos de Fábula");
            // 13.I: guardar y cargar entre el Rey y la cuerda.
            s.Save();
            s.LoadGame();
            st = FableProgressionService.State("P01");
            Expect(st.bossResolved && !st.resolutionCommitted && !FableProgressionService.PendingPresentation("P02") && !FableProgressionService.IsUnlocked("P02"),
                   "guardar y cargar tras el Rey y antes de la cuerda: Rey vencido, sin sello ni P02");

            Face(player, rope.transform.position + new Vector3(0f, 0f, -2.2f), rope.transform.position);
            rope.Interact(player);
            yield return new WaitForSecondsRealtime(0.4f);
            Expect(st.conclusionActed && st.resolutionCommitted && !ropeGate.blocker.activeSelf && !rope.passageWall.activeSelf
                   && FableProgressionService.Flag("V_ROPE_RELEASED") && FableProgressionService.Flag("V_BOSS_DEFEATED"),
                   "liberar la cuerda: conclusión y reparación de P01 en el mismo paso; V12 abierto");
            int echoesAfterRope = s.Echoes;
            rope.Interact(player);
            yield return new WaitForSecondsRealtime(0.2f);
            Expect(s.Echoes == echoesAfterRope && FableProgressionService.State("P01").resolutionCommitted, "repetir la cuerda no da nada otra vez");
            // 13.I: cerrar el juego tras la cuerda y antes de volver.
            s.Save();
            s.LoadGame();
            st = FableProgressionService.State("P01");
            Expect(st.resolutionCommitted && FableProgressionService.PendingPresentation("P02"),
                   "guardar y cargar tras la cuerda: P01 reparado y la presentación de P02 sigue pendiente");
            yield return Shot("42_cuerda_liberada", 1.2f);
            Expect(MarginBook.Page(0).Contains("campana real dirigía"), "el libro registra P01-FACT");
            var proc = FindAnyObjectByType<Procession>();
            Expect(proc != null && proc.pilgrims[0].Held && !proc.Active, "con P01 reparado la procesión de V03 se queda en oración");

            var keep = Find<DialogueNPC>(n => n.displayName == "Mecanismo menor");
            if (keep != null)
            {
                keep.Interact(player);
                Expect(ChoiceMenu.IsOpen && ChoiceMenu.Options.Length == 2, "mecanismo menor: opción de dejar una campana");
                ChoiceMenu.Pick(0);
                Expect(s.HasFlag("BELL_KEEP_RITE"), "dejar la campana de vigilia pone BELL_KEEP_RITE");
                ChoiceMenu.Pick(-1);
            }
            else Expect(false, "mecanismo menor en V11");

            var osric = Find<DialogueNPC>(n => n.displayName == "Osric");
            if (osric != null)
            {
                osric.Interact(player);
                Expect(ChoiceMenu.Body != null && ChoiceMenu.Body.Contains("viento") && ChoiceMenu.Options[0] == "¿Vienes al Atrio?", "Osric tras reparar: nueva línea e invitación");
                ChoiceMenu.Pick(0);
                Expect(s.HasFlag("OSRIC_INVITED"), "invitar a Osric pone OSRIC_INVITED");
                ChoiceMenu.Pick(-1);
                yield return new WaitForSecondsRealtime(0.2f);
                Expect(!osric.gameObject.activeInHierarchy, "Osric invitado deja el Valle");
            }
            else Expect(false, "Osric en V01 al volver");

            // 13.D: muerte, depósito de Ecos y segunda muerte (lógica de partida, sin matar al jugador del recorrido).
            int e0 = s.Echoes, lvl = s.Data.progression.level;
            Vector3 at = player.transform.position;
            s.OnPlayerDeath(at);
            Expect(s.Echoes == 0 && s.Data.hasRemnant && s.Data.remnantEchoes == e0, "muerte: los Ecos quedan en el suelo");
            int got = s.CollectRemnant(), again = s.CollectRemnant();
            Expect(got == e0 && again == 0 && s.Echoes == e0 && s.Data.progression.level == lvl
                   && FableProgressionService.State("P00").resolutionCommitted && FableProgressionService.State("P01").resolutionCommitted,
                   "Ecos recuperables una sola vez; no se pierden sellos ni nivel");
            s.AddEchoes(-s.Echoes + 40);
            s.OnPlayerDeath(at);
            s.AddEchoes(10);
            s.OnPlayerDeath(at);
            Expect(s.Data.hasRemnant && s.Data.remnantEchoes == 10, "una segunda muerte sustituye el depósito anterior");
            s.CollectRemnant();
            s.AddEchoes(-s.Echoes + e0);
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            DumpDevices("título");
            Loc.Seen = new HashSet<string>();
            _log.AppendLine("hardware: " + SystemInfo.processorType + " | " + SystemInfo.graphicsDeviceName + " | "
                            + SystemInfo.systemMemorySize + " MB | " + Screen.width + "×" + Screen.height + " | vSync " + QualitySettings.vSyncCount);
            yield return Shot("01_titulo", 1.5f);
            yield return MenuStudy();
            GearStudy();

            // Nueva partida real: el prólogo empieza y, al saltarlo, la partida arranca en la cripta.
            var title = FindAnyObjectByType<TitleScreen>();
            title.PlayIntro(true);
            yield return new WaitForSecondsRealtime(4f);
            title.EndIntro();
            yield return new WaitForSecondsRealtime(0.9f);
            Expect(SceneTransition.ShownCaption == "Capilla del Silencio · Allí abajo, una campana espera.", "pantalla de carga con lugar y estado");
            yield return Shot("01h_carga_capilla", 0f);
            yield return Shot("02_cripta_despertar", 4f);
            Expect(Active == "SilentChapel", "saltar el prólogo de una partida nueva lleva a la cripta");
            CryptAwakening.Instance?.FinalizeAwakening();
            yield return Fps("cripta");
            DumpDevices("cripta");
            InputDeviceTracker.DebugForce(ControlScheme.Gamepad);
            yield return Shot("03_cripta_mando_ps4", 0.8f);

            var player = PlayerController.Instance;
            Expect(player != null && Vector3.Distance(player.transform.position, new Vector3(108f, -10f, 15f)) < 0.6f,
                   "nueva partida: aparece en la cripta C00 (108, −10, 15)");

            // Primer santuario (S1, Claustro): prompt, menú y progresión.
            var shrine = Find<Shrine>(x => x.shrineId == "SANT_C_01");
            Expect(shrine != null, "santuario SANT_C_01 en el Claustro");
            if (shrine != null && player != null)
            {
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

            if (player != null)
            {
                // Estudio en el Claustro sin enemigos alrededor.
                foreach (var e in FindObjectsByType<AI.EnemyBrain>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
                GameSession.Instance.SetFlag("C_SHIELD"); // el estudio de animación incluye el parry
                player.Motor.Teleport(Studio + new Vector3(0f, 0f, -9f), Quaternion.identity);
                PlayerCamera.Instance?.SnapBehindTarget();
                yield return Shot("06_claustro", 1.5f);

                var eyesCam = PlayerCamera.Instance;
                var eyesRoot = FindAnyObjectByType<SkyEyes>();
                Expect(eyesRoot != null && eyesRoot.eyes.Length > 0, "ojos del cielo sobre la Capilla");
                if (eyesCam != null && eyesRoot != null && eyesRoot.eyes.Length > 0)
                {
                    var eyeMat = eyesRoot.eyes[0].sharedMaterial;
                    Expect(eyeMat != null && eyeMat.shader.name == "HollowFable/SkyEyeArt" && eyeMat.GetTexture("_IrisTex") != null,
                           "ojos del cielo con la cuenca y el iris pintados");
                    eyesCam.enabled = false;
                    var eye = eyesRoot.eyes[0].transform.position;
                    eyesCam.transform.position = player.transform.position + new Vector3(0f, 1.2f, -5f);
                    eyesCam.transform.rotation = Quaternion.LookRotation(eye - eyesCam.transform.position);
                    yield return Shot("07_ojos_cielo", 1.5f);
                    eyesCam.enabled = true;
                    eyesCam.SnapBehindTarget();
                }

                yield return UiStudy(player);
                yield return AnimStudy(player);
            }

            // El recorrido empieza de cero, sin lo que han tocado los estudios.
            GameSession.Instance.NewGame();
            yield return Travel(() => SceneTransition.Load("SilentChapel", "default"), 4.5f);
            yield return FableTour();

            // Bloque G: textos mostrados sin inglés y palabras que el canon reserva.
            var missing = new List<string>();
            foreach (var es in Loc.Seen)
                if (!Loc.Has(es) && System.Text.RegularExpressions.Regex.IsMatch(es, "[a-záéíóúñ]{3}") && !Composed(es)) missing.Add(es);
            missing.Sort();
            foreach (var m in missing) _log.AppendLine("  sin inglés: " + m);
            Expect(missing.Count == 0, "todos los textos mostrados en el recorrido tienen inglés (" + Loc.Seen.Count + " vistos)");
            string[] reserved = { "Aurelian", "Mórrava", "Morrava", "Cofradía", "Brotherhood" };
            var enText = Resources.Load<TextAsset>("Localization/en").text;
            var leaks = new List<string>();
            foreach (var w in reserved)
            {
                if (enText.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) leaks.Add("en.txt: " + w);
                foreach (var es in Loc.Seen) if (es.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) leaks.Add(w + " en «" + es + "»");
            }
            foreach (var l in leaks) _log.AppendLine("  spoiler: " + l);
            Expect(leaks.Count == 0, "sin nombres reservados por el canon en textos mostrados ni en en.txt");

            _log.Insert(0, "errores: " + _errors + "\n");
            File.WriteAllText(Path.Combine(Directory, "log.txt"), _log.ToString());
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
