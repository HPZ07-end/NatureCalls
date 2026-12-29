using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Shared wall state. Only the server advances online repairs.</summary>
    public sealed class SpaceWallRepair : InteractableComponent, IHoldInteractable, ISharedState
    {
        public SpaceWallDamagePreview Preview;
        public SpaceRepairItem Hammer;
        public SpaceRepairItem Plate;
        public Collider HitArea;
        public GameObject InstalledPatch;
        public float PlateRadius = 1.5f;
        public bool PlateAligned { get; private set; }
        public float HoldSeconds => 3f;
        public override Vector3 AimPoint => HitArea.bounds.center;
        public override float Distance => 1.8f;
        public override bool CanInteract(InteractionContext context) => (!context.Online || MapRules.Current.Space) && !context.Busy && context.Player != null &&
            Preview != null && Preview.Broken.activeInHierarchy && HitArea != null &&
            Vector3.Distance(context.Player.ViewOrigin, HitArea.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        private bool HammerHeld(Movement player) => Item.FindInSlot(player, player.ActiveHand) == Hammer;
        public bool CarryingPlate(Movement player) => Plate != null && Item.FindInSlot(player, player.ActiveHand) == Plate && !PlateAligned;
        public override string Prompt(InteractionContext context) => CarryingPlate(context.Player) ? "按 F 对准钢板位置" :
            !PlateAligned ? "请拿钢板对准破洞" : !HammerHeld(context.Player) ? "钢板已对准，请拿锤子" : "F  维修";
        public bool AlignPlate(InteractionContext context)
        {
            if (!CanInteract(context) || !CarryingPlate(context.Player)) return false;
            Plate.Store(HitArea.bounds.center);
            Archive.ArchiveTracker.Report(context.Player, "plate");
            PlateAligned = true;
            if (InstalledPatch != null) InstalledPatch.SetActive(true);
            return true;
        }
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context) || !HammerHeld(context.Player) || !PlateAligned) return false;
            Preview.SetBroken(false);
            Archive.ArchiveTracker.Report(context.Player, "hammer");
            InstalledPatch.SetActive(true);
            return true;
        }
        public float Progress { get; private set; }
        public bool Leaking => Preview && Preview.Broken.activeInHierarchy;
        public int SharedEntryCount => 1;
        // Low bits are the breach and plate flags. The remaining bits hold progress in thousandths.
        public SharedFacilityValue ReadShared(int index) => new((ushort)(
            (Leaking ? 1 : 0) | (PlateAligned ? 2 : 0) | (Mathf.RoundToInt(Progress * 1000) << 2)));
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            bool broken = (value.State & 1) != 0;
            if (broken != Leaking) Preview.SetBroken(broken);
            PlateAligned = (value.State & 2) != 0;
            Progress = (value.State >> 2) / 1000f;
            if (InstalledPatch) InstalledPatch.SetActive(PlateAligned);
        }
        public void ReleaseOwner(ulong clientId) { }
        internal void SetProgress(float fraction) => Progress = Mathf.Clamp01(fraction);
        public void ResetPatch() { Progress = 0; PlateAligned = false; if (InstalledPatch != null) InstalledPatch.SetActive(false); }
    }
}
