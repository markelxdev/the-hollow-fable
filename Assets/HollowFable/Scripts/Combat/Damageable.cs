using System;
using UnityEngine;

namespace HollowFable.Combat
{
    public enum Team
    {
        Player,
        Enemy,
    }

    public struct DamageInfo
    {
        public float Amount;
        public float PoiseDamage;
        public bool Heavy;
        public Damageable Attacker;
        public Vector3 HitPoint;
        public Vector3 Direction;     // del atacante hacia el objetivo
        public bool Unblockable;      // ni la esquiva ni el parry lo anulan (onda de la campana: hay que saltarla)
    }

    public enum HitResult
    {
        Ignored,  // i-frames, mismo equipo, muerto
        Hit,
        Parried,
    }

    /// <summary>
    /// Vida + poise (equilibrio). Al romper la poise se produce un tambaleo.
    /// <see cref="Interceptor"/> permite al dueño anular un golpe (esquiva, parry).
    /// </summary>
    public sealed class Damageable : MonoBehaviour
    {
        public Team team = Team.Enemy;
        public float maxHealth = 100f;
        public float maxPoise = 40f;
        /// <summary>Factor del daño recibido (Piel de Hierro en el jugador).</summary>
        public float damageTakenMultiplier = 1f;
        [Tooltip("Tope de un solo golpe, en fracción de la vida máxima (el jugador: 0,5; nunca muere de un golpe con la vida llena).")]
        [Range(0.05f, 1f)] public float maxHitFraction = 1f;
        [Tooltip("Segundos sin recibir golpes antes de recuperar la poise.")]
        public float poiseRegenDelay = 2f;
        public float poiseRegenPerSecond = 30f;
        [Tooltip("Altura del punto de impacto / marcador de fijado.")]
        public float centerHeight = 1.1f;

        public float Health { get; private set; }
        public float Poise { get; private set; }
        public bool IsDead => Health <= 0f;
        public float Health01 => maxHealth > 0 ? Health / maxHealth : 0f;
        public Vector3 Center => transform.position + Vector3.up * centerHeight;
        public float LastHitTime { get; private set; } = -100f;

        /// <summary>Devuelve un resultado distinto de Hit para anular el golpe.</summary>
        public Func<DamageInfo, HitResult> Interceptor;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> PoiseBroken;
        public event Action<DamageInfo> Died;
        public event Action<DamageInfo> Parried; // lanzado sobre el que hizo el parry

        void Awake() => ResetVitals();

        void Update()
        {
            if (!IsDead && Time.time - LastHitTime > poiseRegenDelay)
                Poise = Mathf.MoveTowards(Poise, maxPoise, poiseRegenPerSecond * Time.deltaTime);
        }

        public void ResetVitals()
        {
            Health = maxHealth;
            Poise = maxPoise;
        }

        public void SetHealth(float value)
        {
            if (IsDead) return;
            Health = Mathf.Clamp(value, 1f, maxHealth);
        }

        /// <summary>Cambia la salud máxima; la diferencia se suma (o resta) a la salud actual.</summary>
        public void SetMaxHealth(float newMax)
        {
            float delta = newMax - maxHealth;
            maxHealth = newMax;
            if (!IsDead) Health = Mathf.Clamp(Health + delta, 1f, maxHealth);
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Health = Mathf.Min(maxHealth, Health + amount);
        }

        public HitResult ApplyDamage(DamageInfo info)
        {
            if (IsDead) return HitResult.Ignored;
            if (info.Attacker != null && info.Attacker.team == team) return HitResult.Ignored;

            if (Interceptor != null)
            {
                var r = Interceptor(info);
                if (r == HitResult.Parried)
                {
                    Parried?.Invoke(info);
                    return r;
                }
                if (r != HitResult.Hit) return r;
            }

            LastHitTime = Time.time;
            Health = Mathf.Max(0f, Health - Mathf.Min(info.Amount * damageTakenMultiplier, maxHealth * maxHitFraction));
            Poise -= info.PoiseDamage;

            Damaged?.Invoke(info);

            if (IsDead)
            {
                Died?.Invoke(info);
            }
            else if (Poise <= 0f)
            {
                Poise = maxPoise;
                PoiseBroken?.Invoke(info);
            }
            return HitResult.Hit;
        }

        /// <summary>Mata sin pasar por interceptores (caídas al vacío, scripts).</summary>
        public void Kill()
        {
            if (IsDead) return;
            Health = 0f;
            Died?.Invoke(new DamageInfo());
        }
    }
}
