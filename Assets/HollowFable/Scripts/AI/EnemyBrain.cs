using System.Collections.Generic;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.AI
{
    /// <summary>
    /// Cerebro de un Hueco: vaga → detecta → persigue → telegrafía el ataque → golpea →
    /// recupera. Romper su poise o hacerle parry lo deja vulnerable (daño crítico x2).
    /// Al morir suelta Ecos. Reaparece al descansar en un santuario.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(Damageable), typeof(Hitbox))]
    [RequireComponent(typeof(Perception))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        /// <summary>Enemigos activos (fijado de objetivo).</summary>
        public static readonly List<EnemyBrain> All = new List<EnemyBrain>();
        /// <summary>Todos los de la escena, incluidos los muertos/ocultos (para reaparecer).</summary>
        static readonly List<EnemyBrain> Spawned = new List<EnemyBrain>();

        enum State { Idle, Chase, Attack, Recover, Stagger, Dead }

        [Header("Datos")]
        public WeaponData weapon;
        public CharacterRig rig;
        public int echoReward = 60;
        [Tooltip("Falso para jefes vencidos: no vuelven al descansar.")]
        public bool respawns = true;

        [Tooltip("Orante/neutral: no busca al jugador hasta que le hacen daño.")]
        public bool passive;

        [Header("Comportamiento")]
        public float walkSpeed = 1.4f;
        public float chaseSpeed = 3.3f;
        public float attackRange = 1.9f;
        public float wanderRadius = 3f;
        public float leashRange = 22f;
        [Tooltip("Probabilidad de usar el ataque pesado.")]
        [Range(0f, 1f)] public float heavyChance = 0.3f;

        public Damageable Vitals { get; private set; }

        CharacterMotor _motor;
        Hitbox _hitbox;
        Perception _perception;
        Vector3 _spawnPos;
        Quaternion _spawnRot;

        State _state;
        float _stateTime;
        float _cooldown;
        AttackData _attack;
        bool _heavy;
        bool _struck;
        bool _criticalWindow;
        float _staggerDuration;
        Vector3 _wanderTarget;
        float _nextWander;
        bool _aware;
        float _holdUntil;
        Vector3? _holdTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Spawned.Clear();
        }

        public static void ResetAll()
        {
            foreach (var e in Spawned.ToArray())
                if (e != null) e.ResetToSpawn();
        }

        void Awake()
        {
            _motor = GetComponent<CharacterMotor>();
            _hitbox = GetComponent<Hitbox>();
            _perception = GetComponent<Perception>();
            Vitals = GetComponent<Damageable>();
            Vitals.team = Team.Enemy;
            Vitals.Interceptor = info => HitResult.Hit;
            Vitals.Damaged += OnDamaged;
            Vitals.PoiseBroken += _ => EnterStagger(0.9f, false);
            Vitals.Died += OnDied;
            _hitbox.Connected += OnConnected;
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            _wanderTarget = _spawnPos;
            Spawned.Add(this);
        }

        void OnDestroy() => Spawned.Remove(this);
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void ResetToSpawn()
        {
            if (!respawns) return;
            gameObject.SetActive(true);
            _motor.Teleport(_spawnPos, _spawnRot);
            Vitals.ResetVitals();
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = true;
            _hitbox.End();
            _aware = false;
            SetState(State.Idle);
        }

        /// <summary>True mientras una campana lo retiene (oración, retirada, llamada).</summary>
        public bool Held => Time.time < _holdUntil;

        /// <summary>
        /// Reacción a una campana local: deja de cazar y, si hay destino, camina hasta él durante <paramref name="seconds"/>.
        /// Un golpe ya lanzado termina antes de reaccionar. 0 segundos lo libera.
        /// </summary>
        public void Hold(float seconds, Vector3? target = null)
        {
            _holdUntil = Time.time + seconds;
            _holdTarget = target;
            if (seconds > 0f) _aware = false;
        }

        void TickHold()
        {
            if (_state == State.Chase) SetState(State.Idle);
            Vector3 to = _holdTarget.HasValue ? _holdTarget.Value - transform.position : Vector3.zero;
            to.y = 0f;
            if (to.magnitude > 0.5f)
            {
                _motor.Move(to.normalized * walkSpeed * 1.6f);
                _motor.Face(to, 240f);
                Pose(RigPose.Locomotion, 0f, walkSpeed * 1.6f / chaseSpeed);
            }
            else
            {
                _motor.Move(Vector3.zero);
                Pose(RigPose.Locomotion, 0f, 0f);
            }
        }

        void SetState(State s)
        {
            _state = s;
            _stateTime = 0f;
        }

        Damageable PlayerTarget => PlayerController.Instance != null ? PlayerController.Instance.Vitals : null;

        void Update()
        {
            float dt = Time.deltaTime;
            _stateTime += dt;
            _cooldown -= dt;

            var player = PlayerTarget;
            const float speedMult = 1f;
            if ((passive || Held) && (_state == State.Idle || _state == State.Chase)) { TickHold(); return; }

            switch (_state)
            {
                case State.Idle: TickIdle(player); break;
                case State.Chase: TickChase(player, speedMult); break;
                case State.Attack: TickAttack(speedMult); return;
                case State.Recover: TickRecover(player); break;
                case State.Stagger: TickStagger(); break;
                case State.Dead: TickDead(); return;
            }
        }

        void TickIdle(Damageable player)
        {
            bool loud = PlayerController.Instance != null && PlayerController.Instance.SprintHeld;
            if (player != null && !player.IsDead && _perception.CanPerceive(player, loud))
            {
                if (!_aware) AudioService.Play(Sfx.EnemyAlert, transform.position);
                _aware = true;
                SetState(State.Chase);
                return;
            }

            // Deambular cerca de su punto de origen.
            if (Time.time >= _nextWander)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                _wanderTarget = _spawnPos + new Vector3(r.x, 0f, r.y);
                _nextWander = Time.time + Random.Range(3f, 7f);
            }
            Vector3 to = _wanderTarget - transform.position;
            to.y = 0f;
            if (to.magnitude > 0.4f)
            {
                _motor.Move(to.normalized * walkSpeed);
                _motor.Face(to, 180f);
                Pose(RigPose.Locomotion, 0f, walkSpeed / chaseSpeed);
            }
            else
            {
                _motor.Move(Vector3.zero);
                Pose(RigPose.Locomotion, 0f, 0f);
            }
        }

        void TickChase(Damageable player, float speedMult)
        {
            if (player == null || player.IsDead || Vector3.Distance(transform.position, _spawnPos) > leashRange)
            {
                // Pierde el interés y vuelve a casa.
                _aware = false;
                _wanderTarget = _spawnPos;
                SetState(State.Idle);
                return;
            }

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            _motor.Face(to, 300f);

            if (dist <= attackRange && _cooldown <= 0f && Vector3.Angle(transform.forward, to) < 35f)
            {
                StartAttack();
                return;
            }

            float speed = dist > attackRange * 0.8f ? chaseSpeed * speedMult : 0f;
            _motor.Move(to.normalized * speed);
            Pose(RigPose.Locomotion, 0f, speed / (chaseSpeed * 1.2f));
        }

        void StartAttack()
        {
            _heavy = weapon != null && Random.value < heavyChance;
            _attack = weapon != null ? (_heavy ? weapon.heavy : weapon.light) : new AttackData();
            _struck = false;
            if (rig != null) { rig.Heavy = _heavy; rig.Mirror = Random.value < 0.5f; }
            SetState(State.Attack);
        }

        void TickAttack(float speedMult)
        {
            var a = _attack;
            float windup = a.windup / speedMult;
            float t = _stateTime;

            if (t < windup)
            {
                if (t < windup * 0.5f && PlayerTarget != null)
                    _motor.Face(PlayerTarget.transform.position - transform.position, 200f);
                _motor.Move(Vector3.zero);
                Pose(RigPose.Windup, t / windup);
            }
            else if (t < windup + a.active)
            {
                if (!_struck)
                {
                    _struck = true;
                    _hitbox.Begin(a, _heavy);
                    AudioService.Play(_heavy ? Sfx.HeavySwing : Sfx.Swing, transform.position);
                }
                _hitbox.Tick();
                _motor.Move(transform.forward * (a.lunge / a.active));
                Pose(RigPose.Strike, (t - windup) / a.active);
            }
            else
            {
                _hitbox.End();
                _cooldown = Random.Range(0.6f, 1.6f);
                SetState(State.Recover);
            }
        }

        void TickRecover(Damageable player)
        {
            var a = _attack ?? new AttackData();
            _motor.Move(Vector3.zero);
            Pose(RigPose.Recover, _stateTime / a.recovery);
            if (_stateTime >= a.recovery) SetState(State.Chase);
        }

        /// <summary>Tambaleo forzado (campana que rompe un ritual del jefe).</summary>
        public void Stagger(float seconds) => EnterStagger(seconds, false);

        void EnterStagger(float duration, bool critical)
        {
            if (_state == State.Dead) return;
            _hitbox.End();
            _staggerDuration = duration;
            _criticalWindow = critical;
            SetState(State.Stagger);
        }

        void TickStagger()
        {
            float k = _stateTime / _staggerDuration;
            _motor.Move(-transform.forward * Mathf.Lerp(1.5f, 0f, k));
            Pose(RigPose.Stagger, k);
            if (_stateTime >= _staggerDuration)
            {
                _criticalWindow = false;
                SetState(State.Chase);
            }
        }

        void TickDead()
        {
            _motor.Move(Vector3.zero);
            Pose(RigPose.Dead, _stateTime);
            if (_stateTime > 4f) gameObject.SetActive(false);
        }

        void OnConnected(Damageable target, HitResult result)
        {
            if (result == HitResult.Parried) EnterStagger(1.6f, true);
        }

        void OnDamaged(DamageInfo info)
        {
            if (_state == State.Dead) return;
            passive = false; // amenazado: deja de ser neutral
            _holdUntil = 0f;
            if (!_aware) { _aware = true; if (_state == State.Idle) SetState(State.Chase); }

            // Golpe crítico durante el tambaleo por parry.
            if (_criticalWindow && Vitals.Health > 0f)
            {
                _criticalWindow = false;
                var bonus = info;
                bonus.Attacker = null;
                bonus.PoiseDamage = 0f;
                Vitals.ApplyDamage(bonus);
                if (PlayerCamera.Instance != null) PlayerCamera.Instance.Shake(0.25f);
            }
        }

        void OnDied(DamageInfo info)
        {
            if (_state == State.Dead) return;
            _hitbox.End();
            SetState(State.Dead);
            AudioService.Play(Sfx.EnemyDeath, transform.position);
            VfxService.EnemyDeath(transform.position);
            if (GameSession.Instance != null) GameSession.Instance.AddEchoes(echoReward);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void Pose(RigPose pose, float t, float speed01 = 0f)
        {
            if (rig == null) return;
            rig.Pose = pose;
            rig.PoseT = t;
            rig.Speed01 = speed01;
        }
    }
}
