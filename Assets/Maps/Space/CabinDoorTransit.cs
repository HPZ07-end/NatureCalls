using NatureCalls.Facility;
using NatureCalls.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>
    /// A fixed passage. Only the local player's position changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CabinDoorTransit : InteractableComponent
    {
        public Transform Inside;
        public Transform Outside;
        public BoxCollider Panel;
        public string InsideName;
        public string OutsideName;
        public override Transform Target => transform;
        public override Vector3 AimPoint => Panel != null ? Panel.bounds.center : transform.position;
        public override float Distance => 2f;

        public override bool CanInteract(InteractionContext context)
        {
            if ((context.Online && !MapRules.Current.Space) || context.Busy || context.Player == null || Panel == null || Inside == null || Outside == null)
                return false;
            var origin = context.Player.ViewOrigin;
            return Vector3.Distance(origin, Panel.ClosestPoint(origin)) <= Distance;
        }

        public override string Prompt(InteractionContext context) => IsOutside(context.Player)
            ? "E  " + (string.IsNullOrEmpty(InsideName) ? "进入舱室" : "进入 " + InsideName + " 舱")
            : "E  " + (string.IsNullOrEmpty(OutsideName) ? "离开舱室" : "进入 " + OutsideName + " 舱");

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            Move(context.Player, IsOutside(context.Player) ? Inside : Outside);
            if (context.Player.TryGetComponent<NatureCalls.Input.PlayerInput>(out var input)) input.SpaceTransits++;
            Archive.ArchiveTracker.Local(context.Player, "door");
            return true;
        }

        private bool IsOutside(Movement player) =>
            Vector3.SqrMagnitude(player.transform.position - Outside.position) <= Vector3.SqrMagnitude(player.transform.position - Inside.position);

        private static void Move(Movement player, Transform destination)
        {
            var controller = player.GetComponent<CharacterController>();
            var offset = destination.position - player.transform.position;
            if (controller != null) controller.enabled = false;
            var sync = player.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (sync != null && sync.CanCommitToTransform)
                sync.Teleport(destination.position, destination.rotation, player.transform.localScale);
            else player.transform.SetPositionAndRotation(destination.position, destination.rotation);
            if (controller != null) controller.enabled = true;
            CinemachineCore.OnTargetObjectWarped(player.transform, offset);
            Physics.SyncTransforms();
        }
    }
}
