using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Campana local repetible (V03, V04, prado). Cada una cambia solo lo suyo: fuerza la oración de una procesión,
    /// mueve a ciertos enemigos durante unos segundos (llamar, retirarse a su nido) o llama a las ovejas.
    /// Si tiene <see cref="flagId"/>, el primer toque lo pone para siempre (abre una puerta). Enfriamiento entre toques.
    /// </summary>
    public sealed class LocalBell : Interactable
    {
        public string flagId;
        public string verb = "Tocar la campana";
        [TextArea] public string message;
        public Transform swing;
        public float cooldown = 8f;

        [Header("Efectos")]
        public Procession procession;
        public float prayerSeconds = 6f;
        public EnemyBrain[] movers = new EnemyBrain[0];
        public Vector3[] moveTo = new Vector3[0];
        public float moveSeconds = 8f;
        public bool callsSheep;
        public float sheepRadius = 45f;

        float _ready, _swing;
        Quaternion _rest;

        public override string Prompt => verb;

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && Time.time >= _ready;

        void Start()
        {
            if (swing != null) _rest = swing.localRotation;
        }

        void Update()
        {
            if (swing == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            swing.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 22f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player) => Ring();

        public void Ring()
        {
            if (Time.time < _ready) return;
            _ready = Time.time + cooldown;
            _swing = 1f;
            AudioService.Play(Sfx.Bell, transform.position);
            var s = GameSession.Instance;
            if (!string.IsNullOrEmpty(flagId) && s != null && !s.HasFlag(flagId))
            {
                s.SetFlag(flagId);
                s.Save();
            }
            if (procession != null) procession.ForcePrayer(prayerSeconds);
            for (int i = 0; i < movers.Length; i++)
                if (movers[i] != null && movers[i].isActiveAndEnabled && !movers[i].Vitals.IsDead)
                    movers[i].Hold(moveSeconds, i < moveTo.Length ? moveTo[i] : (Vector3?)null);
            if (callsSheep) Sheep.Call(transform.position, sheepRadius);
            if (!string.IsNullOrEmpty(message)) HUDMessages.Show(message);
        }
    }
}
