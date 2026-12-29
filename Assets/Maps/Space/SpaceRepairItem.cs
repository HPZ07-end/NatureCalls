using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Space tools drift only during an active throw.</summary>
    public class SpaceRepairItem : Item
    {
        public override Vector3 AimPoint => GetComponent<Collider>() is Collider target ? target.bounds.center : base.AimPoint;
        protected override Vector3 PickupPosition => AimPoint;
        private Map.SpaceCleaningModel fittings;
        protected override void Awake()
        {
            PickupHeightOffset = 1f;
            base.Awake();
            if (name == "Hammer" && !Core.RuntimeMode.Dedicated && transform.Find("Hammer_Head"))
                fittings = new Map.SpaceCleaningModel(transform);
        }

        protected virtual void OnDestroy() => fittings?.Release();
        internal bool InFlight => stopAt > 0;
        public override bool CanPickupForHand(NatureCalls.Player.Movement player) => !InFlight && base.CanPickupForHand(player);
        private Collider ignoredPlayer;
        private float stopAt;
        private float flightDistance, maxFlightDistance;
        private Vector3 lastFlightPosition;
        public bool CanRestAt(Vector3 position, Quaternion rotation) => CanRestAt(this, position, rotation);
        internal static bool CanRestAt(Item item, Vector3 position, Quaternion rotation)
        {
            var transform = item.transform;
            var shape = item.GetComponent<Collider>();
            if (shape == null) return false;
            var center = shape is BoxCollider box ? box.center : shape is SphereCollider sphere ? sphere.center : Vector3.zero;
            var centerWorld = position + rotation * Vector3.Scale(center, transform.lossyScale);
            var half = shape is BoxCollider b ? Vector3.Scale(b.size * .5f, transform.lossyScale) :
                shape is SphereCollider s ? Vector3.one * s.radius * Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z)) : Vector3.one * .1f;
            half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
            foreach (var other in Physics.OverlapBox(centerWorld, half, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (other == null || other.transform.IsChildOf(transform) || other.isTrigger) continue;
                if (Physics.ComputePenetration(shape, position, rotation, other, other.transform.position, other.transform.rotation, out _, out var depth) && depth > .005f) return false;
            }
            return true;
        }
        public bool LaunchInZeroGravity(NatureCalls.Player.Movement player, Vector3 position, Vector3 direction, float strength)
        {
            if (!Drop(player, position, direction.normalized * Mathf.Lerp(2f, 8f, Mathf.Clamp01(strength)))) return false;
            FindFirstObjectByType<Map.SpacePracticeRound>()?.Released(this);
            Physics.SyncTransforms();
            var body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            flightDistance = 0f;
            maxFlightDistance = Mathf.Lerp(.6f, 7f, Mathf.Clamp01(strength));
            lastFlightPosition = body.position;
            ignoredPlayer = player.GetComponent<Collider>();
            if (ignoredPlayer != null)
                foreach (var shape in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(shape, ignoredPlayer, true);
            stopAt = Time.time + 8f;
            return true;
        }
        protected void FixedUpdate()
        {
            if (stopAt <= 0) return;
            var body = GetComponent<Rigidbody>();
            flightDistance += Vector3.Distance(body.position, lastFlightPosition);
            lastFlightPosition = body.position;
            if (IsPickedUp || Time.time >= stopAt || flightDistance >= maxFlightDistance) StopFlight();
        }
        protected void OnCollisionEnter(Collision collision)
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
