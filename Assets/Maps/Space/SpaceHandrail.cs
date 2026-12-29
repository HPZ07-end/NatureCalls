using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class SpaceHandrail : InteractableComponent
    {
        public BoxCollider Panel;
        public override Vector3 AimPoint => Panel.bounds.center;
        public override float Distance => 1.8f;
        public override bool CanInteract(InteractionContext context) => (!context.Online || MapRules.Current.Space) && !context.Busy && context.Player != null && Panel != null &&
            Vector3.Distance(context.Player.ViewOrigin, Panel.ClosestPoint(context.Player.ViewOrigin)) < Distance;
        public override string Prompt(InteractionContext context) => "E  抓住扶手";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            var state = context.Player.GetComponent<SpaceHandrailFlight>();
            if (state == null) state = context.Player.gameObject.AddComponent<SpaceHandrailFlight>();
            return state.Grab(this);
        }
    }

    public sealed class SpaceHandrailFlight : MonoBehaviour
    {
        public bool Holding { get; private set; }
        public bool Flying { get; private set; }
        public float Charge { get; private set; }
        private float remaining;
        private Vector3 direction;
        private CharacterController controller;
        private Movement movement;
        private void Awake() { controller = GetComponent<CharacterController>(); movement = GetComponent<Movement>(); }
        public bool Grab(SpaceHandrail rail)
        {
            if (Holding || Flying || rail == null || !controller.enabled) return false;
            var away = Vector3.ProjectOnPlane(movement.ViewOrigin - rail.Panel.bounds.center, Vector3.up);
            if (away.sqrMagnitude > .001f) movement.LookAt(movement.ViewOrigin + away.normalized * 5f);
            Holding = true; Charge = 0f;
            Archive.ArchiveTracker.Local(movement, "rail");
            return true;
        }
        public void Cancel() { Holding = false; Charge = 0f; }
        public void Stop() { Holding = false; Flying = false; Charge = 0f; remaining = 0f; }
        public void ChargeFor(float seconds) { if (Holding) Charge = Mathf.Clamp01(Charge + seconds / 1.5f); }
        public void Launch()
        {
            if (!Holding) return;
            direction = movement.ViewRotation * Vector3.forward;
            remaining = Mathf.Lerp(1f, 5f, Charge);
            Holding = false; Charge = 0f; Flying = true;
        }
        public void Advance(float deltaTime)
        {
            if (!Flying || !controller.enabled) return;
            float step = Mathf.Min(remaining, 4f * deltaTime);
            var before = transform.position;
            var flags = controller.Move(direction * step);
            remaining -= step;
            if (flags != CollisionFlags.None || Vector3.Distance(before, transform.position) < step * .25f || remaining <= .001f) Flying = false;
        }
    }
}
