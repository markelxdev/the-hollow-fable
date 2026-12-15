using System.Collections;
using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    public sealed class WaterJetValve : Interactable
    {
        public string flagId = "Q2_D1";
        public GameObject jetVisual;
        public Transform wheelMesh;

        bool Stopped => FableProgressionService.Flag(flagId);

        public override string Prompt => "Cerrar aliviadero";

        void Start() => SyncVisual();

        void SyncVisual()
        {
            if (jetVisual != null) jetVisual.SetActive(!Stopped);
            if (wheelMesh != null && Stopped) wheelMesh.localEulerAngles = new Vector3(0f, 0f, 120f);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Stopped;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Stopped) return;
            s.SetFlag(flagId);
            s.Save();
            SyncVisual();
            AudioService.Play(Sfx.Gate, transform.position);
            HUDMessages.Show("El chorro de agua cede. El sendero de cera queda seco.");
        }
    }
}
