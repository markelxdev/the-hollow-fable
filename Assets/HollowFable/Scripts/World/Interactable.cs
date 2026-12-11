using System.Collections.Generic;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Base de todo lo que se usa con Interactuar (E / Triángulo).</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        public float radius = 2f;

        /// <summary>Verbo mostrado junto al glifo: "Descansar", "Recoger"…</summary>
        public abstract string Prompt { get; }

        public virtual Vector3 InteractionPoint => transform.position;

        public virtual bool CanInteract(PlayerController player) => isActiveAndEnabled;

        public abstract void Interact(PlayerController player);

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);
    }
}
