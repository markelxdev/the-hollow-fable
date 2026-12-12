using System;
using System.Collections.Generic;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>
    /// Zona de golpe frontal del dueño. Durante la ventana activa barre una esfera
    /// delante del personaje y golpea una sola vez a cada objetivo por ataque.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class Hitbox : MonoBehaviour
    {
        public float height = 1.1f;
        [Tooltip("Multiplicador de daño físico del dueño (Fuerza en el jugador).")]
        public float damageMultiplier = 1f;

        static readonly Collider[] Buffer = new Collider[24];

        readonly HashSet<Damageable> _hit = new HashSet<Damageable>();
        Damageable _owner;
        AttackData _attack;
        bool _heavy;

        public bool Active { get; private set; }

        /// <summary>Se lanza al conectar un golpe (objetivo, resultado).</summary>
        public event Action<Damageable, HitResult> Connected;

        void Awake() => _owner = GetComponent<Damageable>();

        public void Begin(AttackData attack, bool heavy)
        {
            _attack = attack;
            _heavy = heavy;
            _hit.Clear();
            Active = true;
        }

        public void End() => Active = false;

        /// <summary>Llamar cada frame durante la ventana activa.</summary>
        public void Tick()
        {
            if (!Active || _attack == null) return;

            Vector3 center = transform.position + Vector3.up * height + transform.forward * (_attack.reach * 0.6f);
            int n = Physics.OverlapSphereNonAlloc(center, _attack.radius + _attack.reach * 0.4f, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var target = Buffer[i].GetComponentInParent<Damageable>();
                if (target == null || target == _owner || target.IsDead || _hit.Contains(target)) continue;
                if (target.team == _owner.team) continue;

                // Debe estar delante (abanico de ~150º).
                Vector3 to = target.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > 75f) continue;
                if (to.magnitude > _attack.reach + _attack.radius + 0.5f) continue;

                _hit.Add(target);
                var info = new DamageInfo
                {
                    Amount = _attack.damage * damageMultiplier,
                    PoiseDamage = _attack.poiseDamage,
                    Heavy = _heavy,
                    Attacker = _owner,
                    HitPoint = target.Center,
                    Direction = to.sqrMagnitude > 0.001f ? to.normalized : transform.forward,
                };
                var result = target.ApplyDamage(info);
                if (result == HitResult.Hit)
                {
                    AudioService.Play(Sfx.Hit, info.HitPoint);
                    VfxService.Hit(info.HitPoint, info.Direction, _heavy);
                    // Hitstop: más largo al golpear con un pesado; corto cuando el golpeado es el jugador.
                    HitStop.Freeze(target.team == Team.Player ? HitStop.Hurt : _heavy ? HitStop.Heavy : HitStop.Light);
                }
                else if (result == HitResult.Parried)
                {
                    VfxService.Parry(Vector3.Lerp(info.HitPoint, transform.position + Vector3.up * 1.3f, 0.5f));
                    HitStop.Freeze(HitStop.Parry);
                }
                Connected?.Invoke(target, result);
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (_attack == null) return;
            Gizmos.color = Active ? Color.red : new Color(1f, 0.5f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * height + transform.forward * (_attack.reach * 0.6f),
                                  _attack.radius + _attack.reach * 0.4f);
        }
#endif
    }
}
