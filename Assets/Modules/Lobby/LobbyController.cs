using System.Collections.Generic;
using System.Linq;
using System.Net;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.UI
{
    /// <summary>
    /// DressingRoom overlay behaviour: mirror outfit panel, Lobby (offline / create / join / room) and map selection.
    /// Reads room state from <see cref="LobbyRoom"/> and connects through <see cref="Session"/>; layout lives in <see cref="LobbyView"/>.
    /// </summary>
    [RequireComponent(typeof(LobbyView))]
    public sealed class LobbyController : MonoBehaviour
    {
        [SerializeField] private MapCatalog maps;
        [SerializeField] private GameObject networkPrefab;

        private LobbyView view;
        private FloatingOutfitMenu outfitText;
        private ToiletLobby toiletLobby;
        private readonly List<Button> outfitButtons = new();
        private readonly List<Button> mapButtons = new();
        private bool offlineMapSelection;
        private int pendingOfflineMap = -1;
        public bool AwaitingMapConfirmation => offlineMapSelection ? pendingOfflineMap >= 0 :
            Room != null && Room.Phase.Value == LobbyPhase.ConfirmingMap;
        public bool CanConfirmMap => AwaitingMapConfirmation && (offlineMapSelection || Room.IsLeader);
        private bool awaitingConnection;
        private bool wasInRoom;
        private LanBeaconListener lanListener;
        private readonly Dictionary<string, Button> lanButtons = new();
        // Course-server rooms listed on the remote stall's water surface while choosing to join.
        private RectTransform serverRooms;
        private readonly Dictionary<int, Button> serverButtons = new();
        private Button serverRoomsNotice;
        private int[] serverCodes = System.Array.Empty<int>();
        private string serverRoomsError;
        private bool serverPolling;
        private float nextServerPoll;
        private const float ServerPollSeconds = 3f;
        /// <summary>Where the remote stall's room list comes from; tests replace it to stay off the course server.</summary>
        public System.Func<System.Threading.Tasks.Task<(int[] codes, string error)>> ServerRoomSource;
        private string message = "";
        // How the last round ended; shown above the room status until the next round starts.
        private string roundResult = "";

        /// <summary>Create LAN rooms even when Unity Cloud is linked (tests, or a network without Relay access).</summary>
        public bool PreferLan;

        public bool IsOutfitPanelOpen => view.OutfitPanel.activeSelf;
        public bool IsLobbyOpen => view.LobbyPanel.activeSelf;
        public bool IsMapPanelOpen => view.MapPanel.activeSelf;
        public IReadOnlyList<Button> MapButtons => mapButtons;
        public IReadOnlyList<Button> OutfitButtons => outfitButtons;
        /// <summary>Runtime container for the course-server room list (toilet lobby only); placed by <see cref="ToiletLobby"/>.</summary>
        public RectTransform ServerRooms => serverRooms;
        public IReadOnlyList<int> ServerRoomCodes => serverCodes;
        private bool ShowingServerRooms => toiletLobby != null && toiletLobby.Focused && toiletLobby.Mode == 1 && toiletLobby.JoinPage;

        private void Awake()
        {
            if (RuntimeMode.Dedicated) { EnsureSession(); gameObject.SetActive(false); return; }
            view = GetComponent<LobbyView>();
            outfitText = view.OutfitPanel.GetComponent<FloatingOutfitMenu>();
            var heading = view.OutfitPanel.transform.Find("ColorHeading")?.GetComponent<Text>();
            if (heading != null)
            {
                heading.text = "衣服颜色  ·  摸领口或头切换";
                heading.resizeTextForBestFit = true;
                heading.resizeTextMinSize = 18;
                heading.resizeTextMaxSize = 24;
            }
            var hint = Instantiate(view.OutfitCurrent, view.OutfitPanel.transform);
            hint.name = "Mirror gesture hint";
            hint.rectTransform.anchoredPosition += Vector2.up * 31;
            hint.text = "镜中上拖后松开 · 确认带入地图";
            hint.fontSize = 19;
            hint.color = new Color(1,.87f,.62f);
            hint.raycastTarget = false;
            foreach (var label in view.OutfitPanel.GetComponentsInChildren<Text>(true))
            {
                var outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.085f,.135f,.15f,.93f);
                outline.effectDistance = new Vector2(1.4f,-1.4f);
            }
            toiletLobby = FindFirstObjectByType<ToiletLobby>();
            view.OutfitOptionTemplate.gameObject.SetActive(false);
            view.MapOptionTemplate.gameObject.SetActive(false);
            view.OutfitConfirm.onClick.AddListener(ConfirmOutfit);
            view.OutfitCancel.onClick.AddListener(CancelOutfit);
            view.OutfitBalanced.onClick.AddListener(() => PreviewBodyType(PlayerBodyType.Balanced));
            view.OutfitTall.onClick.AddListener(() => PreviewBodyType(PlayerBodyType.Tall));
            view.OutfitSwift.onClick.AddListener(() => PreviewBodyType(PlayerBodyType.Swift));
            view.OfflineButton.onClick.AddListener(StartOffline);
            view.CreateButton.onClick.AddListener(() => { if (toiletLobby != null) toiletLobby.SelectCreate(); else CreateRoom(); });
            if (view.CreateServerButton != null) view.CreateServerButton.onClick.AddListener(CreateServerRoom);
            view.JoinButton.onClick.AddListener(() => { if (toiletLobby != null) toiletLobby.SelectJoin(); else JoinRoom(); });
            view.CloseButton.onClick.AddListener(() => { if (toiletLobby != null && toiletLobby.JoinPage) toiletLobby.ShowHome(); else CloseLobby(); });
            view.PrimaryButton.onClick.AddListener(PressPrimary);
            view.LeaveButton.onClick.AddListener(LeaveRoom);
            view.MapBack.onClick.AddListener(BackFromMap);
            if (view.LanRoomTemplate != null) view.LanRoomTemplate.gameObject.SetActive(false);
            BuildServerRoomList();
            try { lanListener = new LanBeaconListener(); } catch (System.Net.Sockets.SocketException) { message = "局域网发现不可用。"; }
            BuildMapButtons();
            HideAll();
        }

        private void Start()
        {
            message = Match.TakeReturnMessage();
            if (!string.IsNullOrEmpty(message)) { roundResult = message; OpenLobby(); }
        }

        // ---- Prompts and mirror (wired from DressingMirror / LobbyDoor UnityEvents) ----

        public void ShowMirrorPrompt() { if (!AnyPanelOpen) view.MirrorPrompt.SetActive(true); }
        public void HideMirrorPrompt() => view.MirrorPrompt.SetActive(false);
        public void ShowDoorPrompt() { if (!AnyPanelOpen) view.DoorPrompt.SetActive(true); }
        public void HideDoorPrompt() => view.DoorPrompt.SetActive(false);

        public void OpenOutfitPanel()
        {
            var outfits = LocalOutfits;
            if (outfits == null) { Debug.LogWarning("LOBBY_NO_OUTFIT_CONTROLLER"); return; }
            BuildOutfitButtons(outfits.Catalog);
            outfits.BeginSelection();
            HidePrompts();
            view.OutfitPanel.SetActive(true);
            SetPlayerControl(false);
            RefreshOutfit();
            outfitText.Show(transform, LocalPlayer);
        }

        public void PreviewOutfit(int index)
        {
            LocalOutfits.Preview(index);
            RefreshOutfit();
        }

        public void ConfirmOutfit()
        {
            LocalOutfits.ConfirmSelection();
            if (Room != null) Room.SetAppearance(LocalProfile.BodyType, LocalProfile.OutfitIndex);
            CloseOutfitPanel();
        }

        private void PreviewBodyType(PlayerBodyType bodyType)
        {
            LocalOutfits.PreviewByBodyType(bodyType);
            RefreshOutfit();
        }

        public void CancelOutfit()
        {
            LocalOutfits.CancelSelection();
            CloseOutfitPanel();
        }

        private void CloseOutfitPanel()
        {
            view.OutfitPanel.SetActive(false);
            SetPlayerControl(true);
        }

        private void RefreshOutfit()
        {
            var outfits = LocalOutfits;
            view.OutfitBalanced.GetComponent<OutfitChoice>().SetSelected(outfits.PreviewBodyType == PlayerBodyType.Balanced);
            view.OutfitTall.GetComponent<OutfitChoice>().SetSelected(outfits.PreviewBodyType == PlayerBodyType.Tall);
            view.OutfitSwift.GetComponent<OutfitChoice>().SetSelected(outfits.PreviewBodyType == PlayerBodyType.Swift);
            for (int index = 0; index < outfitButtons.Count; index++)
                outfitButtons[index].GetComponent<OutfitChoice>().SetSelected(index == outfits.PreviewIndex);
            view.OutfitCurrent.text = $"预览  {BodyTypeName(outfits.PreviewBodyType)} · {outfits.PreviewName}";
            view.OutfitCurrent.color = Color.Lerp(outfits.Catalog[outfits.PreviewIndex].Color,Color.white,.52f);
        }

        private void OnDestroy()
        {
            if (outfitText != null && outfitText.transform.parent == null) Destroy(outfitText.gameObject);
            lanListener?.Dispose();
        }

        private static string BodyTypeName(PlayerBodyType bodyType) => bodyType switch
        {
            PlayerBodyType.Swift => "矮快型",
            PlayerBodyType.Tall => "高伸型",
            _ => "均衡型"
        };

        // ---- Lobby ----

        public void OpenLobby()
        {
            if (toiletLobby != null && !toiletLobby.Focused) toiletLobby.OpenDefault();
            HidePrompts();
            view.Blur.Set(toiletLobby == null);
            view.LobbyPanel.SetActive(true);
            SetPlayerControl(false);
        }

        public void CloseLobby()
        {
            if (toiletLobby != null && toiletLobby.Departing) return;
            pendingOfflineMap = -1;
            offlineMapSelection = false;
            roundResult = "";
            view.LobbyPanel.SetActive(false);
            view.MapPanel.SetActive(false);
            view.Blur.Set(false);
            SetPlayerControl(true);
            if (toiletLobby != null) toiletLobby.CloseView();
        }

        public void StartOffline()
        {
            if (InRoom || Busy) return;
            pendingOfflineMap = -1;
            offlineMapSelection = true;
            message = "单人离线测试：请选择地图。";
        }

        public void SubmitConnection(bool creating, bool lan)
        {
            if (InRoom || Busy) return;
            PreferLan = lan;
            if (!creating)
            {
                var code = view.CodeInput.text.Trim();
                if (code.Length == 0) { message = lan ? "请输入房主 IP 或 IP:端口。" : "点选上方的房间，或输入房间号。"; return; }
                if (code.Length == 3 && int.TryParse(code, out _)) { JoinRoom(); return; }
                if (!lan && !Session.CloudLinked) { message = "Relay 需要关联 Unity Cloud，当前不能连接。"; return; }
                if (Session.TryAddress(code, 7777, out _, out _) != lan) { message = lan ? "局域网入口需要有效 IP 地址。" : "此入口需要房间号或 Relay Join Code，请到 LAN 隔间输入 IP。"; return; }
            }
            // The remote stall creates rooms on the course server; the LAN stall hosts on this machine.
            if (creating && !lan) CreateServerRoom();
            else if (creating) CreateRoom();
            else JoinRoom();
        }

        public void CreateRoom()
        {
            if (InRoom || Busy) return;
            var session = EnsureSession();
            session.LobbyMode = true;
            awaitingConnection = true;
            message = "正在创建房间…";
            if (Session.CloudLinked && !PreferLan) _ = session.ConnectRelayAsync(true);
            else if (!session.StartDirect(true)) message = session.Status;
        }

        public void JoinRoom()
        {
            if (InRoom || Busy) return;
            var code = view.CodeInput.text.Trim();
            if (string.IsNullOrEmpty(code)) { message = "请输入房间号或 IP:端口。"; return; }
            var isAddress = Session.TryAddress(code, 7777, out _, out _);
            if (code.Length == 3 && int.TryParse(code, out var roomCode))
            {
                var server = EnsureSession(); server.LobbyMode = true; awaitingConnection = true;
                message = "正在查询服务器房间…"; _ = server.JoinServerRoomAsync(roomCode); return;
            }
            if (!isAddress && (code.Contains(":") || code.Contains("."))) { message = "地址无效，请输入 IP:端口（1–65535）。"; return; }
            if (!isAddress && !Session.CloudLinked) { message = "未关联 Unity Cloud：请输入服务器 IP:端口。"; return; }
            var session = EnsureSession();
            session.LobbyMode = true;
            awaitingConnection = true;
            message = "正在加入房间…";
            if (isAddress) { if (!session.StartDirect(false, code)) message = session.Status; }
            else _ = session.ConnectRelayAsync(false, code);
        }

        public void CreateServerRoom()
        {
            if (InRoom || Busy) return;
            var session = EnsureSession(); session.LobbyMode = true; awaitingConnection = true;
            message = "正在创建服务器房间…"; _ = session.CreateServerRoomAsync();
        }

        public void PressPrimary()
        {
            var room = Room;
            if (room == null) return;
            if (room.IsLeader) room.RequestStart();
            else room.SetReady(!LocalMember(room).Ready);
        }

        public void LeaveRoom()
        {
            if (Session.Instance != null && Session.Instance.Active) _ = Session.Instance.LeaveAsync();
            message = "已离开房间。";
            wasInRoom = false;
        }

        // ---- Map selection ----

        public void ChooseMap(int choice)
        {
            if (offlineMapSelection)
            {
                var index = MapSelection.Resolve(choice, maps.Count, count => Random.Range(0, count));
                pendingOfflineMap = index;
                return;
            }
            var room = Room;
            if (room != null && room.IsLeader) room.ChooseMap(choice);
        }

        public void BackFromMap()
        {
            if (offlineMapSelection && pendingOfflineMap >= 0) { pendingOfflineMap = -1; return; }
            if (offlineMapSelection) { offlineMapSelection = false; message = ""; return; }
            var room = Room;
            if (room != null && room.IsLeader) room.CancelMapSelection();
        }

        // ---- View refresh ----
        public void ConfirmMapSelection()
        {
            if (!CanConfirmMap) return;
            if (offlineMapSelection)
            {
                int index = pendingOfflineMap; pendingOfflineMap = -1; offlineMapSelection = false;
                if (toiletLobby != null) toiletLobby.PlayDeparture(() => Match.Begin(MatchMode.Offline, maps, index));
                else Match.Begin(MatchMode.Offline, maps, index);
            }
            else Room.ConfirmMap();
        }

        private void Update()
        {
            if (!view.LobbyPanel.activeSelf) return;
            var room = Room;
            var session = Session.Instance;
            bool inRoom = room != null;
            bool selectingMap = offlineMapSelection || (inRoom && (room.Phase.Value == LobbyPhase.SelectingMap || room.Phase.Value == LobbyPhase.ConfirmingMap));

            view.EntryGroup.SetActive(!inRoom && !offlineMapSelection);
            view.RoomGroup.SetActive(inRoom && !selectingMap);
            view.MapPanel.SetActive(selectingMap);
            if (view.LanRooms != null) view.LanRooms.gameObject.SetActive(!inRoom && !offlineMapSelection && (toiletLobby == null || (toiletLobby.Mode == 0 && toiletLobby.JoinPage)));
            view.LobbyPanel.transform.Find("Title").gameObject.SetActive(!selectingMap);
            view.Status.gameObject.SetActive(!selectingMap);
            bool canChoose = offlineMapSelection || (inRoom && room.IsLeader);
            foreach (var button in mapButtons) button.gameObject.SetActive(canChoose);
            view.MapOptions.gameObject.SetActive(!AwaitingMapConfirmation);
            view.MapBack.gameObject.SetActive(canChoose);
            view.MapHint.text = canChoose ? "选择本局地图" : "等待领队选择地图…";
            if (AwaitingMapConfirmation)
            {
                int selected = offlineMapSelection ? pendingOfflineMap : room.SelectedMap.Value;
                view.MapHint.text = (selected >= 0 && selected < maps.Count ? MapLabel(maps[selected].DisplayName) : "地图已选择") +
                    (CanConfirmMap ? "\n\n<size=32>对准按钮按 E 冲水出发</size>" : "\n\n<size=32>等待领队冲水出发</size>");
            }
            view.MapPanel.transform.Find("Title").GetComponent<Text>().text = AwaitingMapConfirmation ? "即将前往" : "选择地图";
            view.MapHint.supportRichText = true;
            if (toiletLobby == null)
            {
                // The water lobby lays the hint out inside the bowl itself (ToiletLobby.ArrangePage).
                view.MapHint.fontSize = AwaitingMapConfirmation ? 46 : 32;
                view.MapHint.rectTransform.anchoredPosition = new Vector2(0, AwaitingMapConfirmation ? -220 : -80);
                view.MapHint.rectTransform.sizeDelta = new Vector2(590, AwaitingMapConfirmation ? 180 : 70);
            }
            view.MapBack.GetComponentInChildren<Text>().text = AwaitingMapConfirmation ? "重新选图" : "返回";

            bool busy = Busy;
            view.OfflineButton.interactable = view.CreateButton.interactable = view.JoinButton.interactable = !busy;
            if (view.CreateServerButton != null) view.CreateServerButton.interactable = !busy;
            if (inRoom) { awaitingConnection = false; RefreshRoom(room, session); }
            else if (session != null && !busy && !session.Active && (awaitingConnection || wasInRoom))
            {
                // Connection failed, was refused, or the room closed: show the Session reason.
                awaitingConnection = false;
                message = session.Status;
            }
            wasInRoom = inRoom;
            if (inRoom && room.Phase.Value != LobbyPhase.Waiting) roundResult = "";
            var status = busy && session != null ? session.Status : message;
            view.Status.text = string.IsNullOrEmpty(roundResult) || status == roundResult ? status : roundResult + "\n" + status;
            RefreshLanRooms();
            RefreshServerRooms(inRoom);
        }

        private void BuildServerRoomList()
        {
            if (toiletLobby == null || view.LanRoomTemplate == null) return;
            var objectValue = new GameObject("ServerRooms", typeof(RectTransform), typeof(GridLayoutGroup));
            objectValue.transform.SetParent(view.EntryGroup.transform, false);
            serverRooms = (RectTransform)objectValue.transform;
            var grid = objectValue.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(100, 50); grid.spacing = new Vector2(10, 10);
            grid.childAlignment = TextAnchor.UpperCenter; grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
            serverRoomsNotice = Instantiate(view.LanRoomTemplate, serverRooms);
            serverRoomsNotice.name = "ServerRoomsNotice"; serverRoomsNotice.interactable = false; StyleWaterEntry(serverRoomsNotice, 28);
            objectValue.SetActive(false);
        }

        // Water-surface entries are text only, like the other floating lobby controls.
        private static void StyleWaterEntry(Button button, int fontSize)
        {
            if (button.TryGetComponent<Image>(out var image)) image.color = Color.clear;
            var label = button.GetComponentInChildren<Text>(true);
            if (label == null) return;
            button.targetGraphic = label; button.transition = Selectable.Transition.ColorTint;
            label.fontSize = fontSize; label.alignment = TextAnchor.MiddleCenter; label.color = new Color(.98f, .96f, .87f);
        }

        private void RefreshServerRooms(bool inRoom)
        {
            if (serverRooms == null) return;
            bool show = ShowingServerRooms && !inRoom && !offlineMapSelection && view.EntryGroup.activeSelf;
            serverRooms.gameObject.SetActive(show);
            if (!show) { if (!serverPolling) nextServerPoll = 0; return; }
            if (!serverPolling && Time.unscaledTime >= nextServerPoll) _ = PollServerRooms();
            var live = new HashSet<int>(serverCodes);
            foreach (var code in serverCodes)
            {
                if (!serverButtons.TryGetValue(code, out var button))
                {
                    button = Instantiate(view.LanRoomTemplate, serverRooms); button.name = "ServerRoom" + code;
                    button.gameObject.SetActive(true); serverButtons[code] = button; StyleWaterEntry(button, 36);
                    var label = button.GetComponentInChildren<Text>(true); if (label != null) label.text = code.ToString();
                    int chosen = code; button.onClick.AddListener(() => JoinListedServerRoom(chosen));
                }
                button.interactable = !Busy;
            }
            foreach (var pair in new Dictionary<int, Button>(serverButtons))
                if (!live.Contains(pair.Key)) { Destroy(pair.Value.gameObject); serverButtons.Remove(pair.Key); }
            bool notice = serverCodes.Length == 0;
            serverRoomsNotice.gameObject.SetActive(notice);
            if (notice)
            {
                var label = serverRoomsNotice.GetComponentInChildren<Text>(true);
                if (label != null) label.text = serverRoomsError ?? (serverPolling && nextServerPoll == 0 ? "正在获取房间列表…" : "服务器上暂时没有房间");
                ((RectTransform)serverRoomsNotice.transform).SetAsFirstSibling();
            }
            var grid = serverRooms.GetComponent<GridLayoutGroup>();
            grid.cellSize = notice ? new Vector2(400, 50) : new Vector2(100, 50);
            grid.constraintCount = notice ? 1 : 4;
        }

        private async System.Threading.Tasks.Task PollServerRooms()
        {
            serverPolling = true;
            try
            {
                var (codes, error) = await (ServerRoomSource ?? QueryBroker)();
                if (this == null) return;
                serverRoomsError = error;
                serverCodes = codes ?? System.Array.Empty<int>();
            }
            finally { serverPolling = false; nextServerPoll = Time.unscaledTime + ServerPollSeconds; }
        }

        // Reads the broker endpoint without creating a Session, so merely looking at the list never opens a connection.
        private System.Threading.Tasks.Task<(int[] codes, string error)> QueryBroker()
        {
            var source = Session.Instance != null ? Session.Instance : networkPrefab != null ? networkPrefab.GetComponent<Session>() : null;
            if (source == null) return System.Threading.Tasks.Task.FromResult<(int[], string)>((null, "无法连接课程服务器。"));
            var (host, port) = (source.BrokerHost, source.BrokerPort);
            if (Session.Instance == null) (host, port) = Session.ResolveBroker(host, port, System.Environment.GetCommandLineArgs());
            return Session.ListServerRoomsAsync(host, port);
        }

        /// <summary>Join a room picked from the server list; same path as typing its code.</summary>
        public void JoinListedServerRoom(int code)
        {
            if (InRoom || Busy) return;
            view.CodeInput.text = code.ToString();
            JoinRoom();
        }

        private void RefreshLanRooms()
        {
            if (lanListener == null || view.LanRooms == null || view.LanRoomTemplate == null) return;
            var seen = new HashSet<string>();
            foreach (var entry in lanListener.Snapshot(Time.unscaledTime))
            {
                seen.Add(entry.Address);
                if (!lanButtons.TryGetValue(entry.Address, out var button))
                {
                    button = Instantiate(view.LanRoomTemplate, view.LanRooms); button.gameObject.SetActive(true); lanButtons[entry.Address] = button;
                }
                button.interactable = entry.Beacon.Joinable && !InRoom && !Busy;
                var label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.text = $"{entry.Beacon.HostName}  {entry.Address}:{entry.Beacon.GamePort}  {entry.Beacon.Players}/{entry.Beacon.MaxPlayers}" + (entry.Beacon.Joinable ? "" : "（不可加入）");
                var address = entry.Address + ":" + entry.Beacon.GamePort;
                button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => JoinLan(address));
            }
            foreach (var pair in new Dictionary<string, Button>(lanButtons))
                if (!seen.Contains(pair.Key)) { Destroy(pair.Value.gameObject); lanButtons.Remove(pair.Key); }
        }

        private void JoinLan(string address)
        {
            if (InRoom || Busy) return;
            var session = EnsureSession(); session.LobbyMode = true; awaitingConnection = true; message = "正在加入局域网房间…";
            if (!session.StartDirect(false, address)) message = session.Status;
        }

        private void RefreshRoom(LobbyRoom room, Session session)
        {
            view.RoomCode.text = "房间号：" + (session.ServerRoomCode > 0 ? session.ServerRoomCode.ToString() : session.IsRelay ? session.JoinCode : session.Manager.IsHost ? LanRoomCode() : session.Transport.ConnectionData.Address + ":" + session.Port);
            var catalog = LocalCatalog;
            for (int slot = 0; slot < view.Slots.Length; slot++)
            {
                view.Slots[slot].text = "空位";
                foreach (var member in room.Members)
                {
                    if (member.Slot != slot) continue;
                    var host = member.ClientId == room.LeaderId;
                    var you = member.ClientId == room.LocalClientId ? "（你）" : "";
                    var outfit = catalog != null && catalog.Contains(member.Outfit) ? catalog[member.Outfit].Name : "-";
                    var state = host ? "领队" : member.Ready ? "已准备" : "未准备";
                    view.Slots[slot].text = $"玩家 {slot + 1}{you}\n{state}";
                }
            }
            if (room.IsLeader)
            {
                view.PrimaryLabel.text = "开始游戏";
                view.PrimaryButton.interactable = room.CanStart;
                if (!room.CanStart) message = $"等待玩家：{room.Members.Count}/{LobbyRules.MaxPlayers}，需至少 {LobbyRules.MinPlayers} 人且全员准备。";
                else message = "全员已准备，可以开始游戏。";
            }
            else
            {
                bool ready = LocalMember(room).Ready;
                view.PrimaryLabel.text = ready ? "取消准备" : "准备";
                view.PrimaryButton.interactable = room.Phase.Value == LobbyPhase.Waiting;
                message = ready ? "已准备，等待领队开始。" : "准备好后点击「准备」。";
            }
        }

        // ---- Helpers ----

        // The best guess first; other candidates (second adapter, Tailscale) follow in case it is the wrong one.
        private static string LanRoomCode()
        {
            var addresses = Session.LocalAddresses();
            if (addresses.Length == 0) return "未找到局域网地址（检查网络连接）";
            return addresses[0] + "（局域网）" + (addresses.Length > 1 ? "  其他：" + string.Join("、", addresses.Skip(1)) : "");
        }

        private static LobbyRoom Room => LobbyRoom.Current;
        private static bool InRoom => LobbyRoom.Current != null;
        private static bool Busy => Session.Instance != null && Session.Instance.Busy;
        private bool AnyPanelOpen => view.OutfitPanel.activeSelf || view.LobbyPanel.activeSelf;

        private static LobbyMember LocalMember(LobbyRoom room) =>
            room.TryGetMember(room.LocalClientId, out var member) ? member : default;

        private static Movement LocalPlayer
        {
            get
            {
                var world = FindFirstObjectByType<Playground>();
                return world != null ? world.OfflinePlayer : null;
            }
        }
        private static PlayerOutfitController LocalOutfits => LocalPlayer != null ? LocalPlayer.GetComponent<PlayerOutfitController>() : null;
        private static OutfitCatalog LocalCatalog => LocalPlayer != null ? LocalPlayer.GetComponent<PlayerAppearance>().Catalog : null;

        private Session EnsureSession()
        {
            if (Session.Instance == null) Instantiate(networkPrefab).name = "Network";
            return Session.Instance;
        }

        private static void SetPlayerControl(bool enabled)
        {
            var player = LocalPlayer;
            if (player != null) player.SetControl(enabled);
            if (!enabled) PlayerInput.Unlock();
        }

        private void HidePrompts()
        {
            view.MirrorPrompt.SetActive(false);
            view.DoorPrompt.SetActive(false);
        }

        private void HideAll()
        {
            HidePrompts();
            view.OutfitPanel.SetActive(false);
            view.LobbyPanel.SetActive(false);
            view.MapPanel.SetActive(false);
            view.Blur.Set(false);
        }

        private void BuildOutfitButtons(OutfitCatalog catalog)
        {
            if (outfitButtons.Count == catalog.Count) return;
            foreach (var button in outfitButtons) Destroy(button.gameObject);
            outfitButtons.Clear();
            for (int index = 0; index < catalog.Count; index++)
            {
                var choice = index;
                var button = CloneOption(view.OutfitOptionTemplate, view.OutfitOptions, catalog[index].Name);
                button.GetComponent<OutfitChoice>().SetSwatch(catalog[index].Color);
                button.onClick.AddListener(() => PreviewOutfit(choice));
                outfitButtons.Add(button);
            }
        }

        private void BuildMapButtons()
        {
            for (int index = 0; index < maps.Count; index++)
            {
                var choice = index;
                var button = CloneOption(view.MapOptionTemplate, view.MapOptions, MapLabel(maps[index].DisplayName));
                button.onClick.AddListener(() => ChooseMap(choice));
                mapButtons.Add(button);
            }
            var random = CloneOption(view.MapOptionTemplate, view.MapOptions, MapCatalog.RandomName);
            random.onClick.AddListener(() => ChooseMap(MapSelection.Random));
            mapButtons.Add(random);
        }

        private static string MapLabel(string label)
        {
            int suffix = label.IndexOfAny(new[] { '(', '（' });
            return suffix < 0 ? label : label.Substring(0, suffix).Trim();
        }

        private static Button CloneOption(Button template, RectTransform parent, string label)
        {
            var button = Instantiate(template, parent);
            button.gameObject.SetActive(true);
            button.name = template.name + " " + label;
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
            return button;
        }
    }
}
