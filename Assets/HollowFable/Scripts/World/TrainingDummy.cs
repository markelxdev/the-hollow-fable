using HollowFable.Combat;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Muñeco del patio (H05): recibe golpes y se recompone. Sin cerebro, así que no da Ecos.</summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        Damageable _d;

        void Awake()
        {
            _d = GetComponent<Damageable>();
            _d.Damaged += _ => _d.SetHealth(_d.maxHealth);
        }
    }
}
