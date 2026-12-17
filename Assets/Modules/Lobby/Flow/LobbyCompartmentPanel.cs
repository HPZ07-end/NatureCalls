using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.UI;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The screen above the compartment toilet: the room list and the ready buttons.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyCompartmentPanel : InteractableComponent
    {
        public int Slot;
        [Min(.1f)] public float InteractionDistance = 2.4f;

        public override float Distance => InteractionDistance;

        private TextMesh sign;

        private void Awake() => sign = GetComponentInChildren<TextMesh>();

        private void LateUpdate()
        {
            if (sign == null || !UnityEngine.Camera.main) return;
            var eye = UnityEngine.Camera.main.transform.position;
            var offset = eye - transform.position;
            // The font material draws through walls. Only show the sign from its own stall.
            var visible = Mathf.Abs(offset.x) < 1.375f && offset.z < 0 && -offset.z <= InteractionDistance;
            sign.GetComponent<Renderer>().enabled = visible;
            var text = LobbyLocal.Room == null ? "<房间>\nE 创建 / 加入" : "<房间>\nE 查看房间";
            if (sign.text != text) sign.text = text;
        }

        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            Vector3.Distance(context.Player.ViewOrigin, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (room == null) return "E 创建或加入房间";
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
            LobbyController.RequestCompartmentPanel();
            return true;
        }
    }
}
