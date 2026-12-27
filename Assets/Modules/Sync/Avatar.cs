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
        /// <summary>Server-owned hit-stun countdown in seconds; zero is the fully recovered state.</summary>
        public NetworkVariable<float> SharedStunRemaining = new(0f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        /// <summary>Server-owned Palace penalty. <see cref="Spray"/> derives its phases from the shared clock.</summary>
        public NetworkVariable<SprayState> SharedSpray = new(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private static Facility.PalaceItemConfig Balance => Map.MapRules.Current.Palace ? Facility.PalaceItemConfig.Current : null;
        public static float MinImpactSpeed => Balance?.impactSpeed ?? 2.6f;
        public static float MaxImpactSpeed => Balance?.maxImpactSpeed ?? 8f;
        public static float MinStunSeconds => Balance?.minStun ?? 1.35f;
        public static float MaxStunSeconds => Balance?.maxStun ?? 3f;
        public static float StunGraceSeconds => Balance?.grace ?? .35f;
        private float localStunRemaining, stunGraceUntil, nextStunPublish;
        private int stunEvents;
        private AudioSource stunAudio;
        private static AudioClip stunClip;
        public bool IsStunned => localStunRemaining > 0f;
        public float StunRemaining => Mathf.Max(0f, localStunRemaining);
        public float LastStunDuration { get; private set; }
        public int StunEvents => stunEvents;
        public int StunFeedbackPlays { get; private set; }
        private Movement movement;
        private Posture posture;
        private PlayerAppearance appearance;
        private Map.Playground world;

        private void Awake() => CacheComponents();
        private void CacheComponents()
        {
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
            appearance = GetComponent<PlayerAppearance>();
            if (Map.MapRules.Current.Palace && !TryGetComponent<Spray>(out _)) gameObject.AddComponent<Spray>();
        }

        public override void OnNetworkSpawn()
        {
            CacheComponents();
            world = FindFirstObjectByType<Map.Playground>();
            SharedPosture.OnValueChanged += PostureChanged;
            posture.Set(SharedPosture.Value);
            posture.Changed += PublishPosture;
            SharedAirborne.OnValueChanged += AirborneChanged;
            appearance.SetRemoteAirborne(SharedAirborne.Value);
            SharedActiveHand.OnValueChanged += ActiveHandChanged;
            SharedStunRemaining.OnValueChanged += StunChanged;
            SharedSpray.OnValueChanged += SprayChanged;
            SprayChanged(default, SharedSpray.Value);
            movement.ActiveHand = SharedActiveHand.Value == (byte)HandSide.Left ? HandSide.Left : HandSide.Right;
            if (IsOwner) SharedActiveHand.Value = (byte)movement.ActiveHand;
            movement.SetControl(IsOwner);
            var playerInput = GetComponent<PlayerInput>();
            playerInput.enabled = IsOwner;
            if (IsOwner) playerInput.CaptureMouse = true;
            if (IsOwner) world.Camera.Bind(movement);
            SetStunRemaining(SharedStunRemaining.Value);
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

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        public void PlayHandAnimationRpc(HandAnimation animation, HandSide side) => appearance.PlayGesture(animation, side);

        /// <summary>Owner observes its own capsule contact; the server validates/clamps and broadcasts the resulting stun.</summary>
        public void ReportImpact(float speed)
        {
            if (!float.IsFinite(speed) || speed < MinImpactSpeed || NatureCalls.Map.Match.Frozen) return;
            if (IsSpawned)
            {
                if (!IsOwner) return;
                if (IsServer) TryStunAuthority(speed);
                else ReportImpactRpc(Mathf.Min(speed, 20f));
            }
            else TryStunAuthority(speed);
        }

        /// <summary>Called by the client simulating a moving item against a possibly remote avatar's synced pose.</summary>
        public void ReportIncomingImpact(float speed)
        {
            if (!float.IsFinite(speed) || speed < MinImpactSpeed || NatureCalls.Map.Match.Frozen) return;
            if (IsSpawned && !IsServer) ReportExternalImpactRpc(Mathf.Min(speed, 20f));
            else TryStunAuthority(speed);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReportExternalImpactRpc(float speed)
        {
            if (!IsSpawned || NatureCalls.Map.Match.Frozen || !float.IsFinite(speed) || speed < MinImpactSpeed) return;
            TryStunAuthority(Mathf.Min(speed, 20f));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReportImpactRpc(float speed)
        {
            if (!IsSpawned || NatureCalls.Map.Match.Frozen || !float.IsFinite(speed) || speed < MinImpactSpeed) return;
            TryStunAuthority(Mathf.Min(speed, 20f));
        }

        private bool TryStunAuthority(float speed)
        {
            if (IsSpawned && !IsServer) return false;
            if (localStunRemaining > 0f || Time.time < stunGraceUntil || GetComponent<Gait>()?.Falling == true) return false;
            Stun(Mathf.Lerp(MinStunSeconds, MaxStunSeconds, Mathf.InverseLerp(MinImpactSpeed, MaxImpactSpeed, speed)));
            return true;
        }

        /// <summary>Authority only: run into by a spraying player, or running into someone while spraying.</summary>
        internal void Stagger(float seconds)
        {
            if (IsSpawned && !IsServer || localStunRemaining > 0f || Time.time < stunGraceUntil) return;
            Stun(seconds);
        }

        private void Stun(float duration)
        {
            LastStunDuration = duration;
            SetStunRemaining(duration);
            if (IsSpawned)
            {
                nextStunPublish = Time.time + .1f;
                SharedStunRemaining.Value = localStunRemaining;
            }
        }

        private void SprayChanged(SprayState previous, SprayState current)
        {
            if (!IsServer && TryGetComponent<Spray>(out var spray)) spray.Apply(current);
        }

        private void StunChanged(float previous, float current) => SetStunRemaining(current);

        private void SetStunRemaining(float remaining)
        {
            remaining = float.IsFinite(remaining) ? Mathf.Max(0f, remaining) : 0f;
            bool wasStunned = localStunRemaining > 0f;
            localStunRemaining = remaining;
            bool stunned = localStunRemaining > 0f;
            if (wasStunned == stunned) return;
            if (movement != null) movement.Stunned = stunned;
            if (appearance != null) appearance.SetStunned(stunned);
            if (stunned)
            {
                stunEvents++;
                PlayStunFeedback();
            }
            else stunGraceUntil = Time.time + StunGraceSeconds;
        }

        private void PlayStunFeedback()
        {
            if (NatureCalls.Core.RuntimeMode.Dedicated) return;
            StunFeedbackPlays++;
            if (stunClip == null)
            {
                const int rate = 22050;
                const float duration = .55f;
                var data = new float[Mathf.CeilToInt(rate * duration)];
                float low = 0f, peak = .001f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate, u = t / duration;
                    float phase = 2f * Mathf.PI * (360f * t + 160f * t * t);
                    low = Mathf.Lerp(low, Mathf.Sin(t * 83f), .09f);
                    float sample = ((Mathf.Sin(phase) + .35f * Mathf.Sin(phase * 2.02f)) * .62f + low * .28f) * Mathf.Pow(1f - u, 1.4f);
                    data[i] = sample;
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                for (int i = 0; i < data.Length; i++) data[i] = data[i] / peak * .72f;
                stunClip = AudioClip.Create("NatureCalls stun chirp", data.Length, 1, rate, false);
                stunClip.SetData(data, 0);
            }
            if (stunAudio == null)
            {
                stunAudio = gameObject.AddComponent<AudioSource>();
                stunAudio.playOnAwake = false;
                stunAudio.spatialBlend = 1f;
                stunAudio.rolloffMode = AudioRolloffMode.Linear;
                stunAudio.minDistance = 1f;
                stunAudio.maxDistance = 14f;
                stunAudio.volume = .58f;
            }
            stunAudio.PlayOneShot(stunClip);
        }

        private void Update()
        {
            if (IsSpawned && !IsServer) return;
            if (localStunRemaining <= 0f) return;
            SetStunRemaining(localStunRemaining - Time.deltaTime);
            if (IsSpawned && (localStunRemaining <= 0f || Time.time >= nextStunPublish))
            {
                nextStunPublish = Time.time + .1f;
                SharedStunRemaining.Value = localStunRemaining;
            }
        }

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
            SharedStunRemaining.OnValueChanged -= StunChanged;
            SharedSpray.OnValueChanged -= SprayChanged;
            if (posture != null) posture.Changed -= PublishPosture;
            if (localStunRemaining > 0f)
            {
                localStunRemaining = 0f;
                if (movement != null) movement.Stunned = false;
                if (appearance != null) appearance.SetStunned(false);
            }
            if (movement != null) movement.SetControl(false);
            GetComponent<PlayerInput>().enabled = false;
            if (world != null && world.Camera.Target == movement) world.Camera.Unbind();
        }
    }
}
