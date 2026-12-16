using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Pickup-only AED placeholder for the local space prototype.</summary>
    public sealed class SpaceAED : Item
    {
        protected override void Awake() { PickupHeightOffset = 1f; base.Awake(); }
    }
}
