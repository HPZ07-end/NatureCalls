using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.UI;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The compartment toilet opens the water menu.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyCompartmentPanel : InteractableComponent
    {
        public int Slot;
        [Min(.1f)] public float InteractionDistance = 2.4f;

        public override float Distance => InteractionDistance;

        private void Awake()
        {
            // Retain the existing E target and remove the old wall display from view.
            foreach (var child in GetComponentsInChildren<Renderer>()) child.enabled = false;
            if (TryGetComponent<BoxCollider>(out var target) && target.isTrigger)
            {
                target.center += new Vector3(0, -.58f, -.52f);
                target.size += new Vector3(0, 1.16f, .75f);
            }
        }

        internal Archive.ToiletRollInteraction ReadingRack;
        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            !(ReadingRack && ReadingRack.Aimed(context)) &&
            Vector3.Distance(context.Player.ViewOrigin, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline != null) return LobbyLocal.Offline.Phase == LobbyFlowPhase.Waiting
                ? "E 查看房间 · 准备并开始" : LobbyController.MeetingHint;
            if (room == null) return "靠近马桶看向水面 · E 打开大厅";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "E 查看房间 · 准备后等房主开始",
                LobbyPhase.Meeting => "E 查看房间 · 出门去镜子前准备",
                LobbyPhase.MapDoorUnlocked => "E 查看房间 · 去左边地图门",
                LobbyPhase.MapSelected => "E 查看房间 · 等待房主开门",
                LobbyPhase.Departing => "正在出发…",
                _ => "E 查看房间"
            };
        }

        public override bool Perform(InteractionContext context)
        {
            if (LobbyLocal.Offline == null || LobbyLocal.Offline.Phase == LobbyFlowPhase.Waiting)
                LobbyController.RequestCompartmentPanel();
            return true;
        }
    }
}
