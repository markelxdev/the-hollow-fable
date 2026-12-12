using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowFable.Input
{
    /// <summary>
    /// Servicio central de entrada (InputRouter en la arquitectura técnica).
    /// Las acciones se definen en código para que funcionen en cualquier escena.
    ///
    /// Grupos de bindings:
    ///   - "Keyboard&amp;Mouse": teclado + ratón
    ///   - "Gamepad": cualquier mando (se muestra siempre con glifos de PS4)
    ///
    /// Mapas:
    ///   - Player: acciones de juego. Se desactiva con <see cref="SetGameplayEnabled"/> en menús.
    ///   - UI: navegación de menús (siempre activo).
    /// </summary>
    public static class InputRouter
    {
        public const string KeyboardMouseGroup = "Keyboard&Mouse";
        public const string GamepadGroup = "Gamepad";

        static InputActionMap _player, _ui;
        static InputAction _move, _look, _dodge, _lightAttack, _heavyAttack, _parry, _heal, _interact, _lockOn, _toggleControls;
        static InputAction _navigate, _submit, _cancel, _pause;

        public static InputActionMap PlayerMap { get { EnsureCreated(); return _player; } }
        public static InputActionMap UIMap { get { EnsureCreated(); return _ui; } }

        /// <summary>WASD / Stick izquierdo.</summary>
        public static InputAction Move { get { EnsureCreated(); return _move; } }
        /// <summary>Ratón / Stick derecho.</summary>
        public static InputAction Look { get { EnsureCreated(); return _look; } }
        /// <summary>Espacio / ✕. Tocar = esquivar, mantener = correr.</summary>
        public static InputAction Dodge { get { EnsureCreated(); return _dodge; } }
        /// <summary>Clic izquierdo / R1.</summary>
        public static InputAction LightAttack { get { EnsureCreated(); return _lightAttack; } }
        /// <summary>Clic derecho / R2.</summary>
        public static InputAction HeavyAttack { get { EnsureCreated(); return _heavyAttack; } }
        /// <summary>Q / L2.</summary>
        public static InputAction Parry { get { EnsureCreated(); return _parry; } }
        /// <summary>R / Cuadrado. Curación comprometida (frasco).</summary>
        public static InputAction Heal { get { EnsureCreated(); return _heal; } }
        /// <summary>E / Triángulo.</summary>
        public static InputAction Interact { get { EnsureCreated(); return _interact; } }
        /// <summary>Botón central / R3.</summary>
        public static InputAction LockOn { get { EnsureCreated(); return _lockOn; } }
        /// <summary>F1 / SHARE: mostrar u ocultar el panel de controles.</summary>
        public static InputAction ToggleControls { get { EnsureCreated(); return _toggleControls; } }

        /// <summary>Flechas, WASD / Cruceta, stick izquierdo.</summary>
        public static InputAction Navigate { get { EnsureCreated(); return _navigate; } }
        /// <summary>Intro, Espacio / ✕.</summary>
        public static InputAction Submit { get { EnsureCreated(); return _submit; } }
        /// <summary>Esc / Círculo.</summary>
        public static InputAction Cancel { get { EnsureCreated(); return _cancel; } }
        /// <summary>Pausa: OPTIONS en el mando, Esc en teclado.</summary>
        public static InputAction Pause { get { EnsureCreated(); return _pause; } }

        public static bool GameplayEnabled => PlayerMap.enabled;

        /// <summary>Activa o bloquea las acciones de juego (menús, transiciones, muerte).</summary>
        public static void SetGameplayEnabled(bool enabled)
        {
            EnsureCreated();
            if (enabled) _player.Enable();
            else _player.Disable();
            // ToggleControls debe seguir funcionando en menús.
            _toggleControls.Enable();
        }

        // Soporte para "Enter Play Mode Options" sin recarga de dominio.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _player?.Dispose();
            _ui?.Dispose();
            _player = _ui = null;
            _move = _look = _dodge = _lightAttack = _heavyAttack = _parry = _heal = _interact = _lockOn = _toggleControls = null;
            _navigate = _submit = _cancel = _pause = null;
        }

        static void EnsureCreated()
        {
            if (_player != null) return;

            const string kbm = KeyboardMouseGroup;
            const string pad = GamepadGroup;

            // ---------------------------------------------------------- Player
            _player = new InputActionMap("Player");

            _move = _player.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", groups: kbm)
                .With("Left", "<Keyboard>/a", groups: kbm)
                .With("Down", "<Keyboard>/s", groups: kbm)
                .With("Right", "<Keyboard>/d", groups: kbm);
            _move.AddBinding("<Gamepad>/leftStick", groups: pad);

            _look = _player.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            _look.AddBinding("<Mouse>/delta", groups: kbm);
            _look.AddBinding("<Gamepad>/rightStick", groups: pad);

            _dodge = Button(_player, "Dodge", "<Keyboard>/space", "<Gamepad>/buttonSouth");            // ✕
            _lightAttack = Button(_player, "LightAttack", "<Mouse>/leftButton", "<Gamepad>/rightShoulder"); // R1
            _heavyAttack = Button(_player, "HeavyAttack", "<Mouse>/rightButton", "<Gamepad>/rightTrigger"); // R2
            _parry = Button(_player, "Parry", "<Keyboard>/q", "<Gamepad>/leftTrigger");                // L2
            _heal = Button(_player, "Heal", "<Keyboard>/r", "<Gamepad>/buttonWest");                   // Cuadrado
            _interact = Button(_player, "Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");          // Triángulo
            _lockOn = Button(_player, "LockOn", "<Mouse>/middleButton", "<Gamepad>/rightStickPress");  // R3

            // --------------------------------------------------------------- UI
            _ui = new InputActionMap("UI");

            _navigate = _ui.AddAction("Navigate", InputActionType.Value, expectedControlLayout: "Vector2");
            _navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", groups: kbm)
                .With("Left", "<Keyboard>/leftArrow", groups: kbm)
                .With("Down", "<Keyboard>/downArrow", groups: kbm)
                .With("Right", "<Keyboard>/rightArrow", groups: kbm);
            _navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", groups: kbm)
                .With("Left", "<Keyboard>/a", groups: kbm)
                .With("Down", "<Keyboard>/s", groups: kbm)
                .With("Right", "<Keyboard>/d", groups: kbm);
            _navigate.AddBinding("<Gamepad>/dpad", groups: pad);
            _navigate.AddBinding("<Gamepad>/leftStick", groups: pad);

            _submit = Button(_ui, "Submit", "<Keyboard>/enter", "<Gamepad>/buttonSouth");   // ✕
            _submit.AddBinding("<Keyboard>/space", groups: kbm);
            _cancel = Button(_ui, "Cancel", "<Keyboard>/escape", "<Gamepad>/buttonEast");   // Círculo
            _toggleControls = Button(_ui, "ToggleControls", "<Keyboard>/f1", "<Gamepad>/select"); // SHARE
            _pause = Button(_ui, "Pause", "<Keyboard>/escape", "<Gamepad>/start");                 // OPTIONS

            _player.Enable();
            _ui.Enable();
        }

        static InputAction Button(InputActionMap map, string name, string keyboardMouse, string gamepad)
        {
            var a = map.AddAction(name, InputActionType.Button);
            a.AddBinding(keyboardMouse, groups: KeyboardMouseGroup);
            a.AddBinding(gamepad, groups: GamepadGroup);
            return a;
        }
    }
}
