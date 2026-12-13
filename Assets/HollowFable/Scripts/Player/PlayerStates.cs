using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Gear;
using HollowFable.UI;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.Player
{
    /// <summary>Máquina de estados mínima: un estado activo con Enter / Tick / Exit.</summary>
    public sealed class PlayerStateMachine
    {
        public PlayerState Current { get; private set; }

        public void Change(PlayerState next)
        {
            Current?.Exit();
            Current = next;
            Current?.Enter();
        }

        public void Tick(float dt) => Current?.Tick(dt);
    }

    public abstract class PlayerState
    {
        protected readonly PlayerController P;
        protected float Time;

        protected PlayerState(PlayerController p) { P = p; }

        public virtual void Enter() { }
        public virtual void Tick(float dt) { Time += dt; }
        public virtual void Exit() { }

        protected CharacterRig Rig => P.rig;

        protected void SetPose(RigPose pose, float t, float speed01 = 0f)
        {
            if (Rig == null) return;
            Rig.Pose = pose;
            Rig.PoseT = t;
            Rig.Speed01 = speed01;
        }

        /// <summary>Intenta iniciar la acción del búfer. Devuelve true si cambió de estado.</summary>
        protected bool TryStartBuffered(bool allowHeal = true)
        {
            switch (P.PeekBuffer())
            {
                case BufferedAction.Light:
                    if (!P.Stamina.CanAct) return false;
                    P.ClearBuffer();
                    P.Machine.Change(new AttackState(P, false, 0));
                    return true;
                case BufferedAction.Heavy:
                    if (!P.Stamina.CanAct) return false;
                    P.ClearBuffer();
                    P.Machine.Change(new AttackState(P, true, 0));
                    return true;
                case BufferedAction.Dodge:
                    if (!P.Stamina.CanAct) return false;
                    P.ClearBuffer();
                    P.Machine.Change(new DodgeState(P));
                    return true;
                case BufferedAction.Parry:
                    if (!P.Stamina.CanAct) return false;
                    P.ClearBuffer();
                    P.Machine.Change(new ParryState(P));
                    return true;
                case BufferedAction.Special:
                    P.ClearBuffer();
                    return TryStartSpecial();
                case BufferedAction.Jump:
                    P.ClearBuffer();
                    if (!P.Motor.Grounded) return false;
                    P.Machine.Change(new JumpState(P));
                    return true;
                case BufferedAction.Heal:
                    if (!allowHeal) return false;
                    P.ClearBuffer();
                    string why = HealState.Blocker(P);
                    if (why == null)
                    {
                        P.Machine.Change(new HealState(P));
                        return true;
                    }
                    HUDMessages.Show(why);
                    return false;
            }
            return false;
        }

        /// <summary>
        /// L2 (V3.3 §06): se valida al empezar y el maná se cobra una sola vez al comprometer. Si falta maná o no hay
        /// acción, no se hace nada: no hay acción de respaldo.
        /// </summary>
        bool TryStartSpecial()
        {
            var g = GearService.Current;
            var sp = SpecialResolver.Resolve(g, GearService.Strength);
            if (sp.kind == SpecialKind.None) return false;
            sp.manaCost = Mathf.RoundToInt(sp.manaCost * Progression.SkillTree.SpecialCostMultiplier); // Canalización
            if (P.Mana.Value < sp.manaCost)
            {
                HUDMessages.Show("No tienes maná suficiente.");
                return false;
            }
            if (sp.kind == SpecialKind.Spell)
            {
                P.Machine.Change(new SpellState(P, sp.manaCost));
                return true;
            }
            if (!P.Stamina.CanAct) return false;
            P.Machine.Change(new AttackState(P, ArtAttack(P.ActiveWeapon, sp.id), sp.id == "TAJO_DEL_UMBRAL", sp.manaCost));
            return true;
        }

        /// <summary>Artes y sinergias físicas sobre el moveset actual (cero magia en P00).</summary>
        static AttackData ArtAttack(WeaponData w, string id)
        {
            var b = w != null ? (id == "TAJO_DEL_UMBRAL" ? w.heavy : w.light) : new AttackData();
            float dmg = id == "TAJO_DEL_UMBRAL" ? 1.5f
                      : id == SpecialResolver.CrossCut ? 1.8f
                      : id == "TAJO_DESPEDIDA" ? 1.35f : 1.3f;
            return new AttackData
            {
                damage = b.damage * dmg, poiseDamage = b.poiseDamage * 1.5f, staminaCost = b.staminaCost,
                windup = b.windup * 1.15f, active = b.active * 1.2f, recovery = b.recovery, cancelAt = b.cancelAt,
                reach = b.reach * 1.2f, radius = b.radius * 1.15f,
                lunge = id == "PASO_HENDIDO" ? b.lunge * 2.5f : id == "TAJO_DESPEDIDA" ? b.lunge * 1.4f : b.lunge,
            };
        }
    }

    // ------------------------------------------------------------------ estados

    public sealed class LocomotionState : PlayerState
    {
        public LocomotionState(PlayerController p) : base(p) { }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (TryStartBuffered()) return;

            Vector3 dir = P.MoveDirection();
            bool moving = dir.sqrMagnitude > 0.01f;
            var prof = P.Profile;
            bool sprint = P.SprintHeld && moving && P.Stamina.Drain(P.sprintPerSecond * Progression.SkillTree.SprintCostMultiplier);
            float speed = dir.magnitude * (sprint ? prof.sprint : prof.walk) * Progression.SkillTree.SpeedMultiplier;
            P.Motor.Move(dir * speed);

            // Con objetivo fijado se camina de lado mirándolo (salvo al correr).
            if (P.LockTarget != null && !sprint) P.Motor.Face(P.DirectionToLockTarget(), P.turnSpeed);
            else if (moving) P.Motor.Face(dir, P.turnSpeed);

            SetPose(RigPose.Locomotion, 0f, speed / prof.sprint);
        }
    }

    public sealed class AttackState : PlayerState
    {
        readonly bool _heavy;
        readonly int _combo;
        readonly AttackData _a;
        readonly float _manaCost;
        bool _struck;

        public const float CounterWindow = 1.2f, CounterBonus = 1.5f, RemateBonus = 1.3f;

        public AttackState(PlayerController p, bool heavy, int combo, float bonus = 1f) : base(p)
        {
            _heavy = heavy;
            _combo = combo;
            var activeWpn = p.ActiveWeapon;
            _a = activeWpn != null ? (heavy ? activeWpn.heavy : activeWpn.light) : new AttackData();
            // El tercer golpe seguido es el remate: más carga, más zancada y más daño.
            if (!heavy && combo % 3 == 2) _a = Finisher(_a);
            // Contraataque (nodo): el primer ligero justo después de un parry pega más.
            if (!heavy && combo == 0 && Progression.SkillTree.Has(Progression.SkillTree.Contraataque)
                && UnityEngine.Time.time - p.LastParryTime <= CounterWindow) bonus *= CounterBonus;
            if (!Mathf.Approximately(bonus, 1f)) _a = Scaled(_a, bonus);
            Bonus = bonus;
        }

        /// <summary>Multiplicador de técnica aplicado a este golpe (QA).</summary>
        public float Bonus { get; private set; } = 1f;
        public int Combo => _combo;

        static AttackData Scaled(AttackData a, float k) => new AttackData
        {
            damage = a.damage * k, poiseDamage = a.poiseDamage * k, staminaCost = a.staminaCost, windup = a.windup, active = a.active,
            recovery = a.recovery, cancelAt = a.cancelAt, reach = a.reach, radius = a.radius, lunge = a.lunge,
        };

        /// <summary>Arte o sinergia: el maná se cobra al empezar la ventana activa (compromiso), no antes.</summary>
        public AttackState(PlayerController p, AttackData a, bool heavy, float manaCost) : base(p)
        {
            _heavy = heavy;
            _a = a;
            _manaCost = manaCost;
        }

        static AttackData Finisher(AttackData a) => new AttackData
        {
            damage = a.damage * 1.35f, poiseDamage = a.poiseDamage * 1.6f, staminaCost = a.staminaCost * 1.2f,
            windup = a.windup * 1.2f, active = a.active * 1.15f, recovery = a.recovery * 1.25f, cancelAt = a.cancelAt,
            reach = a.reach * 1.15f, radius = a.radius, lunge = a.lunge * 1.8f,
        };

        public override void Enter()
        {
            P.Stamina.TrySpend(_a.staminaCost);
            if (Rig != null)
            {
                Rig.Heavy = _heavy;
                Rig.Mirror = _combo % 2 == 1;
                Rig.Combo = _combo % 3;
            }
            // Orientación inicial: objetivo fijado > dirección del stick.
            Vector3 face = P.LockTarget != null ? P.DirectionToLockTarget() : P.MoveDirection();
            P.Motor.FaceInstant(face);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            float t = Time;
            Vector3 move = Vector3.zero;

            if (t < _a.windup)
            {
                // Se puede corregir la puntería durante la primera parte de la preparación.
                if (t < _a.windup * 0.6f)
                {
                    Vector3 face = P.LockTarget != null ? P.DirectionToLockTarget() : P.MoveDirection();
                    P.Motor.Face(face, 240f);
                }
                if (t > _a.windup * 0.7f) move = P.transform.forward * (_a.lunge / (_a.windup * 0.3f + _a.active));
                SetPose(RigPose.Windup, t / _a.windup);
            }
            else if (t < _a.windup + _a.active)
            {
                if (!_struck)
                {
                    _struck = true;
                    if (_manaCost > 0f && !P.Mana.TrySpend(_manaCost))
                    {
                        P.Machine.Change(new LocomotionState(P)); // sin maná al comprometer: ni golpe ni gasto
                        return;
                    }
                    P.Hitbox.Begin(_a, _heavy);
                    AudioService.Play(_heavy ? Sfx.HeavySwing : Sfx.Swing, P.transform.position);
                }
                P.Hitbox.Tick();
                move = P.transform.forward * (_a.lunge / (_a.windup * 0.3f + _a.active));
                SetPose(RigPose.Strike, (t - _a.windup) / _a.active);
            }
            else if (t < _a.Total)
            {
                P.Hitbox.End();
                float rt = (t - _a.windup - _a.active) / _a.recovery;
                SetPose(RigPose.Recover, rt);
                if (rt >= _a.cancelAt)
                {
                    var b = P.PeekBuffer();
                    if (b == BufferedAction.Light && P.Stamina.CanAct)
                    {
                        P.ClearBuffer();
                        // Sin Encadenamiento la cadena es de dos golpes: el tercero vuelve a empezar.
                        int next = _combo + 1;
                        if (next % 3 == 2 && !Progression.SkillTree.Has(Progression.SkillTree.Encadenamiento)) next = 0;
                        P.Machine.Change(new AttackState(P, false, next));
                        return;
                    }
                    // Remate (nodo): ligero, ligero y pesado.
                    if (b == BufferedAction.Heavy && !_heavy && _combo % 3 == 1 && P.Stamina.CanAct
                        && Progression.SkillTree.Has(Progression.SkillTree.Remate))
                    {
                        P.ClearBuffer();
                        P.Machine.Change(new AttackState(P, true, 0, RemateBonus));
                        return;
                    }
                    if (b != BufferedAction.None && b != BufferedAction.Light && TryStartBuffered()) return;
                }
            }
            else
            {
                P.Machine.Change(new LocomotionState(P));
                return;
            }

            P.Motor.Move(move);
        }

        public override void Exit() => P.Hitbox.End();
    }

    public sealed class DodgeState : PlayerState
    {
        const float RollTime = 0.62f;
        const float BackstepTime = 0.36f;
        const float IFrameStart = 0.05f;
        const float IFrameEnd = 0.4f;

        Vector3 _dir;
        bool _backstep;
        float _duration, _roll, _scale;
        MovementProfile _prof;

        public DodgeState(PlayerController p) : base(p) { }

        public bool Invulnerable => Time >= IFrameStart && Time <= (_backstep ? 0.22f : IFrameEnd);

        public override void Enter()
        {
            _prof = P.Profile; // copia: cambiar de carga a mitad no altera esta esquiva
            P.Stamina.TrySpend(_prof.dodgeCost);
            _dir = P.MoveDirection();
            _backstep = _dir.sqrMagnitude < 0.01f;
            if (_backstep) _dir = -P.transform.forward;
            else P.Motor.FaceInstant(_dir);
            _dir.Normalize();
            _roll = _backstep ? BackstepTime : RollTime;
            _duration = _roll + _prof.dodgeRecovery;
            // Perfil de velocidad fijo; se escala para recorrer la distancia de la clase (∫ = 5,83·T en la rodada).
            _scale = _backstep ? 1f : _prof.dodgeDistance / ((8f - 6.5f / 3f) * RollTime);
            AudioService.Play(Sfx.Dodge, P.transform.position);
            VfxService.Dust(P.transform.position);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            float k = Mathf.Clamp01(Time / _roll);
            float speed = Time >= _roll ? 0f : _backstep ? Mathf.Lerp(6f, 0.5f, k) : Mathf.Lerp(8f, 1.5f, k * k) * _scale;
            P.Motor.Move(_dir * speed);
            if (_backstep) SetPose(RigPose.Backstep, k);
            else SetPose(RigPose.Dodge, k);

            if (Time >= _duration)
            {
                if (!TryStartBuffered()) P.Machine.Change(new LocomotionState(P));
            }
        }
    }

    /// <summary>
    /// Salto (V3.3 §05): impulso sqrt(2·g·h) con la altura del perfil tomada al saltar. El doble salto (nodo
    /// Doble Salto) da hasta el 75 % de esa altura, una vez por salto; se repone al aterrizar.
    /// Se despega parado, andando o corriendo (cada uno con su clip) y en el aire se conserva esa velocidad.
    /// </summary>
    public sealed class JumpState : PlayerState
    {
        public const string DoubleJumpSkill = "DOBLE_SALTO";
        MovementProfile _prof;
        float _airSpeed, _flight, _t0;
        public bool DoubleUsed { get; private set; }
        /// <summary>Velocidad horizontal al despegar respecto a la de correr (0 parado, ~0,7 andando, 1 corriendo).</summary>
        public float TakeoffSpeed01 { get; private set; }

        readonly float _forced;

        /// <param name="takeoff01">Solo QA: fija la velocidad de despegue que elige el clip (sin stick no se puede andar).</param>
        public JumpState(PlayerController p, float takeoff01 = -1f) : base(p) { _forced = takeoff01; }

        public override void Enter()
        {
            _prof = P.Profile;
            Vector3 dir = P.MoveDirection();
            bool moving = dir.sqrMagnitude > 0.01f;
            _airSpeed = moving && P.SprintHeld && P.Stamina.Value > 0f ? _prof.sprint : _prof.walk;
            TakeoffSpeed01 = _forced >= 0f ? _forced : moving ? dir.magnitude * _airSpeed / _prof.sprint : 0f;
            _airSpeed *= Progression.SkillTree.SpeedMultiplier;
            Launch(_prof.jumpHeight);
            AudioService.Play(Sfx.Dodge, P.transform.position, 0.6f);
        }

        public bool TryDoubleJump()
        {
            if (DoubleUsed || P.Motor.Grounded || !PlayerController.HasSkill(DoubleJumpSkill)) return false;
            DoubleUsed = true;
            Launch(_prof.DoubleJumpHeight);
            VfxService.Dust(P.transform.position);
            return true;
        }

        // Impulso y duración del vuelo en llano (2·v/g) para estirar el clip a ese tiempo.
        void Launch(float height)
        {
            P.Motor.Jump(height);
            _flight = Mathf.Max(0.2f, 2f * P.Motor.VerticalSpeed / -P.Motor.gravity);
            _t0 = Time;
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            Vector3 dir = P.MoveDirection();
            P.Motor.Move(dir * _airSpeed); // en el aire se mantiene la velocidad con la que se saltó
            if (dir.sqrMagnitude > 0.01f) P.Motor.Face(dir, P.turnSpeed * 0.5f);
            SetPose(RigPose.Jump, (Time - _t0) / _flight, TakeoffSpeed01);
            if (Time > 0.12f && P.Motor.Grounded) P.Machine.Change(new LocomotionState(P));
        }
    }

    public sealed class ParryState : PlayerState
    {
        // V3.3 §02: 0,12 s de anticipación, 0,16 s activa y 0,45 s de recuperación.
        const float WindowStart = 0.12f;
        const float WindowEnd = WindowStart + 0.16f;
        const float Duration = WindowEnd + 0.45f;

        public ParryState(PlayerController p) : base(p) { }

        public bool InWindow => Time >= WindowStart && Time <= WindowEnd;

        public override void Enter()
        {
            P.Stamina.TrySpend(P.parryCost);
            if (P.LockTarget != null) P.Motor.FaceInstant(P.DirectionToLockTarget());
            AudioService.Play(Sfx.Swing, P.transform.position, 0.5f);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            P.Motor.Move(Vector3.zero);
            SetPose(RigPose.Parry, Time / Duration);
            if (Time >= Duration) P.Machine.Change(new LocomotionState(P));
        }
    }

    /// <summary>
    /// Lanzar el hechizo de la mano izquierda (Llama Menor). Antes de <see cref="CommitAt"/> se puede interrumpir sin
    /// gasto; al comprometer se cobra el maná una vez y sale el proyectil. Pose provisional (sin clip de lanzamiento).
    /// </summary>
    public sealed class SpellState : PlayerState
    {
        public const float CommitAt = 0.45f;
        const float Duration = 0.95f;
        readonly float _cost;
        bool _cast;

        public SpellState(PlayerController p, float cost) : base(p) { _cost = cost; }

        public override void Enter()
        {
            if (P.LockTarget != null) P.Motor.FaceInstant(P.DirectionToLockTarget());
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            P.Motor.Move(Vector3.zero);
            SetPose(RigPose.Parry, Time / Duration);
            if (!_cast && Time >= CommitAt)
            {
                _cast = true;
                if (!P.Mana.TrySpend(_cost)) { P.Machine.Change(new LocomotionState(P)); return; }
                var prog = Progression.PlayerProgressionService.Current;
                float power = (prog != null ? Progression.PlayerProgressionService.SpellPower(prog) : 1f) * Progression.SkillTree.SpellPowerMultiplier;
                Vector3 dir = P.LockTarget != null ? P.DirectionToLockTarget() : P.transform.forward;
                SpellBolt.Fire(P.Vitals, P.transform.position + Vector3.up * 1.4f + P.transform.forward * 0.8f, dir, 30f * power);
            }
            if (Time >= Duration) P.Machine.Change(new LocomotionState(P));
        }
    }

    /// <summary>
    /// Consumible activo elegido con la cruceta abajo (Anexo P00 §05.5, §05.6, §06.4):
    /// Frasco de vida (1,10 s / compromiso 0,65 s / +45 HP, recargable en santuario) o consumible finito como
    /// Venda de lino funerario (1,30 s / compromiso 0,80 s / +25 HP, no recargable). Si no hay consumibles, Blocker lo impide sin animación.
    /// </summary>
    public sealed class HealState : PlayerState
    {
        public const float ApplyAt = 0.65f;
        public const float HealthAmount = 45f, ManaAmount = 30f;

        readonly string _itemId;
        readonly float _duration;
        readonly float _commitAt;
        readonly float _healHp;
        readonly float _healMana;
        readonly bool _isMana;
        readonly bool _isFinite;
        bool _applied;
        PlayerEquipmentVisuals _vis;

        public HealState(PlayerController p) : base(p)
        {
            var d = GameSession.Instance != null ? GameSession.Instance.Data : null;
            _itemId = d != null ? d.ActiveConsumableId : null;
            var def = ItemCatalog.Def(_itemId);
            _isMana = _itemId == ItemCatalog.ManaFlask;
            _isFinite = def != null && !def.rechargeableAtShrine;
            _duration = def != null && def.useDuration > 0.1f ? def.useDuration : 1.10f;
            _commitAt = def != null && def.commitSeconds > 0.05f ? def.commitSeconds : ApplyAt;
            _healHp = def != null && def.healHp > 0 ? def.healHp : HealthAmount;
            _healMana = def != null && def.healMana > 0 ? def.healMana : ManaAmount;
        }

        /// <summary>Motivo para no empezar (sin consumibles, sin cargas o recurso lleno), o null.</summary>
        public static string Blocker(PlayerController p)
        {
            var s = GameSession.Instance;
            if (s == null) return "";
            var d = s.Data;
            string activeId = d.ActiveConsumableId;
            if (string.IsNullOrEmpty(activeId))
                return "No tienes ningún consumible.";

            if (activeId == ItemCatalog.ManaFlask)
            {
                if (d.manaFlasks <= 0) return "No quedan pociones de maná.";
                if (p.Mana.Value >= p.Mana.max) return "El maná ya está lleno.";
                return null;
            }
            if (activeId == ItemCatalog.LifeFlask)
            {
                if (d.maxFlasks <= 0) return "No tienes ningún consumible.";
                if (s.Flasks <= 0) return "No quedan frascos.";
                if (p.Vitals.Health >= p.Vitals.maxHealth) return "La vida ya está llena.";
                return null;
            }

            if (d.ConsumableCount(activeId) <= 0) return "No quedan usos de ese consumible.";
            if (p.Vitals.Health >= p.Vitals.maxHealth) return "La vida ya está llena.";
            return null;
        }

        public override void Enter()
        {
            _vis = P.GetComponent<PlayerEquipmentVisuals>();
            if (_vis != null) _vis.SetUsingConsumable(_itemId);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            Vector3 dir = P.MoveDirection();
            P.Motor.Move(dir * P.Profile.walk * 0.3f);
            if (dir.sqrMagnitude > 0.01f && P.LockTarget == null) P.Motor.Face(dir, 360f);
            SetPose(RigPose.Heal, Time / _duration, 0.2f);

            if (!_applied && Time >= _commitAt)
            {
                _applied = true;
                var s = GameSession.Instance;
                bool ok = s != null && (_isMana
                    ? s.TryConsumeManaFlask()
                    : _isFinite ? s.TryConsumeFiniteConsumable(_itemId) : s.TryConsumeFlask());
                if (!ok) { P.Machine.Change(new LocomotionState(P)); return; }
                if (_isMana) P.Mana.Set(P.Mana.Value + _healMana);
                else P.Vitals.Heal(_healHp);
                AudioService.Play(Sfx.Heal, P.transform.position);
                VfxService.Heal(P.transform.position, 1.70f);
            }
            if (Time >= _duration) P.Machine.Change(new LocomotionState(P));
        }

        public override void Exit()
        {
            if (_vis != null) _vis.SetUsingConsumable(null);
        }
    }

    /// <summary>Estado pasivo durante la secuencia cinemática de despertar en C00.</summary>
    public sealed class AwakeningState : PlayerState
    {
        public AwakeningState(PlayerController p) : base(p) { }
        public override void Enter() => P.ClearBuffer();
        public override void Tick(float dt) { base.Tick(dt); P.ClearBuffer(); }
    }

    /// <summary>
    /// Estado de recogida de objeto en mundo (Anexo P00 §03.3): 0,75 s totales con compromiso atómico en 0,45 s.
    /// Si es interrumpido por daño antes de 0,45 s, libera el bloqueo y el objeto sigue intacto en el mundo.
    /// </summary>
    public sealed class PickupState : PlayerState
    {
        public const float Duration = 0.75f;
        public const float CommitAt = 0.45f;

        readonly WorldPickup _pickup;
        bool _committed;

        public PickupState(PlayerController p, WorldPickup pickup) : base(p)
        {
            _pickup = pickup;
        }

        public override void Enter()
        {
            P.ClearBuffer();
            if (_pickup != null)
            {
                _pickup.LockInteraction(true);
                Vector3 toItem = _pickup.transform.position - P.transform.position;
                toItem.y = 0f;
                if (toItem.sqrMagnitude > 0.005f) P.Motor.FaceInstant(toItem.normalized);
            }
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            P.Motor.Move(Vector3.zero);
            SetPose(RigPose.Pickup, Mathf.Clamp01(Time / Duration));

            if (!_committed && Time >= CommitAt)
            {
                _committed = true;
                if (_pickup != null) _pickup.CommitCollect(P);
            }

            if (Time >= Duration)
                P.Machine.Change(new LocomotionState(P));
        }

        public override void Exit()
        {
            if (!_committed && _pickup != null)
                _pickup.LockInteraction(false);
        }
    }

    public sealed class StaggerState : PlayerState
    {
        readonly float _duration;

        public StaggerState(PlayerController p, float duration) : base(p) { _duration = duration; }

        public override void Enter() => P.ClearBuffer();

        public override void Tick(float dt)
        {
            base.Tick(dt);
            float k = Time / _duration;
            P.Motor.Move(-P.transform.forward * Mathf.Lerp(2.5f, 0f, k));
            SetPose(RigPose.Stagger, k);
            if (Time >= _duration) P.Machine.Change(new LocomotionState(P));
        }
    }

    public sealed class DeadState : PlayerState
    {
        const float RespawnAfter = 3f;
        bool _requested;

        public DeadState(PlayerController p) : base(p) { }

        public override void Enter()
        {
            P.ClearBuffer();
            P.Hitbox.End();
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            P.Motor.Move(Vector3.zero);
            SetPose(RigPose.Dead, Time);
            if (!_requested && Time >= RespawnAfter)
            {
                _requested = true;
                P.Respawn();
            }
        }
    }
}
