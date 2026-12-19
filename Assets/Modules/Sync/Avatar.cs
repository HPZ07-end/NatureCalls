using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Network
{
    /// <summary>
    /// A networked player: gives control, input and the camera to the owner only, and shares the owner's posture.
    /// Appearance, needs and facility requests live in <see cref="AvatarAppearance"/>, <see cref="NeedsSync"/>
    /// and <see cref="DoorSync"/> on the same object.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(Movement), typeof(Posture))]
    public sealed class Avatar : NetworkBehaviour
    {
        public NetworkVariable<PostureState> SharedPosture = new(PostureState.Standing,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> SharedAirborne = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<byte> SharedActiveHand = new((byte)HandSide.Right,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<byte> SharedThrowAim = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private Movement movement;
        private Posture posture;
        private PlayerAppearance appearance;
        private Map.Playground world;

        public override void OnNetworkSpawn()
        {
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
            appearance = GetComponent<PlayerAppearance>();
            world = FindFirstObjectByType<Map.Playground>();
            SharedPosture.OnValueChanged += PostureChanged;
            posture.Set(SharedPosture.Value);
            posture.Changed += PublishPosture;
            SharedAirborne.OnValueChanged += AirborneChanged;
            appearance.SetRemoteAirborne(SharedAirborne.Value);
            SharedActiveHand.OnValueChanged += ActiveHandChanged;
            movement.ActiveHand = SharedActiveHand.Value == (byte)HandSide.Left ? HandSide.Left : HandSide.Right;
            if (IsOwner) SharedActiveHand.Value = (byte)movement.ActiveHand;
            movement.SetControl(IsOwner);
            var playerInput = GetComponent<PlayerInput>();
            playerInput.enabled = IsOwner;
            if (IsOwner) playerInput.CaptureMouse = true;
            if (IsOwner) world.Camera.Bind(movement);
        }

        private void PublishPosture(PostureState value)
        {
            if (IsSpawned && IsOwner) SharedPosture.Value = value;
        }

        private void PostureChanged(PostureState previous, PostureState current) => posture.Set(current);
        private void AirborneChanged(bool previous, bool current) => appearance.SetRemoteAirborne(current);
        private void ActiveHandChanged(byte previous, byte current) =>
            movement.ActiveHand = current == (byte)HandSide.Left ? HandSide.Left : HandSide.Right;
        public void PublishActiveHand(HandSide hand)
        {
            if (IsSpawned && IsOwner) SharedActiveHand.Value = (byte)hand;
        }
        public void PublishThrowAim(bool aiming, HandSide hand)
        {
            if (IsSpawned && IsOwner) SharedThrowAim.Value = (byte)(aiming ? hand == HandSide.Left ? 1 : 2 : 0);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        public void PlayReachRpc() => appearance.PlayReach();

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        public void PlayHandReachRpc(HandSide side) => appearance.PlayHandReach(side);

        private void LateUpdate()
        {
            if (IsSpawned && IsOwner && SharedAirborne.Value != movement.Airborne)
                SharedAirborne.Value = movement.Airborne;
        }

        public override void OnNetworkDespawn()
        {
            SharedPosture.OnValueChanged -= PostureChanged;
            SharedAirborne.OnValueChanged -= AirborneChanged;
            SharedActiveHand.OnValueChanged -= ActiveHandChanged;
            if (posture != null) posture.Changed -= PublishPosture;
            if (movement != null) movement.SetControl(false);
            GetComponent<PlayerInput>().enabled = false;
            if (world != null && world.Camera.Target == movement) world.Camera.Unbind();
        }
    }
}
