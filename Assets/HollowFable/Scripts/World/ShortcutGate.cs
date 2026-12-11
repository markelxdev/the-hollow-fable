using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Atajo: una verja que sólo se abre desde un lado (el de su eje +Z).
    /// Una vez abierta queda abierta para siempre (flag guardado).
    /// </summary>
    public sealed class ShortcutGate : Interactable
    {
        public string gateId = "gate";
        [Tooltip("Barrotes que se mueven (con su collider).")]
        public Transform bars;
        public Vector3 openOffset = new Vector3(0f, -3.4f, 0f);
        public float openSeconds = 1.6f;

        Vector3 _closedPos;
        bool _open;
        float _anim = -1f;

        public override string Prompt => OnOpenSide(PlayerController.Instance) ? "Abrir verja" : "Examinar verja";

        void Start()
        {
            if (bars != null) _closedPos = bars.localPosition;
            if (GameSession.Instance != null && GameSession.Instance.HasFlag(gateId))
            {
                _open = true;
                if (bars != null) bars.localPosition = _closedPos + openOffset;
            }
        }

        void Update()
        {
            if (_anim < 0f || bars == null) return;
            _anim += Time.deltaTime / openSeconds;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_anim));
            bars.localPosition = _closedPos + openOffset * k;
            if (_anim >= 1f) _anim = -1f;
        }

        bool OnOpenSide(PlayerController p)
        {
            if (p == null) return false;
            return Vector3.Dot(p.transform.position - transform.position, transform.forward) > 0f;
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !_open;

        public override void Interact(PlayerController player)
        {
            if (!OnOpenSide(player))
            {
                HUDMessages.Show("No se abre desde este lado.");
                return;
            }
            _open = true;
            _anim = 0f;
            AudioService.Play(Sfx.Gate, transform.position);
            HUDMessages.Show("Se ha abierto un atajo.");
            if (GameSession.Instance != null)
            {
                GameSession.Instance.SetFlag(gateId);
                GameSession.Instance.Save();
            }
        }
    }
}
