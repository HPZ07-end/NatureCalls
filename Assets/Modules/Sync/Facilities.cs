using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    public struct MessSnapshot : INetworkSerializeByMemcpy, IEquatable<MessSnapshot>
    {
        public MessKind Kind;
        public Vector3 Position;
        public int ToiletIndex;
        public bool SaboteurSource;
        public bool Rinsed;
        public Portion Portion;
        public double DroppedAt;
        public bool Equals(MessSnapshot other) => Kind == other.Kind && Position == other.Position && ToiletIndex == other.ToiletIndex && SaboteurSource == other.SaboteurSource && Rinsed == other.Rinsed && Portion.Equals(other.Portion) && DroppedAt == other.DroppedAt;
    }
    public struct FacilityStateEntry : INetworkSerializeByMemcpy, IEquatable<FacilityStateEntry>
    {
        public ushort Id;
        public ushort State;
        public ulong Owner;
        public bool Equals(FacilityStateEntry other) => Id == other.Id && State == other.State && Owner == other.Owner;
    }
    /// <summary>Server-owned facility state for one map, independent of every player.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class Facilities : NetworkBehaviour
    {
        public static Facilities Current { get; private set; }
        // dedicated: item pose, velocity, uses, and flight ownership need streaming snapshots.
        public NetworkList<ItemSnapshot> SharedItems;
        // dedicated: mess count is append/remove state, not a fixed facility value.
        public NetworkList<MessSnapshot> SharedMesses;
        private Map.Playground world;
        internal ITraversalFacility[] TraversalSources { get; private set; } = Array.Empty<ITraversalFacility>();
        public NetworkList<FacilityStateEntry> SharedFacilityState;
        // Generic shared state: every ISharedState under the map, in hierarchy order; entry ids are assigned
        // consecutively over (source, local index), so every peer derives the same ids from the same map.
        private ISharedState[] sharedSources = Array.Empty<ISharedState>();
        private int[] sharedFirstId = Array.Empty<int>();
        private float nextRepairSnapshot;
        private readonly List<int> fallingItems = new();

        // Simulator zero denotes a server-simulated fall without a throwing client.
        internal void TrackFallingItem(Item item)
        {
            if (!IsServer || items == null) return;
            int index = Array.IndexOf(items,item);
            if (index < 0 || index >= SharedItems.Count) return;
            SharedItems[index] = Snapshot(item,ItemSnapshot.Flying,0);
            if (!fallingItems.Contains(index)) fallingItems.Add(index);
        }

        private void PublishFallingItems()
        {
            for (int i=fallingItems.Count-1;i>=0;i--)
            {
                int index=fallingItems[i];
                if (index>=SharedItems.Count || SharedItems[index].Mode!=ItemSnapshot.Flying ||
                    SharedItems[index].Simulator!=0 || items[index]==null)
                {
                    fallingItems.RemoveAt(i);
                    continue;
                }
                var item=items[index];
                bool settled=item.GetComponent<Rigidbody>().IsSleeping();
                SharedItems[index]=Snapshot(item,settled?ItemSnapshot.Landed:ItemSnapshot.Flying,0);
                if (settled) fallingItems.RemoveAt(i);
            }
        }
        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.unscaledTime < nextRepairSnapshot) return;
            nextRepairSnapshot = Time.unscaledTime + .1f;
            PublishFallingItems();
            PublishShared();
        }
        /// <summary>Provider interactables reachable through the generic DoorSync.RequestInteract, in hierarchy order.</summary>
        internal List<IInteractable> SharedInteractables { get; } = new();


        internal StallDoor[] doors;
        internal Item[] items;
        internal Toilet[] toilets;
        internal Toolbox[] toolboxes;
        private static int facilitySceneHandle = -1;
        private static StallDoor[] sceneDoors;
        private static Item[] sceneItems;
        private static Toilet[] sceneToilets;

        private void Awake()
        {
            SharedItems = new NetworkList<ItemSnapshot>();
            SharedMesses = new NetworkList<MessSnapshot>();
            SharedFacilityState = new NetworkList<FacilityStateEntry>();
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (Map.MapRules.Current.Space) InitSpace();
            Map.Playground.MessAuthority = AddMessWithSource;
            world = FindFirstObjectByType<Map.Playground>();
            if (world != null)
            {
                TraversalSources = world.gameObject.scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonoBehaviour>(true)).OfType<ITraversalFacility>()
                    .OrderBy(access => ((MonoBehaviour)access).name).ToArray();
                toolboxes = FindObjectsByType<Toolbox>(FindObjectsSortMode.None).OrderBy(item => FacilityPath(item.transform), StringComparer.Ordinal).ToArray();
                foreach (var toolbox in toolboxes) toolbox.Initialize();
                // Every facility in the map scene, not only under the Playground root (stalls and urinals are scene roots).
                var owners = world.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .OrderBy(item => FacilityPath(item.transform), StringComparer.Ordinal).ToArray();
                sharedSources = owners.OfType<ISharedState>().ToArray();
                foreach (var source in owners.OfType<ISharedStateAuthority>()) source.SetAuthority(IsServer);
                sharedFirstId = new int[sharedSources.Length];
                for (int i = 0, next = 0; i < sharedSources.Length; next += sharedSources[i].SharedEntryCount, i++) sharedFirstId[i] = next;
                SharedInteractables.Clear();
                foreach (var provider in owners.OfType<IInteractableProvider>()) SharedInteractables.AddRange(provider.Interactables);
                if (IsServer) PublishShared();
                SharedFacilityState.OnListChanged += FacilityStateChanged;
                ApplyGenericFacilityState();
                // Capture the map ordering once, before a carried roll is reparented to a player.
                if (facilitySceneHandle != world.gameObject.scene.handle || sceneDoors == null || sceneItems == null || sceneToilets == null)
                {
                    facilitySceneHandle = world.gameObject.scene.handle;
                    sceneDoors = FindObjectsByType<StallDoor>(FindObjectsSortMode.None)
                        .Where(item => item.gameObject.scene == world.gameObject.scene)
                        .OrderBy(item => FacilityPath(item.transform), StringComparer.Ordinal).ToArray();
                    // Palace duties are assigned and consumed independently on each client.
                    sceneItems = FindObjectsByType<Item>(FindObjectsSortMode.None)
                        .Where(item => item.gameObject.scene == world.gameObject.scene && item is not NatureCalls.Tasks.IPalaceTaskObject)
                        .OrderBy(item => FacilityPath(item.transform), StringComparer.Ordinal).ToArray();
                    sceneToilets = FindObjectsByType<Toilet>(FindObjectsSortMode.None)
                        .Where(item => item.gameObject.scene == world.gameObject.scene)
                        .OrderBy(item => FacilityPath(item.transform), StringComparer.Ordinal).ToArray();
                }
                doors = sceneDoors;
                items = sceneItems;
                toilets = sceneToilets;
            }
            if (doors == null) return;
            if (IsServer)
                foreach (var roll in items) SharedItems.Add(Snapshot(roll, roll.Stored ? ItemSnapshot.Stored : ItemSnapshot.OnMap, 0));
            SharedItems.OnListChanged += ItemChanged;
            SharedMesses.OnListChanged += MessesChanged;
            ApplyAllFacilityState();
            ShowMesses();
        }
        private static string FacilityPath(Transform item)
        {
            var path = "";
            for (var node = item; node != null; node = node.parent)
                path = "/" + node.name + "[" + node.GetSiblingIndex() + "]" + path;
            return path;
        }

        internal static ItemSnapshot Snapshot(Item roll, byte mode, ulong carrier)
        {
            var body = roll.GetComponent<Rigidbody>();
            return new ItemSnapshot
            {
                Mode = mode, Carrier = carrier, Uses = roll is PalaceItem prop ? prop.ChargeMask : roll.RemainingUses,
                Position = roll.transform.position,
                Rotation = roll.transform.rotation, Hand = (byte)roll.HeldSide,
                Velocity = body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero
            };
        }

        /// <summary>Server: performs a generic interactable for a player after re-checking it with a server-side context, then publishes.</summary>
        internal void PerformShared(int id, Movement player, ulong clientId, bool busy)
        {
            if (!IsServer || player == null || id < 0 || id >= SharedInteractables.Count) return;
            var interactable = SharedInteractables[id];
            var context = new InteractionContext(player, clientId, false, null, busy || player.GetComponent<Posture>().IsResting);
            if (!interactable.CanInteract(context) || !interactable.Perform(context)) return;
            PublishShared();
            PublishItemTransfers();
        }

        /// <summary>Server: writes every shared entry that differs from the list (seeds the list on first call).</summary>
        public void PublishShared()
        {
            if (!IsServer) return;
            for (int i = 0; i < sharedSources.Length; i++)
                for (int k = 0; k < sharedSources[i].SharedEntryCount; k++)
                {
                    var id = (ushort)(sharedFirstId[i] + k); var value = sharedSources[i].ReadShared(k); var current = GetFacilityState(id, out var found);
                    if (!found || current.State != value.State || current.Owner != value.Owner) SetFacilityState(id, value.State, value.Owner);
                }
        }

        // A station can take or hand back an item, for example the curtain tie or a dispenser.
        internal void PublishItemTransfers()
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                var carrier = item.PickedUpBy;
                if (carrier == null)
                {
                    if (item.Stored && SharedItems[i].Mode == ItemSnapshot.Carried)
                        SharedItems[i] = Snapshot(item, ItemSnapshot.Stored, 0);
                    continue;
                }
                var network = carrier.GetComponent<NetworkObject>();
                // Somebody else may have taken it out of the first carrier's hand.
                if (SharedItems[i].Mode == ItemSnapshot.Carried && (network == null || SharedItems[i].Carrier == network.OwnerClientId)) continue;
                SharedItems[i] = Snapshot(item, ItemSnapshot.Carried, network != null ? network.OwnerClientId : 0);
            }
        }

        internal void ReleaseOwned(ulong clientId)
        {
            if (!IsServer) return;
            foreach (var source in sharedSources) source.ReleaseOwner(clientId);
            PublishShared();
        }

        /// <summary>The published entry for one source's local entry, if the server has published it.</summary>
        public bool TryGetShared(ISharedState source, int index, out FacilityStateEntry entry)
        {
            entry = default;
            int i = Array.IndexOf(sharedSources, source);
            if (i < 0 || index < 0 || index >= source.SharedEntryCount) return false;
            entry = GetFacilityState((ushort)(sharedFirstId[i] + index), out var found);
            return found;
        }

        private FacilityStateEntry GetFacilityState(ushort id, out bool found)
        {
            // Initial publication assigns consecutive IDs in list order.
            if (id < SharedFacilityState.Count && SharedFacilityState[id].Id == id)
            {
                found = true;
                return SharedFacilityState[id];
            }
            for (int i = 0; i < SharedFacilityState.Count; i++) if (SharedFacilityState[i].Id == id) { found = true; return SharedFacilityState[i]; }
            found = false; return new FacilityStateEntry { Id = id };
        }
        private void SetFacilityState(ushort id, ushort state, ulong owner)
        {
            for (int i = 0; i < SharedFacilityState.Count; i++) if (SharedFacilityState[i].Id == id) { SharedFacilityState[i] = new FacilityStateEntry { Id = id, State = state, Owner = owner }; return; }
            SharedFacilityState.Add(new FacilityStateEntry { Id = id, State = state, Owner = owner });
        }
        private void FacilityStateChanged(NetworkListEvent<FacilityStateEntry> change)
        {
            if (IsServer) return;
            // A Palace round can change dozens of repair points in a single packet.
            // Replaying every fixture for each value stalls the network thread.
            // Full snapshots still use the ordered replay below.
            if ((Map.MapRules.Current.Palace || Map.MapRules.Current.Prison) && change.Type == NetworkListEvent<FacilityStateEntry>.EventType.Value)
            {
                var entry = change.Value;
                for (int i = sharedSources.Length - 1; i >= 0; i--)
                {
                    int index = entry.Id - sharedFirstId[i];
                    if (index < 0 || index >= sharedSources[i].SharedEntryCount) continue;
                    sharedSources[i].ApplyShared(index, new SharedFacilityValue(entry.State, entry.Owner));
                    return;
                }
            }
            ApplyGenericFacilityState();
        }
        private void ApplyGenericFacilityState()
        {
            if (IsServer) return;
            for (int i = 0; i < sharedSources.Length; i++)
                for (int k = 0; k < sharedSources[i].SharedEntryCount; k++)
                {
                    var value = GetFacilityState((ushort)(sharedFirstId[i] + k), out var found);
                    if (found) sharedSources[i].ApplyShared(k, new SharedFacilityValue(value.State, value.Owner));
                }
        }
        private void ItemChanged(NetworkListEvent<ItemSnapshot> change) => ApplyAllFacilityState();

        private static Movement MovementOf(ulong clientId)
        {
            foreach (var sync in FindObjectsByType<DoorSync>(FindObjectsSortMode.None))
                if (sync.IsSpawned && sync.OwnerClientId == clientId) return sync.GetComponent<Movement>();
            return null;
        }

        internal void ApplyAllFacilityState()
        {
            if (doors == null || IsServer) return;
            for (var index = 0; index < items.Length && index < SharedItems.Count; index++)
            {
                var state = SharedItems[index];
                if (items[index] is PaperRoll paper) paper.ApplyUses(state.Uses);
                if (items[index] is PalaceItem prop) prop.RestoreCharges(state.Uses);
                if (state.Mode == ItemSnapshot.Stored) { items[index].Store(state.Position); continue; }
                if (state.Mode == ItemSnapshot.Carried)
                {
                    var carrier = MovementOf(state.Carrier);
                    if (carrier != null) items[index].Take(carrier, state.Hand == (byte)HandSide.Left ? HandSide.Left : HandSide.Right);
                }
                // The simulating player already has the roll in flight; everyone else follows its reports.
                else if (state.Mode == ItemSnapshot.Flying && state.Simulator != NetworkManager.LocalClientId + 1)
                {
                    if (items[index] is SpaceRepairItem && Map.MapRules.Current.Space)
                        items[index].ApplySharedRest(state.Position, state.Rotation);
                    else items[index].FollowShared(state.Position, state.Rotation, state.Velocity);
                }
                else if (state.Mode == ItemSnapshot.Landed)
                    items[index].ApplySharedRest(state.Position, state.Rotation);
            }
        }

        // Deposits are append-only. Cleaning writes an empty snapshot at the same stable index.
        private void MessesChanged(NetworkListEvent<MessSnapshot> change)
        {
            if (world == null) return;
            if (change.Type is NetworkListEvent<MessSnapshot>.EventType.Add or NetworkListEvent<MessSnapshot>.EventType.Value)
                ShowMess(change.Index);
            else ShowMesses();
        }

        private void ShowMesses()
        {
            if (IsServer) Mess.RinseAuthority = SetMessRinsed;
            if (world == null) return;
            for (int i = 0; i < SharedMesses.Count; i++) ShowMess(i);
        }

        private void ShowMess(int index)
        {
            var state = SharedMesses[index];
            world.ShowMess(index, state.Kind, state.Position, state.ToiletIndex, state.SaboteurSource, state.Portion, state.DroppedAt);
            if (world.Messes[index] is { } mess) mess.ApplyRinse(state.Rinsed);
        }

        public int AddMess(MessKind kind, Vector3 position, int toiletIndex = -1)
        {
            return AddMessWithSource(kind, position, toiletIndex, null, default);
        }
        private int AddMessWithSource(MessKind kind, Vector3 position, int toiletIndex, Movement source, Portion portion)
        {
            if (!IsServer || kind == MessKind.None) return -1;
            if (kind == MessKind.DirtyToilet)
                foreach (var state in SharedMesses) if (state.Kind == kind && state.ToiletIndex == toiletIndex) return -1;
            SharedMesses.Add(new MessSnapshot { Portion = portion, DroppedAt = Mess.Now, Kind = kind, Position = position, ToiletIndex = toiletIndex, SaboteurSource = RoleRegistry.IsSaboteur(source) });
            return SharedMesses.Count - 1;
        }
        public void RinseMess(int index) => SetMessRinsed(index,true);
        private void SetMessRinsed(int index,bool value) { if (IsServer && index >= 0 && index < SharedMesses.Count) { var state = SharedMesses[index]; state.Rinsed = value; SharedMesses[index] = state; } }
        internal void ChangeMess(int index, Portion portion, double droppedAt)
        {
            if (!IsServer || index < 0 || index >= SharedMesses.Count) return;
            var state = SharedMesses[index];
            state.Portion = portion;
            state.DroppedAt = droppedAt;
            SharedMesses[index] = state;
        }
        /// <summary>Server: a thing that moves by its own rules rather than by physics.</summary>
        internal void PublishItem(Item item)
        {
            int index = items != null ? Array.IndexOf(items, item) : -1;
            if (IsServer && index >= 0) SharedItems[index] = Snapshot(item, item.Stored ? ItemSnapshot.Stored : ItemSnapshot.Landed, 0);
        }
        public void RemoveMess(int index)
        {
            if (IsServer && index >= 0 && index < SharedMesses.Count) SharedMesses[index] = default;
        }
        public override void OnNetworkDespawn()
        {
            if (Map.Playground.MessAuthority != null) Map.Playground.MessAuthority = null;
            SharedFacilityState.OnListChanged -= FacilityStateChanged;
            SharedItems.OnListChanged -= ItemChanged;
            SharedMesses.OnListChanged -= MessesChanged;
            if (Current == this) { Current = null; Mess.RinseAuthority = null; }
        }
    }
}
