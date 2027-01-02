using System;
using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Network
{
    /// <summary>The shared room phases of LOBBY-FLOW-CONTRACT@1.0.0. Entry is local UI only.</summary>
    public enum LobbyPhase : byte { Waiting, Meeting, MapDoorUnlocked, MapSelected, Departing, InGame }

    public struct LobbyMember : INetworkSerializeByMemcpy, IEquatable<LobbyMember>
    {
        public ulong ClientId;
        public int Slot;
        public int Outfit;
        public PlayerBodyType BodyType;
        public bool Ready;
        /// <summary>Mirror color (0–3), one per slot.</summary>
        public int Color;
        /// <summary>Second preparation, at the mirror; the host takes part in this one too.</summary>
        public bool MeetingReady;

        public bool Equals(LobbyMember other) =>
            ClientId == other.ClientId && Slot == other.Slot && Outfit == other.Outfit && BodyType == other.BodyType &&
            Ready == other.Ready && Color == other.Color && MeetingReady == other.MeetingReady;
        public override bool Equals(object obj) => obj is LobbyMember other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Slot, Outfit, BodyType, Ready, Color, MeetingReady);
    }

    /// <summary>
    /// Host-authoritative room state shared by all players: members, both preparation stages, mirror colors,
    /// the chosen map and the map door. Spawned by <see cref="Session"/> when a Lobby room is created and
    /// kept while a map loads, so a round can return to the same room.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class LobbyRoom : NetworkBehaviour
    {
        public static LobbyRoom Current { get; private set; }
        /// <summary>Server sentence for the requesting client; the lobby UI shows it above the controls.</summary>
        public static event Action<string> Feedback;
        /// <summary>Local feedback (map door, mirrors); the lobby UI shows it and then lets it fade.</summary>
        public static void PublishFeedback(string message) => Feedback?.Invoke(message);

        [SerializeField] private MapCatalog maps;
        public NetworkList<LobbyMember> Members;
        public NetworkList<Standing> Results;
        public NetworkVariable<LobbyPhase> Phase = new(LobbyPhase.Waiting);
        public NetworkVariable<int> SelectedMap = new(-1);
        // Server time at which the current round ends; -1 while no round is running.
        public NetworkVariable<double> RoundEndTime = new(-1);
        public NetworkVariable<MatchPhase> VersusPhase = new(MatchPhase.None);
        public NetworkVariable<double> VersusElapsed = new(0);
        public NetworkVariable<float> VersusTidiness = new(100);
        public NetworkList<MatchRoleEntry> Roles;
        public NetworkVariable<int> EventKind = new(-1);
        public NetworkVariable<int> EventSerial = new(0);
        public NetworkVariable<MatchWinner> VersusWinner = new(MatchWinner.None);
        public NetworkVariable<int> VersusReason = new(0);
        public NetworkVariable<MatchSettlementNet> Settlement = new();
        public float SpaceAir => Facilities.Current ? Facilities.Current.SpaceAir : SpacePracticeRound.MaximumAir;
        private readonly LobbyFlow flow = new();
        private readonly Dictionary<ulong, int> departedColors = new();

        // A later backflow can still contain portions from a disconnected player.
        private void RememberColor(NetworkListEvent<LobbyMember> change)
        {
            if (change.Type == NetworkListEvent<LobbyMember>.EventType.RemoveAt && Phase.Value == LobbyPhase.InGame)
                departedColors[change.Value.ClientId] = change.Value.Color;
        }

        internal bool TryGetColor(ulong clientId, out int color)
        {
            if (!TryGetMember(clientId, out var member)) return departedColors.TryGetValue(clientId, out color);
            color = member.Color;
            return true;
        }

        private double nextRandomEvent = -1;
        private double settlementUntil = -1;
        private bool settlementPending;
        public static float SettlementDurationSeconds { get; set; } = MatchRules.SettlementSeconds;
        public static float CleanupDurationSeconds { get; set; } = MatchRules.CleanupSeconds;
        public static float RevealDurationSeconds { get; set; } = MatchRules.RevealSeconds;
        public const string RoundOverMessage = "时间到，本局结束，回到房间。";
        private readonly HashSet<ulong> loaded = new();
        private readonly HashSet<ulong> departed = new();
        private float departureDeadline;
        private float loadDeadline;
        private float nextAvatarSweep;
        private bool spawnedPlayers;
        private bool serverLoaded;
        // Compartment placement is one-time per client; walking around afterwards must never be undone.
        private readonly HashSet<ulong> placed = new();

        public MapCatalog Maps => maps;
        public bool IsLeader => IsClient && Members.Count > 0 && LocalClientId == LeaderId;
        public ulong LeaderId => Members.Count > 0 ? Members[0].ClientId : ulong.MaxValue;
        public ulong LocalClientId => NetworkManager.LocalClientId;

        private void Awake() { Results = new NetworkList<Standing>(); Members = new NetworkList<LobbyMember>(); Roles = new NetworkList<MatchRoleEntry>(); }

        public override void OnNetworkSpawn()
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += SceneLoaded;
            Members.OnListChanged += RememberColor;
            if (IsClient) HideOfflinePlayer();
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += AddMember;
                NetworkManager.OnClientDisconnectCallback += RemoveMember;
                foreach (var id in NetworkManager.ConnectedClientsIds) AddMember(id);
            }
            if (IsClient) SetAppearanceRpc(LocalProfile.BodyType, LocalProfile.OutfitIndex);
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            Members.OnListChanged -= RememberColor;
            departedColors.Clear();
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= AddMember;
                NetworkManager.OnClientDisconnectCallback -= RemoveMember;
            }
            ShowOfflinePlayer();
            if (Current == this) Current = null;
        }

        /// <summary>The room's avatars replace the single-player dressing-room walker.</summary>
        private static void HideOfflinePlayer()
        {
            var world = FindFirstObjectByType<Playground>();
            var player = world != null ? world.OfflinePlayer : null;
            if (player != null && player.gameObject.activeSelf) player.gameObject.SetActive(false);
        }

        private static void ShowOfflinePlayer()
        {
            var world = FindFirstObjectByType<Playground>();
            var player = world != null ? world.OfflinePlayer : null;
            if (player != null && !player.gameObject.activeSelf) player.gameObject.SetActive(true);
        }

        public bool TryGetMember(ulong clientId, out LobbyMember member)
        {
            foreach (var candidate in Members)
                if (candidate.ClientId == clientId) { member = candidate; return true; }
            member = default;
            return false;
        }

        /// <summary>Each compartment slot owns one bit. Only the server writes the open state.</summary>
        public NetworkVariable<byte> OpenCompartments = new();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SetCompartmentRpc(int slot, bool open, RpcParams rpc = default)
        {
            if (slot < 0 || slot >= LobbyFlow.SlotCount || !TryGetMember(rpc.Receive.SenderClientId, out _)) return;
            if (Phase.Value != LobbyPhase.Meeting && Phase.Value != LobbyPhase.MapDoorUnlocked &&
                Phase.Value != LobbyPhase.MapSelected) return;
            int bit = 1 << slot;
            OpenCompartments.Value = (byte)(open ? OpenCompartments.Value | bit : OpenCompartments.Value & ~bit);
        }

        public int ReadyMembers()
        {
            int ready = 0;
            foreach (var member in Members)
                if (member.Ready) ready++;
            return ready;
        }

        public int MeetingReadyMembers()
        {
            int ready = 0;
            foreach (var member in Members)
                if (member.MeetingReady) ready++;
            return ready;
        }

        public bool AllMeetingReady => Members.Count > 0 && MeetingReadyMembers() == Members.Count;

        /// <summary>Seconds left in the running round, or -1 before the players have spawned.</summary>
        public double RoundRemaining => RoundEndTime.Value < 0 ? -1 :
            MapRules.Current.Palace && PalaceRound.Current != null ? PalaceRound.Current.Remaining :
            RoundClock.Remaining(RoundEndTime.Value, NetworkManager.ServerTime.Time);

        public bool CanStart => Phase.Value == LobbyPhase.Waiting && LobbyRules.CanStart(Members.Count, ReadyMembers());

        /// <summary>Concrete reason the local player cannot start right now; None when they can.</summary>
        public LobbyRefusal StartRefusal
        {
            get
            {
                if (Phase.Value != LobbyPhase.Waiting) return LobbyRefusal.WrongPhase;
                if (!IsLeader) return LobbyRefusal.NotHost;
                if (Members.Count < LobbyRules.MinPlayers) return LobbyRefusal.NotEnoughPlayers;
                if (Members.Count > LobbyRules.MaxPlayers) return LobbyRefusal.TooManyPlayers;
                return ReadyMembers() == Members.Count ? LobbyRefusal.None : LobbyRefusal.NotAllReady;
            }
        }

        /// <summary>Host-side map-choice reason: the door must be unlocked and the chosen map offered by the lobby.</summary>
        public LobbyRefusal MapChoiceRefusal(int catalogIndex)
        {
            if (Phase.Value != LobbyPhase.MapDoorUnlocked && Phase.Value != LobbyPhase.MapSelected) return LobbyRefusal.WrongPhase;
            if (!IsLeader) return LobbyRefusal.NotHost;
            if (catalogIndex == MapSelection.Random) return RandomAllowedMap() >= 0 ? LobbyRefusal.None : LobbyRefusal.MapUnavailable;
            return IsAllowedCatalogMap(catalogIndex) ? LobbyRefusal.None : LobbyRefusal.MapUnavailable;
        }

        /// <summary>
        /// The shipped lobby offers only Palace, Prison and Space. Regression tests keep the other
        /// catalog maps reachable by setting this before creating the room.
        /// </summary>
        public static bool AllowAllMapsForTests { get; set; }

        public bool IsAllowedCatalogMap(int catalogIndex)
        {
            if (maps == null || catalogIndex < 0 || catalogIndex >= maps.Count) return false;
            return AllowAllMapsForTests || LobbyMapGate.IsOfferedPath(maps[catalogIndex].ScenePath);
        }

        public LobbyRefusal OpenDoorRefusal =>
            Phase.Value != LobbyPhase.MapSelected ? LobbyRefusal.WrongPhase :
            !IsLeader ? LobbyRefusal.NotHost :
            SelectedMap.Value < 0 ? LobbyRefusal.NoMapSelected :
            Members.Count < LobbyRules.MinPlayers ? LobbyRefusal.NotEnoughPlayers :
            AllMeetingReady ? LobbyRefusal.None : LobbyRefusal.NotReady;

        public int CatalogIndexFor(int offeredIndex)
        {
            if (maps == null) return -1;
            return LobbyMapGate.CatalogIndex(offeredIndex, maps.Count, index => maps[index].ScenePath);
        }

        public int OfferedIndexOf(int catalogIndex)
        {
            if (maps == null || catalogIndex < 0 || catalogIndex >= maps.Count) return -1;
            var path = maps[catalogIndex].ScenePath;
            for (int index = 0; index < LobbyMapGate.Options.Length; index++)
                if (string.Equals(LobbyMapGate.Options[index].ScenePath, path, StringComparison.OrdinalIgnoreCase)) return index;
            return -1;
        }

        public void SetReady(bool ready) => SetReadyRpc(ready);
        public void SetColor(int color) => SetColorRpc(color);
        public void SetMeetingReady(bool ready) => SetMeetingReadyRpc(ready);
        public void SetAppearance(PlayerBodyType bodyType, int outfit) => SetAppearanceRpc(bodyType, outfit);
        public void RequestStart() => RequestStartRpc();
        public void CancelMapSelection() => CancelMapSelectionRpc();
        public void ChooseMap(int choice) => ChooseMapRpc(choice);
        public void ConfirmMap() => OpenMapDoorRpc();
        public void EndForTests(MatchWinner winner = MatchWinner.Individual) { if (IsServer) BeginSettlement(winner, ReasonFor(winner)); }

        /// <summary>Server-only fixture: adds a member without a transport client (regression tests, probes).</summary>
        public bool ServerAddMemberForTests(ulong clientId, int slot, bool ready = false, bool meetingReady = false)
        {
            if (!IsServer || TryGetMember(clientId, out _)) return false;
            if (flow.Join(clientId, slot, out int assigned) != LobbyRefusal.None) return false;
            var participant = flow.Find(clientId);
            participant.Ready = ready;
            participant.MeetingReady = meetingReady;
            Members.Add(new LobbyMember
            {
                ClientId = clientId, Slot = assigned, Color = participant.Color,
                Ready = ready, MeetingReady = meetingReady
            });
            PublishFlow();
            return true;
        }

        /// <summary>Server-only fixture: removes a member through the same path as a disconnect.</summary>
        public void ServerRemoveMemberForTests(ulong clientId) => RemoveMember(clientId);

        /// <summary>Server-only fixture: second preparation for a member without a transport client.</summary>
        public void ServerSetMeetingReady(ulong clientId, bool ready)
        {
            if (!IsServer) return;
            flow.SetMeetingReady(clientId, ready);
            PublishFlow();
        }

        // ---- Membership ----

        private void AddMember(ulong clientId)
        {
            if (!IsServer) return;
            if ((!IsHost && clientId == NetworkManager.ServerClientId) || TryGetMember(clientId, out _)) return;
            int preferred = Session.Instance != null ? Session.Instance.Slot(clientId) : -1;
            var refusal = flow.Join(clientId, preferred, out int slot);
            if (refusal != LobbyRefusal.None)
            {
                NetworkManager.DisconnectClient(clientId, "无法加入房间：" + LobbyText.Describe(refusal));
                return;
            }
            var participant = flow.Find(clientId);
            Members.Add(new LobbyMember { ClientId = clientId, Slot = slot, Color = participant?.Color ?? slot, Outfit = 0 });
            PublishFlow();
        }

        private void RemoveMember(ulong clientId)
        {
            if (!IsServer) return;
            var wasDeparting = Phase.Value == LobbyPhase.Departing;
            flow.Leave(clientId);
            RemoveVoiceMember(clientId);
            for (int index = 0; index < Members.Count; index++)
                if (Members[index].ClientId == clientId) { Members.RemoveAt(index); break; }
            PublishFlow();
            loaded.Remove(clientId);
            departed.Remove(clientId);
            if (wasDeparting) TryFinishDeparture();
            if (Members.Count == 0)
            {
                if (Phase.Value == LobbyPhase.InGame) EndRoundNow();
                else { flow.ReturnToWaiting(); PublishFlow(); }
                loaded.Clear();
                serverLoaded = false;
                spawnedPlayers = false;
                return;
            }
            if (Phase.Value == LobbyPhase.InGame) TrySpawnPlayers();
        }

        private void ChangeMember(ulong clientId, Func<LobbyMember, LobbyMember> change)
        {
            for (int index = 0; index < Members.Count; index++)
                if (Members[index].ClientId == clientId) { Members[index] = change(Members[index]); return; }
        }

        private bool FromLeader(RpcParams rpc) => Members.Count > 0 && rpc.Receive.SenderClientId == LeaderId;

        /// <summary>Server: copy the pure state machine onto the replicated members and phase.</summary>
        private void PublishFlow()
        {
            if (!IsServer) return;
            Phase.Value = flow.Phase switch
            {
                LobbyFlowPhase.Meeting => LobbyPhase.Meeting,
                LobbyFlowPhase.MapDoorUnlocked => LobbyPhase.MapDoorUnlocked,
                LobbyFlowPhase.MapSelected => LobbyPhase.MapSelected,
                LobbyFlowPhase.Departing => LobbyPhase.Departing,
                LobbyFlowPhase.InGame => LobbyPhase.InGame,
                _ => LobbyPhase.Waiting
            };
            if (Phase.Value == LobbyPhase.Waiting) OpenCompartments.Value = 0;
            SelectedMap.Value = flow.SelectedMap;
            for (int index = 0; index < Members.Count; index++)
            {
                var member = Members[index];
                var participant = flow.Find(member.ClientId);
                if (participant == null) continue;
                if (member.Slot == participant.Slot && member.Color == participant.Color &&
                    member.Ready == participant.Ready && member.MeetingReady == participant.MeetingReady) continue;
                member.Slot = participant.Slot;
                member.Color = participant.Color;
                member.Ready = participant.Ready;
                member.MeetingReady = participant.MeetingReady;
                Members[index] = member;
            }
            RefreshAvatarColors();
        }

        private void RefreshAvatarColors()
        {
            if (!IsServer) return;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || !player.TryGetComponent<AvatarAppearance>(out var avatar)) continue;
                if (TryGetMember(client.ClientId, out var member) && avatar.ColorIndex.Value != member.Color)
                    avatar.ColorIndex.Value = member.Color;
            }
        }

        // ---- Requests ----

        [Rpc(SendTo.Server)]
        private void SetAppearanceRpc(PlayerBodyType bodyType, int outfit, RpcParams rpc = default)
        {
            if (!OutfitSelection.IsValidBodyType(bodyType)) return;
            var sender = rpc.Receive.SenderClientId;
            if (Phase.Value != LobbyPhase.Waiting && (Phase.Value != LobbyPhase.Meeting ||
                !TryGetMember(sender, out var current) || current.MeetingReady)) return;
            ChangeMember(rpc.Receive.SenderClientId, member =>
            {
                member.Outfit = Mathf.Max(0, outfit);
                member.BodyType = bodyType;
                return member;
            });
            if (NetworkManager.ConnectedClients.TryGetValue(sender, out var client) &&
                client.PlayerObject != null && client.PlayerObject.TryGetComponent<AvatarAppearance>(out var avatar))
                avatar.BodyType.Value = bodyType;
        }

        [Rpc(SendTo.Server)]
        private void SetReadyRpc(bool ready, RpcParams rpc = default)
        {
            var refusal = flow.SetRoomReady(rpc.Receive.SenderClientId, ready);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void SetColorRpc(int color, RpcParams rpc = default)
        {
            var refusal = flow.SetColor(rpc.Receive.SenderClientId, color);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void SetMeetingReadyRpc(bool ready, RpcParams rpc = default)
        {
            var refusal = flow.SetMeetingReady(rpc.Receive.SenderClientId, ready);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void RequestStartRpc(RpcParams rpc = default)
        {
            var refusal = flow.Start(rpc.Receive.SenderClientId);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(StartReason(refusal), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void CancelMapSelectionRpc(RpcParams rpc = default)
        {
            var refusal = flow.CancelMap(rpc.Receive.SenderClientId);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void ChooseMapRpc(int choice, RpcParams rpc = default)
        {
            int catalog = choice == MapSelection.Random ? RandomAllowedMap() : choice;
            if (!IsAllowedCatalogMap(catalog))
            {
                FeedbackRpc(LobbyText.Describe(LobbyRefusal.MapUnavailable), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
                return;
            }
            var refusal = flow.SelectMap(rpc.Receive.SenderClientId, catalog);
            if (refusal != LobbyRefusal.None)
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
            PublishFlow();
        }

        [Rpc(SendTo.Server)]
        private void OpenMapDoorRpc(RpcParams rpc = default)
        {
            var refusal = flow.OpenMapDoor(rpc.Receive.SenderClientId);
            if (refusal != LobbyRefusal.None)
            {
                FeedbackRpc(LobbyText.Describe(refusal, PhaseKey(flow.Phase)), RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
                return;
            }
            departed.Clear();
            departureDeadline = Time.unscaledTime + 10;
            DespawnAvatars();
            PublishFlow();
            BeginDepartureRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void BeginDepartureRpc()
        {
            if (!IsClient) return;
            var presentation = FindFirstObjectByType<LobbyDeparture>();
            if (presentation != null) presentation.PlayDeparture(() => DepartureReadyRpc());
            else DepartureReadyRpc();
        }

        [Rpc(SendTo.Server)]
        private void DepartureReadyRpc(RpcParams rpc = default)
        {
            if (Phase.Value != LobbyPhase.Departing || !TryGetMember(rpc.Receive.SenderClientId, out _)) return;
            departed.Add(rpc.Receive.SenderClientId);
            TryFinishDeparture();
        }

        private void TryFinishDeparture()
        {
            if (!IsServer || Phase.Value != LobbyPhase.Departing || Members.Count == 0) return;
            foreach (var member in Members)
                if (!departed.Contains(member.ClientId)) return;
            int mapIndex = SelectedMap.Value;
            flow.BeginGame();
            PublishFlow();
            loaded.Clear();
            serverLoaded = false;
            spawnedPlayers = false;
            loadDeadline = Time.unscaledTime + 20;
            LoadMapRpc(mapIndex);
        }

        [Rpc(SendTo.Everyone)]
        private void LoadMapRpc(int mapIndex)
        {
            departedColors.Clear();
            Match.Begin(MatchMode.Networked, maps, mapIndex);
        }

        // ---- Map loading and the round (unchanged responsibilities) ----

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Match.Mode == MatchMode.Networked && Match.MapIndex >= 0 && scene.path == maps[Match.MapIndex].ScenePath)
            {
                if (IsServer) { serverLoaded = true; TrySpawnPlayers(); }
                if (IsClient) MapLoadedRpc();
                return;
            }
            if (IsServer && scene.path == Match.DressingRoomScenePath && Phase.Value != LobbyPhase.InGame)
            {
                // Back in the room: keep the room, drop both preparations, and put everyone in a compartment again.
                flow.ReturnToWaiting();
                PublishFlow();
                nextAvatarSweep = 0;
            }
        }

        [Rpc(SendTo.Server)]
        private void MapLoadedRpc(RpcParams rpc = default)
        {
            if (!TryGetMember(rpc.Receive.SenderClientId, out _)) return;
            loaded.Add(rpc.Receive.SenderClientId);
            TrySpawnPlayers();
        }

        // Spawn only after every member has loaded the map, so no client receives a player into the old scene.
        private void TrySpawnPlayers()
        {
            if (!IsServer || !serverLoaded || Phase.Value != LobbyPhase.InGame || spawnedPlayers || Members.Count == 0) return;
            foreach (var member in Members)
                if (!loaded.Contains(member.ClientId)) return;
            var world = FindFirstObjectByType<Playground>();
            if (world == null) { Debug.LogError("LOBBY_MAP_WITHOUT_PLAYGROUND"); return; }
            Session.Instance.SpawnFacilities();
            spawnedPlayers = true;
            foreach (var member in Members)
            {
                var spawn = world.Spawns[Mathf.Clamp(member.Slot, 0, world.Spawns.Length - 1)];
                var player = Instantiate(NetworkManager.NetworkConfig.PlayerPrefab, spawn.position, spawn.rotation);
                var appearance = player.GetComponent<AvatarAppearance>();
                // Set the initial snapshot before NGO attaches these variables to the spawned avatar.
                appearance.OutfitIndex.Reset(member.Outfit);
                appearance.BodyType.Reset(member.BodyType);
                appearance.ColorIndex.Reset(member.Color);
                player.GetComponent<NetworkObject>().SpawnAsPlayerObject(member.ClientId, true);
            }
            // The global round clock and everyone's needs start once everyone is on the map.
            Results.Clear();
            VersusWinner.Value = MatchWinner.None;
            VersusReason.Value = 0;

            if (MapRules.Current.Space)
            {
                Roles.Clear();
                RoundEndTime.Value = NetworkManager.ServerTime.Time + Match.RoundSeconds;
                return;
            }
            RoundEndTime.Value = Match.BeginRound(NetworkManager.ServerTime.Time, RevealDurationSeconds, CleanupDurationSeconds);
            if (RoundEndTime.Value < 0) return;
            if (MapRules.Current.Palace || MapRules.Current.Prison)
            {
                VersusPhase.Value = MatchPhase.Playing;
                VersusElapsed.Value = 0;
                Roles.Clear();
                nextRandomEvent = -1;
                foreach (var member in Members) Roles.Add(new MatchRoleEntry { ClientId = member.ClientId, Role = PlayerRole.Keeper });
                foreach (var player in FindObjectsByType<NeedsSync>(FindObjectsSortMode.None)) player.BeginNeeds();
                return;
            }
            VersusPhase.Value = MatchPhase.Reveal; VersusElapsed.Value = 0; VersusTidiness.Value = 100; nextRandomEvent = NetworkManager.ServerTime.Time + UnityEngine.Random.Range(MatchRules.RandomEventMinSeconds, MatchRules.RandomEventMaxSeconds);
            Roles.Clear();
            var saboteur = (MatchDirector.ForceSaboteur || MatchDirector.CommandLineSaboteur) ? Members[0].ClientId : Members[UnityEngine.Random.Range(0, Members.Count)].ClientId;
            foreach (var member in Members) Roles.Add(new MatchRoleEntry { ClientId = member.ClientId, Role = Map.MapRules.Current.Roles && member.ClientId == saboteur ? PlayerRole.Saboteur : PlayerRole.Keeper });
            foreach (var player in FindObjectsByType<NeedsSync>(FindObjectsSortMode.None)) player.BeginNeeds();
        }

        private void Update()
        {
            if (!IsServer) return;
            if (Phase.Value == LobbyPhase.Departing && Time.unscaledTime > departureDeadline)
            { EndRound("转场等待超时，已返回准备房，请重试。"); return; }
            if (Phase.Value == LobbyPhase.InGame)
            {
                if (!spawnedPlayers && Time.unscaledTime > loadDeadline)
                { EndRound("地图加载超时，已返回准备房，请重试。"); return; }
                UpdateRound();
                return;
            }
            if (Time.unscaledTime >= nextAvatarSweep && SceneManager.GetActiveScene().path == Match.DressingRoomScenePath)
            {
                nextAvatarSweep = Time.unscaledTime + 1f;
                EnsureLobbyAvatars();
            }
        }

        private void UpdateRound()
        {
            if (MapRules.Current.Round == RoundMode.None) return;
            if (MapRules.Current.Space)
            {
                if (!IsServer || !spawnedPlayers || RoundEndTime.Value < 0) return;
                var space = Facilities.Current;
                if (!space) return;
                if (space.Result.Ended)
                {
                    if (space.ReturnIn <= 0) EndRound(Standings.Summary());
                    return;
                }
                double serverNow = NetworkManager.ServerTime.Time;
                space.AdvanceSpace(Math.Min(serverNow, RoundEndTime.Value));
                space.CheckSpaceResult(serverNow, RoundRemaining);
                if (space.Result.Ended)
                {
                    RoundEndTime.Value = serverNow;
                    PublishResults();
                }
                return;
            }
            if (MapRules.Current.Prison)
            {
                if (IsServer && Prison.Current != null)
                {
                    var published = VersusPhase.Value;
                    VersusElapsed.Value = Prison.Current.Day.Elapsed;
                    Match.Evaluate(VersusElapsed.Value, 100, false, ref published);
                    VersusPhase.Value = published;
                    if (Match.Frozen) PublishResults();
                }
                return;
            }
            if (MapRules.Current.Palace)
            {
                if (IsServer && spawnedPlayers && PalaceRound.Current != null && PalaceRound.Current.Phase != PalaceRoundPhase.Waiting)
                {
                    VersusElapsed.Value = PalaceRound.Current.Elapsed;
                    var published = VersusPhase.Value;
                    Match.Evaluate(VersusElapsed.Value, 100, false, ref published);
                    VersusPhase.Value = published;
                    if (Match.Frozen) PublishResults();
                }
                return;
            }
            ApplyPublishedMatch();
            if (!IsServer) return;
            if (settlementPending) { if (NetworkManager.ServerTime.Time >= settlementUntil) EndRoundNow(); return; }
            if (RoundEndTime.Value < 0) return;
            var now = NetworkManager.ServerTime.Time;
            var elapsed = now - (RoundEndTime.Value - (RevealDurationSeconds + Match.RoundSeconds + CleanupDurationSeconds));
            VersusElapsed.Value = System.Math.Max(0, elapsed - RevealDurationSeconds);
            if (nextRandomEvent > 0 && Map.MapRules.Current.RandomEvents && now >= nextRandomEvent) { PublishRandomEvent(); nextRandomEvent = now + UnityEngine.Random.Range(MatchRules.RandomEventMinSeconds, MatchRules.RandomEventMaxSeconds); }
            var dirt = NatureCalls.Facility.DirtField.Total();
            VersusTidiness.Value = MatchRules.Tidiness(dirt);
            var phase = VersusPhase.Value;
            var winner = Match.Evaluate(elapsed - RevealDurationSeconds, VersusTidiness.Value, RoundClock.IsOver(RoundEndTime.Value, now), ref phase);
            VersusPhase.Value = phase;
            if (winner != MatchWinner.None) BeginSettlement(winner, ReasonFor(winner));
        }

        private void PublishResults()
        {
            if (!IsServer || Results.Count != 0) return;
            var participants = new List<Standing>();
            foreach (var member in Members)
                participants.Add(new Standing { Author = new Author(member.ClientId), Slot = member.Slot });
            if (MapRules.Current.Space)
            {
                VersusWinner.Value = MatchWinner.Individual;
                var groups = FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None);
                foreach (var row in Standings.CalculateSpace(groups, participants)) Results.Add(row);
                return;
            }
            if (NatureCalls.Facility.MessSinkRegistry.Current is not Playground world) return;
            foreach (var row in Standings.Calculate(world.Messes, participants)) Results.Add(row);
            VersusWinner.Value = MatchWinner.Individual;
        }

        // ---- Lobby avatars (shared DressingRoom scene) ----

        private void EnsureLobbyAvatars()
        {
            if (!IsServer || Phase.Value == LobbyPhase.Departing || Phase.Value == LobbyPhase.InGame) return;
            if (FindFirstObjectByType<LobbySpawnPoint>() == null) return;
            foreach (var member in Members)
            {
                if (!NetworkManager.ConnectedClients.TryGetValue(member.ClientId, out var client))
                    continue; // Test members and disconnecting clients have no avatar.
                if (client.PlayerObject != null && client.PlayerObject.IsSpawned)
                {
                    PlaceOnce(member.ClientId, client.PlayerObject);
                    continue;
                }
                var spawn = LobbySpawnPoint.ForSlot(member.Slot);
                if (spawn == null) continue;
                var prefab = NetworkManager.NetworkConfig.PlayerPrefab;
                if (prefab == null) return;
                var player = Instantiate(prefab, spawn.transform.position, spawn.transform.rotation);
                var appearance = player.GetComponent<AvatarAppearance>();
                if (appearance != null)
                {
                    // In the hall the identity is the mirror color; the chosen outfit belongs to the map.
                    appearance.OutfitIndex.Reset(-1);
                    appearance.BodyType.Reset(member.BodyType);
                    appearance.ColorIndex.Reset(member.Color);
                }
                player.GetComponent<NetworkObject>().SpawnAsPlayerObject(member.ClientId, true);
                placed.Add(member.ClientId);
            }
        }

        private void PlaceOnce(ulong clientId, NetworkObject player)
        {
            if (!placed.Add(clientId)) return;
            if (!TryGetMember(clientId, out var member)) return;
            var spawn = LobbySpawnPoint.ForSlot(member.Slot);
            if (spawn == null) return;
            var movement = player.GetComponent<Movement>();
            if (movement == null) return;
            var controller = movement.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            movement.transform.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
            if (controller != null) controller.enabled = movement.Controlled;
            Physics.SyncTransforms();
        }

        private void DespawnAvatars()
        {
            if (!IsServer) return;
            placed.Clear();
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player != null && player.IsSpawned) player.Despawn(true);
            }
        }

        // ---- Feedback ----

        [Rpc(SendTo.SpecifiedInParams)]
        private void FeedbackRpc(string message, RpcParams rpc = default) => Feedback?.Invoke(message);

        private string StartReason(LobbyRefusal refusal) => refusal switch
        {
            LobbyRefusal.NotEnoughPlayers => $"至少需要 {LobbyRules.MinPlayers} 名玩家，当前 {Members.Count} 人。",
            LobbyRefusal.NotAllReady => $"还有 {Members.Count - ReadyMembers()} 名玩家没有准备。",
            LobbyRefusal.TooManyPlayers => $"房间最多 {LobbyRules.MaxPlayers} 名玩家。",
            _ => LobbyText.Describe(refusal, PhaseKey(flow.Phase))
        };

        private static string PhaseKey(LobbyFlowPhase phase) => phase switch
        {
            LobbyFlowPhase.Waiting => "waiting",
            LobbyFlowPhase.Meeting => "meeting",
            LobbyFlowPhase.MapDoorUnlocked => "map_door_unlocked",
            LobbyFlowPhase.MapSelected => "map_selected",
            LobbyFlowPhase.Departing => "departing",
            LobbyFlowPhase.InGame => "in_game",
            _ => ""
        };

        private int RandomAllowedMap()
        {
            var available = new List<int>();
            if (maps == null) return -1;
            for (int index = 0; index < maps.Count; index++)
                if (IsAllowedCatalogMap(index) && maps[index].ScenePath != MapCatalog.SpaceScene) available.Add(index);
            return available.Count == 0 ? -1 : available[UnityEngine.Random.Range(0, available.Count)];
        }

        // ---- Round end and return ----

        private void PublishRandomEvent()
        {
            var kind = MatchDirector.NextEvent();
            MatchDirector.TriggerEvent(kind, FindFirstObjectByType<Playground>());
            Facilities.Current?.PublishShared();
            EventKind.Value = (int)kind; EventSerial.Value++;
        }

        private string ReasonFor(MatchWinner winner) => winner == MatchWinner.None ? "" :
            VersusTidiness.Value <= 0 ? "干净值归零，按个人面积结算。" : Match.RoundOverMessage;
        private void BeginSettlement(MatchWinner winner, string reason)
        {
            VersusPhase.Value = MatchPhase.Ended; VersusWinner.Value = winner; VersusReason.Value = VersusTidiness.Value <= 0 ? 1 : 2; PublishResults(); settlementPending = true; settlementUntil = NetworkManager.ServerTime.Time + SettlementDurationSeconds;
            MatchContext.Winner = winner; MatchContext.EndReason = reason; MatchContext.Settlement = MatchStats.Snapshot(winner, reason); var stats = MatchContext.Settlement; Settlement.Value = new MatchSettlementNet { Winner = winner, Produced = stats.Produced, Cleaned = stats.Cleaned, Accidents = stats.Accidents, Vomits = stats.Vomits, ToiletingSuccesses = stats.ToiletingSuccesses, Backflows = stats.Backflows };
        }
        private void ApplyPublishedMatch()
        {
            MatchContext.Phase = VersusPhase.Value; MatchContext.Elapsed = VersusElapsed.Value; MatchContext.Tidiness = VersusTidiness.Value; if (MatchContext.Schedule.Length <= 0) MatchContext.Schedule = MatchRules.Schedule(Match.RoundSeconds); MatchContext.Winner = VersusWinner.Value; MatchContext.EndReason = ReasonFor(VersusWinner.Value); var stats = Settlement.Value; MatchContext.Settlement = new MatchSettlement(winner: stats.Winner, reason: MatchContext.EndReason, produced: stats.Produced, cleaned: stats.Cleaned, accidents: stats.Accidents, vomits: stats.Vomits, toiletingSuccesses: stats.ToiletingSuccesses, backflows: stats.Backflows);
            if (EventSerial.Value != MatchContext.EventSerial && EventKind.Value >= 0) MatchDirector.ReceiveEvent((RandomEventKind)EventKind.Value, EventSerial.Value);
            MatchContext.BlackoutRemaining = MatchDirector.BlackoutRemaining;
            foreach (var role in Roles) MatchDirector.ApplyRole(role.ClientId, role.Role);
        }

        // The round is over: everyone goes back to the DressingRoom and stays in the room for another round.
        private void EndRound(string message)
        {
            MatchContext.EndReason = message;
            EndRoundNow();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReturnFromPrisonRpc(RpcParams rpc = default)
        {
            if (MapRules.Current.Prison && Match.Frozen && TryGetMember(rpc.Receive.SenderClientId, out _))
                EndRound(Standings.Summary());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReturnFromSpaceRpc(RpcParams rpc = default)
        {
            var space = Facilities.Current;
            if (spawnedPlayers && MapRules.Current.Space && space && space.Result.Ended &&
                TryGetMember(rpc.Receive.SenderClientId, out _)) EndRound(Standings.Summary());
        }

        public void ReturnFromPalace() => ReturnFromPalaceRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReturnFromPalaceRpc(RpcParams rpc = default)
        {
            if (spawnedPlayers && MapRules.Current.Palace && PalaceRound.Current != null &&
                PalaceRound.Current.Ended && TryGetMember(rpc.Receive.SenderClientId, out _))
                EndRound(Standings.Summary());
        }

        private void EndRoundNow()
        {
            DespawnAvatars();
            flow.ReturnToWaiting();
            PublishFlow();
            RoundEndTime.Value = -1;
            settlementPending = false; SettlementDurationSeconds = MatchRules.SettlementSeconds; CleanupDurationSeconds = MatchRules.CleanupSeconds; settlementUntil = -1;
            VersusPhase.Value = MatchPhase.Ended;
            loaded.Clear();
            serverLoaded = false;
            spawnedPlayers = false;
            if (Facilities.Current != null && Facilities.Current.IsSpawned) Facilities.Current.NetworkObject.Despawn(true);
            ReturnToRoomRpc(MatchContext.EndReason);
        }

        [Rpc(SendTo.Everyone)]
        private void ReturnToRoomRpc(string message)
        {
            Match.ReturnToDressingRoom(message);
        }
    }
}
