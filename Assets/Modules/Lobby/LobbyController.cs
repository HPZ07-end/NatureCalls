using System.Collections.Generic;
using System.Linq;
using System.Net;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.UI
{
    /// <summary>
    /// DressingRoom overlay behaviour: mirror outfit panel, Lobby (offline / create / join / room) and map
    /// selection. Reads room state from <see cref="LobbyRoom"/> and connects through <see cref="Session"/>;
    /// layout lives in <see cref="LobbyView"/>. New lobby widgets (hold bar, phase hints) are created here so
    /// the shared prefab keeps its existing references.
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
            Room != null && Room.Phase.Value == LobbyPhase.MapSelected;
        public bool CanConfirmMap => AwaitingMapConfirmation && (offlineMapSelection || Room != null && Room.OpenDoorRefusal == LobbyRefusal.None);
        private bool awaitingConnection;
        private bool wasInRoom;
        private bool restoreWalker;
        private LobbyPhase lastPhase;
        private LanBeaconListener lanListener;
        private readonly Dictionary<string, Button> lanButtons = new();
        // Course-server rooms listed on the remote stall's water surface while choosing to join.
        private RectTransform serverRooms;
        private readonly Dictionary<int, Button> serverButtons = new();
        private Button serverRoomsNotice;
        private Button mapConfirm;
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
        private float messageUntil;
        private Text toastLabel;
        private string feedback = "";
        // The map door opened the chooser locally; everyone also sees it while the phase allows choosing.
        private bool mapPanelRequested;

        /// <summary>Create LAN rooms even when Unity Cloud is linked (tests, or a network without Relay access).</summary>
        public bool PreferLan;

        /// <summary>Opened by the compartment wall panel; no water-stall camera move.</summary>
        public static event System.Action CompartmentPanelRequested;
        /// <summary>Opened by the compartment wall panel / the old lobby door.</summary>
        public static event System.Action LobbyPanelRequested;
        /// <summary>Opened by the map-door handle.</summary>
        public static event System.Action MapPanelRequested;
        public static void RequestLobbyPanel() => LobbyPanelRequested?.Invoke();
        public static void RequestCompartmentPanel() => CompartmentPanelRequested?.Invoke();
        public static void RequestMapPanel() => MapPanelRequested?.Invoke();
        public static void Say(string text) => LobbyRoom.PublishFeedback(text);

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
            // The compartment UI stays on screen. Mirror and water panels detach into world space.
            view.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var theme = HudTheme.For("DressingRoom");
            foreach (var panel in new[] { view.MapPanel, view.OutfitPanel, view.LobbyPanel })
                if (panel && panel.TryGetComponent<Image>(out var face) && face.color.a > .65f)
                    theme.Frame(face);
            foreach (var label in new[] { view.MapHint, view.RoomCode, view.Status, view.OutfitCurrent })
                if (label) label.color = theme.Paper;
            foreach (var button in new[] { view.OfflineButton, view.CreateButton, view.CreateServerButton,
                view.JoinButton, view.PrimaryButton, view.LeaveButton, view.MapBack, view.CloseButton,
                view.OutfitConfirm, view.OutfitCancel, view.LanRoomTemplate })
                StyleButton(button, theme);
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
            view.CreateButton.onClick.AddListener(() => { if (FocusedWaterLobby) toiletLobby.SelectCreate(); else CreateRoom(); });
            if (view.CreateServerButton != null) view.CreateServerButton.onClick.AddListener(CreateServerRoom);
            view.JoinButton.onClick.AddListener(() => { if (FocusedWaterLobby) toiletLobby.SelectJoin(); else JoinRoom(); });
            view.CloseButton.onClick.AddListener(() => { if (FocusedWaterLobby && toiletLobby.JoinPage) toiletLobby.ShowHome(); else CloseLobby(); });
            view.StartButton = CloneOption(view.PrimaryButton, (RectTransform)view.PrimaryButton.transform.parent, "开始游戏");
            view.StartButton.onClick.AddListener(PressStart);
            view.PrimaryButton.onClick.AddListener(PressPrimary);
            view.LeaveButton.onClick.AddListener(LeaveRoom);
            view.MapBack.onClick.AddListener(BackFromMap);
            if (view.LanRoomTemplate != null) view.LanRoomTemplate.gameObject.SetActive(false);
            BuildServerRoomList();
            try { lanListener = new LanBeaconListener(); } catch (System.Net.Sockets.SocketException) { message = "局域网发现不可用。"; }
            BuildMapButtons();
            BuildHoldBar();
            HideAll();
            LobbyPanelRequested += OpenLobby;
            CompartmentPanelRequested += OpenCompartmentPanel;
            MapPanelRequested += OpenMapPanel;
            LobbyRoom.Feedback += OnFeedback;
        }

        private void Start()
        {
            message = Match.TakeReturnMessage();
            if (!string.IsNullOrEmpty(message)) { roundResult = message; OpenLobby(); }
        }

        private void OnDestroy()
        {
            if (LobbyLocal.OfflineController == this) LobbyLocal.OfflineController = null;
            LobbyPanelRequested -= OpenLobby;
            CompartmentPanelRequested -= OpenCompartmentPanel;
            MapPanelRequested -= OpenMapPanel;
            LobbyRoom.Feedback -= OnFeedback;
            if (outfitText != null && outfitText.transform.parent == null) Destroy(outfitText.gameObject);
            lanListener?.Dispose();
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

        private static string BodyTypeName(PlayerBodyType bodyType) => bodyType switch
        {
            PlayerBodyType.Swift => "矮快型",
            PlayerBodyType.Tall => "高伸型",
            _ => "均衡型"
        };

        // ---- Lobby ----

        /// <summary>The old door/water presentation: park the walker over the bowl and show the panel above it.</summary>
        public void OpenLobby()
        {
            if (InRoom && !FocusedWaterLobby) { OpenCompartmentPanel(); return; }
            if (FocusedWaterLobby) { view.LobbyPanel.SetActive(true); return; }
            if (toiletLobby != null && !toiletLobby.Focused) toiletLobby.OpenDefault();
            OpenOverlay(toiletLobby != null && toiletLobby.Focused);
        }

        public void OpenCompartmentPanel()
        {
            if (toiletLobby != null && Room == null && (OfflineFlow == null || OfflineFlow.Phase == LobbyFlowPhase.Waiting))
            {
                toiletLobby.FocusCompartment();
                return;
            }
            if (toiletLobby != null && view.LobbyPanel.transform.parent == null) toiletLobby.ShowCompartment();
            OpenOverlay(false);
        }

        private void OpenOverlay(bool water)
        {
            HidePrompts();
            if (!water && toiletLobby != null) toiletLobby.StyleScreenPanels();
            view.Blur.Set(!water && toiletLobby == null);
            view.LobbyPanel.SetActive(true);
            SetPlayerControl(false);
        }

        private bool FocusedWaterLobby => toiletLobby != null && toiletLobby.Focused;

        public void CloseLobby()
        {
            if (toiletLobby != null && toiletLobby.Departing) return;
            var input = LocalPlayer != null ? LocalPlayer.GetComponent<PlayerInput>() : null;
            if (input != null && input.MapChooser == this)
            {
                input.MapChooser = null;
                if (Application.isFocused && input.CaptureMouse)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            pendingOfflineMap = -1;
            offlineMapSelection = false;
            mapPanelRequested = false;
            roundResult = "";
            view.LobbyPanel.SetActive(false);
            view.MapPanel.SetActive(false);
            view.Blur.Set(false);
            SetPlayerControl(true);
            if (toiletLobby != null) toiletLobby.CloseView();
        }

        public void OpenMapPanel()
        {
            if (OfflineFlow != null)
            {
                if (OfflineFlow.Phase != LobbyFlowPhase.MapDoorUnlocked) return;
                offlineMapSelection = true;
            }
            if (mapPanelRequested) return;
            var walker = LocalPlayer;
            if (walker != null && !FocusedWaterLobby)
            {
                HidePrompts();
                view.LobbyPanel.SetActive(true);
                view.Blur.Set(false);
                walker.SetControl(true);
                var input = walker.GetComponent<PlayerInput>();
                input.MapChooser = this;
                PlayerInput.Unlock();
            }
            else if (!view.LobbyPanel.activeSelf) OpenOverlay(FocusedWaterLobby);
            mapPanelRequested = true;
            view.MapPanel.SetActive(true);
            RefreshPanels();
            Canvas.ForceUpdateCanvases();
            if (walker != null && doorCanvas != null && doorCanvas.isActiveAndEnabled) StartCoroutine(FaceDoorMaps(walker));
        }

        /// <summary>The handle sits at the door's edge. Bring the player square in front of the three maps, unless they walk off.</summary>
        private System.Collections.IEnumerator FaceDoorMaps(Movement walker)
        {
            var input = walker.GetComponent<PlayerInput>();
            var body = walker.GetComponent<CharacterController>();
            var middle = doorCanvas.transform.position;
            var normal = Vector3.ProjectOnPlane(doorCanvas.transform.forward, Vector3.up).normalized;
            float away = Vector3.Dot(walker.transform.position - middle, normal);
            if (away < 0) { normal = -normal; away = -away; }
            var from = walker.transform.position;
            var to = middle + normal * Mathf.Clamp(away, 1.1f, 1.4f);
            to.y = from.y;
            var turnedFrom = walker.transform.rotation;
            float pitchFrom = walker.Pitch;
            const float seconds = .35f;
            for (float t = 0; t < seconds;)
            {
                yield return null;
                if (walker == null || input.MapChooser != this) yield break;
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                var step = Vector3.Lerp(from, to, k) - walker.transform.position;
                step.y = 0;
                if (body.enabled) body.Move(step);
                walker.LookAt(middle);
                float pitch = walker.Pitch;
                walker.transform.rotation = Quaternion.Slerp(turnedFrom, walker.transform.rotation, k);
                walker.SetPitch(Mathf.Lerp(pitchFrom, pitch, k));
            }
        }

        internal LobbyFlow OfflineFlow { get; private set; }

        public void StartOffline()
        {
            if (InRoom || Busy) return;
            // Legacy water-map regression fixtures exercise old catalog scenes directly.
            if (LobbyRoom.AllowAllMapsForTests && toiletLobby != null && toiletLobby.Inside)
            {
                pendingOfflineMap = -1;
                offlineMapSelection = true;
                return;
            }
            OfflineFlow = new LobbyFlow(offline: true);
            OfflineFlow.Join(0, out _);
            LocalPlayer.GetComponent<PlayerAppearance>().ApplyIdentityColor(LobbyPalette.ColorOf(0));
            LobbyLocal.OfflineController = this;
        }

        private void RefreshOfflineRoom()
        {
            var player = OfflineFlow.Find(0);
            view.LobbyPanel.transform.Find("Title").gameObject.SetActive(true);
            view.EntryGroup.SetActive(false);
            view.RoomGroup.SetActive(true);
            view.MapPanel.SetActive(false);
            view.RoomCode.text = "单人离线测试";
            for (int i = 0; i < view.Slots.Length; i++)
                view.Slots[i].text = i == 0 ? $"玩家 1 · 房主\n{LobbyText.ReadyState(player.Ready)}" : "";
            view.PrimaryButton.interactable = true;
            view.PrimaryLabel.text = player.Ready ? "取消准备" : "准备";
            view.StartButton.gameObject.SetActive(true);
            view.StartButton.interactable = player.Ready;
            view.StartButton.GetComponentInChildren<Text>().text = "开始游戏";
            view.Status.text = player.Ready ? "点击开始游戏" : "请先准备";
        }

        internal void DepartOffline()
        {
            if (OfflineFlow.OpenMapDoor(0) != LobbyRefusal.None) return;
            SetPlayerControl(false);
            var index = OfflineFlow.SelectedMap;
            void Begin() => Match.Begin(MatchMode.Offline, maps, index);
            var departure = FindFirstObjectByType<LobbyDeparture>();
            if (departure != null) departure.PlayDeparture(Begin);
            else Begin();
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
            if (OfflineFlow != null)
            {
                OfflineFlow.SetRoomReady(0, !OfflineFlow.Find(0).Ready);
                return;
            }
            var room = Room;
            if (room != null && room.Phase.Value == LobbyPhase.Waiting)
                room.SetReady(!LocalMember(room).Ready);
        }

        private void PressStart()
        {
            if (OfflineFlow != null)
            {
                if (OfflineFlow.Start(0) != LobbyRefusal.None) return;
                CloseLobby();
                LobbyRoom.PublishFeedback("转身按 E 开门 · 到对面镜子前选色");
                return;
            }
            var room = Room;
            if (room == null) return;
            var refusal = room.StartRefusal;
            if (refusal == LobbyRefusal.None) room.RequestStart();
            else LobbyRoom.PublishFeedback(RefusalText(room, refusal));
        }

        public void LeaveRoom()
        {
            OfflineFlow = null;
            LobbyLocal.OfflineController = null;
            if (Session.Instance != null && Session.Instance.Active) _ = Session.Instance.LeaveAsync();
            message = "已离开房间。";
            wasInRoom = false;
            mapPanelRequested = false;
        }

        // ---- Map selection ----

        /// <param name="choice">Catalog index or <see cref="MapSelection.Random"/>; the room accepts only its three offered maps.</param>
        public void ChooseMap(int choice)
        {
            if (maps == null) return;
            if (offlineMapSelection)
            {
                if (OfflineFlow != null)
                {
                    if (!Offered(choice) || OfflineFlow.SelectMap(0, choice) != LobbyRefusal.None) return;
                    CloseLobby();
                    return;
                }
                var index = choice == MapSelection.Random ? RandomCatalogMap() : choice;
                if (index < 0 || index >= maps.Count) { message = "这张地图当前不可用。"; return; }
                pendingOfflineMap = index;
                return;
            }
            var room = Room;
            if (room == null) return;
            var refusal = room.MapChoiceRefusal(choice);
            if (refusal != LobbyRefusal.None) { message = LobbyText.Describe(refusal, PhaseKey(room.Phase.Value)); return; }
            room.ChooseMap(choice);
            // The door handle is the confirmation: return to the hall so the host can walk to it.
            CloseLobby();
        }

        public void BackFromMap()
        {
            if (OfflineFlow != null) { CloseLobby(); return; }
            if (offlineMapSelection && pendingOfflineMap >= 0) { pendingOfflineMap = -1; return; }
            if (offlineMapSelection) { offlineMapSelection = false; message = ""; return; }
            mapPanelRequested = false;
            CloseLobby();
        }

        public void ConfirmMapSelection()
        {
            if (!CanConfirmMap) { if (Room != null) message = RefusalText(Room, Room.OpenDoorRefusal); return; }
            if (offlineMapSelection)
            {
                int index = pendingOfflineMap; pendingOfflineMap = -1; offlineMapSelection = false;
                var begin = new System.Action(() => Match.Begin(MatchMode.Offline, maps, index));
                if (FocusedWaterLobby) toiletLobby.PlayDeparture(begin);
                else
                {
                    var departure = FindFirstObjectByType<LobbyDeparture>();
                    if (departure != null) departure.PlayDeparture(begin);
                    else begin();
                }
            }
            else { mapPanelRequested = false; Room.ConfirmMap(); }
        }

        // ---- View refresh ----
        private void Update()
        {
            RestoreWalkerAfterDisconnect();
            UpdateHoldBar();
            UpdateToast();
            if (doorCanvas != null && !mapPanelRequested)
            {
                int selected = OfflineFlow?.Phase == LobbyFlowPhase.MapSelected ? OfflineFlow.SelectedMap :
                    Room != null && Room.Phase.Value == LobbyPhase.MapSelected ? Room.SelectedMap.Value : -1;
                doorCanvas.gameObject.SetActive(selected >= 0);
                doorCanvas.GetComponent<GraphicRaycaster>().enabled = false;
                if (selected >= 0) AnimateCovers(selected);
            }
            if (view.LobbyPanel.activeSelf || Room != null || OfflineFlow != null || mapPanelRequested)
                RefreshPanels();
        }

        // Despawning the owner unbinds Cinemachine. Wait until NGO is done with
        // the camera before handing it back, even if the panel has already closed.
        private void RestoreWalkerAfterDisconnect()
        {
            if (Room != null)
            {
                if (Room.IsClient) restoreWalker = true;
                return;
            }
            if (!restoreWalker || Busy || (Session.Instance != null && Session.Instance.Active)) return;
            restoreWalker = false;
            var world = toiletLobby != null ? toiletLobby.World : Hud.World;
            if (!world || world.gameObject.scene.path != Match.DressingRoomScenePath) return;
            // A dressing room reloaded after a match started with network avatars only.
            if (!world.OfflinePlayer) world.Practice();
            var walker = world.OfflinePlayer;
            if (!walker) return;
            if (world.Camera.Target != walker) world.Camera.Bind(walker);
            walker.SetControl(!AnyPanelOpen && !FocusedWaterLobby);
        }

        private void RefreshPanels()
        {
            if (OfflineFlow != null)
            {
                if (OfflineFlow.Phase == LobbyFlowPhase.MapSelected &&
                    UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    OfflineFlow.CancelMap(0);
                if (!view.LobbyPanel.activeSelf) return;
                if (OfflineFlow.Phase == LobbyFlowPhase.Waiting) { RefreshOfflineRoom(); return; }
            }
            var room = Room;
            var phase = room != null ? room.Phase.Value : LobbyPhase.Waiting;
            if (room != null && lastPhase != LobbyPhase.Waiting && phase == LobbyPhase.Waiting)
            {
                // A player left during the meeting. Put the remaining local owner back behind the lock.
                var spawn = LobbySpawnPoint.ForSlot(LocalMember(room).Slot);
                var walker = LocalPlayer;
                if (spawn != null && walker != null)
                {
                    walker.SetControl(false);
                    walker.transform.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
                    walker.SetPitch(0);
                }
                messageUntil = 0;
                if (walker != null) walker.GetComponent<PlayerInput>().MapChooser = null;
                mapPanelRequested = false;
                OpenCompartmentPanel();
            }
            if (room != null && phase == LobbyPhase.MapSelected && room.IsLeader &&
                !view.LobbyPanel.activeSelf && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                room.CancelMapSelection();
            if (OfflineFlow == null && mapPanelRequested && (room == null || !room.IsLeader || phase == LobbyPhase.Meeting))
                CloseLobby();
            if (!view.LobbyPanel.activeSelf)
            {
                if (room != null && lastPhase != phase)
                    LobbyRoom.PublishFeedback(phase == LobbyPhase.Meeting && lastPhase == LobbyPhase.Waiting
                        ? "隔间门已解锁 · 转身按 E 开门，走向对面的镜子" : PhaseMessage(room));
                lastPhase = phase;
                return;
            }
            var session = Session.Instance;
            bool inRoom = room != null;
            if (inRoom && session != null && session.Manager.LocalClient?.PlayerObject != null)
            {
                var walker = LocalPlayer;
                if (!mapPanelRequested && walker != null && walker.Controlled) SetPlayerControl(false);
            }
            if (!FocusedWaterLobby && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (view.MapPanel.activeSelf) BackFromMap();
                else CloseLobby();
                return;
            }
            bool mapPhase = inRoom && (room.Phase.Value == LobbyPhase.MapDoorUnlocked || room.Phase.Value == LobbyPhase.MapSelected);
            bool selectingMap = offlineMapSelection || (inRoom && mapPanelRequested);
            bool canChoose = offlineMapSelection || (inRoom && room.IsLeader && mapPhase && mapPanelRequested);

            // The room just started: leave the panel so everyone can turn around and open the compartment door.
            if (inRoom && lastPhase == LobbyPhase.Waiting && room.Phase.Value != LobbyPhase.Waiting &&
                !offlineMapSelection)
            {
                lastPhase = room.Phase.Value;
                CloseLobby();
                LobbyRoom.PublishFeedback("房间已开始，隔间门解锁：转身按 E 开门，去镜子前准备。");
                return;
            }
            lastPhase = inRoom ? room.Phase.Value : default;

            if (!FocusedWaterLobby && view.LobbyPanel.TryGetComponent<Image>(out var backdrop))
                backdrop.enabled = !selectingMap;
            view.EntryGroup.SetActive(!inRoom && !offlineMapSelection);
            view.RoomGroup.SetActive(inRoom && !selectingMap);
            view.MapPanel.SetActive(selectingMap || (mapPanelRequested && inRoom));
            if (view.LanRooms != null) view.LanRooms.gameObject.SetActive(!inRoom && !offlineMapSelection && (toiletLobby == null || (FocusedWaterLobby && toiletLobby.Mode == 0 && toiletLobby.JoinPage)));
            view.LobbyPanel.transform.Find("Title").gameObject.SetActive(!selectingMap);
            view.Status.gameObject.SetActive(!selectingMap || offlineMapSelection);
            for (int index = 0; index < mapButtons.Count; index++)
            {
                bool offered = Offered(index) || (LobbyRoom.AllowAllMapsForTests && OfflineFlow == null && !inRoom);
                mapButtons[index].gameObject.SetActive(canChoose && offered);
            }
            view.MapOptions.gameObject.SetActive(!AwaitingMapConfirmation);
            view.MapBack.gameObject.SetActive(canChoose);
            if (mapConfirm != null)
            {
                mapConfirm.gameObject.SetActive(offlineMapSelection && AwaitingMapConfirmation);
                mapConfirm.interactable = CanConfirmMap;
            }
            view.MapHint.supportRichText = true;
            view.MapHint.text = MapHintText(room, canChoose);
            view.MapPanel.transform.Find("Title").GetComponent<Text>().text = AwaitingMapConfirmation ? "即将前往" : "选择地图";
            if (toiletLobby == null)
            {
                view.MapHint.fontSize = AwaitingMapConfirmation ? 42 : 30;
                view.MapHint.rectTransform.anchoredPosition = new Vector2(0, AwaitingMapConfirmation ? -220 : -80);
                view.MapHint.rectTransform.sizeDelta = new Vector2(590, AwaitingMapConfirmation ? 180 : 70);
            }
            if (selectingMap && !FocusedWaterLobby && toiletLobby != null)
            {
                if (OfflineFlow != null || inRoom) ShowDoorMaps();
                else toiletLobby.ArrangeScreenMaps(AwaitingMapConfirmation);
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

        private Canvas doorCanvas;
        private readonly Dictionary<Button, RectTransform> covers = new();

        private void ShowDoorMaps()
        {
            if (doorCanvas == null)
            {
                var door = FindFirstObjectByType<LobbyMapDoor>();
                if (door == null || door.Leaf == null) { toiletLobby.ArrangeScreenMaps(false); return; }
                var board = new GameObject("Door maps", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                doorCanvas = board.GetComponent<Canvas>();
                doorCanvas.renderMode = RenderMode.WorldSpace;
                doorCanvas.worldCamera = Hud.World.Camera.Output;
                var rect = (RectTransform)board.transform;
                rect.SetParent(door.Leaf, false);
                rect.localPosition = new Vector3(-.046f, 1.34f, .39f);
                rect.localRotation = Quaternion.Euler(0, 90, 0);
                rect.localScale = Vector3.one * .00108f;
                rect.sizeDelta = new Vector2(360, 690);
                view.MapOptions.SetParent(rect, false);
                view.MapOptions.anchorMin = view.MapOptions.anchorMax = view.MapOptions.pivot = Vector2.one * .5f;
                view.MapOptions.sizeDelta = rect.sizeDelta;
                view.MapOptions.anchoredPosition3D = Vector3.zero;
                if (view.MapOptions.TryGetComponent<VerticalLayoutGroup>(out var layout)) layout.enabled = false;
            }
            view.MapPanel.GetComponent<Image>().enabled = false;
            view.MapPanel.transform.Find("Title").gameObject.SetActive(false);
            view.MapHint.gameObject.SetActive(false);
            view.MapBack.gameObject.SetActive(false);
            view.Status.gameObject.SetActive(false);
            doorCanvas.gameObject.SetActive(true);
            doorCanvas.GetComponent<GraphicRaycaster>().enabled = true;
            int row = 0;
            foreach (var button in mapButtons)
            {
                if (!button.gameObject.activeSelf) continue;
                var slot = (RectTransform)button.transform;
                slot.anchorMin = slot.anchorMax = slot.pivot = Vector2.one * .5f;
                slot.anchoredPosition3D = Vector3.up * (1 - row++) * 214;
                slot.sizeDelta = new Vector2(224, 184);
                if (covers.ContainsKey(button)) continue;
                var label = button.GetComponentInChildren<Text>(true);
                label.fontSize = 36;
                label.alignment = TextAnchor.MiddleCenter;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                var lid = new GameObject("Cover", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                lid.raycastTarget = false;
                lid.color = row switch { 1 => new Color(.84f,.46f,.22f), 2 => new Color(.27f,.55f,.53f), _ => new Color(.36f,.45f,.72f) };
                var cover = lid.rectTransform;
                cover.SetParent(slot, false);
                cover.anchorMin = Vector2.zero;
                cover.anchorMax = Vector2.one;
                cover.pivot = new Vector2(.5f, 1);
                cover.offsetMin = cover.offsetMax = Vector2.zero;
                var rim = lid.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(.24f,.12f,.08f);
                rim.effectDistance = new Vector2(3,-3);
                void Trim(float x, float y, float width, float height, Color color)
                {
                    var part = new GameObject("Trim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    part.transform.SetParent(cover, false);
                    part.raycastTarget = false;
                    part.color = color;
                    part.rectTransform.anchoredPosition = new Vector2(x,y);
                    part.rectTransform.sizeDelta = new Vector2(width,height);
                }
                var light = Color.Lerp(lid.color, Color.white, .32f);
                var shade = Color.Lerp(lid.color, Color.black, .28f);
                Trim(0, 82, 208, 5, light);
                Trim(-102, 0, 5, 160, light);
                Trim(0, -82, 208, 5, shade);
                Trim(102, 0, 5, 160, shade);
                Trim(0,-60,66,15,shade);
                Trim(0,-55,62,12,new Color(1,.81f,.46f));
                covers.Add(button, cover);
            }
            AnimateCovers(-1);
        }

        private void AnimateCovers(int selected)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            foreach (var pair in covers)
            {
                bool open = selected >= 0 ? selected < mapButtons.Count && mapButtons[selected] == pair.Key :
                    mouse != null && RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)pair.Key.transform, mouse.position.ReadValue(), doorCanvas.worldCamera);
                pair.Value.localRotation = Quaternion.RotateTowards(pair.Value.localRotation,
                    Quaternion.Euler(open ? 88 : 0, 0, 0), 480 * Time.unscaledDeltaTime);
            }
        }

        private static string PhaseKey(LobbyPhase phase) => phase switch
        {
            LobbyPhase.Waiting => "waiting",
            LobbyPhase.Meeting => "meeting",
            LobbyPhase.MapDoorUnlocked => "map_door_unlocked",
            LobbyPhase.MapSelected => "map_selected",
            LobbyPhase.Departing => "departing",
            _ => "in_game"
        };

        private string MapHintText(LobbyRoom room, bool canChoose)
        {
            if (offlineMapSelection)
                return AwaitingMapConfirmation
                    ? $"{MapDisplay(pendingOfflineMap)}\n\n<size=30>确认后开始单人离线测试</size>"
                    : "选择单人离线测试的地图";
            if (room == null) return "";
            if (!canChoose)
                return room.Phase.Value == LobbyPhase.MapSelected
                    ? $"{MapDisplay(room.SelectedMap.Value)}\n\n<size=30>等待房主开门</size>"
                    : "等待房主选择地图…";
            if (AwaitingMapConfirmation)
                return $"{MapDisplay(room.SelectedMap.Value)}\n\n<size=30>用地图门把手开门出发</size>";
            return "请选择地图";
        }

        private string MapDisplay(int catalogIndex)
        {
            if (maps == null || catalogIndex < 0 || catalogIndex >= maps.Count) return "地图已选择";
            var label = MapLabel(maps[catalogIndex].DisplayName);
            return string.IsNullOrEmpty(label) ? "地图已选择" : label;
        }

        private bool Offered(int index) => index >= 0 && index < maps.Count &&
            LobbyMapGate.IsOfferedPath(maps[index].ScenePath);

        private int RandomCatalogMap()
        {
            return maps == null || maps.Count == 0 ? -1 : maps.ResolveChoice(MapSelection.Random, count => Random.Range(0, count));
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
            view.RoomCode.text = session.Busy && session.ServerRoomCode == 0 ? "正在获取房间号…" :
                "房间号：" + (session.ServerRoomCode > 0 ? session.ServerRoomCode.ToString() : session.IsRelay ? session.JoinCode : session.Manager.IsHost ? LanRoomCode() : session.Transport.ConnectionData.Address + ":" + session.Port);
            var catalog = LocalCatalog;
            for (int slot = 0; slot < view.Slots.Length; slot++)
            {
                view.Slots[slot].text = "空位";
                foreach (var member in room.Members)
                {
                    if (member.Slot != slot) continue;
                    var host = member.ClientId == room.LeaderId;
                    var you = member.ClientId == room.LocalClientId ? "（你）" : "";
                    var color = LobbyPalette.NameOf(member.Color);
                    var state = room.Phase.Value == LobbyPhase.Waiting
                        ? LobbyText.ReadyState(member.Ready)
                        : $"{color} · {LobbyText.ReadyState(member.MeetingReady)}";
                    view.Slots[slot].text = $"玩家 {slot + 1}{you}{(host ? " · 房主" : "")}\n{state}";
                }
            }
            bool waiting = room.Phase.Value == LobbyPhase.Waiting;
            bool ready = LocalMember(room).Ready;
            view.PrimaryButton.interactable = waiting;
            view.PrimaryLabel.text = waiting ? ready ? "取消准备" : "准备" : "请在镜子前准备";
            view.StartButton.gameObject.SetActive(waiting);
            view.StartButton.interactable = room.StartRefusal == LobbyRefusal.None;
            view.StartButton.GetComponentInChildren<Text>().text = room.IsLeader ? "开始游戏" : "仅房主可开始";
            message = !waiting ? PhaseMessage(room)
                : room.IsLeader ? view.StartButton.interactable ? "全员已准备，可以开始游戏。" : RefusalText(room, room.StartRefusal)
                : ready ? "已准备，只有房主可以开始游戏。" : "点击准备，全部就绪后由房主开始。";
        }

        private string PhaseMessage(LobbyRoom room) => room.Phase.Value switch
        {
            LobbyPhase.Meeting => $"镜前准备：{room.MeetingReadyMembers()}/{room.Members.Count}。走到自己隔间对面的镜子准备；旁边台面换色。",
            LobbyPhase.MapDoorUnlocked => "全员镜前准备完成，左侧地图门已解锁。",
            LobbyPhase.MapSelected => $"已选择 {MapDisplay(room.SelectedMap.Value)}。房主开门，Esc 重选。",
            LobbyPhase.Departing => "地图门正在打开，准备进入地图。",
            _ => "游戏进行中。"
        };

        private string RefusalText(LobbyRoom room, LobbyRefusal refusal)
        {
            if (refusal == LobbyRefusal.NotEnoughPlayers) return $"至少需要 {LobbyRules.MinPlayers} 名玩家，当前 {room.Members.Count} 人。";
            if (refusal == LobbyRefusal.NotAllReady) return $"还有 {room.Members.Count - room.ReadyMembers()} 名玩家没有准备。";
            if (refusal == LobbyRefusal.NotReady) return $"还有 {room.Members.Count - room.MeetingReadyMembers()} 名玩家没有在镜子前准备。";
            return LobbyText.Describe(refusal, PhaseKey(room.Phase.Value));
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
        private bool InRoom => Room != null || OfflineFlow != null;
        private static bool Busy => Session.Instance != null && Session.Instance.Busy;
        private bool AnyPanelOpen => view.OutfitPanel.activeSelf || view.LobbyPanel.activeSelf;

        private static LobbyMember LocalMember(LobbyRoom room) =>
            room.TryGetMember(room.LocalClientId, out var member) ? member : default;

        /// <summary>The local walker: the networked lobby avatar when inside a room, otherwise the offline player.</summary>
        private static Movement LocalPlayer
        {
            get
            {
                // Ownership can change between opening and closing the same panel.
                var manager = Unity.Netcode.NetworkManager.Singleton;
                var avatar = manager != null ? manager.LocalClient?.PlayerObject : null;
                if (avatar != null && avatar.TryGetComponent<Movement>(out var walker) && walker.isActiveAndEnabled) return walker;
                var world = Hud.World ? Hud.World : FindFirstObjectByType<Playground>();
                return world != null ? world.OfflinePlayer : null;
            }
        }
        private static PlayerOutfitController LocalOutfits => LocalPlayer != null && LocalPlayer.TryGetComponent<PlayerOutfitController>(out var outfits)
            ? outfits : OfflineOutfits;
        private static PlayerOutfitController OfflineOutfits
        {
            get
            {
                var world = FindFirstObjectByType<Playground>();
                return world != null && world.OfflinePlayer != null ? world.OfflinePlayer.GetComponent<PlayerOutfitController>() : null;
            }
        }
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
                StyleButton(button, HudTheme.For(System.IO.Path.GetFileNameWithoutExtension(maps[index].ScenePath)));
                button.onClick.AddListener(() => ChooseMap(choice));
                mapButtons.Add(button);
            }
            var random = CloneOption(view.MapOptionTemplate, view.MapOptions, MapCatalog.RandomName);
            random.onClick.AddListener(() => ChooseMap(MapSelection.Random));
            mapButtons.Add(random);

            // Offline play has no map door, so the confirmation is an ordinary button.
            mapConfirm = CloneOption(view.MapOptionTemplate, (RectTransform)view.MapPanel.transform, "开始离线测试");
            mapConfirm.name = "MapConfirm";
            var rect = (RectTransform)mapConfirm.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 118);
            rect.sizeDelta = new Vector2(320, 64);
            mapConfirm.onClick.AddListener(ConfirmMapSelection);
            mapConfirm.gameObject.SetActive(false);
            mapConfirm.transform.SetAsLastSibling();
        }

        private static string MapLabel(string label)
        {
            int suffix = label.IndexOfAny(new[] { '(', '（' });
            return suffix < 0 ? label : label.Substring(0, suffix).Trim();
        }

        private static void StyleButton(Button button, HudTheme theme)
        {
            if (!button || !button.image) return;
            theme.Frame(button.image);
            var label = button.GetComponentInChildren<Text>(true);
            if (label) label.color = theme.Accent;
        }

        private Button CloneOption(Button template, RectTransform parent, string label)
        {
            var button = Instantiate(template, parent);
            button.gameObject.SetActive(true);
            if (template == view.MapOptionTemplate) StyleButton(button, HudTheme.For("DressingRoom"));
            button.name = template.name + " " + label;
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
            return button;
        }

        // ---- Hold progress ----

        private RectTransform holdBar;
        private Image holdFill;

        private void BuildHoldBar()
        {
            var canvas = view.LobbyPanel.transform.parent;
            var root = new GameObject("Lobby Hold Bar", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(canvas, false);
            root.anchorMin = root.anchorMax = new Vector2(.5f, 0);
            root.pivot = new Vector2(.5f, 0);
            root.anchoredPosition = new Vector2(0, 120);
            root.sizeDelta = new Vector2(360, 34);
            holdBar = root;
            var background = new GameObject("Track", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.transform.SetParent(root, false);
            HudTheme.For("DressingRoom").Frame(background);
            ((RectTransform)background.transform).anchorMin = Vector2.zero;
            ((RectTransform)background.transform).anchorMax = Vector2.one;
            ((RectTransform)background.transform).sizeDelta = Vector2.zero;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(root, false);
            fill.color = HudTheme.For("DressingRoom").Accent;
            // A sprite-less Image ignores fillAmount. Resize the rect inside the track.
            var rect = (RectTransform)fill.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(3, 3); rect.offsetMax = new Vector2(-3, -3);
            holdFill = fill;
            var toast = new GameObject("Lobby Toast", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            toast.transform.SetParent(canvas, false);
            toast.font = HandwritingFont.Shared;
            toast.fontSize = 26;
            toast.alignment = TextAnchor.MiddleCenter;
            toast.color = HudTheme.For("DressingRoom").Paper;
            toast.raycastTarget = false;
            toast.gameObject.AddComponent<Outline>().effectColor = new Color(.06f, .09f, .09f, .9f);
            var toastRect = toast.rectTransform;
            toastRect.anchorMin = toastRect.anchorMax = new Vector2(.5f, 0);
            toastRect.pivot = new Vector2(.5f, 0);
            toastRect.anchoredPosition = new Vector2(0, 172);
            toastRect.sizeDelta = new Vector2(980, 60);
            toast.gameObject.SetActive(false);
            toastLabel = toast;

            root.gameObject.SetActive(false);
        }

        private void UpdateHoldBar()
        {
            if (holdBar == null) return;
            var player = LocalPlayer;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            float progress = input != null ? input.HoldProgress : 0;
            bool show = progress > 0 && !view.LobbyPanel.activeSelf &&
                input.HoldTarget is LobbyMirrorStation or LobbyMapDoor;
            holdBar.gameObject.SetActive(show);
            if (!show) return;
            holdFill.rectTransform.anchorMax = new Vector2(progress, 1);
            holdFill.rectTransform.offsetMax = new Vector2(3 - 6 * progress, -3);
        }

        private void UpdateToast()
        {
            if (toastLabel == null) return;
            bool show = !mapPanelRequested && !AwaitingMapConfirmation && Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(feedback);
            toastLabel.gameObject.SetActive(show);
            if (show) toastLabel.text = feedback;
        }

        private void OnFeedback(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            feedback = text;
            messageUntil = Time.unscaledTime + 4f;
        }
    }
}
