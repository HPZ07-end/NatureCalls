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
        private readonly NetworkVariable<byte> holdingMask = new(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> SharedUrgency = new(0);
        public NetworkVariable<float> SharedBladder = new(0);
        public NetworkVariable<float> SharedBowel = new(0);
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
        public float SpaceHealth { get; private set; } = Map.SpacePracticeNeeds.MaximumHealth;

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
        }

        private void SetSpaceHealth(float health)
        {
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
            SpaceReliefRpc(urine);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SpaceReliefRpc(bool urine)
        {
            if (space == null || !Map.MapRules.Current.Space ||
                !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0 || !space.Relieve(urine)) return;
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

        internal void SetHolding(byte holding)
        {
            if (IsSpawned && IsOwner && holdingMask.Value != holding) holdingMask.Value = holding;
        }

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
            SharedUnwiped.Value = needs.Unwiped;
            SharedHandsDirty.Value = needs.HandsDirty;
            SharedPaperRequired.Value = needs.PaperRequired;
            SharedBladder.Value = needs.Bladder; SharedBowel.Value = needs.Bowel; SharedComposure.Value = needs.Composure;
            SharedEndurance.Value = needs.InEndurance; SharedVomiting.Value = needs.Vomiting; SharedVomitProgress.Value = needs.VomitProgress; SharedComfortBoost.Value = needs.ComfortBoostRemaining; SharedComfort.Value = needs.Comfort; SharedOutOfControl.Value = needs.IsOutOfControl;
            if (Mathf.Abs(SharedUrgency.Value - needs.Urgency) > .05f) SharedUrgency.Value = needs.Urgency;
            if (Mathf.Abs(SharedDisgust.Value - needs.Disgust) > .05f) SharedDisgust.Value = needs.Disgust;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void TestSpaceIncapacitationRpc()
        {
            if (!IsHost || !space || SpaceHealth <= 0 || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0) return;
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
            if (IsServer && (Map.MapRules.Current.Palace || Map.MapRules.Current.Prison)) needs.Holding = holdingMask.Value;
            if (!IsServer) { needs.ApplyShared(SharedUrgency.Value, SharedDisgust.Value, SharedUnwiped.Value, SharedHandsDirty.Value, SharedPaperRequired.Value); needs.ApplyVersusShared(SharedBladder.Value, SharedBowel.Value, SharedComposure.Value, SharedEndurance.Value, SharedVomiting.Value, SharedVomitProgress.Value, SharedComfortBoost.Value, SharedComfort.Value, SharedOutOfControl.Value); }
            else if (Time.time >= nextNeedsUpdate) { nextNeedsUpdate = Time.time + .2f; PublishNeeds(); }
        }
    }
}
