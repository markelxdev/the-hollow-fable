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
    /// Variedad: combos encadenados, estocadas que cierran distancia, amagos (preparación de duración variable) y
    /// rodeos mientras espera. Los jefes suman poderes: golpe de suelo en área, ráfaga de llamas y embestida;
    /// el Sacristán, barrido de espaldas (castiga al que se queda detrás) y campanada con onda que hay que saltar.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(Damageable), typeof(Hitbox))]
    [RequireComponent(typeof(Perception))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        /// <summary>Enemigos activos (fijado de objetivo).</summary>
        public static readonly List<EnemyBrain> All = new List<EnemyBrain>();
        /// <summary>Todos los de la escena, incluidos los muertos/ocultos (para reaparecer).</summary>
        static readonly List<EnemyBrain> Spawned = new List<EnemyBrain>();

        enum State { Idle, Chase, Attack, Recover, Stagger, Dead, Special }
        enum Power { Slam, Volley, Charge, BackSweep, BellWave }

        // Fases (contrato con los clips del Sacristán, BossClips): rig.Combo 1 = barrido de espaldas, 2 = campanada.
        // Avisos cortos pero legibles; tras cada uno queda una ventana de castigo de ~0,75 s.
        const float SweepWindup = 0.6f, SweepCoil = 0.35f, SweepStrike = 0.25f, SweepRecover = 0.75f; // SweepCoil: igual que en BossClips
        const float BellWindup = 0.7f, BellStrike = 0.2f, BellRecover = 0.8f, WaveGap = 1f; // aterrizar y volver a saltar con equipo pesado (vuelo ≈0,53 s)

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

        [Header("Dureza (se aplica al aparecer)")]
        [Tooltip("Multiplica la vida y la poise.")]
        public float healthScale = 1.4f;
        [Tooltip("Multiplica el daño de sus golpes y poderes.")]
        public float damageScale = 1.3f;
        [Tooltip("Multiplica el tamaño: cuerpo, alcance, altura del golpe y de los ojos.")]
        public float sizeScale = 1.12f;

        [Header("Variedad")]
        [Tooltip("Probabilidad de encadenar otro golpe al terminar uno.")]
        [Range(0f, 1f)] public float comboChance = 0.35f;
        public int maxCombo = 1;
        [Tooltip("Probabilidad, en cada decisión, de una estocada que salta a media distancia.")]
        [Range(0f, 1f)] public float lungeChance = 0.3f;
        [Tooltip("Retraso extra aleatorio de la preparación (amago), en fracción de la preparación.")]
        public float feintJitter = 0.45f;
        [Tooltip("Multiplica la preparación y la recuperación de sus golpes normales (1 = las del arma).")]
        [Range(0.1f, 3f)] public float windupScale = 1f, recoveryScale = 1f;
        [Tooltip("Rodea al jugador mientras espera para volver a atacar.")]
        public bool strafes = true;

        [Header("Poderes (jefes)")]
        [Range(0f, 1f)] public float slamChance;
        [Range(0f, 1f)] public float volleyChance;
        [Range(0f, 1f)] public float chargeChance;
        public float specialCooldown = 7f;
        public float slamRadius = 4.5f;
        public float slamDamage = 40f;
        public int volleyCount = 3;
        public float boltDamage = 18f;
        public float chargeSpeed = 9f;

        [Header("Poderes del Sacristán")]
        [Tooltip("Barrido de espaldas: si el jugador se queda detrás, gira con la campana y le golpea. Aprende: cada golpe por la espalda la sube.")]
        [Range(0f, 1f)] public float backSweepChance;
        public float backSweepCooldown = 4f;
        [Tooltip("Campanada a distancia: golpea la campana con el palo y lanza una onda baja que hay que saltar. Usa specialCooldown.")]
        [Range(0f, 1f)] public float bellWaveChance;
        [Tooltip("Ondas por campanada (separadas 0,6 s).")]
        public int bellWaveCount = 1;
        public float waveRadius = 16f;
        public float waveDamage = 35f;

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
        AttackData _lightData, _heavyData, _sweepData;
        bool _lunge;
        int _combo;
        float _nextRoll, _specialCd, _strafeDir = 1f, _nextStrafeFlip;
        Power _power;
        bool _powerFired;
        Vector3 _chargeDir;
        float _backCd, _nextBackRoll, _learned, _spinFrom, _spinDelta, _nextWave;
        int _wavesLeft;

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
            ApplyToughness();
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            _wanderTarget = _spawnPos;
            Spawned.Add(this);
        }

        /// <summary>Escala vida, daño y tamaño una sola vez. Copia los ataques para no tocar el WeaponData compartido.</summary>
        void ApplyToughness()
        {
            Vitals.maxHealth *= healthScale;
            Vitals.maxPoise *= healthScale;
            Vitals.centerHeight *= sizeScale;
            Vitals.ResetVitals();
            _hitbox.damageMultiplier *= damageScale;
            _hitbox.height *= sizeScale;
            _perception.eyeHeight *= sizeScale;
            transform.localScale *= sizeScale;
            attackRange *= sizeScale;
            slamRadius *= sizeScale;
            waveRadius *= sizeScale;
            _lightData = Copy(weapon != null ? weapon.light : new AttackData());
            _heavyData = Copy(weapon != null ? weapon.heavy : new AttackData());
            foreach (var a in new[] { _lightData, _heavyData }) { a.reach *= sizeScale; a.radius *= sizeScale; a.lunge *= sizeScale; }
            // Barrido de espaldas: pesado más ancho y algo más fuerte.
            _sweepData = Copy(_heavyData);
            _sweepData.radius *= 1.3f;
            _sweepData.damage *= 1.15f;
            _sweepData.active = SweepStrike;
            _specialCd = specialCooldown * 0.5f;
        }

        static AttackData Copy(AttackData a) => new AttackData
        {
            damage = a.damage, poiseDamage = a.poiseDamage, staminaCost = a.staminaCost,
            windup = a.windup, active = a.active, recovery = a.recovery, cancelAt = a.cancelAt,
            reach = a.reach, radius = a.radius, lunge = a.lunge,
        };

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
            _learned = 0f;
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
            if (_state == State.Special && s != State.Special && rig != null) rig.Combo = 0; // sale de un poder: clips normales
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
                case State.Special: TickSpecial(); return;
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

            // Aprende el castigo por la espalda: en vez de girarse despacio, barre hacia atrás con la campana.
            _backCd -= Time.deltaTime;
            if (backSweepChance > 0f && _backCd <= 0f && Time.time >= _nextBackRoll && dist < attackRange * 1.4f
                && Vector3.Angle(transform.forward, to) > 110f)
            {
                _nextBackRoll = Time.time + 0.4f;
                if (Random.value < Mathf.Min(0.95f, backSweepChance + _learned)) { StartBackSweep(to); return; }
            }

            _motor.Face(to, 300f);

            _specialCd -= Time.deltaTime;
            float angle = Vector3.Angle(transform.forward, to);
            if (_cooldown <= 0f && Time.time >= _nextRoll)
            {
                _nextRoll = Time.time + 0.6f;
                if (_specialCd <= 0f && TryStartPower(dist)) return;
                if (angle < 25f && dist > attackRange * 1.3f && dist < attackRange * 3f && Random.value < lungeChance)
                {
                    StartAttack(lunge: true, combo: false);
                    return;
                }
            }

            if (dist <= attackRange && _cooldown <= 0f && angle < 35f)
            {
                StartAttack(lunge: false, combo: false);
                return;
            }

            // Esperando para volver a golpear: rodea al jugador en vez de quedarse plantado.
            if (strafes && dist <= attackRange * 1.4f && _cooldown > 0f)
            {
                if (Time.time >= _nextStrafeFlip) { _strafeDir = Random.value < 0.5f ? -1f : 1f; _nextStrafeFlip = Time.time + Random.Range(1.2f, 2.2f); }
                _motor.Move(Vector3.Cross(Vector3.up, to.normalized) * _strafeDir * walkSpeed);
                Pose(RigPose.Locomotion, 0f, walkSpeed / chaseSpeed);
                return;
            }

            float speed = dist > attackRange * 0.8f ? chaseSpeed * speedMult : 0f;
            _motor.Move(to.normalized * speed);
            Pose(RigPose.Locomotion, 0f, speed / (chaseSpeed * 1.2f));
        }

        void StartAttack(bool lunge, bool combo)
        {
            _lunge = lunge;
            _heavy = lunge || (weapon != null && Random.value < heavyChance);
            _attack = Copy(_heavy ? _heavyData : _lightData);
            // Combo: preparación corta. Golpe suelto: amago de duración variable para romper el ritmo.
            _attack.windup *= windupScale * (combo ? 0.6f : Random.Range(1f, 1f + feintJitter));
            _attack.recovery *= recoveryScale;
            _struck = false;
            if (rig != null) { rig.Heavy = _heavy; rig.Mirror = Random.value < 0.5f; rig.Combo = 0; }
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
                // Estocada: la segunda mitad de la preparación es un salto hacia el jugador.
                _motor.Move(_lunge && t > windup * 0.5f ? transform.forward * chaseSpeed * 2.4f : Vector3.zero);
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
                var p = PlayerTarget;
                bool close = p != null && !p.IsDead && Vector3.Distance(p.transform.position, transform.position) < attackRange * 1.5f;
                if (close && _combo < maxCombo && Random.value < comboChance)
                {
                    _combo++;
                    StartAttack(lunge: false, combo: true);
                    return;
                }
                _combo = 0;
                _cooldown = Random.Range(0.6f, 1.6f);
                SetState(State.Recover);
            }
        }

        // ------------------------------------------------------------ poderes

        bool TryStartPower(float dist)
        {
            // Cada poder se tira por separado, sólo si tiene sentido a esta distancia.
            Power? pick = null;
            if (slamChance > 0f && dist < slamRadius * 0.9f && Random.value < slamChance) pick = Power.Slam;
            else if (volleyChance > 0f && dist > 4f && Random.value < volleyChance) pick = Power.Volley;
            else if (chargeChance > 0f && dist > 5f && Random.value < chargeChance) pick = Power.Charge;
            else if (bellWaveChance > 0f && dist > 4f && Random.value < bellWaveChance) pick = Power.BellWave;
            if (pick == null) return false;
            _power = pick.Value;
            _powerFired = false;
            _specialCd = specialCooldown * Random.Range(0.8f, 1.2f);
            if (rig != null) { rig.Heavy = true; rig.Mirror = false; rig.Combo = _power == Power.BellWave ? 2 : 0; }
            // Campanada: la campana tiembla bajito al alzar el bastón (aviso discreto); el resto, gruñido.
            if (_power == Power.BellWave) AudioService.Play(Sfx.Bell, transform.position, 0.2f);
            else AudioService.Play(Sfx.EnemyAlert, transform.position);
            SetState(State.Special);
            return true;
        }

        void TickSpecial()
        {
            var p = PlayerTarget;
            float t = _stateTime;
            switch (_power)
            {
                case Power.Slam:
                    // 1 s de aviso con el arma en alto; luego onda en el suelo alrededor. Se esquiva rodando o alejándose.
                    _motor.Move(Vector3.zero);
                    if (t < 1f) { Pose(RigPose.Windup, t); return; }
                    if (!_powerFired) { _powerFired = true; Slam(p); }
                    Pose(RigPose.Strike, Mathf.Clamp01((t - 1f) / 0.35f));
                    if (t > 1.35f) EndPower(1.1f);
                    return;

                case Power.Volley:
                    _motor.Move(Vector3.zero);
                    if (p != null) _motor.Face(p.transform.position - transform.position, 240f);
                    if (t < 0.7f) { Pose(RigPose.Windup, t / 0.7f); return; }
                    if (!_powerFired) { _powerFired = true; Volley(p); }
                    Pose(RigPose.Strike, Mathf.Clamp01((t - 0.7f) / 0.3f));
                    if (t > 1f) EndPower(0.8f);
                    return;

                case Power.Charge:
                    if (t < 0.6f)
                    {
                        _motor.Move(Vector3.zero);
                        if (p != null) _motor.Face(p.transform.position - transform.position, 300f);
                        Pose(RigPose.Windup, t / 0.6f);
                        _chargeDir = transform.forward;
                        return;
                    }
                    if (!_powerFired)
                    {
                        _powerFired = true;
                        _hitbox.Begin(_heavyData, true);
                        AudioService.Play(Sfx.HeavySwing, transform.position);
                    }
                    _hitbox.Tick();
                    _motor.Move(_chargeDir * chargeSpeed);
                    Pose(RigPose.Locomotion, 0f, 1f);
                    if (t > 1.8f) { _hitbox.End(); EndPower(1f); }
                    return;

                case Power.BackSweep:
                    // Se enrosca un poco al revés (aviso), gira 180º con la campana rezagada, barre donde estaba el
                    // jugador y queda expuesto.
                    _motor.Move(Vector3.zero);
                    if (t < SweepWindup)
                    {
                        float x = t / SweepWindup;
                        float spin = x < SweepCoil ? -0.04f * Mathf.SmoothStep(0f, 1f, x / SweepCoil)
                                                   : Mathf.Lerp(-0.04f, 1f, Mathf.SmoothStep(0f, 1f, (x - SweepCoil) / (1f - SweepCoil)));
                        transform.rotation = Quaternion.Euler(0f, _spinFrom + _spinDelta * spin, 0f);
                        Pose(RigPose.Windup, t / SweepWindup);
                        return;
                    }
                    if (!_powerFired)
                    {
                        _powerFired = true;
                        transform.rotation = Quaternion.Euler(0f, _spinFrom + _spinDelta, 0f);
                        _hitbox.Begin(_sweepData, true);
                        AudioService.Play(Sfx.HeavySwing, transform.position);
                    }
                    if (t < SweepWindup + SweepStrike)
                    {
                        _hitbox.Tick();
                        Pose(RigPose.Strike, (t - SweepWindup) / SweepStrike);
                        return;
                    }
                    _hitbox.End();
                    Pose(RigPose.Recover, Mathf.Clamp01((t - SweepWindup - SweepStrike) / SweepRecover));
                    if (t >= SweepWindup + SweepStrike + SweepRecover) FinishPower();
                    return;

                case Power.BellWave:
                    // Planta el palo, golpea la campana y la onda corre a ras de suelo: hay que saltarla.
                    _motor.Move(Vector3.zero);
                    if (t < BellWindup)
                    {
                        if (p != null) _motor.Face(p.transform.position - transform.position, 240f);
                        Pose(RigPose.Windup, t / BellWindup);
                        return;
                    }
                    if (!_powerFired) { _powerFired = true; _wavesLeft = bellWaveCount - 1; _nextWave = t + WaveGap; BellWave(); }
                    else if (_wavesLeft > 0 && t >= _nextWave) { _wavesLeft--; _nextWave = t + WaveGap; BellWave(); }
                    if (t < BellWindup + BellStrike) { Pose(RigPose.Strike, (t - BellWindup) / BellStrike); return; }
                    Pose(RigPose.Recover, Mathf.Clamp01((t - BellWindup - BellStrike) / BellRecover));
                    if (t >= BellWindup + BellStrike + BellRecover && _wavesLeft <= 0) FinishPower();
                    return;
            }
        }

        void StartBackSweep(Vector3 to)
        {
            _power = Power.BackSweep;
            _powerFired = false;
            _backCd = backSweepCooldown * Random.Range(0.8f, 1.2f);
            // Gira por el lado del jugador hasta mirar donde estaba al empezar.
            _spinFrom = transform.eulerAngles.y;
            _spinDelta = Mathf.DeltaAngle(_spinFrom, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            // Mirror = gira a la izquierda (BossClips invierte los giros del torso y la campana).
            if (rig != null) { rig.Combo = 1; rig.Heavy = true; rig.Mirror = _spinDelta < 0f; }
            AudioService.Play(Sfx.Whisper, transform.position, 0.6f); // aviso discreto: el ciego te ha oído detrás
            SetState(State.Special);
        }

        /// <summary>Fin de un poder que ya tuvo su propia recuperación dentro de Special.</summary>
        void FinishPower()
        {
            _cooldown = Random.Range(0.6f, 1.2f);
            SetState(State.Chase);
        }

        void BellWave()
        {
            AudioService.Play(Sfx.Bell, transform.position);
            AudioService.Play(Sfx.HeavySwing, transform.position);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Shake(0.45f);
            ShockwaveRing.Spawn(Vitals, transform.position, waveRadius, waveDamage * damageScale);
        }

        /// <summary>Tras un poder queda una ventana vulnerable para castigarlo.</summary>
        void EndPower(float recovery)
        {
            _attack = new AttackData { recovery = recovery };
            _cooldown = Random.Range(0.6f, 1.2f);
            SetState(State.Recover);
        }

        void Slam(Damageable p)
        {
            AudioService.Play(Sfx.Bell, transform.position);
            AudioService.Play(Sfx.HeavySwing, transform.position);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                VfxService.Dust(transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * slamRadius * 0.7f);
            }
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Shake(0.5f);
            if (p == null || p.IsDead) return;
            Vector3 d = p.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2f) return; // en otra altura (o saltando muy alto): no alcanza
            d.y = 0f;
            if (d.magnitude > slamRadius) return;
            var info = new DamageInfo
            {
                Amount = slamDamage * damageScale, PoiseDamage = 60f, Heavy = true, Attacker = Vitals,
                HitPoint = p.Center, Direction = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward,
            };
            if (p.ApplyDamage(info) == HitResult.Hit)
            {
                VfxService.Hit(info.HitPoint, info.Direction, true);
                HitStop.Freeze(HitStop.Hurt);
            }
        }

        void Volley(Damageable p)
        {
            Vector3 origin = Vitals.Center + transform.forward * 0.8f * sizeScale;
            Vector3 aim = p != null ? p.Center - origin : transform.forward;
            int n = Mathf.Max(1, volleyCount);
            float spread = n > 1 ? 34f : 0f;
            for (int i = 0; i < n; i++)
            {
                float yaw = n > 1 ? Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(n - 1)) : 0f;
                SpellBolt.Fire(Vitals, origin, Quaternion.AngleAxis(yaw, Vector3.up) * aim, boltDamage * damageScale);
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
            else if (_state == State.Special && _power == Power.Charge) { _hitbox.End(); EndPower(1f); } // la embestida frena al conectar
        }

        void OnDamaged(DamageInfo info)
        {
            if (_state == State.Dead) return;
            passive = false; // amenazado: deja de ser neutral
            _holdUntil = 0f;
            if (!_aware) { _aware = true; if (_state == State.Idle) SetState(State.Chase); }

            // Golpe por la espalda: lo recuerda y el barrido hacia atrás sale más a menudo (tope +0,6).
            if (backSweepChance > 0f)
            {
                Vector3 from = info.Attacker != null ? info.Attacker.transform.position - transform.position : -info.Direction;
                from.y = 0f;
                if (from.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, from) > 110f) _learned = Mathf.Min(0.6f, _learned + 0.12f);
            }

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
