using HollowFable.Fables;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// C_BOSS_FOG (Z=142 en P00): cortina de niebla violeta en el vano L09 (C-S2 → C07).
    /// Permite cruzar de sur a norte hacia la arena del Sacristán, impide la retirada hacia C-S2
    /// mientras el combate está activo y desaparece definitivamente tras derrotar al jefe.
    /// </summary>
    public sealed class BossFogGate : MonoBehaviour
    {
        public string defeatedFlag = "C_BOSS_DEFEATED";
        public GameObject fogVisual;
        public GameObject retreatBlocker;
        public Renderer fogRenderer;
        public float arenaThresholdZ = 143.1f;

        MaterialPropertyBlock _mpb;

        void Update()
        {
            bool defeated = FableProgressionService.Flag(defeatedFlag);
            if (fogVisual != null && fogVisual.activeSelf == defeated)
                fogVisual.SetActive(!defeated);

            if (defeated)
            {
                if (retreatBlocker != null && retreatBlocker.activeSelf)
                    retreatBlocker.SetActive(false);
                return;
            }

            var p = PlayerController.Instance;
            bool insideArena = p != null && !p.Vitals.IsDead &&
                               Mathf.Abs(p.transform.position.y - transform.position.y) < 8f &&
                               Mathf.Abs(p.transform.position.x - transform.position.x) < 40f &&
                               p.transform.position.z > arenaThresholdZ;
            bool lockRetreat = BossEncounter.Engaged != null || insideArena;
            if (retreatBlocker != null && retreatBlocker.activeSelf != lockRetreat)
                retreatBlocker.SetActive(lockRetreat);

            if (fogRenderer != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                fogRenderer.GetPropertyBlock(_mpb);
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 1.9f);
                _mpb.SetColor("_BaseColor", new Color(0.52f * pulse, 0.26f * pulse, 0.86f * pulse, 0.62f));
                fogRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
