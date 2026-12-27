using NatureCalls.Player;
using NatureCalls.Facility;
using UnityEngine;
using UnityEngine.Events;

namespace NatureCalls.Map
{
    [RequireComponent(typeof(Collider))]
    public sealed class DressingMirror : InteractableComponent
    {
        [Min(.1f)] public float InteractionDistance = 1.5f;
        public Transform StandingPoint;
        public UnityEvent PlayerEntered = new UnityEvent();
        public UnityEvent PlayerExited = new UnityEvent();
        public UnityEvent Interacted = new UnityEvent();

        private Movement nearbyPlayer;

        private void Start()
        {
            if (!StandingPoint || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // The decorative wall fixture has no light. Aim below it at the
            // standing mark so the face stays visible against the bright room.
            var lamp = new GameObject("Mirror fill").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            var mark = StandingPoint.position;
            lamp.transform.position = mark + StandingPoint.forward * 1.05f + Vector3.up * 2.05f;
            lamp.transform.LookAt(mark + Vector3.up * 1.55f);
            lamp.type = LightType.Spot;
            lamp.range = 2.35f;
            lamp.spotAngle = 105f;
            lamp.innerSpotAngle = 68f;
            lamp.intensity = .95f;
            lamp.shadows = LightShadows.None;
        }

        public bool CanInteract(Movement player) => player != null &&
            Vector3.Distance(player.transform.position, transform.position) <= InteractionDistance;

        public override float Distance => InteractionDistance;
        public override bool CanInteract(InteractionContext context) => CanInteract(context.Player);
        public override string Prompt(InteractionContext context) => "E  换装  ·  按住左键或右键上拖，摸领口或头换色";
        public override bool Perform(InteractionContext context) => Interact(context.Player);

        public bool Interact(Movement player)
        {
            if (!CanInteract(player)) return false;
            Interacted.Invoke();
            return true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<Movement>();
            if (player == null || nearbyPlayer == player) return;
            nearbyPlayer = player;
            PlayerEntered.Invoke();
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<Movement>();
            if (player == null || nearbyPlayer != player) return;
            nearbyPlayer = null;
            PlayerExited.Invoke();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (nearbyPlayer == null) return;
            nearbyPlayer = null;
            PlayerExited.Invoke();
        }
    }
}
