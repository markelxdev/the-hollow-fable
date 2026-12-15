using System.Collections.Generic;
using HollowFable.AI;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Patrulla lineal/cíclica determinista sobre waypoints XZ mientras el actor no está persiguiendo.</summary>
    public sealed class PatrolRouteWalker : MonoBehaviour
    {
        public Vector3[] waypoints = new Vector3[0];
        public float patrolSpeed = 1.45f;
        public float pauseAtPoint = 0.65f;

        EnemyBrain _brain;
        HollowFable.Core.CharacterMotor _motor;
        int _index;
        int _dir = 1;
        float _pauseTimer;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _motor = GetComponent<HollowFable.Core.CharacterMotor>();
            if (_brain != null) _brain.wanderRadius = 0.05f;
        }

        void Update()
        {
            if (waypoints == null || waypoints.Length < 2 || _brain == null || _brain.Vitals == null || _brain.Vitals.IsDead)
                return;
            if (_brain.Held) return;

            // Si el jugador está cerca y percibido, EnemyBrain toma el control de persecución/ataque
            var pc = PlayerController.Instance;
            if (pc != null && !pc.Vitals.IsDead)
            {
                var per = GetComponent<Perception>();
                if (per != null && per.CanPerceive(pc.Vitals, pc.SprintHeld)) return;
                if (Vector3.Distance(transform.position, pc.transform.position) < _brain.attackRange * 1.4f) return;
            }

            if (_pauseTimer > 0f)
            {
                _pauseTimer -= Time.deltaTime;
                return;
            }

            Vector3 target = waypoints[Mathf.Clamp(_index, 0, waypoints.Length - 1)];
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.magnitude <= 0.35f)
            {
                _pauseTimer = pauseAtPoint;
                if (_index + _dir >= waypoints.Length || _index + _dir < 0) _dir = -_dir;
                _index = Mathf.Clamp(_index + _dir, 0, waypoints.Length - 1);
                return;
            }

            if (_motor != null)
            {
                _motor.Move(to.normalized * patrolSpeed);
                _motor.Face(to.normalized, 220f);
            }
        }
    }
}
