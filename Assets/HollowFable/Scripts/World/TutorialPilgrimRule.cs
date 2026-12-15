using System.Collections.Generic;
using HollowFable.AI;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Regla canónica de PIL_TUT en C01: radio de detección de 8 m y límite sur en Z = 64 m
    /// para no invadir el cadáver del escudo y el frasco en Z = 60 m.
    /// </summary>
    public sealed class TutorialPilgrimRule : MonoBehaviour
    {
        public float aggroRadius = 8f;
        public float stopAtZ = 64f;

        EnemyBrain _brain;
        Perception _perception;
        HollowFable.Core.CharacterMotor _motor;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _perception = GetComponent<Perception>();
            _motor = GetComponent<HollowFable.Core.CharacterMotor>();
            ApplyPerception();
        }

        public void ApplyPerception()
        {
            if (_perception == null) _perception = GetComponent<Perception>();
            if (_perception != null)
            {
                _perception.sightRange = aggroRadius;
                _perception.hearingRange = Mathf.Min(_perception.hearingRange, 2.8f);
            }
        }

        void LateUpdate()
        {
            if (_brain == null || _brain.Vitals == null || _brain.Vitals.IsDead) return;
            Vector3 p = transform.position;
            if (p.z < stopAtZ)
            {
                Vector3 clamped = new Vector3(p.x, p.y, stopAtZ);
                if (_motor != null) _motor.Teleport(clamped, transform.rotation);
                else transform.position = clamped;
                _brain.Hold(0.8f, clamped + Vector3.forward * 1.2f);
            }
        }
    }
}
