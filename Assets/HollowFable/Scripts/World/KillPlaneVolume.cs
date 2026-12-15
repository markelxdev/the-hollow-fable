using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.World
{
    /// <summary>
    /// Plano de recuperación ante caída fuera de cota (HF_P00_ARCH_2: centro [140, -32, 200], tamaño [340, 1, 460]).
    /// Devuelve al jugador a su último spawn seguro sin marcar la fábula como reparada ni dejar Ecos inalcanzables
    /// en el vacío, y recoloca en su origen a cualquier enemigo que caiga fuera de malla.
    /// </summary>
    public sealed class KillPlaneVolume : MonoBehaviour
    {
        public Vector3 size = new Vector3(340f, 1f, 460f);
        public string fallbackSpawnId = "START_C00";

        bool _recovering;

        public Bounds WorldBounds => new Bounds(transform.position, size);

        void Update()
        {
            var b = WorldBounds;
            float triggerY = transform.position.y + size.y * 0.5f;

            var pc = PlayerController.Instance;
            if (pc != null && !pc.Vitals.IsDead && !_recovering)
            {
                Vector3 pos = pc.transform.position;
                if (b.Contains(pos) || pos.y <= triggerY)
                    RecoverPlayer(pc, instant: false);
            }

            for (int i = EnemyBrain.All.Count - 1; i >= 0; i--)
            {
                var eb = EnemyBrain.All[i];
                if (eb == null || eb.Vitals == null || eb.Vitals.IsDead) continue;
                Vector3 ep = eb.transform.position;
                if (b.Contains(ep) || ep.y <= triggerY)
                    eb.ResetToSpawn();
            }
        }

        public Vector3 ResolveSafeSpawn(out Quaternion rot)
        {
            var data = GameSession.Instance != null ? GameSession.Instance.Data : null;
            string desiredId = data != null && data.sceneName == SceneManager.GetActiveScene().name && !string.IsNullOrEmpty(data.shrineId)
                ? data.shrineId
                : fallbackSpawnId;

            var sp = SpawnPoint.Find(desiredId) ?? SpawnPoint.Find(fallbackSpawnId) ?? SpawnPoint.Find(SpawnPoint.DefaultId);
            if (sp != null)
            {
                rot = sp.transform.rotation;
                return sp.transform.position;
            }
            rot = Quaternion.identity;
            return new Vector3(108f, -10f, 15f);
        }

        public void RecoverPlayer(PlayerController pc, bool instant)
        {
            if (pc == null) return;
            Vector3 targetPos = ResolveSafeSpawn(out Quaternion targetRot);
            if (instant)
            {
                pc.Motor.Teleport(targetPos, targetRot);
                if (PlayerCamera.Instance != null) PlayerCamera.Instance.SnapBehindTarget();
                return;
            }

            _recovering = true;
            SceneTransition.FadeThrough(() =>
            {
                pc.Motor.Teleport(targetPos, targetRot);
                if (PlayerCamera.Instance != null) PlayerCamera.Instance.SnapBehindTarget();
                HUDMessages.Show("La oscuridad bajo la cripta te devuelve a piedra firme.");
                _recovering = false;
            }, 0.45f);
        }
    }
}
