using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Gear;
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
        Special,
        Jump,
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

        static WeaponData _unarmedFallback;
        /// <summary>Moveset activo: con mano derecha vacía usa ataque desarmado compacto (daño base 6 / 10 tras WeaponFactor 0,25).</summary>
        public WeaponData ActiveWeapon
        {
            get
            {
                if (GearService.ActiveRightWeaponDef(GearService.Current) != null && weapon != null)
                    return weapon;
                if (_unarmedFallback == null)
                {
                    _unarmedFallback = ScriptableObject.CreateInstance<WeaponData>();
                    _unarmedFallback.displayName = "Desarmado";
                    _unarmedFallback.light = new AttackData
                    {
                        damage = 24f, poiseDamage = 9f, staminaCost = 12f,
                        windup = 0.17f, active = 0.12f, recovery = 0.32f, cancelAt = 0.45f,
                        reach = 1.05f, radius = 0.55f, lunge = 0.35f,
                    };
                    _unarmedFallback.heavy = new AttackData
                    {
                        damage = 40f, poiseDamage = 18f, staminaCost = 22f,
                        windup = 0.42f, active = 0.15f, recovery = 0.46f, cancelAt = 0.50f,
                        reach = 1.18f, radius = 0.65f, lunge = 0.55f,
                    };
                }
                return _unarmedFallback;
            }
        }

        [Header("Movimiento")]
        [Tooltip("Velocidades, salto y esquiva salen del perfil de carga (MovementProfile).")]
        public float turnSpeed = 900f;

        [Header("Costes de estamina")]
        public float sprintPerSecond = 14f;
        [Tooltip("V3.3 §02: 15 de estamina.")]
        public float parryCost = 15f;


        const float BufferWindow = 0.5f;

        public CharacterMotor Motor { get; private set; }
        public Damageable Vitals { get; private set; }
        public Stamina Stamina { get; private set; }
        public Mana Mana { get; private set; }
        public Hitbox Hitbox { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public PlayerStateMachine Machine { get; private set; }

        public bool SprintHeld { get; private set; }
        public Damageable LockTarget => PlayerCamera.Instance != null ? PlayerCamera.Instance.LockTarget : null;

        /// <summary>Perfil de la clase de carga actual (se recalcula al cambiar equipo o Fuerza).</summary>
        public MovementProfile Profile { get; private set; } = MovementProfile.Light;

        /// <summary>Nodo de habilidad comprado (los nodos se guardan como banderas «SK_…»).</summary>
        public static bool HasSkill(string id) => SkillTree.Has(id);

        /// <summary>Último parry logrado (Contraataque).</summary>
        public float LastParryTime { get; private set; } = -100f;

        float _basePoise, _baseStaminaRegen;
        BufferedAction _buffer;
        float _bufferTime;
        readonly TapHold _dodgeButton = new TapHold();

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
            GearService.Changed += RefreshDerived;
            SkillTree.Bought += OnSkillBought;
            _basePoise = Vitals.maxPoise;
            _baseStaminaRegen = Stamina.regenPerSecond;
        }

        void OnSkillBought(string id) => ApplySkills();

        /// <summary>Reaplica los nodos de habilidad sobre las bases (también tras quitarlos en la QA).</summary>
        public void ApplySkills()
        {
            var p = PlayerProgressionService.Current;
            if (p != null) Mana.SetMax(PlayerProgressionService.MaxMana(p));
            RefreshDerived();
        }

        void OnDestroy()
        {
            GameSession.BeforeSave -= StoreResources;
            PlayerProgressionService.Upgraded -= OnUpgraded;
            GearService.Changed -= RefreshDerived;
            SkillTree.Bought -= OnSkillBought;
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
            RefreshDerived();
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
            RefreshDerived();
        }

        /// <summary>
        /// Derivados recalculados desde las bases, nunca por incrementos (V3.3 §D): daño físico
        /// = ataque × arma (base y mejora) × Fuerza, y perfil de movimiento según la carga.
        /// </summary>
        public void RefreshDerived()
        {
            var p = PlayerProgressionService.Current;
            var g = GearService.Current;
            Hitbox.damageMultiplier = (p != null ? PlayerProgressionService.PhysicalMultiplier(p) : 1f) * GearService.WeaponFactor(g);
            Profile = MovementProfile.For(GearService.Tier(g, GearService.Strength));
            // Nodos de Fortaleza: se aplican sobre las bases, una sola vez.
            Vitals.maxPoise = _basePoise + SkillTree.PoiseBonus;
            Vitals.damageTakenMultiplier = SkillTree.PhysicalTakenMultiplier;
            Stamina.regenPerSecond = _baseStaminaRegen * SkillTree.StaminaRegenMultiplier;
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
                _dodgeButton.Reset();
                return;
            }

            // Tocar = esquivar; mantener = correr (V3.3 §02, umbral 0,18 s).
            var dodge = InputRouter.Dodge;
            if (_dodgeButton.Step(dodge.WasPressedThisFrame(), dodge.WasReleasedThisFrame(), dodge.IsPressed(), Time.time)) Buffer(BufferedAction.Dodge);
            SprintHeld = _dodgeButton.Holding;

            if (InputRouter.LightAttack.WasPressedThisFrame()) Buffer(BufferedAction.Light);
            if (InputRouter.HeavyAttack.WasPressedThisFrame()) Buffer(BufferedAction.Heavy);
            // Parry (L1): solo disponible cuando el jugador posee Y lleva activo un escudo en la mano izquierda (§01.3).
            if (InputRouter.Parry.WasPressedThisFrame())
            {
                var gNow = GearService.Current;
                if (gNow != null && gNow.HasShieldActive)
                    Buffer(BufferedAction.Parry);
                else if (gNow != null && gNow.OwnsAnyShield)
                    HUDMessages.Show(gNow.twoHand
                        ? "A dos manos el escudo está guardado."
                        : "Equipa el escudo con la cruceta izquierda para desviar golpes.", 2f);
            }
            if (InputRouter.Heal.WasPressedThisFrame()) Buffer(BufferedAction.Heal);
            if (InputRouter.Special.WasPressedThisFrame()) Buffer(BufferedAction.Special);
            if (InputRouter.CycleConsumable.WasPressedThisFrame() && GameSession.Instance != null) CycleConsumable(GameSession.Instance);
            if (InputRouter.Jump.WasPressedThisFrame())
            {
                // En el aire el salto lo consume JumpState (doble salto); en el suelo pasa por el búfer.
                if (Machine.Current is JumpState air) air.TryDoubleJump();
                else Buffer(BufferedAction.Jump);
            }

            // Cruceta (V3.3 §04): un cambio por pulsación, solo en un estado seguro.
            var gear = GearService.Current;
            if (gear != null)
            {
                bool busy = !(Machine.Current is LocomotionState);
                bool changed = false, tried = false;
                if (InputRouter.CycleRight.WasPressedThisFrame()) { tried = true; changed = GearService.CycleRight(gear, GearService.Strength, busy); }
                else if (InputRouter.CycleLeft.WasPressedThisFrame()) { tried = true; changed = GearService.CycleLeft(gear, GearService.Strength, busy); }
                else if (InputRouter.ToggleGrip.WasPressedThisFrame()) { tried = true; changed = GearService.ToggleGrip(gear, GearService.Strength, busy); }
                if (tried) ShowGearNotice(gear, changed);
            }

            if (InputRouter.LockOn.WasPressedThisFrame() && PlayerCamera.Instance != null)
                PlayerCamera.Instance.ToggleLock();

            if (InputRouter.Interact.WasPressedThisFrame() && Machine.Current is LocomotionState)
                Interactor.TryInteract();
        }

        /// <summary>L2 desde código (QA): igual que pulsar el botón.</summary>
        public void RequestSpecial() => Buffer(BufferedAction.Special);
        /// <summary>✕ desde código (QA).</summary>
        public void RequestJump() => Buffer(BufferedAction.Jump);
        /// <summary>□ desde código (QA).</summary>
        public void RequestHeal() => Buffer(BufferedAction.Heal);

        /// <summary>Cruceta abajo: rota entre las ranuras rápidas de consumibles asignadas (hasta 4 ranuras, §06.4).</summary>
        public static void CycleConsumable(GameSession s)
        {
            var d = s.Data;
            d.EnsureConsumableSlots();
            if (d.selectedConsumable < 0)
            {
                HUDMessages.Show("No tienes ningún consumible.", 1.8f);
                return;
            }
            for (int step = 1; step <= 4; step++)
            {
                int idx = (d.selectedConsumable + step) % 4;
                if (string.IsNullOrEmpty(d.consumableSlots[idx])) continue;
                d.selectedConsumable = idx;
                break;
            }
            AudioService.Play(Sfx.UIMove);
            HUDMessages.Show(ConsumableLabel(d), 1.6f);
        }

        public static string ConsumableLabel(SaveData d)
        {
            string id = d != null ? d.ActiveConsumableId : null;
            if (string.IsNullOrEmpty(id)) return Loc.T("Sin consumible");
            if (id == ItemCatalog.LifeFlask) return Loc.F("Frasco de vida {0}/{1}", d.flasks, d.maxFlasks);
            if (id == ItemCatalog.ManaFlask) return Loc.F("Poción de maná {0}/{1}", d.manaFlasks, d.maxManaFlasks);
            var def = ItemCatalog.Def(id);
            string name = def != null ? Loc.T(def.name) : id;
            return Loc.F("{0} ×{1}", name, d.ConsumableCount(id));
        }

        static void ShowGearNotice(GearSave g, bool changed)
        {
            string notice = GearService.Notice;
            if (changed)
            {
                string r = EntryName(g, g.RightEntry), l = g.twoHand ? Loc.T("dos manos") : EntryName(g, g.LeftEntry);
                AudioService.Play(Sfx.UIMove);
                HUDMessages.Show(r + " · " + l + (string.IsNullOrEmpty(notice) ? "" : "\n" + Loc.T(notice)), 2.5f);
            }
            else HUDMessages.Show(Loc.T(notice), 2.5f);
        }

        static string EntryName(GearSave g, string entry)
        {
            var w = g.Weapon(entry);
            var d = GearCatalog.Def(w != null ? w.defId : entry);
            if (d == null) return Loc.T("vacía");
            return Loc.T(d.name) + (w != null && w.upgrade > 0 ? " +" + w.upgrade : "");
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
            if (info.Unblockable) return HitResult.Hit;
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
            LastParryTime = Time.time;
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
