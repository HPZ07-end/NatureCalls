using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Local practice prototype, not a network-authoritative repair.</summary>
    public sealed class SpaceWallRepair : InteractableComponent, IHoldInteractable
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
        public override bool CanInteract(InteractionContext context) => !context.Online && !context.Busy && context.Player != null &&
            Preview != null && Preview.Broken.activeInHierarchy && HitArea != null &&
            Vector3.Distance(context.Player.ViewOrigin, HitArea.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        private bool HammerHeld(Movement player) => Item.FindCarriedBy(player) == Hammer;
        public bool CarryingPlate(Movement player) => Plate != null && Plate.PickedUpBy == player && !PlateAligned;
        public override string Prompt(InteractionContext context) => CarryingPlate(context.Player) ? "按 E 对准钢板位置" :
            !PlateAligned ? "请拿钢板对准破洞" : !HammerHeld(context.Player) ? "钢板已对准，请拿锤子" : "按住 E 维修（3 秒）";
        public bool AlignPlate(InteractionContext context)
        {
            if (!CanInteract(context) || !CarryingPlate(context.Player)) return false;
            Plate.Store(HitArea.bounds.center);
            PlateAligned = true;
            if (InstalledPatch != null) InstalledPatch.SetActive(true);
            return true;
        }
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context) || !HammerHeld(context.Player) || !PlateAligned) return false;
            Preview.SetBroken(false);
            InstalledPatch.SetActive(true);
            return true;
        }
        public void ResetPatch() { PlateAligned = false; if (InstalledPatch != null) InstalledPatch.SetActive(false); }
    }
}
