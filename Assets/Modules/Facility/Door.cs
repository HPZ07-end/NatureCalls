using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    // Room doors share the existing interaction and server-authoritative facility contracts.
    // StallDoor retains the separate stall locking rules.
    public sealed class Door : InteractableComponent, ISharedState, IInteractableProvider
    {
        public Transform Leaf;
        public BoxCollider Panel;
        public float OpenAngle = 90;
        public bool InitiallyOpen;
        [Tooltip("Keep the panel solid while open when its full motion should block players.")]
        public bool SolidWhenOpen;
        public bool Locked { get; internal set; }
        public bool IsOpen { get; private set; }
        public int SharedEntryCount => 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Transform Target => Leaf;
        public override Vector3 AimPoint => Panel.bounds.center;

        private PalaceSpring swing;
        private void Awake()
        {
            SetOpen(InitiallyOpen);
            ApplyRotation();
            swing.Reset(IsOpen?1:0);
        }

        private Quaternion TargetRotation => Quaternion.Euler(0, IsOpen ? OpenAngle : 0, 0);
        private void ApplyRotation() => Leaf.localRotation = TargetRotation;
        private void Update()
        {
            if(Map.MapRules.Current.Palace)
            {
                float goal=IsOpen?1:0;
                if(swing.Position==goal && swing.Velocity==0) return;
                float force=LastTouch.Force;
                float leverage=Panel.center.x<0 ? -LastTouch.Side : LastTouch.Side;
                float angle=swing.Advance(goal,Time.deltaTime,17,12+force*3+leverage);
                Leaf.localRotation=Quaternion.Euler(0,OpenAngle*Mathf.Clamp(angle,0,1.009f),0);
            }
            else if (Map.MapRules.Current.InteractionChoices)
                Leaf.localRotation = Quaternion.RotateTowards(Leaf.localRotation, TargetRotation, 310f * Time.deltaTime);
        }

        public override bool CanInteract(InteractionContext context)
        {
            if (context.Player == null || Panel == null) return false;
            var origin = context.Player.ViewOrigin;
            return Vector3.Distance(origin, Panel.ClosestPoint(origin)) <= Distance;
        }

        public override string Prompt(InteractionContext context) => Locked ? "已锁 · 万能钥匙 G 开锁" : IsOpen ? "E  关门" : "E  开门";
        public override bool Perform(InteractionContext context)
        {
            if (Locked || !CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            SetOpen(!IsOpen);
            return true;
        }

        public void SetOpen(bool value)
        {
            if (value && Locked) return;
            IsOpen = value;
            // Leaf is a dedicated hinge pivot: identity is its authored closed pose.
            if (!Map.MapRules.Current.InteractionChoices && !Map.MapRules.Current.Palace) ApplyRotation();
            // Match StallDoor: an open leaf remains a ray target without narrowing the passage.
            Panel.isTrigger = value && !SolidWhenOpen;
            Physics.SyncTransforms();
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)(Locked ? 2 : IsOpen ? 1 : 0));
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            Locked = value.State == 2;
            SetOpen(value.State == 1);
        }
        public void ReleaseOwner(ulong clientId) { }
    }
}
