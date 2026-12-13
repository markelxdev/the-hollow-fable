using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Enemigo único opcional (élite): no reaparece al descansar; su derrota se guarda en el flag.</summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class UniqueEnemy : MonoBehaviour
    {
        public string flagId = "C_ELITE_DEFEATED";

        void Awake() => GetComponent<Damageable>().Died += _ =>
        {
            // Desactivar colisionador de combate al caer para no bloquear nunca la salida del nicho ni el pickup posterior (§04.8).
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            foreach (var col in GetComponentsInChildren<Collider>())
                if (!col.isTrigger) col.enabled = false;

            var s = GameSession.Instance;
            if (s == null || s.HasFlag(flagId)) return;
            s.SetFlag(flagId);
            s.Save();

            foreach (var wp in FindObjectsByType<WorldPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (wp.requiredFlag == flagId) wp.RefreshVisualState(force: true);
        };

        void Start()
        {
            var brain = GetComponent<EnemyBrain>();
            if (brain != null) brain.respawns = false;
            if (GameSession.Instance != null && GameSession.Instance.HasFlag(flagId)) gameObject.SetActive(false);
        }
    }
}
