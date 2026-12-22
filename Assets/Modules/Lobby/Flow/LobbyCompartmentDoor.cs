using System.Collections;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The closed compartment door. Locked until the room starts; afterwards E opens it.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyCompartmentDoor : InteractableComponent
    {
        public int Slot;
        public Transform Leaf;
        public float OpenAngle = 95;
        public float Seconds = .5f;
        [Min(.1f)] public float InteractionDistance = 1.8f;

        private bool open;
        private Coroutine motion;

        public override float Distance => InteractionDistance;
        public bool IsOpen => open;

        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            Vector3.Distance(context.Player.transform.position, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline?.Phase is LobbyFlowPhase.Meeting or LobbyFlowPhase.MapDoorUnlocked or LobbyFlowPhase.MapSelected) return open ? "E 关门" : "E 开门";
            if (room == null) return "隔间门 · 已锁";
            if (Unlocked(room)) return open ? "E 关上隔间门" : "E 开门 · 走向对面镜子";
            return room.Phase.Value == LobbyPhase.Waiting
                ? "隔间门 · 房主开始后解锁"
                : "隔间门 · 已锁";
        }

        public override bool Perform(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline?.Phase is LobbyFlowPhase.Meeting or LobbyFlowPhase.MapDoorUnlocked or LobbyFlowPhase.MapSelected)
            {
                if (motion == null) motion = StartCoroutine(Swing(open = !open));
                return true;
            }
            if (room == null || !Unlocked(room)) { LobbyRoom.PublishFeedback("房间还没开始，隔间门锁着。"); return true; }
            if (motion == null) room.SetCompartmentRpc(Slot, !open);
            return true;
        }

        private static bool Unlocked(LobbyRoom room) =>
            room.Phase.Value == LobbyPhase.Meeting || room.Phase.Value == LobbyPhase.MapDoorUnlocked ||
            room.Phase.Value == LobbyPhase.MapSelected;

        private IEnumerator Swing(bool toOpen)
        {
            if (Leaf == null) yield break;
            var from = Leaf.localRotation;
            var to = Quaternion.Euler(0, toOpen ? OpenAngle : 0, 0);
            for (float elapsed = 0; elapsed < Seconds; elapsed += Time.deltaTime)
            {
                Leaf.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, elapsed / Seconds));
                yield return null;
            }
            Leaf.localRotation = to;
            motion = null;
        }

        private void Update()
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline != null) return;
            bool target = room != null && (room.OpenCompartments.Value & (1 << Slot)) != 0;
            if (open == target) return;
            open = target;
            if (motion != null) StopCoroutine(motion);
            motion = StartCoroutine(Swing(open));
        }
    }
}
