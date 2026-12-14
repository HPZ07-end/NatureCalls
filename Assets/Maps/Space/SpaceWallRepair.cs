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
        public float HoldSeconds => 3f;
        public override Vector3 AimPoint => HitArea.bounds.center;
        public override float Distance => 1.8f;
        public override bool CanInteract(InteractionContext context) => !context.Online && !context.Busy && context.Player != null &&
            Preview != null && Preview.Broken.activeInHierarchy && HitArea != null &&
            Vector3.Distance(context.Player.ViewOrigin, HitArea.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        private bool HammerHeld(Movement player) => Item.FindCarriedBy(player) == Hammer;
        private bool PlateReady() => Plate != null && !Plate.Stored && !Plate.IsPickedUp && Plate.gameObject.activeInHierarchy &&
            Vector3.Distance(Plate.AimPoint, HitArea.bounds.center) <= PlateRadius;
        public override string Prompt(InteractionContext context) => !HammerHeld(context.Player) ? "需要手持锤子" :
            !PlateReady() ? "请先把钢板放在破洞附近" : "按住 E 维修（3 秒）";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context) || !HammerHeld(context.Player) || !PlateReady()) return false;
            Plate.Store(HitArea.bounds.center);
            Preview.SetBroken(false);
            InstalledPatch.SetActive(true);
            return true;
        }
        public void ResetPatch() { if (InstalledPatch != null) InstalledPatch.SetActive(false); }
    }
}
