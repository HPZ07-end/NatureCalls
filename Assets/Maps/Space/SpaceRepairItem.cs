using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Local prototype prop; repair behavior is intentionally not defined yet.</summary>
    public sealed class SpaceRepairItem : Item
    {
        public override Vector3 AimPoint => GetComponent<Collider>() is Collider target ? target.bounds.center : base.AimPoint;
        protected override Vector3 PickupPosition => AimPoint;
        protected override void Awake() { PickupHeightOffset = 1f; base.Awake(); }
        private Collider ignoredPlayer;
        private float stopAt;
        public bool LaunchInZeroGravity(NatureCalls.Player.Movement player, Vector3 position, Vector3 direction, float strength)
        {
            if (!Drop(player, position, direction.normalized * Mathf.Lerp(2f, 8f, Mathf.Clamp01(strength)))) return false;
            var body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            ignoredPlayer = player.GetComponent<Collider>();
            if (ignoredPlayer != null)
                foreach (var shape in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(shape, ignoredPlayer, true);
            stopAt = Time.time + 8f;
            return true;
        }
        private void FixedUpdate()
        {
            if (stopAt > 0 && (IsPickedUp || Time.time >= stopAt)) StopFlight();
        }
        private void OnCollisionEnter(Collision collision)
        {
            if (stopAt > 0) StopFlight();
        }
        private void StopFlight()
        {
            stopAt = 0;
            if (ignoredPlayer != null)
                foreach (var shape in GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(shape, ignoredPlayer, false);
            ignoredPlayer = null;
            var body = GetComponent<Rigidbody>();
            if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; body.useGravity = false; }
        }
    }
}
