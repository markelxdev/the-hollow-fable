using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Rey de los Peregrinos: KING_CALL. Alza el bastón y la corona tintinea (1,5 s; 2,5 s en fase 2), luego convoca
    /// hasta 2 peregrinos temporales en los marcadores (máximo 4 por intento, sin Ecos, enfriamiento 22 s).
    /// Tocar BELL_A/BELL_B durante la llamada la cancela y lo tambalea 1,8 s; las campanas comparten 14 s de espera.
    /// Al caer el Rey, los convocados se retiran.
    /// </summary>
    [RequireComponent(typeof(BossEncounter))]
    public sealed class KingRite : MonoBehaviour
    {
        public EnemyBrain[] adds = new EnemyBrain[0];
        public Vector3[] markers = new Vector3[0];
        public float cooldown = 22f, bellCooldown = 14f;
        public int maxTotal = 4, maxActive = 2;

        BossEncounter _boss;
        EnemyBrain _brain;
        Damageable _vitals;
        float _next, _callEnd, _bellReady;
        int _summoned;

        public bool Calling => _callEnd > 0f;
        public bool BellReady => Time.time >= _bellReady;
        public int ActiveAdds
        {
            get
            {
                int n = 0;
                foreach (var a in adds) if (a != null && a.gameObject.activeSelf && !a.Vitals.IsDead) n++;
                return n;
            }
        }

        void Awake()
        {
            _boss = GetComponent<BossEncounter>();
            _brain = GetComponent<EnemyBrain>();
            _vitals = GetComponent<Damageable>();
            _next = Time.time + 8f;
        }

        void Update()
        {
            if (_vitals.IsDead)
            {
                foreach (var a in adds) if (a != null) a.gameObject.SetActive(false);
                _callEnd = 0f;
                enabled = false;
                return;
            }
            if (BossEncounter.Engaged != _boss) return;
            if (Calling && Time.time >= _callEnd) Summon();
            else if (!Calling && Time.time >= _next && _summoned < maxTotal && ActiveAdds < maxActive) BeginCall();
        }

        public void BeginCall()
        {
            float windup = _vitals.Health01 <= 0.5f ? 2.5f : 1.5f;
            _callEnd = Time.time + windup;
            _brain.Hold(windup);
            AudioService.Play(Sfx.Bell, transform.position, 0.7f);
            HUDMessages.Show("La corona tintinea: el Rey llama a la procesión.", windup);
        }

        void Summon()
        {
            _callEnd = 0f;
            _next = Time.time + cooldown;
            int slot = 0;
            foreach (var a in adds)
            {
                if (_summoned >= maxTotal || ActiveAdds >= maxActive) break;
                if (a == null || a.gameObject.activeSelf || (a.Vitals != null && a.Vitals.IsDead)) continue; // Vitals llega en Awake, al activarse
                a.transform.position = markers.Length > 0 ? markers[slot++ % markers.Length] : transform.position + transform.forward * 4f;
                a.gameObject.SetActive(true);
                _summoned++;
            }
        }

        /// <summary>Toque de BELL_A o BELL_B.</summary>
        public void RingBell(Vector3 at)
        {
            if (!BellReady) return;
            _bellReady = Time.time + bellCooldown;
            AudioService.Play(Sfx.Bell, at);
            if (!Calling || _vitals.IsDead)
            {
                HUDMessages.Show("La campana suena sola. Nadie la escucha ahora.");
                return;
            }
            _callEnd = 0f;
            _next = Time.time + cooldown;
            _brain.Hold(0f);
            _brain.Stagger(1.8f);
            HUDMessages.Show("La campana rompe la llamada. El Rey se tambalea.");
        }
    }
}
