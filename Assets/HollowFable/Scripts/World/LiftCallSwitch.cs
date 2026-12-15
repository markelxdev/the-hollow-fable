using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Palanca de llamada situada en el desembarco inferior y superior de un ascensor de jaula.</summary>
    public sealed class LiftCallSwitch : Interactable
    {
        public Lift lift;
        public float stationY;
        public Transform leverArm;

        public override string Prompt
        {
            get
            {
                if (lift == null || !lift.IsEnabled) return "Examinar mecanismo";
                return Mathf.Abs(lift.CurrentY - stationY) > 0.25f ? "Llamar ascensor" : "Accionar ascensor";
            }
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && lift != null && !lift.IsMoving;

        public override void Interact(PlayerController player)
        {
            if (lift == null) return;
            if (lift.CallOrSendFromStation(stationY) && leverArm != null)
                leverArm.localEulerAngles = new Vector3(0f, 0f, leverArm.localEulerAngles.z > 180f ? 28f : -28f);
        }
    }
}
