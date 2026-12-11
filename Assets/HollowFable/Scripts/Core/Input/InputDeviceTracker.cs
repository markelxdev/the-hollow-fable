using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities; // Call() sobre onAnyButtonPress

namespace HollowFable.Input
{
    public enum ControlScheme
    {
        KeyboardMouse,
        Gamepad,
    }

    /// <summary>
    /// Detecta qué dispositivo está usando el jugador y avisa cuando cambia.
    ///
    /// - Si al arrancar hay un mando conectado → esquema Gamepad (glifos PS4).
    /// - Al conectar un mando → Gamepad. Al desconectar el último → Teclado y ratón.
    /// - Pulsar cualquier botón / mover un stick o el ratón cambia al dispositivo usado.
    ///
    /// Lo crea ServiceBootstrap al arrancar (no hace falta añadirlo a ninguna escena).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class InputDeviceTracker : MonoBehaviour
    {
        const float StickSwitchThreshold = 0.4f;   // magnitud del stick para considerar "uso"
        const float MouseSwitchThreshold = 4f;     // píxeles por frame para considerar "uso"

        public static ControlScheme Current { get; private set; } = ControlScheme.KeyboardMouse;
        public static Gamepad ActiveGamepad { get; private set; }
        public static event Action<ControlScheme> SchemeChanged;

        static InputDeviceTracker _instance;
        IDisposable _anyButtonListener;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = ControlScheme.KeyboardMouse;
            ActiveGamepad = null;
            SchemeChanged = null;
            _instance = null;
            _forced = false;
        }

        static bool _forced;

        /// <summary>Fuerza un esquema (pruebas automáticas / capturas). Ignora el input real.</summary>
        public static void DebugForce(ControlScheme scheme)
        {
            _forced = false;
            SetScheme(scheme, scheme == ControlScheme.Gamepad ? ActiveGamepad : null, force: true);
            _forced = true;
        }

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
        }

        void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPress);

            // "Si se detecta mando": arrancamos directamente con sus controles.
            var pad = FirstConnectedGamepad(null);
            if (pad != null) SetScheme(ControlScheme.Gamepad, pad, force: true);
            else SetScheme(ControlScheme.KeyboardMouse, null, force: true);
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            _anyButtonListener?.Dispose();
            _anyButtonListener = null;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
            // onAnyButtonPress no cubre ejes: comprobamos sticks y ratón a mano.
            if (Current != ControlScheme.Gamepad)
            {
                var pads = Gamepad.all;
                for (int i = 0; i < pads.Count; i++)
                {
                    var p = pads[i];
                    if (p.leftStick.ReadValue().magnitude > StickSwitchThreshold ||
                        p.rightStick.ReadValue().magnitude > StickSwitchThreshold)
                    {
                        SetScheme(ControlScheme.Gamepad, p);
                        return;
                    }
                }
            }
            else
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.delta.ReadValue().magnitude > MouseSwitchThreshold)
                    SetScheme(ControlScheme.KeyboardMouse, null);
            }
        }

        void OnAnyButtonPress(InputControl control)
        {
            var device = control.device;
            if (device is Gamepad pad) SetScheme(ControlScheme.Gamepad, pad);
            else if (device is Keyboard || device is Mouse) SetScheme(ControlScheme.KeyboardMouse, null);
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad pad)) return;

            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    SetScheme(ControlScheme.Gamepad, pad);
                    break;

                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    if (ActiveGamepad == pad) ActiveGamepad = null;
                    var other = FirstConnectedGamepad(pad);
                    if (other != null) SetScheme(ControlScheme.Gamepad, other);
                    else SetScheme(ControlScheme.KeyboardMouse, null);
                    break;
            }
        }

        static Gamepad FirstConnectedGamepad(Gamepad except)
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var p = pads[i];
                if (p != except && p.added) return p;
            }
            return null;
        }

        static void SetScheme(ControlScheme scheme, Gamepad pad, bool force = false)
        {
            if (_forced) return;
            if (pad != null) ActiveGamepad = pad;
            if (!force && scheme == Current) return;
            Current = scheme;
            SchemeChanged?.Invoke(scheme);
        }
    }
}
