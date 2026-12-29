using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    /// <summary>
    /// Shares a player's Urgency and Disgust. The host's <see cref="PlayerNeeds"/> is the authority; peers show
    /// the published copies. The owner reports a finished toileting and the host applies it.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(PlayerNeeds))]
    public sealed class NeedsSync : NetworkBehaviour
    {
        private struct TransitSnapshot : INetworkSerializeByMemcpy
        {
            public BowelState State;
            public StoolKind Kind;
        }

        private readonly NetworkVariable<TransitSnapshot> transit = new(default,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> SharedUrgency = new(0);
        public NetworkVariable<float> SharedComposure = new(100);
        public NetworkVariable<bool> SharedEndurance = new(false);
        public NetworkVariable<bool> SharedVomiting = new(false);
        public NetworkVariable<float> SharedVomitProgress = new(0);
        public NetworkVariable<float> SharedComfortBoost = new(0);
        public NetworkVariable<float> SharedComfort = new(0);
        public NetworkVariable<bool> SharedOutOfControl = new(false);
        public NetworkVariable<float> SharedDisgust = new(0);
        public NetworkVariable<bool> SharedUnwiped = new(false);
        public NetworkVariable<bool> SharedHandsDirty = new(false);
        public NetworkVariable<int> SharedPaperRequired = new(0);
        private Map.SpacePracticeNeeds space;
        internal readonly NetworkVariable<int> SpaceUrineCountdown = new(0);
        internal readonly NetworkVariable<float> SpaceBladder = new(0);
        public float SpaceHealth { get; private set; } = Map.SpacePracticeNeeds.MaximumHealth;

        private bool reportedThrust;
        private double nextThrustReport, thrustUntil;
        internal bool ThrustingAt(double now) => SpaceHealth > 0 && now < thrustUntil;

        private void LateUpdate()
        {
            if (!space || !IsSpawned || !IsOwner || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0) return;
            bool active = SpaceHealth > 0 && GetComponent<NatureCalls.Input.PlayerInput>().Thrusting;
            double now = NetworkManager.ServerTime.Time;
            if (active == reportedThrust && (!active || now < nextThrustReport)) return;
            reportedThrust = active;
            nextThrustReport = now + .25;
            ReportThrustRpc(active);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReportThrustRpc(bool active)
        {
            if (!space || !Map.MapRules.Current.Space || !LobbyRoom.Current ||
                LobbyRoom.Current.RoundRemaining <= 0 || !Facilities.Current) return;
            double now = NetworkManager.ServerTime.Time;
            Facilities.Current.TickBeforeThrustChange(now);
            // Expire a stalled client's last input even if the release never arrives.
            thrustUntil = active && SpaceHealth > 0 ? now + .6 : 0;
        }

        private Vector3 lastManeuverImpact;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void ManeuverImpactRpc(Vector3 direction)
        {
            if (!space || SpaceHealth <= 0 || !LobbyRoom.Current || !Facilities.Current || Facilities.Current.Result.Ended) return;
            double remaining = LobbyRoom.Current.RoundRemaining;
            var maneuver = Map.SpaceManeuver.At(remaining);
            // Allow reports crossing the end of the burn in transit.
            if (!maneuver.Active) maneuver = Map.SpaceManeuver.At(remaining + .5);
            if (!maneuver.Active || direction != maneuver.Direction || lastManeuverImpact == maneuver.Direction) return;
            lastManeuverImpact = maneuver.Direction;
            ApplySpaceDamage(Map.SpaceManeuver.Damage);
        }

        internal void ApplySpaceDamage(float damage)
        {
            if (!IsSpawned || !IsServer || !Map.MapRules.Current.Space || !(damage > 0)) return;
            SetSpaceHealth(Mathf.Max(0, SpaceHealth - damage));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void FinishSpaceRescueRpc(ulong targetId, uint emergency)
        {
            if (!Map.MapRules.Current.Space || !space || SpaceHealth <= 0 || !LobbyRoom.Current ||
                LobbyRoom.Current.RoundRemaining <= 0 || !Facilities.Current || !Facilities.Current.AED ||
                !NetworkManager.ConnectedClients.TryGetValue(targetId, out var client) || !client.PlayerObject) return;
            var player = GetComponent<Movement>();
            var target = client.PlayerObject.GetComponent<NeedsSync>();
            if (!target || target == this || !target.space || target.space.Emergency != emergency ||
                Facilities.Current.AED.PickedUpBy != player || !target.space.InRescueRange(player)) return;
            target.SetSpaceHealth(Map.SpacePracticeNeeds.MaximumHealth * .3f);
            Archive.ArchiveTracker.Report(player, "SpaceAED");
        }

        private void SetSpaceHealth(float health)
        {
            if (health <= 0) thrustUntil = 0;
            SpaceHealth = health;
            space.SetHealth(SpaceHealth);
            SpaceHealthRpc(SpaceHealth);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void SpaceHealthRpc(float health)
        {
            SpaceHealth = health;
            space.SetHealth(health);
        }

        internal bool RequestSpaceRelief(bool urine)
        {
            if (!IsSpawned || !IsOwner || space == null || space.Incapacitated) return false;
            if (!(urine ? space.ReadyToUrinate() : space.ReadyForRelief())) return false;
            SpaceReliefRpc(urine);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SpaceReliefRpc(bool urine)
        {
            if (space == null || !Map.MapRules.Current.Space ||
                !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0 || space.Incapacitated || !(urine ? space.Urinate() : space.Relieve())) return;
            PublishNeeds();
        }

        internal void PublishSpaceRelief(bool urine, bool safe, bool accident, StoolKind kind, float amount)
        {
            if (!IsServer || !Facilities.Current) return;
            if (safe && urine) Facilities.Current.CollectSpaceUrine(amount);
            if (!safe) Facilities.Current.SpawnWaste(OwnerClientId, urine, kind, amount);
            ShowSpaceReliefRpc(urine, safe, accident, kind, amount);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void ShowSpaceReliefRpc(bool urine, bool safe, bool accident, StoolKind kind, float amount)
        {
            if (space != null) space.PresentRelief(urine, safe, accident, kind, amount);
        }

        private PlayerNeeds needs;
        private float nextNeedsUpdate;

        public override void OnNetworkSpawn()
        {
            needs = GetComponent<PlayerNeeds>();
            needs.NeedsAuthority = IsServer;
            if (Map.MapRules.Current.Space)
            {
                SpaceHealth = Map.SpacePracticeNeeds.MaximumHealth;
                space = gameObject.AddComponent<Map.SpacePracticeNeeds>();
                space.Bind(this);
            }
        }

        public override void OnNetworkDespawn() { if (needs != null) needs.NeedsAuthority = true; }

        /// <summary>The host starts this player's needs for a round.</summary>
        public void BeginNeeds()
        {
            if (IsServer && needs != null) needs.BeginRound(Random.value);
        }

        public bool NeedsFailed => needs != null && needs.Failed;
        public bool UrgencyFailed => needs != null && NeedsRules.UrgencyFailed(needs.Urgency);

        private void PublishNeeds()
        {
            if (!IsServer || needs == null) return;
            if (space != null)
            {
                SpaceBladder.Value = space.Bladder;
                SpaceUrineCountdown.Value = space.UrineCountdown;
            }
            transit.Value = new TransitSnapshot { State = needs.Transit, Kind = needs.NextStoolKind };
            SharedUnwiped.Value = needs.Unwiped;
            SharedHandsDirty.Value = needs.HandsDirty;
            SharedPaperRequired.Value = needs.PaperRequired;
            SharedComposure.Value = needs.Composure;
            SharedEndurance.Value = needs.InEndurance; SharedVomiting.Value = needs.Vomiting; SharedVomitProgress.Value = needs.VomitProgress; SharedComfortBoost.Value = needs.ComfortBoostRemaining; SharedComfort.Value = needs.Comfort; SharedOutOfControl.Value = needs.IsOutOfControl;
            if (Mathf.Abs(SharedUrgency.Value - needs.Urgency) > .05f) SharedUrgency.Value = needs.Urgency;
            if (Mathf.Abs(SharedDisgust.Value - needs.Disgust) > .05f) SharedDisgust.Value = needs.Disgust;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void TestSpaceIncapacitationRpc()
        {
            if (!IsServer || !space || SpaceHealth <= 0 || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0) return;
            ApplySpaceDamage(Map.SpacePracticeNeeds.MaximumHealth);
        }
#endif

        private void Update()
        {
            if (!IsSpawned || needs == null) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (space && IsOwner && SpaceHealth > 0 && Application.isFocused &&
                UnityEngine.InputSystem.Keyboard.current?.f6Key.wasPressedThisFrame == true)
                TestSpaceIncapacitationRpc();
#endif
            if (space != null && IsServer && LobbyRoom.Current && LobbyRoom.Current.RoundRemaining > 0)
                space.Advance(Time.deltaTime);
            if (IsServer)
            {
                if (Time.time < nextNeedsUpdate) return;
                nextNeedsUpdate = Time.time + .1f;
                PublishNeeds();
                return;
            }
            if (IsOwner) needs.Receive(transit.Value.State, transit.Value.Kind);
            needs.ApplyShared(SharedUrgency.Value, SharedDisgust.Value, SharedUnwiped.Value,
                SharedHandsDirty.Value, SharedPaperRequired.Value);
            needs.ApplyVersusShared(SharedComposure.Value, SharedEndurance.Value, SharedVomiting.Value,
                SharedVomitProgress.Value, SharedComfortBoost.Value, SharedComfort.Value, SharedOutOfControl.Value);
        }
    }
}
