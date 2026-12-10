using UnityEngine;
using NatureCalls.Player;

namespace NatureCalls.Facility
{
    /// <summary>Small, ray-addressable flush control. The toilet body is not a flush target.</summary>
    public sealed class ToiletFlushButton : InteractableComponent, IInteractableProvider
    {
        public bool SnapOnStart = true;
        [SerializeField] private Toilet toilet;
        public Toilet Toilet => toilet != null ? toilet : GetComponentInParent<Toilet>();
        public override int Priority => 110;
        public override float Distance => 1.5f;
        public System.Collections.Generic.IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint => transform.position;
        public override bool CanInteract(InteractionContext context) => Toilet != null && context.Player != null && Vector3.Distance(context.Player.transform.position, transform.position) <= Distance &&
            !Toilet.IsBroken && (Map.PalaceRound.Current != null || Toilet.ConnectedPipe == null || Toilet.ConnectedPipe.HasSupply) && (Toilet.Plumbing==null || !Toilet.Plumbing.HandleFault) && (!Toilet.IsOccupied || Toilet.Occupant == context.Player);
        public override string Prompt(InteractionContext context) => Map.PalaceRound.Current != null ? "按住蓄力，松开冲水 · " + Toilet.WaterPrompt : "E  冲水";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (Map.PalaceRound.Current != null) return Toilet.PalaceFlush(.6f);
            if (Toilet.ConnectedPipe != null && Toilet.ConnectedPipe.IsBlocked) Toilet.Backflow();
            else Toilet.Flush(); // a working flush swirls and empties the bowl
            Map.PalaceRound.Current?.RecordUse(this);
            return true;
        }
        public void SetToilet(Toilet value) => toilet = value;

        private void Start() { if(SnapOnStart)SnapToModel(); }

        /// <summary>
        /// The scenes place this target at one fixed offset per toilet, which misses the real button on most models
        /// (behind the tank on Map2, at the front on Playground, under the floor on Map3). Move it onto the model's
        /// flush part (a renderer named Flush/Button/Handle/Lever) and cover it; failing that, the top of the tank at
        /// the back of the toilet.
        /// </summary>
        public void SnapToModel()
        {
            var owner = Toilet;
            if (owner == null) return;
            var root = owner.OpenUseArea == null && owner.transform.parent != null && owner.transform.parent.GetComponent<StallDoor>() == null
                ? owner.transform.parent : owner.transform;
            Bounds? part = null, whole = null;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is LineRenderer || renderer.transform.IsChildOf(transform)) continue;
                var name = renderer.name.ToLowerInvariant();
                if (name.Contains("flush") || name.Contains("button") || name.Contains("handle") || name.Contains("lever")) { if (part == null) part = renderer.bounds; }
                if (whole == null) whole = renderer.bounds; else { var b = whole.Value; b.Encapsulate(renderer.bounds); whole = b; }
            }
            if (whole == null) return;
            Vector3 centre, size;
            if (part.HasValue) { centre = part.Value.center; size = part.Value.size; }
            else
            {
                var front = Vector3.ProjectOnPlane((owner.Anchor != null ? owner.Anchor.position : whole.Value.center) - owner.TargetCenter, Vector3.up);
                front = front.sqrMagnitude > .0001f ? front.normalized : -owner.transform.forward;
                var b = whole.Value;
                float depth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(front.x), 0, Mathf.Abs(front.z))));
                centre = new Vector3(b.center.x, b.max.y - .03f, b.center.z) - front * depth * .7f;
                size = new Vector3(.12f, .05f, .08f);
            }
            transform.position = centre;
            var reach = Vector3.Max(size + Vector3.one * .04f, Vector3.one * .1f); // easy to hit with the crosshair
            if (TryGetComponent<BoxCollider>(out var box)) { box.center = Vector3.zero; var local = transform.InverseTransformVector(reach); box.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)); }
            else if (TryGetComponent<SphereCollider>(out var sphere)) { sphere.center = Vector3.zero; sphere.radius = reach.magnitude * .5f / Mathf.Max(.0001f, transform.lossyScale.x); }
        }
    }
}
