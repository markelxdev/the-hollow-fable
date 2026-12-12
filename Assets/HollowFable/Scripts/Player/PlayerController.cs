using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Progression;
using HollowFable.Input;
using HollowFable.UI;
using HollowFable.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.Player
{
    public enum BufferedAction
    {
        None,
        Light,
        Heavy,
        Dodge,
        Parry,
        Heal,
    }

    /// <summary>
    /// Jugador: lee el InputRouter, guarda la última acción en un búfer corto y delega
    /// el comportamiento en la máquina de estados (ver PlayerStates.cs).
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(Damageable), typeof(Stamina))]
    [RequireComponent(typeof(Hitbox), typeof(PlayerInteractor))]
    public sealed class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Datos")]
        public WeaponData weapon;
        public CharacterRig rig;

        [Header("Movimiento")]
        public float walkSpeed = 3.4f;
        public float runSpeed = 5.8f;
        public float turnSpeed = 900f;

        [Header("Costes de estamina")]
        public float sprintPerSecond = 14f;
        public float dodgeCost = 20f;
        public float parryCost = 12f;

        [Header("Curación")]
        [Range(0f, 1f)] public float healFraction = 0.45f;

        const float BufferWindow = 0.5f;
        const float SprintHoldTime = 0.28f;

        public CharacterMotor Motor { get; private set; }
        public Damageable Vitals { get; private set; }
        public Stamina Stamina { get; private set; }
        public Mana Mana { get; private set; }
        public Hitbox Hitbox { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public PlayerStateMachine Machine { get; private set; }

        public bool SprintHeld { get; private set; }
        public Damageable LockTarget => PlayerCamera.Instance != null ? PlayerCamera.Instance.LockTarget : null;

        BufferedAction _buffer;
        float _bufferTime;
        float _dodgePressedAt = -1f;

        void Awake()
        {
            Instance = this;
            Motor = GetComponent<CharacterMotor>();
            Vitals = GetComponent<Damageable>();
            Stamina = GetComponent<Stamina>();
            Mana = GetComponent<Mana>();
            if (Mana == null) Mana = gameObject.AddComponent<Mana>();
            Hitbox = GetComponent<Hitbox>();
            Interactor = GetComponent<PlayerInteractor>();

            Vitals.team = Team.Player;
            Vitals.Interceptor = Intercept;
            Vitals.Damaged += OnDamaged;
            Vitals.PoiseBroken += _ => { if (!Vitals.IsDead) Machine.Change(new StaggerState(this, 0.6f)); };
            Vitals.Died += OnDied;
            Vitals.Parried += OnParried;

            Machine = new PlayerStateMachine();

            GameSession.BeforeSave += StoreResources;
            PlayerProgressionService.Upgraded += OnUpgraded;
        }

        void OnDestroy()
        {
            GameSession.BeforeSave -= StoreResources;
            PlayerProgressionService.Upgraded -= OnUpgraded;
            // Al cambiar de escena los recursos actuales viajan en la partida (sin escribir a disco).
            if (GameSession.Instance != null) StoreResources(GameSession.Instance.Data);
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ atributos

        /// <summary>Fija máximos y multiplicadores desde los cuatro atributos y restaura los recursos guardados.</summary>
        void ApplyProgression()
        {
            var p = PlayerProgressionService.Current;
            if (p == null) return;
            Vitals.maxHealth = PlayerProgressionService.MaxHealth(p);
            Stamina.max = PlayerProgressionService.MaxStamina(p);
            Mana.max = PlayerProgressionService.MaxMana(p);
            Hitbox.damageMultiplier = PlayerProgressionService.PhysicalMultiplier(p) * Forge.WeaponMultiplier;
            Vitals.ResetVitals();
            Stamina.Refill();
            Mana.Refill();
            if (p.hpCurrent > 0f) Vitals.SetHealth(p.hpCurrent);
            if (p.staminaCurrent >= 0f) Stamina.Set(p.staminaCurrent);
            if (p.manaCurrent >= 0f) Mana.Set(p.manaCurrent);
        }

        void OnUpgraded(PlayerAttribute a)
        {
            var p = PlayerProgressionService.Current;
            if (p == null) return;
            // La mejora se nota al momento: el aumento del máximo se suma al valor actual.
            Vitals.SetMaxHealth(PlayerProgressionService.MaxHealth(p));
            Stamina.SetMax(PlayerProgressionService.MaxStamina(p));
            Mana.SetMax(PlayerProgressionService.MaxMana(p));
            Hitbox.damageMultiplier = PlayerProgressionService.PhysicalMultiplier(p) * Forge.WeaponMultiplier;
        }

        void StoreResources(SaveData data)
        {
            var p = data.progression;
            if (Vitals.IsDead) { p.MarkResourcesFull(); return; }
            p.hpCurrent = Vitals.Health;
            p.staminaCurrent = Mathf.Max(0f, Stamina.Value);
            p.manaCurrent = Mana.Value;
        }

        void Start()
        {
            ApplyProgression();
            PlaceAtSpawn();
            Machine.Change(new LocomotionState(this));
        }

        void Update()
        {
            ReadInput();
            Machine.Tick(Time.deltaTime);

            // Caída al vacío.
            if (transform.position.y < -40f && !Vitals.IsDead) Vitals.Kill();
        }

        // ------------------------------------------------------------- input

        void ReadInput()
        {
            if (!InputRouter.GameplayEnabled)
            {
                SprintHeld = false;
                _dodgePressedAt = -1f;
                return;
            }

            if (InputRouter.Dodge.WasPressedThisFrame()) _dodgePressedAt = Time.time;
            bool held = InputRouter.Dodge.IsPressed() && _dodgePressedAt >= 0f;
            SprintHeld = held && Time.time - _dodgePressedAt >= SprintHoldTime;
            if (InputRouter.Dodge.WasReleasedThisFrame())
            {
                // Tocar = esquivar; mantener = correr (estilo soulslike).
                if (_dodgePressedAt >= 0f && Time.time - _dodgePressedAt < SprintHoldTime) Buffer(BufferedAction.Dodge);
                _dodgePressedAt = -1f;
            }

            if (InputRouter.LightAttack.WasPressedThisFrame()) Buffer(BufferedAction.Light);
            if (InputRouter.HeavyAttack.WasPressedThisFrame()) Buffer(BufferedAction.Heavy);
            // El escudo se recoge en C01 (C_SHIELD): sin él no hay bloqueo ni parry.
            if (InputRouter.Parry.WasPressedThisFrame() && GameSession.Instance != null && GameSession.Instance.HasFlag("C_SHIELD")) Buffer(BufferedAction.Parry);
            if (InputRouter.Heal.WasPressedThisFrame()) Buffer(BufferedAction.Heal);

            if (InputRouter.LockOn.WasPressedThisFrame() && PlayerCamera.Instance != null)
                PlayerCamera.Instance.ToggleLock();

            if (InputRouter.Interact.WasPressedThisFrame() && Machine.Current is LocomotionState)
                Interactor.TryInteract();
        }

        void Buffer(BufferedAction a)
        {
            _buffer = a;
            _bufferTime = Time.time;
        }

        /// <summary>Acción en el búfer (sin consumirla).</summary>
        public BufferedAction PeekBuffer()
        {
            if (_buffer != BufferedAction.None && Time.time - _bufferTime > BufferWindow) _buffer = BufferedAction.None;
            return _buffer;
        }

        public void ClearBuffer() => _buffer = BufferedAction.None;

        /// <summary>Dirección de movimiento en mundo, relativa a la cámara (magnitud 0..1).</summary>
        public Vector3 MoveDirection()
        {
            if (!InputRouter.GameplayEnabled) return Vector3.zero;
            Vector2 m = InputRouter.Move.ReadValue<Vector2>();
            if (m.sqrMagnitude < 0.02f) return Vector3.zero;
            m = Vector2.ClampMagnitude(m, 1f);

            Transform cam = PlayerCamera.Instance != null ? PlayerCamera.Instance.transform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd = cam != null ? cam.forward : Vector3.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            return fwd * m.y + right * m.x;
        }

        public Vector3 DirectionToLockTarget()
        {
            var t = LockTarget;
            if (t == null) return Vector3.zero;
            Vector3 d = t.transform.position - transform.position;
            d.y = 0f;
            return d.normalized;
        }

        // ------------------------------------------------------------ combate

        HitResult Intercept(DamageInfo info)
        {
            if (Machine.Current is DodgeState d && d.Invulnerable) return HitResult.Ignored;
            if (Machine.Current is ParryState p && p.InWindow)
            {
                Vector3 toAttacker = -info.Direction;
                toAttacker.y = 0f;
                if (Vector3.Angle(transform.forward, toAttacker) < 100f) return HitResult.Parried;
            }
            return HitResult.Hit;
        }

        void OnParried(DamageInfo info)
        {
            AudioService.Play(Sfx.Parry, transform.position);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Shake(0.15f);
            HUDMessages.Flash(0.08f);
            Machine.Change(new LocomotionState(this)); // libre para castigar
        }

        void OnDamaged(DamageInfo info)
        {
            AudioService.Play(Sfx.PlayerHurt, transform.position);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Shake(info.Heavy ? 0.35f : 0.18f);
        }

        void OnDied(DamageInfo info)
        {
            AudioService.Play(Sfx.Death);
            Machine.Change(new DeadState(this));
            if (GameSession.Instance != null) GameSession.Instance.OnPlayerDeath(transform.position);
            HUDMessages.ShowDeath();
        }

        /// <summary>Tras morir: vuelve al último santuario con todo restaurado.</summary>
        public void Respawn()
        {
            var data = GameSession.Instance != null ? GameSession.Instance.Data : null;
            string current = SceneManager.GetActiveScene().name;
            if (data != null && !string.IsNullOrEmpty(data.sceneName) && data.sceneName != current)
            {
                SceneTransition.Load(data.sceneName, data.shrineId);
                return;
            }

            SceneTransition.FadeThrough(() =>
            {
                PlaceAtSpawn();
                Vitals.ResetVitals();
                Stamina.Refill();
                Mana.Refill();
                EnemyBrain.ResetAll();
                EchoRemnant.Refresh();
                Machine.Change(new LocomotionState(this));
                HUDMessages.ClearDeath();
            }, 0.6f);
        }

        /// <summary>Restaura vida, estamina y maná (santuario).</summary>
        public void RestoreAll()
        {
            Vitals.ResetVitals();
            Stamina.Refill();
            Mana.Refill();
        }

        void PlaceAtSpawn()
        {
            string id = SceneTransition.PendingSpawnId;
            SceneTransition.PendingSpawnId = null;

            var data = GameSession.Instance != null ? GameSession.Instance.Data : null;
            if (string.IsNullOrEmpty(id) && data != null && data.sceneName == SceneManager.GetActiveScene().name)
                id = data.shrineId;

            var spawn = SpawnPoint.Find(id) ?? SpawnPoint.Find(SpawnPoint.DefaultId);
            if (spawn != null) Motor.Teleport(spawn.transform.position, spawn.transform.rotation);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.SnapBehindTarget();
        }
    }
}
