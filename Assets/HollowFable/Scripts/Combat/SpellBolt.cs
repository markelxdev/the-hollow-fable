using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>
    /// Proyectil de Llama Menor (placeholder visual: fuego del VfxService, sin malla final).
    /// Avanza en línea recta y golpea una sola vez al primer objetivo de otro equipo.
    /// </summary>
    public sealed class SpellBolt : MonoBehaviour
    {
        const float Speed = 16f, Life = 1.4f, Radius = 0.45f;
        static readonly Collider[] Buffer = new Collider[16];

        /// <summary>Proyectiles lanzados desde el arranque (para la QA).</summary>
        public static int Fired { get; private set; }

        Damageable _owner;
        Vector3 _dir;
        float _damage, _age;

        public static SpellBolt Fire(Damageable owner, Vector3 origin, Vector3 dir, float damage)
        {
            Fired++;
            var go = new GameObject("LlamaMenor");
            go.transform.position = origin;
            var bolt = go.AddComponent<SpellBolt>();
            bolt._owner = owner;
            bolt._dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            bolt._damage = damage;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 4f;
            light.intensity = 3f;
            VfxService.AttachFire(go.transform, 0.5f);
            AudioService.Play(Sfx.Whisper, origin);
            return bolt;
        }

        void Update()
        {
            _age += Time.deltaTime;
            transform.position += _dir * Speed * Time.deltaTime;
            int n = Physics.OverlapSphereNonAlloc(transform.position, Radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var target = Buffer[i].GetComponentInParent<Damageable>();
                if (target == null)
                {
                    // Pared o suelo: el hechizo se apaga.
                    if (_owner == null || !Buffer[i].transform.IsChildOf(_owner.transform)) { Destroy(gameObject); return; }
                    continue;
                }
                if (target == _owner || target.IsDead || (_owner != null && target.team == _owner.team)) continue;
                target.ApplyDamage(new DamageInfo
                {
                    Amount = _damage, PoiseDamage = 10f, Attacker = _owner, HitPoint = target.Center, Direction = _dir,
                });
                VfxService.Hit(target.Center, _dir, false);
                Destroy(gameObject);
                return;
            }
            if (_age >= Life) Destroy(gameObject);
        }
    }
}
