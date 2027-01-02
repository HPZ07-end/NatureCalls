using System.Collections;
using System.IO;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Linq;
using NUnit.Framework;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Avatar = NatureCalls.Network.Avatar;

namespace NatureCalls.Tests
{
    public sealed class DressingRoomTests
    {
        private const string ScenePath = "Assets/Scenes/DressingRoom.unity";
        private Scene scene;
        private Playground world;
        private DressingMirror mirror;
        private LobbyDoor door;
        private LobbyController lobby;
        private LobbyView view;
        private int savedOutfit;
        private PlayerBodyType savedBodyType;
        private MapCatalog timedCatalog;
        private float savedRoundSeconds;
        private int timedMapIndex;

        [UnityTest]
        public IEnumerator CompartmentEntryPointerTargets()
        {
            LobbyController.RequestCompartmentPanel();
            yield return new WaitForSecondsRealtime(1);
            Canvas.ForceUpdateCanvases();
            Assert.That(view.CodeInput.gameObject.activeInHierarchy, Is.False);
            foreach (var button in new[] { view.OfflineButton, view.CreateButton, view.JoinButton })
                Assert.That(FloatingTarget(button, world.Camera.Output).target, Is.SameAs(button));
            Assert.That(view.EntryGroup.GetComponentsInChildren<Button>().Length, Is.EqualTo(3));
            var create = (RectTransform)view.CreateButton.transform;
            var join = (RectTransform)view.JoinButton.transform;
            var offline = (RectTransform)view.OfflineButton.transform;
            Assert.That(create.anchoredPosition.x, Is.EqualTo(join.anchoredPosition.x));
            Assert.That(join.anchoredPosition.x, Is.EqualTo(offline.anchoredPosition.x));
            Assert.That(create.anchoredPosition.y, Is.GreaterThan(join.anchoredPosition.y));
            Assert.That(join.anchoredPosition.y, Is.GreaterThan(offline.anchoredPosition.y));
            CaptureRoom(world.Camera.Output, "compartment-entry.png");
            ClickFloating(view.JoinButton, world.Camera.Output);
            yield return null;
            Assert.That(view.CodeInput.gameObject.activeInHierarchy, Is.True);
            CaptureRoom(world.Camera.Output, "compartment-join.png");
        }

        [UnityTest]
        public IEnumerator LobbyWheelZoom()
        {
            var input = world.OfflinePlayer.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = true;
            input.CaptureMouse = false;
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var prior = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            void Wheel(float y) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                new UnityEngine.InputSystem.LowLevel.MouseState { scroll = Vector2.up * y });
            try
            {
                var hand = input.ActiveHand;
                var from = world.Camera.Eye.position;
                Wheel(-120f);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(input.CameraZoom, Is.GreaterThan(0));
                Assert.That(input.ActiveHand, Is.EqualTo(hand));
                Assert.That(Vector3.Distance(from, world.Camera.Eye.position), Is.GreaterThan(.02f));
                Wheel(120f);
                yield return null;
                yield return null;
                Assert.That(input.CameraZoom, Is.Zero);
                lobby.OpenCompartmentPanel();
                yield return new WaitForSecondsRealtime(1f);
                var fov = world.Camera.Output.fieldOfView;
                Wheel(-120f);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(world.Camera.Output.fieldOfView, Is.GreaterThan(fov));
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                settings.editorInputBehaviorInPlayMode = prior;
                settings.backgroundBehavior = background;
            }
        }

        [UnityTest]
        public IEnumerator OfflineCompartmentToPalace()
        {
            LobbyRoom.AllowAllMapsForTests = false;
            var player = world.OfflinePlayer;
            var water = Object.FindFirstObjectByType<ToiletLobby>();
            yield return Teleport(player, LobbySpawnPoint.ForSlot(0).transform.position + Vector3.forward * .45f);
            player.SetPitch(48);
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.That(water.Focused, Is.True);
            Assert.That(LobbyRoom.Current, Is.Null);
            ClickFloating(view.OfflineButton, world.Camera.Output);
            yield return null;
            yield return null;
            Assert.That(view.StartButton.interactable, Is.False);
            ClickFloating(view.PrimaryButton, world.Camera.Output);
            yield return null;
            yield return null;
            Assert.That(view.StartButton.interactable, Is.True);
            CaptureRoom(world.Camera.Output, "offline-ready.png");
            ClickFloating(view.StartButton, world.Camera.Output);
            yield return null;
            Assert.That(player.Controlled, Is.True);
            var stall = Object.FindObjectsByType<LobbyCompartmentDoor>(FindObjectsSortMode.None).Single(d => d.Slot == 0);
            stall.Perform(default);
            yield return new WaitForSeconds(.7f);
            Assert.That(stall.IsOpen, Is.True);
            var station = Object.FindObjectsByType<LobbyMirrorStation>(FindObjectsSortMode.None).Single(s => s.Slot == 0);
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = true;
            input.CaptureMouse = false;
            yield return Teleport(player, station.StandingPoint.position);
            player.transform.rotation = station.StandingPoint.rotation;
            player.SetPitch(0);
            var swatch = Object.FindObjectsByType<LobbyMirrorSwatch>(FindObjectsSortMode.None).First(s => s.Station == station);
            var buttons = station.GetComponentsInChildren<LobbyBodyButton>();
            Assert.That(buttons.Length, Is.EqualTo(3));
            var context = new InteractionContext(player, 0, false, null);
            foreach (var button in buttons)
            {
                LookAt(player, button.transform.position);
                input.RefreshFocus();
                Assert.That(input.Focus, Is.SameAs(button));
                Assert.That(input.TryInteract(), Is.True);
                Assert.That(player.GetComponent<PlayerAppearance>().BodyType, Is.EqualTo(LocalProfile.BodyType));
            }
            player.transform.rotation = station.StandingPoint.rotation;
            player.SetPitch(0);
            var lamp = station.ReadyMark.GetComponent<Light>();
            Assert.That(lamp.isActiveAndEnabled, Is.False);
            swatch.Perform(context);
            var selected = LobbyPalette.ColorOf(1);
            Assert.That(player.GetComponent<PlayerAppearance>().OutfitColor, Is.EqualTo(selected));
            yield return HoldAndRelease(input, 1.2f);
            Assert.That(lamp.isActiveAndEnabled, Is.True);
            Assert.That(buttons[0].Perform(context), Is.False);
            var mapDoor = Object.FindFirstObjectByType<LobbyMapDoor>();
            yield return Teleport(player, mapDoor.transform.position + new Vector3(-1.5f, .05f, .9f));
            player.transform.rotation = Quaternion.Euler(0, 90, 0);
            player.SetPitch(14);
            yield return HoldAndRelease(input, .2f);
            Assert.That(lobby.IsMapPanelOpen, Is.True);
            Assert.That(lobby.MapButtons.Count(b => b.gameObject.activeInHierarchy), Is.EqualTo(3));
            Assert.That(player.Controlled, Is.True);
            Assert.That(player.GetComponent<CharacterController>().enabled, Is.True);
            Assert.That(view.LobbyPanel.GetComponent<Image>().enabled, Is.False);
            var choices = lobby.MapButtons.Where(b => b.gameObject.activeInHierarchy).ToArray();
            Assert.That(view.MapHint.gameObject.activeInHierarchy, Is.False);
            Assert.That(choices.All(b => b.transform.IsChildOf(mapDoor.Leaf)), Is.True);
            Assert.That(choices.Select(b => b.transform.localPosition.y).Distinct().Count(), Is.EqualTo(3));
            Assert.That(choices.All(b => b.GetComponent<RectTransform>().rect.width * b.transform.lossyScale.x < .30f));
            yield return new WaitForSecondsRealtime(.6f);
            var board = choices[1].transform.position;
            var off = Vector3.ProjectOnPlane(player.transform.position - board, Vector3.up);
            Assert.That(Vector3.Angle(off, Vector3.left), Is.LessThan(6f), "The player ends square in front of the maps.");
            Assert.That(Vector3.Angle(player.ViewRay.direction, board - player.ViewOrigin), Is.LessThan(6f), "Looking at their middle.");
            CaptureRoom(world.Camera.Output, "door-maps.png");
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var prior = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try
            {
                var beforeWalk = player.transform.position;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new WaitForSeconds(.12f);
                Assert.That(Vector3.Dot(player.transform.position - beforeWalk, player.transform.forward),
                    Is.GreaterThan(.02f), "Walking must move the capsule, not only dismiss the map.");
                Assert.That(lobby.IsMapPanelOpen, Is.False);
                Assert.That(input.MapChooser, Is.Null);
                Assert.That(player.Controlled, Is.True);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = prior;
                settings.backgroundBehavior = background;
            }
            lobby.OpenMapPanel();
            yield return null;
            lobby.MapButtons[6].onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            var lid = lobby.MapButtons[6].transform.Find("Cover");
            Assert.That(lid.gameObject.activeInHierarchy, Is.True);
            Assert.That(Quaternion.Angle(lid.localRotation, Quaternion.identity), Is.GreaterThan(80));
            CaptureRoom(world.Camera.Output, "door-selected.png");
            Assert.That(player.Controlled, Is.True);
            yield return HoldAndRelease(input, .2f);
            Assert.That(lobby.OfflineFlow.Phase, Is.EqualTo(LobbyFlowPhase.MapSelected));
            yield return HoldAndRelease(input, 1.15f);
            yield return AwaitPlayableMap("Assets/Scenes/Palace.unity");
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.Offline));
            var map = Object.FindFirstObjectByType<Playground>();
            var actor = map.OfflinePlayer;
            Assert.That(RendererColor(actor.GetComponent<PlayerAppearance>()), Is.EqualTo(selected));
            var author = StoolOutput.AuthorOf(actor);
            Assert.That(LobbyPalette.IndexFor(author), Is.EqualTo(1));
            Assert.That(LobbyPalette.ForAuthor(author), Is.EqualTo(selected));
            foreach (var kind in new[] { MessKind.Dropping, MessKind.Backflow })
            {
                int index = map.AddPortion(kind, actor.transform.position, -1, null,
                    new Portion(author, StoolKind.Soft, 40));
                var renderer = map.Messes[index].GetComponent<MessLook>().Look.GetComponent<MeshRenderer>();
                Assert.That(renderer.sharedMaterial.GetColor("_BaseColor"),
                    Is.EqualTo(Color.Lerp(new Color(.42f,.20f,.08f), selected, .83f)));
            }
        }

        private sealed class LobbyMouse : BaseInput
        {
            public Vector2 Position;
            public int PressFrame;
            public override bool mousePresent => true;
            public override Vector2 mousePosition => Position;
            public override bool GetMouseButtonDown(int button) => button == 0 && Time.frameCount == PressFrame;
            public override bool GetMouseButtonUp(int button) => button == 0 && Time.frameCount == PressFrame + 1;
            public override bool GetMouseButton(int button) => GetMouseButtonDown(button);
        }

        [UnityTest]
        public IEnumerator CompartmentLeaveRestoresOfflineCamera([Values(false, true)] bool closeImmediately)
        {
            // Exercise local teardown without a broker request outliving the test scene.
            lobby.PreferLan = true;
            var player = world.OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = true;
            input.CaptureMouse = false;
            var origin = player.transform.position;
            LobbyController.RequestCompartmentPanel();
            yield return new WaitForSecondsRealtime(.9f);
            ClickFloating(view.CreateButton, world.Camera.Output);
            float joinedBy = Time.unscaledTime + 5;
            var voice = Audio.GameAudio.Current.voice;
            while ((!LobbyRoom.Current || !voice.Actor(LobbyRoom.Current.LocalClientId) ||
                FloatingTarget(view.LeaveButton, world.Camera.Output).target != view.LeaveButton) &&
                Time.unscaledTime < joinedBy) yield return null;
            Assert.That(LobbyRoom.Current, Is.Not.Null, view.Status.text);
            ulong clientId = LobbyRoom.Current.LocalClientId;
            Assert.IsTrue(voice.Actor(clientId));
            Assert.That(world.Camera.Target, Is.Not.SameAs(player));
            ClickFloating(view.LeaveButton, world.Camera.Output);
            if (closeImmediately) lobby.CloseLobby();
            float deadline = Time.unscaledTime + 5;
            while (Session.Instance.Active && Time.unscaledTime < deadline) yield return null;
            yield return null;
            Assert.That(LobbyRoom.Current, Is.Null);
            Assert.IsFalse(voice.Actor(clientId));
            if (!closeImmediately)
            {
                Assert.That(view.EntryGroup.activeInHierarchy, Is.True);
                lobby.CloseLobby();
            }
            yield return new WaitForSecondsRealtime(1);
            Assert.That(world.Camera.Target, Is.SameAs(player));
            Assert.That(world.Camera.Brain.enabled && world.Camera.FirstPerson.gameObject.activeInHierarchy, Is.True);
            Assert.That(player.isActiveAndEnabled && player.Controlled && player.GetComponent<CharacterController>().enabled, Is.True);
            Assert.That(Vector3.Distance(origin,player.transform.position), Is.LessThan(.35f));
            Assert.That(Vector3.Distance(world.Camera.Output.transform.position,player.ViewOrigin), Is.LessThan(3f));
        }

        [UnityTest]
        public IEnumerator CompartmentCreateOpensRoom()
        {
            var input = world.OfflinePlayer.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = true;
            input.CaptureMouse = false;
            var panel = Object.FindObjectsByType<LobbyCompartmentPanel>(FindObjectsSortMode.None).Single(p => p.Slot == 0);
            var player = world.OfflinePlayer;
            var spawn = LobbySpawnPoint.ForSlot(0);
            Assert.That(Vector3.Distance(player.transform.position, spawn.transform.position), Is.LessThan(.25f));
            Physics.SyncTransforms();
            yield return null;
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(panel), input.FocusPrompt);
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var prior = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.E));
                yield return null;
                yield return null;
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = prior;
                settings.backgroundBehavior = background;
            }
            yield return new WaitForSecondsRealtime(1);
            Assert.That(lobby.IsLobbyOpen, Is.True, $"Focus={input.FocusPrompt} controlled={player.Controlled} rules={MapRules.Current.Round}");
            var module = EventSystem.current.GetComponent<StandaloneInputModule>();
            var mouse = module.gameObject.AddComponent<LobbyMouse>();
            module.inputOverride = mouse;
            lobby.PreferLan = true;
            var rect = (RectTransform)view.CreateButton.transform;
            mouse.Position = RectTransformUtility.WorldToScreenPoint(world.Camera.Output, rect.TransformPoint(rect.rect.center));
            mouse.PressFrame = Time.frameCount + 2;
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(LobbyRoom.Current, Is.Not.Null, view.Status.text);
            Assert.That(view.RoomGroup.activeInHierarchy, Is.True);
            Assert.That(view.RoomCode.text, Does.Contain("房间号："));
            Assert.That(view.Slots.Any(s => s.text.Contains("你")), Is.True);
            lobby.CloseLobby();
            yield return null;
            Assert.That(world.Camera.Target, Is.Not.SameAs(player));
            Assert.That(world.Camera.Target.Controlled && world.Camera.Brain.enabled, Is.True);
            Assert.That(player.Controlled && player.isActiveAndEnabled, Is.False);
        }

        [UnityTest]
        public IEnumerator FourMemberCompartmentAndMirrorFlow()
        {
            lobby.OpenCompartmentPanel();
            yield return new WaitForSecondsRealtime(1);
            lobby.PreferLan = true;
            lobby.CreateRoom();
            yield return null;
            yield return null;
            var room = LobbyRoom.Current;
            Assert.That(room, Is.Not.Null);
            for (int i = 1; i < 4; ++i)
                Assert.That(room.ServerAddMemberForTests((ulong)i + 100, i, ready: true), Is.True);
            room.SetCompartmentRpc(0, true);
            Assert.That(room.OpenCompartments.Value, Is.Zero);
            view.PrimaryButton.onClick.Invoke();
            yield return null;
            Assert.That(view.StartButton.interactable, Is.True);
            view.StartButton.onClick.Invoke();
            yield return null;
            Assert.That(lobby.IsLobbyOpen, Is.False);
            var stall = Object.FindObjectsByType<LobbyCompartmentDoor>(FindObjectsSortMode.None).Single(d => d.Slot == 0);
            stall.Perform(default);
            yield return new WaitForSeconds(.65f);
            Assert.That(stall.IsOpen, Is.True);
            Assert.That(room.OpenCompartments.Value, Is.EqualTo(1));
            room.SetColor(1);
            Assert.That(new[] { room.Members[0].Color, room.Members[1].Color, room.Members[2].Color, room.Members[3].Color }.Distinct().Count(), Is.EqualTo(4));
            var player = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<Movement>();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var localMirror = Object.FindObjectsByType<LobbyMirrorStation>(FindObjectsSortMode.None).Single(s => s.Slot == 0);
            yield return Teleport(player, localMirror.StandingPoint.position);
            player.transform.rotation = localMirror.StandingPoint.rotation;
            player.SetPitch(0);
            input.CaptureMouse = false;
            room.SetAppearance(PlayerBodyType.Tall, LocalProfile.OutfitIndex);
            yield return null;
            Assert.That(player.GetComponent<PlayerAppearance>().BodyType, Is.EqualTo(PlayerBodyType.Tall));
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(localMirror), input.FocusPrompt);
            yield return HoldAndRelease(input, .3f);
            Assert.That(room.MeetingReadyMembers(), Is.Zero);
            yield return HoldAndRelease(input, 1.2f);
            Assert.That(room.MeetingReadyMembers(), Is.EqualTo(1));
            room.SetAppearance(PlayerBodyType.Swift, LocalProfile.OutfitIndex);
            Assert.That(room.Members[0].BodyType, Is.EqualTo(PlayerBodyType.Tall));
            for (ulong id = 101; id <= 103; ++id) room.ServerSetMeetingReady(id, true);
            yield return null;
            foreach (var station in Object.FindObjectsByType<LobbyMirrorStation>(FindObjectsSortMode.None))
                Assert.That(station.ReadyMark.gameObject.activeSelf, Is.True);
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapDoorUnlocked));
            var mapDoor = Object.FindFirstObjectByType<LobbyMapDoor>();
            yield return Teleport(player, mapDoor.transform.position + new Vector3(-1.5f, .05f, .9f));
            player.transform.rotation = Quaternion.Euler(0, 90, 0);
            player.SetPitch(14);
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(mapDoor), input.FocusPrompt);
            yield return HoldAndRelease(input, 1.2f);
            Assert.That(lobby.IsLobbyOpen, Is.False);
            yield return HoldAndRelease(input, .2f);
            Assert.That(view.MapPanel.activeInHierarchy, Is.True);
            var palace = lobby.MapButtons[6];
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)palace.transform;
            var pointer = new PointerEventData(EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(world.Camera.Output, rect.TransformPoint(rect.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(palace), string.Join(", ", hits.Select(h => h.gameObject.name)));
            palace.onClick.Invoke();
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapSelected));
            room.ServerRemoveMemberForTests(101);
            Assert.That(room.SelectedMap.Value, Is.EqualTo(LobbyFlow.NoMap));
            room.ServerRemoveMemberForTests(102);
            room.ServerRemoveMemberForTests(103);
            yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Waiting));
            Assert.That(room.OpenCompartments.Value, Is.Zero);
            Assert.That(lobby.IsLobbyOpen, Is.True);
        }

        private static IEnumerator HoldAndRelease(NatureCalls.Input.PlayerInput input, float seconds)
        {
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var prior = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.E));
                yield return new WaitForSeconds(seconds);
                if (seconds < 1f && input.Focus is not LobbyMapDoor) Assert.That(input.HoldProgress, Is.GreaterThan(0f), input.FocusPrompt);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                yield return null;
                Assert.That(input.HoldProgress, Is.Zero);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = prior;
                settings.backgroundBehavior = background;
            }
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            savedOutfit = LocalProfile.OutfitIndex;
            savedBodyType = LocalProfile.BodyType;
            LocalProfile.SetAppearance(PlayerBodyType.Balanced, savedOutfit);
            Match.End();
            // The shipped lobby offers three maps; keep the older catalog regressions reachable.
            LobbyRoom.AllowAllMapsForTests = true;
            world = null; mirror = null; door = null; lobby = null;
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath(ScenePath);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out Playground foundWorld)) world = foundWorld;
                mirror ??= root.GetComponentInChildren<DressingMirror>(true);
                door ??= root.GetComponentInChildren<LobbyDoor>(true);
                lobby ??= root.GetComponentInChildren<LobbyController>(true);
            }
            yield return null;
            Assert.That(world, Is.Not.Null);
            Assert.That(world.OfflinePlayer, Is.Not.Null);
            Assert.That(mirror, Is.Not.Null);
            Assert.That(door, Is.Not.Null);
            Assert.That(lobby, Is.Not.Null);
            view = lobby.GetComponent<LobbyView>();
            // Keep the remote stall's room list off the course server; tests that need rooms supply their own.
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((new int[0], null));
            world.OfflinePlayer.GetComponent<NatureCalls.Input.PlayerInput>().enabled = false;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            LocalProfile.SetAppearance(savedBodyType, savedOutfit);
            LobbyRoom.AllowAllMapsForTests = false;
            if (timedCatalog != null) { timedCatalog[timedMapIndex].RoundSeconds = savedRoundSeconds; timedCatalog = null; }
            Match.End();
            var session = Session.Instance;
            if (session != null)
            {
                if (session.Active)
                {
                    var leaving = session.LeaveAsync();
                    yield return new WaitUntil(() => leaving.IsCompleted);
                }
                Object.Destroy(session.gameObject);
            }
            if (world != null) world.StopPractice();
            LobbyRoom.RevealDurationSeconds = MatchRules.RevealSeconds;
            // Match flows load scenes in Single mode; leave only an empty scene behind for the next test.
            var empty = SceneManager.CreateScene("DressingRoomTestsEmpty" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int index = SceneManager.sceneCount - 1; index >= 0; index--)
            {
                var loaded = SceneManager.GetSceneAt(index);
                if (loaded != empty && loaded.isLoaded && (loaded.path == ScenePath || loaded.path == "Assets/Scenes/Playground.unity" ||
                    loaded.path == "Assets/Scenes/MapLayoutPrototype.unity" || loaded.path == "Assets/Scenes/Map1.unity" || loaded.path == "Assets/Scenes/Map2.unity" || loaded.path == "Assets/Scenes/Gallery.unity" || loaded.path == "Assets/Scenes/Palace.unity"))
                    yield return SceneManager.UnloadSceneAsync(loaded);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RebuiltRoomHasCeilingTwoWorkingMirrorsAndLocalCamera()
        {
            Assert.That(scene.GetRootGameObjects().Any(root => root.name == "DressingRoomBlockout"), Is.False);
            var roomRoot = scene.GetRootGameObjects().Single(root => root.name == "DressingRoom");
            var ceiling = roomRoot.transform.Find("Ceiling").GetComponent<Collider>();
            Assert.That(ceiling.bounds.min.y, Is.EqualTo(2.8f).Within(.01f));
            Assert.That(Physics.Raycast(world.Spawns[0].position + Vector3.up * 1.8f, Vector3.up, out var overhead, 2), Is.True);
            Assert.That(overhead.collider, Is.SameAs(ceiling));
            AssertLocalCamera(world, world.OfflinePlayer);
            var mirrors = roomRoot.GetComponentsInChildren<DressingMirror>();
            Assert.That(mirrors, Has.Length.EqualTo(2));
            var reflections = roomRoot.GetComponentsInChildren<PlanarMirror>();
            Assert.That(reflections, Has.Length.EqualTo(2));
            Assert.That(reflections[0].ReflectionCamera.targetTexture, Is.Not.SameAs(reflections[1].ReflectionCamera.targetTexture));
            var player = world.OfflinePlayer;
            foreach (var target in mirrors)
            {
                yield return Teleport(player, target.StandingPoint.position);
                AimAt(player, target);
                Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.True);
                Assert.That(lobby.IsOutfitPanelOpen, Is.True);
                lobby.CancelOutfit();
            }
            yield return Teleport(player, world.Spawns[0].position);
            LookAt(player, new Vector3(2.2f, 1.5f, -.1f));
            yield return null;
            yield return null;
            CaptureRoom(world.Camera.Output, "dressing-room.png");
        }

        [UnityTest]
        public IEnumerator StoolCanBeCarriedPlacedAndJumpedOnToUseMirror()
        {
            var stool = Object.FindFirstObjectByType<DressingRoomStool>();
            Assert.That(stool, Is.Not.Null);
            var player = world.OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            yield return Teleport(player, stool.transform.position + Vector3.back * .75f + Vector3.up * .02f);
            AimAt(player, stool);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(stool.Carrier, Is.SameAs(player));
            Assert.That(stool.GetComponent<Collider>().enabled, Is.False);
            yield return Teleport(player, new Vector3(2.1f, .02f, -1.7f));
            LookAt(player, new Vector3(4, 1.65f, -1.7f));
            Assert.That(input.TryAction(), Is.False, "A stool cannot be placed outside the room.");
            Assert.That(stool.IsCarried, Is.True);
            var target = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DressingMirror>()).OrderBy(value => value.transform.position.z).First();
            yield return Teleport(player, target.StandingPoint.position + Vector3.left * .95f);
            LookAt(player, target.StandingPoint.position + Vector3.up * 1.65f);
            Assert.That(input.TryAction(), Is.True);
            Assert.That(stool.IsCarried, Is.False);
            Assert.That(stool.transform.position.x, Is.EqualTo(target.StandingPoint.position.x).Within(.05f));
            Assert.That(stool.GetComponent<Collider>().enabled, Is.True);
            for (int index = 0; index < 12; index++) { player.Move(Vector2.zero, 1f / 60); yield return null; }
            Assert.That(player.Jump(), Is.True);
            for (int index = 0; index < 80; index++)
            {
                player.Move(player.transform.position.x < stool.transform.position.x ? Vector2.up : Vector2.zero, 1f / 60);
                yield return null;
            }
            Assert.That(stool.Supports(player), Is.True, "Production movement lands on the stool top.");
            Assert.That(stool.CanInteract(player), Is.False, "The player cannot pick up the stool beneath their feet.");
            AimAt(player, target);
            Assert.That(input.TryInteract(), Is.True);
            view.OutfitSwift.onClick.Invoke();
            yield return null;
            yield return null;
            CaptureRoom(world.Camera.Output, "dressing-room-stool-mirror.png");
            lobby.CancelOutfit();
        }

        private static void CaptureRoom(UnityEngine.Camera camera, string name)
        {
            var directory = System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if (string.IsNullOrEmpty(directory)) return;
            var texture = new RenderTexture(1100, 760, 24);
            texture.Create();
            var previous = RenderTexture.active;
            var image = new Texture2D(1100, 760, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1100, 760), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(directory, name), image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; texture.Release(); Object.Destroy(texture); Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator MirrorsRenderEveryModelAtBothHeightsAndRespondToLateralMovement()
        {
            var player = world.OfflinePlayer;
            var appearance = player.GetComponent<PlayerAppearance>();
            var mirrors = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DressingMirror>()).ToArray();
            foreach (var station in mirrors)
            foreach (var bodyType in new[] { PlayerBodyType.Swift, PlayerBodyType.Balanced, PlayerBodyType.Tall })
            foreach (float elevation in new[] { 0f, .36f })
            {
                appearance.SetBodyType(bodyType);
                yield return Teleport(player, station.StandingPoint.position + Vector3.up * elevation);
                AimAt(player, station);
                yield return null;
                yield return null;
                var reflection = station.GetComponent<PlanarMirror>();
                Assert.That(reflection.RenderReflection(), Is.True);
                var normal = -reflection.Surface.transform.forward;
                var offset = world.Camera.Output.transform.position - reflection.Surface.transform.position;
                var expected = world.Camera.Output.transform.position - 2 * Vector3.Dot(offset, normal) * normal;
                Assert.That(Vector3.Distance(reflection.ReflectionCamera.transform.position, expected), Is.LessThan(.001f));
                var visible = ReadMirror(reflection.ReflectionCamera);
                var mask = reflection.ReflectionCamera.cullingMask;
                reflection.ReflectionCamera.cullingMask &= ~(1 << NatureCalls.Camera.CameraController.LocalBodyLayer);
                Color32[] empty;
                try { empty = ReadMirror(reflection.ReflectionCamera); }
                finally { reflection.ReflectionCamera.cullingMask = mask; }
                int bodyPixels = visible.Zip(empty, (a, b) => Mathf.Abs(a.r-b.r) + Mathf.Abs(a.g-b.g) + Mathf.Abs(a.b-b.b)).Count(delta => delta > 35);
                Assert.That(bodyPixels, Is.GreaterThan(20), $"{station.name}/{bodyType}/{elevation}: the rendered image must contain the local body.");
                CaptureRoom(world.Camera.Output, $"mirror-{station.name}-{bodyType}-{(elevation == 0 ? "ground" : "stool")}.png");
            }
            var target = mirrors[0].GetComponent<PlanarMirror>();
            var prior = target.ReflectionCamera.transform.position;
            yield return Teleport(player, mirrors[0].StandingPoint.position + Vector3.forward * .2f);
            AimAt(player, mirrors[0]);
            yield return null;
            Assert.That(target.UpdateView(), Is.True);
            Assert.That(Vector3.Distance(prior, target.ReflectionCamera.transform.position), Is.GreaterThan(.15f));
        }

        private static Color32[] ReadMirror(UnityEngine.Camera camera)
        {
            var texture = new RenderTexture(224, 256, 24); texture.Create();
            var previous = RenderTexture.active;
            var image = new Texture2D(224, 256, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 224, 256), 0, 0); image.Apply();
                return image.GetPixels32();
            }
            finally { RenderTexture.active = previous; texture.Release(); Object.Destroy(texture); Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator MirrorSurfaceDisplaysAllFourTextureCornersWithoutCroppingOrFlippingVertically()
        {
            var stations = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DressingMirror>()).ToArray();
            foreach (var station in stations)
            {
                yield return Teleport(world.OfflinePlayer, station.StandingPoint.position);
                AimAt(world.OfflinePlayer, station);
                yield return null;
                yield return null;
                var mirror = station.GetComponent<PlanarMirror>();
                var material = mirror.Surface.sharedMaterial;
                var previousMap = material.GetTexture("_BaseMap");
                var pattern = new Texture2D(16, 16, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                    pattern.SetPixel(x, y, y < 8 ? (x < 8 ? Color.red : Color.green) : (x < 8 ? Color.blue : Color.yellow));
                pattern.Apply();
                var camera = world.Camera.Output;
                var priorTarget = camera.targetTexture;
                var priorActive = RenderTexture.active;
                var target = new RenderTexture(1100, 760, 24); target.Create();
                var image = new Texture2D(1100, 760, TextureFormat.RGB24, false);
                try
                {
                    material.SetTexture("_BaseMap", pattern);
                    camera.targetTexture = target;
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1100, 760), 0, 0); image.Apply();
                    foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 })
                    {
                        var point = mirror.Surface.transform.TransformPoint(new Vector3(x * mirror.Size.x * .3f, y * mirror.Size.y * .3f, -.001f));
                        var pixel = camera.WorldToViewportPoint(point);
                        Assert.That(pixel.x, Is.InRange(0f, 1f)); Assert.That(pixel.y, Is.InRange(0f, 1f));
                        var actual = image.GetPixel(Mathf.RoundToInt(pixel.x * 1099), Mathf.RoundToInt(pixel.y * 759));
                        var expected = y < 0 ? (x < 0 ? Color.green : Color.red) : (x < 0 ? Color.yellow : Color.blue);
                        Assert.That(Vector3.Distance(new Vector3(actual.r, actual.g, actual.b), new Vector3(expected.r, expected.g, expected.b)),
                            Is.LessThan(.35f), $"{station.name} corner {x},{y}: the complete correctly oriented image must reach the visible surface.");
                    }
                    var directory = System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
                    if (!string.IsNullOrEmpty(directory)) File.WriteAllBytes(Path.Combine(directory, "mirror-uv-" + station.name + ".png"), image.EncodeToPNG());
                }
                finally
                {
                    material.SetTexture("_BaseMap", previousMap); camera.targetTexture = priorTarget; RenderTexture.active = priorActive;
                    target.Release(); Object.Destroy(target); Object.Destroy(image); Object.Destroy(pattern);
                }
            }
        }

        [UnityTest]
        public IEnumerator ServerIsNotAMemberAndLeaderFollowsEntryOrder()
        {
            lobby.PreferLan = true;
            lobby.CreateRoom();
            yield return null;
            var session = Session.Instance;
            var leaving = session.LeaveAsync();
            yield return new WaitUntil(() => leaving.IsCompleted && !session.Manager.ShutdownInProgress);
            session.LobbyMode = true;
            Assert.That(session.Manager.StartServer(), Is.True);
            yield return null;
            var room = LobbyRoom.Current;
            Assert.That(room, Is.Not.Null);
            Assert.That(room.Members.Count, Is.Zero, "The server never occupies a player slot.");
            Assert.That(room.IsLeader, Is.False);
            room.Members.Add(new LobbyMember { ClientId = 7, Slot = 2, Ready = true });
            room.Members.Add(new LobbyMember { ClientId = 4, Slot = 0, Ready = true });
            Assert.That(room.LeaderId, Is.EqualTo(7), "Entry order, not slot or client id, determines the leader.");
            Assert.That(room.CanStart, Is.True);
            room.RequestStart();
            yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Waiting), "The server is not allowed to act as a player leader.");
            room.Members.RemoveAt(0);
            Assert.That(room.LeaderId, Is.EqualTo(4));
            Assert.That(room.ReadyMembers(), Is.EqualTo(1), "The remaining player is counted once.");
            Assert.That(room.CanStart, Is.False);
            room.Members.Clear();
        }

        [UnityTest]
        public IEnumerator LobbyExitInterruptsOpeningAndDoesNotRefocusOrFreezeMovement()
        {
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            Assert.That(Vector3.Distance(room.Entry.position, room.Approach[0].position), Is.GreaterThan(2.5f));
            Assert.That(room.FlushButtons.All(button => button.name == "Flush Button"), Is.True, "Reuse the authored toilet buttons.");
            room.Enter();
            yield return Teleport(world.OfflinePlayer, room.Approach[0].position);
            LookAt(world.OfflinePlayer, room.Water[0].position);
            room.Focus(0); yield return new WaitForSecondsRealtime(.1f);
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
            Assert.That(room.Focused, Is.False); Assert.That(world.OfflinePlayer.Controlled, Is.True);
            Assert.That(world.Camera.Brain.enabled, Is.True);
            yield return new WaitForSecondsRealtime(1);
            Assert.That(room.Focused, Is.False, "Looking at the same toilet must not trap the player in a refocus loop.");
            var position = world.OfflinePlayer.transform.position;
            world.OfflinePlayer.Move(Vector2.right, .1f);
            Assert.That(Vector3.Distance(position, world.OfflinePlayer.transform.position), Is.GreaterThan(.05f));
        }

        [UnityTest]
        public IEnumerator ServerRejectsMapConfirmationWhenReadinessNoLongerHolds()
        {
            lobby.PreferLan = true; lobby.CreateRoom();
            yield return null; yield return null;
            var room = LobbyRoom.Current;
            Assert.That(room, Is.Not.Null);
            Assert.That(room.ServerAddMemberForTests(999, 1, ready: true), Is.True);
            room.SetReady(true);
            room.RequestStart(); yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Meeting));
            room.SetMeetingReady(true);
            room.ServerSetMeetingReady(999, true);
            yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapDoorUnlocked));
            lobby.ChooseMap(0); yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapSelected));
            // A member leaving the mirror cancels the second preparation and the pending map.
            room.ServerSetMeetingReady(999, false); yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Meeting));
            Assert.That(room.SelectedMap.Value, Is.EqualTo(-1));
            Assert.That(SceneManager.GetSceneByPath("Assets/Scenes/Playground.unity").isLoaded, Is.False);
            Assert.That(world.OfflinePlayer, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator LobbyDoorsHaveTexturedHangingSignsAndLetteringIsHiddenOutside()
        {
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            Assert.That(room.Inside, Is.False);
            Assert.That(room.RoomLettering.All(renderer => !renderer.enabled), Is.True, "Lobby lettering is hidden in the dressing room.");
            CaptureRoom(world.Camera.Output, "dressing-room-no-lobby-lettering.png");
            room.Enter(); yield return null;
            var player = world.OfflinePlayer;
            for (int index = 0; index < 2; index++)
            {
                var target = room.Doors[index];
                Assert.That(target, Is.Not.Null);
                var sign = target.DoorLeaf.Find(index == 0 ? "本地局域网连接" : "远程房间号连接");
                Assert.That(sign, Is.Not.Null);
                Assert.That(sign.GetComponentsInChildren<Renderer>().Any(renderer => renderer.sharedMaterials.Any(mat =>
                    mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null && mat.GetTexture("_BaseMap").name.Contains("Relay"))), Is.True);
                yield return Teleport(player, new Vector3(room.Approach[index].position.x, .03f, -.95f));
                LookAt(player, sign.position);
                yield return null; yield return null;
                CaptureRoom(world.Camera.Output, index == 0 ? "lobby-lan-door-closed.png" : "lobby-relay-door-closed.png");
                AimAt(player, target); yield return null;
                Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.True);
                Assert.That(target.State, Is.EqualTo(StallDoorState.Open));
                CaptureRoom(world.Camera.Output, index == 0 ? "lobby-lan-door-sign.png" : "lobby-relay-door-sign.png");
            }
            room.Return();
            Assert.That(room.RoomLettering.All(renderer => !renderer.enabled), Is.True);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyLooksBlendToWaterAndReturnWithoutConnecting()
        {
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            Assert.That(room.Water, Has.Length.EqualTo(2));
            var player = world.OfflinePlayer;
            room.Enter();
            Assert.That(room.Inside, Is.True);
            LookAt(player, new Vector3(8, 1.2f, 1.8f));
            yield return null; yield return null;
            CaptureRoom(world.Camera.Output, "toilet-lobby-room.png");
            for (int mode = 0; mode < 2; mode++)
            {
                yield return Teleport(player, room.Approach[mode].position);
                LookAt(player, room.Water[mode].position);
                float deadline = Time.unscaledTime + 3;
                while (!room.Focused && Time.unscaledTime < deadline) yield return null;
                Assert.That(room.Focused, Is.True, "Looking at the nearby toilet starts the view change.");
                Assert.That(room.Transitioning, Is.True, "The camera blends over time.");
                yield return new WaitForSecondsRealtime(1);
                Assert.That(room.Mode, Is.EqualTo(mode));
                Assert.That(Vector3.Dot(world.Camera.Output.transform.forward, Vector3.down), Is.GreaterThan(.99f));
                Assert.That(view.LobbyPanel.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
                Assert.That(Vector3.Distance(view.LobbyPanel.transform.position, room.Water[mode].position), Is.LessThan(.13f));
                foreach (var button in view.LobbyPanel.GetComponentsInChildren<Button>())
                    Assert.That(button.GetComponent<Image>().color.a, Is.Zero, "Water text has no button backdrop.");
                Assert.That(view.Blur.Active, Is.False);
                ClickFloating(view.JoinButton, world.Camera.Output);
                yield return null;
                view.CodeInput.text = "";
                Assert.That(room.TryFlush(FlushRay(room)), Is.False, "Typing must not activate the physical button.");
                view.CodeInput.DeactivateInputField(); EventSystem.current.SetSelectedGameObject(null);
                Assert.That(room.TryFlush(FlushRay(room)), Is.True); yield return null;
                Assert.That(LobbyRoom.Current, Is.Null, "Empty input must not submit a connection.");
                Assert.That(view.Status.text, Does.Contain("房间号"));
                CaptureRoom(world.Camera.Output, mode == 0 ? "toilet-lobby-lan.png" : "toilet-lobby-relay.png");
                lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
                Assert.That(player.Controlled, Is.True); Assert.That(room.Focused, Is.False);
                Assert.That(world.Camera.Brain.enabled, Is.True);
            }
            room.Return(); Assert.That(room.Inside, Is.False);
            Assert.That(Vector3.Distance(player.transform.position, room.ReturnPoint.position), Is.LessThan(.1f));
        }

        [UnityTest]
        public IEnumerator ToiletLobbyCreateOpensRoomPageWithCodeAndPlayers()
        {
            lobby.PreferLan = true;
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(0);
            yield return new WaitForSecondsRealtime(1);
            Assert.That(room.JoinPage, Is.False);
            Assert.That(view.CreateButton.GetComponentInChildren<Text>().text, Is.EqualTo("创建房间"), "No check mark toggling.");
            ClickFloating(view.CreateButton, world.Camera.Output);
            yield return null; yield return null; yield return null;
            Assert.That(LobbyRoom.Current, Is.Not.Null, "Clicking 创建房间 creates the room right away.");
            Assert.That(view.RoomGroup.activeInHierarchy, Is.True, "The room page replaces the entry page.");
            Assert.That(view.EntryGroup.activeInHierarchy, Is.False);
            Assert.That(view.RoomCode.text, Does.StartWith("房间号："));
            Assert.That(view.Slots[0].text, Does.Contain("（你）"), "The room page lists the players.");
            Assert.That(room.TryFlush(FlushRay(room)), Is.False, "The flush button does not submit anything on the room page.");
            Assert.That(Session.Instance.Active, Is.True);
            Assert.That(LobbyRoom.Current.Members.Count, Is.EqualTo(1));
            Assert.That(LobbyRoom.Current.CanStart, Is.False);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(room.Focused, Is.True);
            Assert.That(world.Camera.Brain.enabled, Is.False);
            Assert.That(FloatingTarget(view.LeaveButton, world.Camera.Output).target, Is.SameAs(view.LeaveButton));
            CaptureRoom(world.Camera.Output, "toilet-lobby-room-page.png");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
            Assert.That(room.Focused, Is.False); Assert.That(world.OfflinePlayer.Controlled, Is.True);
            Assert.That(Session.Instance.Active, Is.True, "Closing the view retains the room; LeaveRoom disconnects explicitly.");
            var walker = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<Movement>();
            Assert.That(walker.Controlled, Is.True);
            Assert.That(world.Camera.Target, Is.SameAs(walker));
            Assert.That(world.Camera.Brain.enabled, Is.True);
            Assert.That(Vector3.Distance(world.Camera.Output.transform.position,walker.ViewOrigin), Is.LessThan(3f));
            walker.SetPitch(0);
            var input = walker.GetComponent<NatureCalls.Input.PlayerInput>();
            input.RefreshFocus();
            Assert.That(input.Focus, Is.TypeOf<LobbyCompartmentPanel>());
            Assert.That(input.TryInteract(), Is.True);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(view.LobbyPanel.transform.parent, Is.SameAs(view.transform));
            Assert.That(view.RoomGroup.activeInHierarchy, Is.True);
            Assert.That(walker.Controlled, Is.False);
            var rect = (RectTransform)view.LeaveButton.transform;
            var pointer = new PointerEventData(EventSystem.current) { position = rect.TransformPoint(rect.rect.center) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.First().gameObject.GetComponentInParent<Button>(), Is.SameAs(view.LeaveButton));
            var canvas = view.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = world.Camera.Output;
            canvas.planeDistance = .6f;
            yield return null;
            CaptureRoom(world.Camera.Output, "compartment-room-overlay.png");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        // A Session whose broker is a closed local port: requests fail fast and never reach the course server.
        private Session LocalBrokerSession()
        {
            var method = typeof(LobbyController).GetMethod("EnsureSession", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var session = (Session)method.Invoke(lobby, null);
            session.BrokerHost = "127.0.0.1"; session.BrokerPort = 9;
            return session;
        }

        private IEnumerator FocusRemoteJoin(ToiletLobby room)
        {
            room.Enter(); room.Focus(1);
            yield return new WaitForSecondsRealtime(1);
            room.SelectJoin(); view.CodeInput.DeactivateInputField(); EventSystem.current.SetSelectedGameObject(null);
            for (int frame = 0; frame < 4; frame++) yield return null;
        }

        [UnityTest]
        public IEnumerator ToiletLobbyRemoteJoinListsServerRoomsOnWater()
        {
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((new[] { 328, 571 }, null));
            var session = LocalBrokerSession();
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            yield return FocusRemoteJoin(room);
            var list = lobby.ServerRooms;
            Assert.That(list, Is.Not.Null);
            Assert.That(list.gameObject.activeInHierarchy, Is.True, "Choosing join in the remote stall shows the server rooms.");
            var rooms = list.GetComponentsInChildren<Button>().Where(button => button.interactable).ToArray();
            Assert.That(rooms.Select(button => button.GetComponentInChildren<Text>().text), Is.EquivalentTo(new[] { "328", "571" }));
            foreach (var button in rooms) Assert.That(button.GetComponent<Image>().color.a, Is.Zero, "Water text has no button backdrop.");
            Assert.That(view.CreateServerButton == null || !view.CreateServerButton.gameObject.activeInHierarchy, Is.True);
            CaptureRoom(world.Camera.Output, "toilet-lobby-server-rooms.png");
            ClickFloating(rooms.Single(button => button.GetComponentInChildren<Text>().text == "328"), world.Camera.Output);
            Assert.That(view.CodeInput.text, Is.EqualTo("328"));
            float deadline = Time.unscaledTime + 12;
            while (session.Busy && Time.unscaledTime < deadline) yield return null;
            yield return null;
            Assert.That(session.Active, Is.False);
            Assert.That(view.Status.text, Does.Contain("加入服务器房间失败"), "The click goes through the room-code lookup.");
            room.SelectCreate(); yield return null;
            Assert.That(list.gameObject.activeInHierarchy, Is.False, "Creating hides the list.");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        // Regression: the compartment toilet is the normal entry and once only offered LAN rooms.
        [UnityTest]
        public IEnumerator CompartmentLobbyUsesCourseServerRoomCodesOnly()
        {
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((new[] { 205, 328, 571, 904, 777 }, null));
            var session = LocalBrokerSession();
            LobbyController.RequestCompartmentPanel();
            yield return new WaitForSecondsRealtime(1);
            ClickFloating(view.CreateButton, world.Camera.Output);
            float deadline = Time.unscaledTime + 12;
            yield return null;
            while (session.Busy && Time.unscaledTime < deadline) yield return null;
            yield return null;
            Assert.That(session.Active, Is.False, "Creating never hosts on this machine.");
            Assert.That(view.Status.text, Does.Contain("创建服务器房间失败"));

            ClickFloating(view.JoinButton, world.Camera.Output);
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(view.LanRooms.gameObject.activeInHierarchy, Is.False);
            Assert.That(view.CodeInput.placeholder.GetComponent<Text>().text, Does.Not.Contain("IP"));
            Assert.That(lobby.ServerRooms.GetComponentsInChildren<Button>().Count(button => button.interactable), Is.EqualTo(5));
            CaptureRoom(world.Camera.Output, "compartment-server-rooms.png");
            foreach (var text in new[] { "127.0.0.1:7777", "ABC123", "8100" })
            {
                view.CodeInput.text = text;
                lobby.SubmitConnection(false);
                yield return null;
                Assert.That(session.Active || session.Busy, Is.False, text);
                Assert.That(view.Status.text, Does.Contain("房间号是三位数字"));
            }
            view.CodeInput.text = "328";
            lobby.SubmitConnection(false);
            while (session.Busy && Time.unscaledTime < deadline + 12) yield return null;
            yield return null;
            Assert.That(view.Status.text, Does.Contain("加入服务器房间失败"));
            view.CodeInput.text = "8000";
            lobby.SubmitConnection(false);
            Assert.That(session.Port, Is.EqualTo(8000), "The always-on room is reached by its port.");
            Assert.That(session.Transport.ConnectionData.Address, Is.EqualTo("127.0.0.1"));
            var leaving = session.LeaveAsync();
            yield return new WaitUntil(() => leaving.IsCompleted && !session.Manager.ShutdownInProgress);
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyRemoteListExplainsUnreachableServer()
        {
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((null, "无法连接课程服务器。"));
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            yield return FocusRemoteJoin(room);
            var entries = lobby.ServerRooms.GetComponentsInChildren<Button>();
            Assert.That(entries, Has.Length.EqualTo(1));
            Assert.That(entries[0].interactable, Is.False);
            Assert.That(entries[0].GetComponentInChildren<Text>().text, Does.Contain("无法连接"));
            Assert.That(Session.Instance, Is.Null, "Listing rooms never opens a Session.");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyRemoteCreateRequestsCourseServerRoom()
        {
            var session = LocalBrokerSession();
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(1);
            yield return new WaitForSecondsRealtime(1);
            ClickFloating(view.CreateButton, world.Camera.Output);
            yield return null;
            Assert.That(lobby.PreferLan, Is.False);
            float deadline = Time.unscaledTime + 12;
            while (session.Busy && Time.unscaledTime < deadline) yield return null;
            yield return null;
            Assert.That(view.Status.text, Does.Contain("创建服务器房间失败"), "The remote stall creates on the course server.");
            Assert.That(session.Active, Is.False, "No LAN host or Relay room is opened instead.");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyJoinPageIsTheStallHallAndReturnsHome()
        {
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((new[] { 205, 328, 571, 904, 777 }, null));
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(1);
            yield return new WaitForSecondsRealtime(1);
            CaptureRoom(world.Camera.Output, "toilet-lobby-home.png");
            foreach (var text in view.LobbyPanel.GetComponentsInChildren<Text>())
                Assert.That(text.GetComponent<UnderwaterText>(), Is.Not.Null, $"{text.name} reads as under the water.");
            Assert.That(view.CodeInput.gameObject.activeInHierarchy, Is.False, "Home has no input field.");
            ClickFloating(view.JoinButton, world.Camera.Output);
            view.CodeInput.DeactivateInputField(); EventSystem.current.SetSelectedGameObject(null);
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(room.JoinPage, Is.True);
            Assert.That(view.LobbyPanel.transform.Find("Title").GetComponent<Text>().text, Is.EqualTo("隔间大厅"));
            Assert.That(view.OfflineButton.gameObject.activeInHierarchy || view.CreateButton.gameObject.activeInHierarchy ||
                view.JoinButton.gameObject.activeInHierarchy, Is.False, "The hall is its own page.");
            Assert.That(view.CodeInput.gameObject.activeInHierarchy, Is.True, "The code field sits below the list.");
            var codes = lobby.ServerRooms.GetComponentsInChildren<Button>().Where(button => button.interactable)
                .Select(button => button.GetComponentInChildren<Text>().text).ToArray();
            Assert.That(codes, Is.EquivalentTo(new[] { "205", "328", "571", "904", "777" }));
            var input = (RectTransform)view.CodeInput.transform;
            Assert.That(input.position.z, Is.LessThan(lobby.ServerRooms.position.z), "Input is below the list on the water.");
            CaptureRoom(world.Camera.Output, "toilet-lobby-hall.png");
            foreach (var button in lobby.ServerRooms.GetComponentsInChildren<Button>())
                Assert.That(button.GetComponentInChildren<UnderwaterText>(), Is.Not.Null, "Listed rooms are submerged too.");
            Assert.That(view.CloseButton.GetComponentInChildren<Text>().text, Is.EqualTo("返回"));
            ClickFloating(view.CloseButton, world.Camera.Output);
            yield return null;
            Assert.That(room.JoinPage, Is.False, "返回 goes back to the home page.");
            Assert.That(lobby.IsLobbyOpen, Is.True, "The lobby stays open.");
            Assert.That(view.CreateButton.gameObject.activeInHierarchy, Is.True);
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        // Every visible glyph's text rect must lie inside the water opening, for each page on the remote stall.
        private void AssertTextInsideWater(ToiletLobby room, string page)
        {
            Canvas.ForceUpdateCanvases();
            var centre = room.Water[room.Mode].position;
            var corners = new Vector3[4];
            foreach (var panel in new[] { view.LobbyPanel, view.MapPanel })
            foreach (var text in panel.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(text.text) || text.color.a <= 0) continue;
                text.rectTransform.GetWorldCorners(corners);
                float width = Mathf.Min(text.preferredWidth, text.rectTransform.rect.width) * text.rectTransform.lossyScale.x;
                float height = Mathf.Min(text.preferredHeight, text.rectTransform.rect.height) * text.rectTransform.lossyScale.y;
                var middle = (corners[0] + corners[2]) / 2;
                foreach (var dx in new[] { -.5f, .5f })
                foreach (var dz in new[] { -.5f, .5f })
                {
                    var point = new Vector2(middle.x + dx * width - centre.x, middle.z + dz * height - centre.z);
                    Assert.That(point.magnitude, Is.LessThan(room.WaterRadius),
                        $"{page}: '{text.text}' ({text.name}) reaches past the bowl rim.");
                }
            }
        }

        [UnityTest]
        public IEnumerator ToiletLobbyTextStaysInsideTheWater()
        {
            lobby.ServerRoomSource = () => System.Threading.Tasks.Task.FromResult<(int[], string)>((new[] { 205, 328, 571, 904, 777, 612, 433, 120, 998 }, null));
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(1);
            yield return new WaitForSecondsRealtime(1);
            var panelRect = (RectTransform)view.LobbyPanel.transform;
            Debug.Log($"WATER_OPENING|radius={room.WaterRadius:F4}|panelUnits={room.WaterRadius / panelRect.lossyScale.x:F1}");
            AssertTextInsideWater(room, "home");
            room.SelectJoin(); yield return null;
            view.CodeInput.DeactivateInputField(); EventSystem.current.SetSelectedGameObject(null);
            for (int frame = 0; frame < 4; frame++) yield return null;
            AssertTextInsideWater(room, "hall");
            CaptureRoom(world.Camera.Output, "toilet-lobby-hall-full.png");
            room.ShowHome(); lobby.StartOffline();
            for (int frame = 0; frame < 3; frame++) yield return null;
            AssertTextInsideWater(room, "map");
            CaptureRoom(world.Camera.Output, "toilet-lobby-map.png");
            lobby.BackFromMap(); yield return null;
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
            room.Focus(0); yield return new WaitForSecondsRealtime(1);
            lobby.PreferLan = true;
            room.SelectCreate(); for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(view.RoomGroup.activeInHierarchy, Is.True);
            AssertTextInsideWater(room, "room");
            CaptureRoom(world.Camera.Output, "toilet-lobby-room-inside.png");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyClickRipplesTheWater()
        {
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(1);
            yield return new WaitForSecondsRealtime(1);
            var panel = (RectTransform)view.LobbyPanel.transform;
            var camera = world.Camera.Output;
            Assert.That(room.RippleAt(camera.ScreenPointToRay(new Vector3(2, 2, 0))), Is.False, "Clicks off the water do nothing.");
            var point = camera.WorldToScreenPoint(panel.TransformPoint(new Vector3(60, -40, 0)));
            float calm = UnderwaterText.Strength;
            Assert.That(room.RippleAt(camera.ScreenPointToRay(point)), Is.True);
            Assert.That(UnderwaterText.Strength, Is.GreaterThan(calm), "The splash strengthens the underwater waves.");
            var ripples = panel.GetComponentsInChildren<WaterRipple>();
            Assert.That(ripples, Has.Length.EqualTo(3), "Three staggered rings.");
            Assert.That(ripples.All(ripple => !ripple.GetComponent<Image>().raycastTarget), Is.True, "Ripples never block clicks.");
            Assert.That(((RectTransform)ripples[0].transform).anchoredPosition, Is.EqualTo(new Vector2(60, -40) - panel.rect.center).Using(new UnityEngine.TestTools.Utils.Vector2EqualityComparer(.05f)));
            yield return new WaitForSecondsRealtime(.35f);
            CaptureRoom(camera, "toilet-lobby-ripple.png");
            yield return new WaitForSecondsRealtime(WaterRipple.Duration + .5f);
            Assert.That(panel.GetComponentsInChildren<WaterRipple>(), Is.Empty, "Rings fade out and are removed.");
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator ToiletLobbyEKeyFlushesButtonUnderPointer()
        {
            // Regression: in the water view the player is parked (not controlled), so E must reach the flush button
            // through the mouse pointer rather than the crosshair. Batch runs are never Application.isFocused, so this
            // drives the method the parked-player E branch calls, with a virtual mouse that ignores focus.
            LocalBrokerSession();
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            room.Enter(); room.Focus(0);
            yield return new WaitForSecondsRealtime(1);
            room.SelectJoin(); yield return null; view.CodeInput.text = "328";
            view.CodeInput.DeactivateInputField(); EventSystem.current.SetSelectedGameObject(null);
            yield return null;
            var player = world.OfflinePlayer;
            Assert.That(player.Controlled, Is.False, "The water view parks the player.");
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var background = settings.backgroundBehavior; var editorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                mouse.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = Vector2.zero });
                yield return null;
                Assert.That(input.TryFlushLobbyFromPointer(), Is.False, "Pointing away from the button does nothing.");
                var screen = world.Camera.Output.WorldToScreenPoint(room.FlushButtons[0].Head.position);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = new Vector2(screen.x, screen.y) });
                yield return null;
                Assert.That(input.TryFlushLobbyFromPointer(), Is.True, "E with the pointer on the flush button flushes.");
                yield return null; yield return null;
                Assert.That(Session.Instance.Busy || view.Status.text.Contains("服务器房间"), Is.True, "The flush submits the typed room code.");
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = editorBehavior;
            }
            lobby.CloseLobby(); yield return new WaitForSecondsRealtime(1);
        }

        [UnityTest]
        public IEnumerator FloatingOutfitTextChecksPreviewChoicesAndReceivesMouseClicks()
        {
            var player = world.OfflinePlayer;
            yield return Teleport(player, mirror.StandingPoint.position);
            AimAt(player, mirror);
            Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.True);
            yield return new WaitForSecondsRealtime(.8f);
            var floating = view.OutfitPanel.GetComponent<FloatingOutfitMenu>();
            Assert.That(floating, Is.Not.Null);
            Assert.That(floating.transform.parent, Is.Null, "Floating text has its own world-space canvas.");
            Assert.That(floating.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
            Assert.That(floating.GetComponent<Image>(), Is.Null, "There is no panel backdrop.");
            Assert.That(view.Blur.Active, Is.False, "The mirror remains visible behind the text.");
            var body = new[] { view.OutfitSwift, view.OutfitBalanced, view.OutfitTall };
            Assert.That(body.Count(button => button.GetComponent<OutfitChoice>().Selected), Is.EqualTo(1));
            Assert.That(view.OutfitBalanced.GetComponent<OutfitChoice>().Check.activeSelf, Is.True);
            ClickFloating(view.OutfitSwift, world.Camera.Output);
            int choice = (savedOutfit + 1) % lobby.OutfitButtons.Count;
            ClickFloating(lobby.OutfitButtons[choice], world.Camera.Output);
            Assert.That(body.Count(button => button.GetComponent<OutfitChoice>().Check.activeSelf), Is.EqualTo(1));
            Assert.That(view.OutfitSwift.GetComponent<OutfitChoice>().Selected, Is.True);
            Assert.That(lobby.OutfitButtons.Count(button => button.GetComponent<OutfitChoice>().Check.activeSelf), Is.EqualTo(1));
            Assert.That(lobby.OutfitButtons[choice].GetComponent<OutfitChoice>().Selected, Is.True);
            Assert.That(LocalProfile.OutfitIndex, Is.EqualTo(savedOutfit), "Checks follow the preview, before confirmation.");
            foreach (var button in body.Concat(lobby.OutfitButtons))
                Assert.That(button.GetComponent<Image>().color.a, Is.Zero, "Option hit areas have no visible button box.");

            var camera = world.Camera.Output;
            var priorTarget = camera.targetTexture;
            var target = new RenderTexture(1100, 760, 24); target.Create();
            try
            {
                camera.targetTexture = target;
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4]; ((RectTransform)floating.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = camera.WorldToViewportPoint(corner);
                    Assert.That(point.x, Is.InRange(0f, 1f)); Assert.That(point.y, Is.InRange(0f, 1f));
                }
                CaptureRoom(camera, "floating-outfit-ui.png");
            }
            finally { camera.targetTexture = priorTarget; target.Release(); Object.Destroy(target); }
            ClickFloating(view.OutfitCancel, camera);
            Assert.That(lobby.IsOutfitPanelOpen, Is.False);
            Assert.That(player.GetComponent<PlayerAppearance>().BodyType, Is.EqualTo(PlayerBodyType.Balanced));
            Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.True);
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(view.OutfitBalanced.GetComponent<OutfitChoice>().Check.activeSelf, Is.True, "Reopening restores the confirmed body check.");
            ClickFloating(view.OutfitTall, camera);
            ClickFloating(lobby.OutfitButtons[choice], camera);
            ClickFloating(view.OutfitConfirm, camera);
            Assert.That(LocalProfile.BodyType, Is.EqualTo(PlayerBodyType.Tall));
            Assert.That(LocalProfile.OutfitIndex, Is.EqualTo(choice));
        }

        private static Ray FlushRay(ToiletLobby room)
        {
            var camera = room.World.Camera.Output;
            var point = camera.WorldToViewportPoint(room.FlushButtons[room.Mode].Head.position);
            Assert.That(point.x, Is.InRange(0f, 1f)); Assert.That(point.y, Is.InRange(0f, 1f));
            Assert.That(room.View.LobbyPanel.transform.Find("Flush Confirm"), Is.Null, "No clickable flush subtitle remains.");
            return camera.ViewportPointToRay(point);
        }

        private static void ClickFloating(Button button, UnityEngine.Camera camera)
        {
            Canvas.ForceUpdateCanvases();
            var (target, data, hits) = FloatingTarget(button, camera);
            Assert.That(target, Is.SameAs(button),
                $"{button.name} at {data.position} must receive the pointer hit. Active={button.gameObject.activeInHierarchy}. Hits: {string.Join(", ", hits.Select(hit => hit.gameObject.name))}");
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        private static (Button target, PointerEventData data, System.Collections.Generic.List<RaycastResult> hits) FloatingTarget(Button button, UnityEngine.Camera camera)
        {
            var rect = (RectTransform)button.transform;
            var data = new PointerEventData(EventSystem.current) { position = camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return (hits.FirstOrDefault().gameObject?.GetComponentInParent<Button>(), data, hits);
        }

        [UnityTest]
        public IEnumerator MirrorOutfitChangesAppearanceAndIsRemembered()
        {
            var player = world.OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            // The compartment spawn has its own interactables. Test the mirror's distance gate directly.
            Assert.That(mirror.Interact(player), Is.False, "The distant mirror must not open the outfit panel.");
            Assert.That(lobby.IsOutfitPanelOpen, Is.False);
            yield return Teleport(player, mirror.StandingPoint.position);
            AimAt(player, mirror);

            Assert.That(input.TryInteract(), Is.True);
            Assert.That(lobby.IsOutfitPanelOpen, Is.True);
            Assert.That(player.Controlled, Is.False, "Choosing an outfit pauses movement.");
            var appearance = player.GetComponent<PlayerAppearance>();
            Assert.That(lobby.OutfitButtons, Has.Count.EqualTo(appearance.Catalog.Count));
            view.OutfitSwift.onClick.Invoke();
            Assert.That(appearance.BodyType, Is.EqualTo(PlayerBodyType.Swift));
            Assert.That(appearance.ActiveAnimator.avatar.isValid, Is.True);
            view.OutfitBalanced.onClick.Invoke();
            Assert.That(appearance.HasRiggedBody, Is.True);
            var balanced = appearance.ActiveAnimator;
            Assert.That(balanced.avatar.isHuman, Is.False);

            int choice = (LocalProfile.OutfitIndex + 2) % appearance.Catalog.Count;
            view.OutfitTall.onClick.Invoke();
            lobby.PreviewOutfit(choice);
            Assert.That(appearance.BodyType, Is.EqualTo(PlayerBodyType.Tall));
            var tall = appearance.ActiveAnimator;
            Assert.That(tall, Is.Not.SameAs(balanced));
            Assert.That(tall.avatar.isHuman, Is.False);
            Assert.That(balanced.gameObject.activeInHierarchy, Is.False);
            Assert.That(tall.gameObject.activeInHierarchy, Is.True);
            Assert.That(tall.GetComponentsInChildren<Renderer>().All(r =>
                r.gameObject.layer == NatureCalls.Camera.CameraController.LocalBodyLayer), Is.True);
            Assert.That(appearance.OutfitIndex, Is.EqualTo(choice));
            Assert.That(LocalProfile.BodyType, Is.EqualTo(PlayerBodyType.Balanced), "Preview isn't persisted.");
            view.OutfitCancel.onClick.Invoke();
            Assert.That(appearance.ActiveAnimator, Is.SameAs(balanced));
            Assert.That(appearance.OutfitIndex, Is.EqualTo(LocalProfile.OutfitIndex));

            Assert.That(input.TryInteract(), Is.True);
            view.OutfitTall.onClick.Invoke();
            lobby.PreviewOutfit(choice);
            lobby.ConfirmOutfit();

            Assert.That(lobby.IsOutfitPanelOpen, Is.False);
            Assert.That(player.Controlled, Is.True);
            Assert.That(LocalProfile.OutfitIndex, Is.EqualTo(choice));
            Assert.That(LocalProfile.BodyType, Is.EqualTo(PlayerBodyType.Tall));
            Assert.That(RendererColor(appearance), Is.EqualTo(appearance.Catalog[choice].Color));
            Assert.That(tall.GetComponentsInChildren<Renderer>().Where(r => r != appearance.OutfitRenderer)
                .All(r => !r.HasPropertyBlock()), Is.True, "Skin, pants, hair and shoes keep their own materials.");
        }

        [UnityTest]
        public IEnumerator DoorOpensBlurredLobbyAndOfflineTestLoadsTheChosenMapWithTheOutfit() =>
            OfflineMap(0, "Assets/Scenes/Playground.unity");

        [UnityTest]
        public IEnumerator LobbyLoadsLayoutMapWithFirstPersonAndOutfit() =>
            OfflineMap(1, "Assets/Scenes/MapLayoutPrototype.unity");

        [UnityTest]
        public IEnumerator LobbyLoadsMap1WithFirstPersonAndOutfit() =>
            OfflineMap(2, "Assets/Scenes/Map1.unity");

        [UnityTest]
        public IEnumerator LobbyLoadsMap2AndAllowsSewerRoundTrip() =>
            OfflineMap(3, "Assets/Scenes/Map2.unity");

        [UnityTest]
        public IEnumerator LobbyLoadsPalaceWithFirstPersonAndOutfit() =>
            OfflineMap(6, "Assets/Scenes/Palace.unity");

        [UnityTest]
        public IEnumerator LobbyLoadsGalleryWithFirstPersonAndOutfit() =>
            OfflineMap(5, "Assets/Scenes/Gallery.unity");

        [UnityTest]
        public IEnumerator GalleryIsClickableAfterWalkingIntoTheLocalToilet() => ClickableMapAfterWalkingIntoTheLocalToilet("gallery", "Assets/Scenes/Gallery.unity");

        [UnityTest]
        public IEnumerator PalaceIsClickableAfterWalkingIntoTheLocalToilet() => ClickableMapAfterWalkingIntoTheLocalToilet("白金汉宫", "Assets/Scenes/Palace.unity");

        private IEnumerator ClickableMapAfterWalkingIntoTheLocalToilet(string mapName, string mapPath)
        {
            var player = world.OfflinePlayer;
            yield return Teleport(player, door.StandingPoint.position);
            AimAt(player, door);
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            Assert.That(input.TryInteract(), Is.True, "Enter the lobby from the actual DressingRoom door.");
            var room = Object.FindFirstObjectByType<ToiletLobby>();
            Assert.That(room.Inside, Is.True);
            var gate = room.Doors[0];
            var approach = room.Approach[0].position;
            var inFront = new Vector3(approach.x, player.transform.position.y, -.96f);
            var controller = player.GetComponent<CharacterController>();
            WalkToward(new Vector3(inFront.x, player.transform.position.y, player.transform.position.z));
            WalkToward(inFront);
            Assert.That(Vector3.Distance(player.transform.position, inFront), Is.LessThan(.12f));
            AimAt(player, gate);
            Assert.That(input.TryInteract(), Is.True, "Opening the local stall must clear the entrance.");
            Assert.That(gate.State, Is.EqualTo(StallDoorState.Open));
            WalkToward(approach);
            Assert.That(Vector3.Distance(player.transform.position, approach), Is.LessThan(.15f));
            LookAt(player, room.Water[0].position);
            float deadline = Time.unscaledTime + 4;
            while ((!room.Focused || !lobby.IsLobbyOpen) && Time.unscaledTime < deadline) yield return null;
            Assert.That(room.Focused && lobby.IsLobbyOpen, Is.True,
                $"Looking into the bowl opens its menu. Focused={room.Focused}, transitioning={room.Transitioning}, player={player.transform.position}");

            yield return null;
            ClickFloating(view.OfflineButton, world.Camera.Output);
            yield return null;
            yield return null;
            Assert.That(lobby.IsMapPanelOpen, Is.True);
            Canvas.ForceUpdateCanvases();
            CaptureRoom(world.Camera.Output, mapName+"-clickable-map-list.png");
            var options = lobby.MapButtons;
            Assert.That(options.Count, Is.EqualTo(Resources.Load<MapCatalog>("MapCatalog").Count + 1));
            Assert.That(options.Any(o => o.GetComponentInChildren<Text>().text == "监狱"), Is.True);
            foreach (var option in options)
            {
                var label = option.GetComponentInChildren<Text>();
                Assert.That(label, Is.Not.Null, option.name);
                var rect = (RectTransform)option.transform;
                var center = rect.TransformPoint(rect.rect.center);
                var water = room.Water[0].position;
                Assert.That(Vector2.Distance(new Vector2(center.x, center.z), new Vector2(water.x, water.z)),
                    Is.LessThan(room.WaterRadius * .85f), option.name + " must fit inside the bowl");
                Assert.That(FloatingTarget(option, world.Camera.Output).target, Is.SameAs(option), option.name);
            }
            var gallery = options.Single(option => option.GetComponentInChildren<Text>().text == mapName);
            ClickFloating(gallery, world.Camera.Output);
            yield return null;
            Assert.That(lobby.AwaitingMapConfirmation, Is.True);
            Assert.That(view.MapHint.text, Does.Contain(mapName));
            Assert.That(room.TryFlush(FlushRay(room)), Is.True);
            yield return AwaitPlayableMap(mapPath);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.Offline));

            void WalkToward(Vector3 point)
            {
                for (int i = 0; i < 80; i++)
                {
                    var delta = Vector3.ProjectOnPlane(point - player.transform.position, Vector3.up);
                    if (delta.sqrMagnitude < .0025f) break;
                    controller.Move(Vector3.ClampMagnitude(delta, .12f));
                }
            }
        }

        private IEnumerator OfflineMap(int mapIndex, string mapPath)
        {
            var player = world.OfflinePlayer;
            var outfit = (LocalProfile.OutfitIndex + 1) % player.GetComponent<PlayerAppearance>().Catalog.Count;
            LocalProfile.SetAppearance(PlayerBodyType.Tall, outfit);
            yield return Teleport(player, door.StandingPoint.position);
            AimAt(player, door);
            Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.True);
            var entryRoom = Object.FindFirstObjectByType<ToiletLobby>();
            Assert.That(entryRoom.Inside, Is.True);
            entryRoom.Focus(0);
            yield return new WaitForSecondsRealtime(1);
            Assert.That(lobby.IsLobbyOpen, Is.True);
            Assert.That(view.Blur.Active, Is.False, "The lobby text floats on water without a screen backdrop.");
            Assert.That(player.Controlled, Is.False);

            lobby.StartOffline();
            yield return null;
            Assert.That(lobby.IsMapPanelOpen, Is.True, "Offline test goes straight to map selection.");
            Assert.That(lobby.MapButtons, Has.Count.GreaterThanOrEqualTo(2), "At least one map plus the random option.");
            CaptureRoom(world.Camera.Output, "water-map-list-" + mapIndex + ".png");

            lobby.MapButtons[mapIndex].onClick.Invoke();
            yield return null;
            Assert.That(lobby.AwaitingMapConfirmation, Is.True);
            Assert.That(SceneManager.GetSceneByPath(mapPath).isLoaded, Is.False, "Selecting a map must not load it.");
            Assert.That(view.MapHint.text, Does.Not.Contain("MapLayoutPrototype"));
            CaptureRoom(world.Camera.Output, "selected-map-confirmation-" + mapIndex + ".png");
            Assert.That(entryRoom.TryFlush(FlushRay(entryRoom)), Is.True, "A second physical flush confirms the selected map.");
            Assert.That(entryRoom.Departing, Is.True);
            Assert.That(SceneManager.GetSceneByPath(mapPath).isLoaded, Is.False, "The suction animation runs before map loading.");
            yield return new WaitForSecondsRealtime(.95f);
            Assert.That(world.OfflinePlayer.transform.localScale.x, Is.LessThan(.9f));
            CaptureRoom(world.Camera.Output, "suction-character-" + mapIndex + ".png");
            yield return AwaitPlayableMap(mapPath);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.Offline));
            Assert.That(MatchContext.Phase, Is.EqualTo(MatchPhase.Reveal).Or.EqualTo(MatchPhase.Playing), "The versus round has entered Reveal or Playing.");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(mapPath));
            var map = Object.FindFirstObjectByType<Playground>();
            Assert.That(map.OfflinePlayer, Is.Not.Null);
            AssertLocalCamera(map, map.OfflinePlayer);
            Assert.That(map.Camera.FirstPerson.Priority.Value, Is.GreaterThan(map.Camera.ThirdPerson.Priority.Value));
            var appearance = map.OfflinePlayer.GetComponent<PlayerAppearance>();
            Assert.That(appearance.OutfitIndex, Is.EqualTo(outfit), "The DressingRoom outfit is worn on the map.");
            Assert.That(appearance.BodyType, Is.EqualTo(PlayerBodyType.Tall));

            if (mapIndex == 3)
            {
                var shaft = Object.FindObjectsByType<SewerAccess>(FindObjectsSortMode.None).Single(item => !item.Ascending);
                var person = map.OfflinePlayer;
                yield return Teleport(person, shaft.Top.position + Vector3.forward * 1.1f);
                var context = new InteractionContext(person, 0, false, null);
                Assert.That(shaft.IsOpen, Is.False, "The hatch starts closed.");
                Assert.That(shaft.ClosedCover.enabled, Is.True);
                Assert.That(shaft.Perform(context), Is.True);
                Assert.That(shaft.IsOpen, Is.True);
                Assert.That(person.IsTraversing, Is.False, "Opening the hatch does not start traversal.");
                Assert.That(shaft.Perform(context), Is.True, "The hatch can be closed from outside.");
                Assert.That(shaft.IsOpen, Is.False);
                Assert.That(shaft.Perform(context), Is.True);
                yield return Teleport(person, shaft.Top.position + Vector3.forward * .4f);
                new GaitDriver().Move(person, -Vector3.forward);
                yield return null;
                Assert.That(person.IsTraversing, Is.True, "Walking into an open hatch starts descent.");
                yield return new WaitForSeconds(1.2f);
                Assert.That(person.transform.position.y, Is.LessThan(shaft.Top.position.y - 1f));
                var ladder = Object.FindObjectsByType<SewerAccess>(FindObjectsSortMode.None).Single(item => item.Ascending);
                yield return Teleport(person, ladder.Landing.position + ladder.ApproachDirection * ladder.ApproachDistance);
                Assert.That(ladder.Perform(context), Is.True, "B continues to return the player via the ladder.");
                yield return new WaitForSeconds(1.8f);
                Assert.That(person.transform.position.y, Is.GreaterThan(ladder.Landing.position.y + 1f));

            }
            var exit = Object.FindFirstObjectByType<MatchExit>();
            Assert.That(exit, Is.Not.Null, "The map shows the top-left exit button.");
            // Holding Q exits; a short tap or letting go early does not.
            exit.Hold(true, MatchExit.HoldSeconds * .6f);
            exit.Hold(false, .1f);
            Assert.That(exit.HoldProgress, Is.EqualTo(0f), "Letting go of Q cancels the exit.");
            yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.Not.EqualTo(ScenePath), "A short press does not leave the map.");
            exit.Hold(true, MatchExit.HoldSeconds * .6f);
            exit.Hold(true, MatchExit.HoldSeconds * .6f);
            float deadline = Time.realtimeSinceStartup + 5;
            while (SceneManager.GetActiveScene().path != ScenePath && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath), "Exit returns to the DressingRoom.");
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
        }

        private static IEnumerator WalkTo(Movement player, float x, float z)
        {
            var target = new Vector3(x, 0, z);
            float deadline = Time.realtimeSinceStartup + 7;
            while (Time.realtimeSinceStartup < deadline)
            {
                var current = player.transform.position;
                current.y = 0;
                var offset = target - current;
                if (offset.magnitude <= .1f) yield break;
                var direction = player.transform.InverseTransformDirection(Vector3.ClampMagnitude(offset * 4, 1));
                player.Move(new Vector2(direction.x, direction.z), Mathf.Min(Time.deltaTime, .045f));
                yield return null;
            }
            Assert.Fail($"Blocked walking to ({x}, {z}) from {player.transform.position}.");
        }



        [UnityTest]
        public IEnumerator VoiceListenerFollowsCameraRotationButKeepsPlayerPosition()
        {
            var rig = world.Camera;
            var local = world.OfflinePlayer;
            Assert.AreSame(local, rig.Target);
            var camera = rig.Output.transform;
            var original = new Pose(camera.position, camera.rotation);
            try
            {
                camera.SetPositionAndRotation(local.ViewOrigin + Vector3.back * 5, Quaternion.Euler(25, 90, 0));
                var pose = Audio.VoiceChat.ListenerPose(local, rig);
                Assert.AreEqual(local.ViewOrigin, pose.position);
                Assert.Less(Vector3.Distance(camera.forward, pose.forward), .0001f);
                Assert.Less(Vector3.Distance(camera.up, pose.up), .0001f);
                Assert.AreEqual(local.ViewRotation, Audio.VoiceChat.ListenerPose(local, null).rotation);
            }
            finally { camera.SetPositionAndRotation(original.position, original.rotation); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator VoiceRoomBindsTheSenderOnlyOnce()
        {
            lobby.OpenLobby();
            lobby.PreferLan = true;
            lobby.CreateRoom();
            float deadline = Time.realtimeSinceStartup + 10;
            while (!LobbyRoom.Current && Time.realtimeSinceStartup < deadline) yield return null;
            var room = LobbyRoom.Current;
            Assert.IsTrue(room && room.IsHost);
            room.RegisterVoiceRpc("");
            room.RegisterVoiceRpc("   ");
            room.RegisterVoiceRpc(new string('x', 65));
            Assert.IsNull(room.VoiceKey);
            room.RegisterVoiceRpc("host");
            yield return null;
            Assert.IsTrue(System.Guid.TryParseExact(room.VoiceKey, "N", out _));
            string original = room.VoiceKey;
            string group = room.VoiceChannel(false);
            string spatial = room.VoiceChannel(true);
            Assert.AreEqual(original + "-all", group);
            Assert.AreEqual(original + "-near", spatial);
            room.RegisterVoiceRpc("changed");
            yield return null;
            Assert.AreEqual(original, room.VoiceKey);
            Assert.AreSame(group, room.VoiceChannel(false));
            Assert.AreSame(spatial, room.VoiceChannel(true));
            Assert.AreEqual("host", room.VoiceId(room.LocalClientId));
            Assert.IsNull(room.VoiceId(12345));
        }

        [UnityTest]
        public IEnumerator HostRoomWaitsForPlayersThenSpawnsTheOutfitOnTheChosenMap() =>
            HostMap(0, "Assets/Scenes/Playground.unity");

        [UnityTest]
        public IEnumerator HostLoadsLayoutMapWithNetworkPlayerAndFacilities() =>
            HostMap(1, "Assets/Scenes/MapLayoutPrototype.unity");

        [UnityTest]
        public IEnumerator HostLoadsMap1AndPublishesCrawlingPosture() =>
            HostMap(2, "Assets/Scenes/Map1.unity");

        [UnityTest]
        public IEnumerator HostLoadsPalaceThroughMapSelection() =>
            HostMap(6, "Assets/Scenes/Palace.unity");

        [UnityTest]
        public IEnumerator HostLoadsPalaceAfterOpeningTheRemoteWaterMenu() =>
            HostMap(6, "Assets/Scenes/Palace.unity", lobbyMode:1);

        [UnityTest]
        public IEnumerator HostLoadsGalleryThroughMapSelection() =>
            HostMap(5, "Assets/Scenes/Gallery.unity");

        [UnityTest]
        public IEnumerator HostLoadsMap2AndGrantsSewerDescent() =>
            HostMap(3, "Assets/Scenes/Map2.unity");

        [UnityTest]
        public IEnumerator HostRepairsPalaceFaucetThroughServerRequests() => HostMap(6,"Assets/Scenes/Palace.unity",true);
        [UnityTest]
        public IEnumerator HostUsesPalacePropsThroughServerRequests() => HostMap(6,"Assets/Scenes/Palace.unity",false,true);

        [UnityTest]
        public IEnumerator HostLoadsSpacePreviewAndReturns()
        {
            var maps = Resources.Load<MapCatalog>("MapCatalog");
            int index = Enumerable.Range(0, maps.Count).Single(i => maps[i].ScenePath == MapCatalog.SpaceScene);
            Assert.That(maps.ResolveChoice(index, _ => -1), Is.EqualTo(index));
            var randomMaps = Enumerable.Range(0, maps.Count - 1)
                .Select(i => maps.ResolveChoice(MapSelection.Random, count => { Assert.AreEqual(maps.Count - 1, count); return i; }));
            Assert.That(randomMaps, Is.EquivalentTo(Enumerable.Range(0, maps.Count).Where(i => i != index)));
            Assert.AreEqual("太空", maps[index].DisplayName);
            Assert.That(maps[index].Rules.Space, Is.True);
            Assert.That(maps[index].RoundSeconds, Is.EqualTo(600));
            yield return HostMap(index, MapCatalog.SpaceScene, lobbyMode: 1);
        }

        private IEnumerator HostMap(int mapIndex, string mapPath, bool repairFaucet = false, bool propActions = false, int lobbyMode=0)
        {
            var outfit = (LocalProfile.OutfitIndex + 3) % world.OfflinePlayer.GetComponent<PlayerAppearance>().Catalog.Count;
            LocalProfile.SetAppearance(PlayerBodyType.Tall, outfit);
            if(lobbyMode==1)
            {
                var waterLobby=Object.FindFirstObjectByType<ToiletLobby>();waterLobby.Enter();waterLobby.Focus(1);
                while(waterLobby.Transitioning)yield return null;
            }
            lobby.OpenLobby();
            // A LAN room on this machine: the test must not depend on reaching Unity's Relay service.
            lobby.PreferLan = true;
            lobby.CreateRoom();
            float deadline = Time.realtimeSinceStartup + 10;
            while (LobbyRoom.Current == null && Time.realtimeSinceStartup < deadline) yield return null;
            var room = LobbyRoom.Current;
            Assert.That(room, Is.Not.Null, "Creating a room spawns the shared LobbyRoom: " + Session.Instance.Status);
            yield return null;
            yield return null;

            Assert.That(room.Members, Has.Count.EqualTo(1));
            Assert.That(room.Members[0].Outfit, Is.EqualTo(outfit), "The room shows each player's outfit.");
            Assert.That(room.Members[0].BodyType, Is.EqualTo(PlayerBodyType.Tall));
            Assert.That(room.CanStart, Is.False, "A room needs at least two players.");
            Assert.That(view.PrimaryLabel.text, Is.EqualTo("准备"));
            Assert.That(view.PrimaryButton.interactable, Is.True);
            Assert.That(view.StartButton.interactable, Is.False);
            Assert.That(Object.FindObjectsByType<Avatar>(FindObjectsSortMode.None), Has.Length.EqualTo(1),
                "The host walks in its own compartment; remote avatars arrive with remote clients.");

            // A server-owned fixture supplies a prepared second member until confirmation.
            // This is a one-process loading regression, not a real two-client network test.
            Assert.That(room.ServerAddMemberForTests(999, 1, ready: true), Is.True);
            Assert.That(room.CanStart, Is.False);
            view.PrimaryButton.onClick.Invoke();
            yield return null;
            Assert.That(room.CanStart, Is.True);
            view.StartButton.onClick.Invoke();
            yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Meeting));
            room.SetColor(2);
            yield return null;
            Assert.That(room.Members[0].Color, Is.EqualTo(2));
            room.SetMeetingReady(true);
            room.ServerSetMeetingReady(999, true);
            yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapDoorUnlocked));
            Assert.That(lobby.IsMapPanelOpen, Is.False, "The chooser opens at the map door, not automatically.");
            lobby.OpenMapPanel();
            yield return null;
            Assert.That(lobby.IsMapPanelOpen, Is.True);
            ShortenRound(room.Maps, mapPath == MapCatalog.SpaceScene ? 6 : 20, mapIndex);
            LobbyRoom.RevealDurationSeconds = 0;
            if (mapPath == "Assets/Scenes/Palace.unity" || mapPath == MapCatalog.SpaceScene)
            {
                Canvas.ForceUpdateCanvases();
                lobby.MapButtons[mapIndex].onClick.Invoke();
            }
            else lobby.ChooseMap(mapIndex);
            yield return null; yield return null;
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.MapSelected));
            Assert.That(room.SelectedMap.Value, Is.EqualTo(mapIndex));
            lobby.ConfirmMapSelection();
            room.ServerRemoveMemberForTests(999); // The fixture has no transport client to report scene-loaded.
            deadline = Time.realtimeSinceStartup + 30; // late in a full run a large map takes longer to load
            Avatar avatar = null;
            while (avatar == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                avatar = Object.FindFirstObjectByType<Avatar>();
            }
            Assert.That(avatar, Is.Not.Null, "The host's player spawns once the map has loaded.");
            yield return AwaitPlayableMap(mapPath);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(mapPath));
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.Networked));
            Assert.That(avatar.IsOwner, Is.True);
            var map = Object.FindFirstObjectByType<Playground>();
            Assert.That(map.OfflinePlayer, Is.Null);
            AssertLocalCamera(map, avatar.GetComponent<Movement>());
            Assert.That(Facilities.Current, Is.Not.Null);
            var former = new Author(999);
            room.Members.Add(new LobbyMember { ClientId = former.Id, Slot = 1, Color = 1 });
            Assert.That(LobbyPalette.ForAuthor(former), Is.EqualTo(LobbyPalette.ColorOf(1)));
            room.Members.RemoveAt(room.Members.Count - 1);
            Assert.That(LobbyPalette.ForAuthor(former), Is.EqualTo(LobbyPalette.ColorOf(1)),
                "Backflow must keep the original color after disconnection.");
            Assert.That(avatar.GetComponent<AvatarAppearance>().OutfitIndex.Value, Is.EqualTo(outfit));
            Assert.That(avatar.GetComponent<AvatarAppearance>().ColorIndex.Value, Is.EqualTo(2));
            Assert.That(avatar.GetComponent<PlayerAppearance>().OutfitColor, Is.EqualTo(LobbyPalette.ColorOf(2)));
            Assert.That(LobbyPalette.ForAuthor(StoolOutput.AuthorOf(avatar.GetComponent<Movement>())),
                Is.EqualTo(LobbyPalette.ColorOf(2)));
            Assert.That(avatar.GetComponent<AvatarAppearance>().BodyType.Value, Is.EqualTo(PlayerBodyType.Tall));
            var appearance = avatar.GetComponent<PlayerAppearance>();
            Assert.That(appearance.BodyType, Is.EqualTo(PlayerBodyType.Tall));
            if (mapPath == MapCatalog.SpaceScene)
            {
                Assert.IsTrue(MapRules.Current.Space);
                Assert.AreEqual(0, room.Roles.Count);
                Assert.IsNull(Object.FindFirstObjectByType<SpacePracticeRound>());
                Assert.AreEqual(4, map.Spawns.Select(s => s.position).Distinct().Count());
                Assert.That(room.RoundRemaining, Is.InRange(0d, 6d));
                var pilot = avatar.GetComponent<Movement>();
                var spaceNeeds = pilot.GetComponent<SpacePracticeNeeds>();
                var bodyNeeds = pilot.GetComponent<PlayerNeeds>();
                Assert.NotNull(Object.FindFirstObjectByType<VersusHud>());
                Assert.Greater(spaceNeeds.Bladder, 0);
                Assert.IsTrue(bodyNeeds.Ticking);
                spaceNeeds.Advance((100 - spaceNeeds.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100);
                spaceNeeds.Advance(9.9f);
                Assert.AreEqual(100, spaceNeeds.Health);
                spaceNeeds.Advance(.11f);
                Assert.AreEqual(90, spaceNeeds.Health);
                Assert.AreEqual(0, spaceNeeds.Bladder);
                var start = pilot.transform.position;
                pilot.MoveZeroGravity(Vector2.zero, 1, .1f);
                Assert.Greater(pilot.transform.position.y, start.y);
                var context = new InteractionContext(pilot, avatar.OwnerClientId, true, null);
                var rail = Object.FindFirstObjectByType<SpaceHandrail>();
                yield return Teleport(pilot, rail.AimPoint - (pilot.ViewOrigin - pilot.transform.position));
                Assert.IsTrue(rail.Perform(context));
                var flight = pilot.GetComponent<SpaceHandrailFlight>();
                flight.ChargeFor(1);
                flight.Launch();
                Assert.IsTrue(flight.Flying);
                flight.Stop();
                var door = Object.FindFirstObjectByType<CabinDoorTransit>();
                yield return Teleport(pilot, door.AimPoint - (pilot.ViewOrigin - pilot.transform.position));
                Assert.IsTrue(door.Perform(context));
                Assert.That(Vector3.Distance(pilot.transform.position, door.Inside.position) < .01f ||
                    Vector3.Distance(pilot.transform.position, door.Outside.position) < .01f);
                var capsule = GameObject.Find("Toilet capsules").GetComponentInChildren<Door>();
                var shell = capsule.GetComponentsInChildren<MeshCollider>().First(c => c.name.StartsWith("Capsule_HollowShell"));
                var approach = Vector3.ProjectOnPlane(capsule.AimPoint - shell.bounds.center, Vector3.up).normalized;
                var point = capsule.AimPoint + approach * .85f;
                point.y = capsule.transform.position.y + .4f;
                yield return Teleport(pilot, point);
                TestAim.AimAt(pilot, capsule);
                Assert.IsTrue(pilot.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract());
                yield return null;
                Assert.IsTrue(capsule.IsOpen);
                yield return Teleport(pilot, shell.bounds.center - (pilot.ViewOrigin - pilot.transform.position));
                Assert.IsTrue(spaceNeeds.InsideCapsule());
                Transit.Full(pilot);
                bodyNeeds.Advance(5.1f);
                Assert.AreEqual(0, bodyNeeds.Bowel);
                Assert.AreEqual(90, spaceNeeds.Health);
                deadline = Time.realtimeSinceStartup + 10;
                while (!Facilities.Current.Result.Ended && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.AreEqual(SpaceOutcome.Survived, Facilities.Current.Result.Outcome);
                Assert.AreEqual(room.Members.Count, room.Results.Count);
                Assert.That(Standings.Summary(), Does.Contain("m²"));
                Assert.IsTrue(pilot.Immobile);
                deadline = Time.realtimeSinceStartup + 12;
                while (SceneManager.GetActiveScene().path != ScenePath && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.AreEqual(ScenePath, SceneManager.GetActiveScene().path);
                Assert.AreEqual(LobbyPhase.Waiting, room.Phase.Value);
                yield break;
            }
            Assert.That(room.Roles, Has.Count.EqualTo(1), "Host publishes a role entry.");
            Assert.That(RoleRegistry.Of(avatar.GetComponent<Movement>()), Is.EqualTo(room.Roles[0].Role), "Host applies the published role locally.");
            Assert.That(RendererColor(appearance), Is.EqualTo(LobbyPalette.ColorOf(2)));
            Assert.That(NetworkManager.Singleton, Is.SameAs(Session.Instance.Manager), "The map's own Network object yields to the Lobby's.");
            if (mapPath == "Assets/Scenes/Map1.unity")
            {
                var passage = Object.FindObjectsByType<VentPassage>(FindObjectsSortMode.None).First();
                var movement = avatar.GetComponent<Movement>();
                var spawn = movement.transform.position;
                yield return Teleport(movement, passage.transform.TransformPoint(new Vector3(-.25f, .015f, 0)));
                movement.Move(Vector2.zero, .02f);
                Assert.That(avatar.SharedPosture.Value, Is.EqualTo(PostureState.Crawling));
                yield return Teleport(movement, spawn);
                movement.Move(Vector2.zero, .02f);
                Assert.That(avatar.SharedPosture.Value, Is.EqualTo(PostureState.Standing));
            }


            // The global round clock and the needs start once everyone is on the map.
            Assert.That(room.RoundRemaining, Is.InRange(0, MapRules.Current.Palace ? PalaceRound.Duration : Match.RoundSeconds + MatchRules.CleanupSeconds + MatchRules.RevealSeconds));
            if (repairFaucet)
            {
                var movement=avatar.GetComponent<Movement>();
                var sync=avatar.GetComponent<DoorSync>();
                var faucet=Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).First(p=>p.name=="FaucetPoint" && p.AffectedSink.transform.parent.name=="WC");
                faucet.Plumbing.ValveOpen=false;
                Assert.That(faucet.Break(),Is.True);
                var wrench=Object.FindFirstObjectByType<Wrench>();
                var cabinet=wrench.PickupContainer;
                var approach=cabinet.transform.TransformPoint(new Vector3(0,0,.85f));approach.y=1.84f;
                yield return Teleport(movement,approach);
                Assert.That(wrench.CanPickup(movement),Is.False);
                Assert.That(sync.RequestInteract(cabinet),Is.True);yield return new WaitForSeconds(.6f);
                Assert.That(cabinet.IsOpen,Is.True);
                Assert.That(Facilities.Current.TryGetShared(cabinet,0,out var cabinetState),Is.True);Assert.That(cabinetState.State,Is.EqualTo(1));
                Assert.That(sync.GetComponent<ItemSync>().RequestPickup(wrench),Is.True);yield return null;
                Assert.That(wrench.PickedUpBy,Is.EqualTo(movement));
                var repairFeet=faucet.AimPoint+Vector3.forward*.7f-Vector3.up*Movement.StandingEyeHeight;repairFeet.y=Mathf.Max(1.84f,repairFeet.y);
                yield return Teleport(movement,repairFeet);
                Assert.That(sync.RequestInteract(faucet),Is.True);yield return null;
                Assert.That(faucet.State,Is.EqualTo(RepairState.Repairing));
                Assert.That(faucet.Repairer,Is.EqualTo(avatar.OwnerClientId+1));
                Assert.That(sync.RequestInteract(faucet),Is.True);yield return null;
                float repairDeadline=Time.realtimeSinceStartup+8;
                while(faucet.State==RepairState.Repairing && Time.realtimeSinceStartup<repairDeadline)yield return null;
                Assert.That(faucet.State,Is.EqualTo(RepairState.Normal));
                yield return new WaitForSeconds(.2f);
                Assert.That(Facilities.Current.TryGetShared(faucet,0,out var repairEntry),Is.True);
                Assert.That(repairEntry.State,Is.EqualTo((ushort)RepairState.Normal));
                Assert.That(Facilities.Current.TryGetShared(faucet,2,out var countEntry),Is.True);
                Assert.That(countEntry.State,Is.EqualTo(1));
            }
            if(propActions)
            {
                var movement=avatar.GetComponent<Movement>();var sync=avatar.GetComponent<DoorSync>();
                var seat=Object.FindObjectsByType<FurnitureSeat>(FindObjectsSortMode.None).First(s=>s.name=="Armchair");
                var point=seat.Anchor.position+seat.transform.forward*1.1f;point.y=1.84f;
                yield return Teleport(movement,point);
                Assert.That(sync.RequestInteract(seat),Is.True);yield return new WaitForSeconds(.9f);
                Assert.That(seat.Occupant,Is.SameAs(movement));Assert.That(avatar.SharedPosture.Value,Is.EqualTo(PostureState.Seated));
                Assert.That(Facilities.Current.TryGetShared(seat,0,out var occupancy),Is.True);Assert.That(occupancy.Owner,Is.EqualTo(avatar.OwnerClientId+1));
                Assert.That(sync.RequestInteract(seat),Is.True);yield return new WaitForSeconds(.8f);
                Assert.That(seat.Occupant,Is.Null);Assert.That(avatar.SharedPosture.Value,Is.EqualTo(PostureState.Standing));
                var gaitInput=avatar.GetComponent<NatureCalls.Input.PlayerInput>();gaitInput.enabled=false;
                float gaitUntil=Time.time+2;
                while(Time.time<gaitUntil){sync.GetComponent<GaitSync>().ReportGait(-1,true,false);yield return null;}
                var gait=movement.GetComponent<Gait>();Assert.That(gait.Falling,Is.False,"Long hold alone never falls.");
                sync.GetComponent<GaitSync>().ReportGait(0,true,true);yield return new WaitForSeconds(.8f);
                // Keep the intended 0.30 / 0.70 s cadence when rendering takes longer than a press.
                var originalStep = Time.captureDeltaTime;
                Time.captureDeltaTime = .02f;
                try
                {
                    for(int step=0;step<7;step++)
                    {
                        int side=step%2==0?1:-1;
                        var sender = sync.GetComponent<GaitSync>();
                        for (int frame = 0; frame < (step % 2 == 0 ? 15 : 35); frame++)
                        {
                            sender.ReportGait(frame < 3 ? side : frame < 10 ? side * 2 : 0, true, frame >= 10);
                            yield return null;
                        }
                    }
                }
                finally { Time.captureDeltaTime = originalStep; }
                Assert.That(gait.Falling,Is.False,"Unequal walking intervals never trigger a server fall.");
                Assert.That(gait.Balance,Is.Zero);
                Assert.That(sync.RequestInteract(seat),Is.True);yield return new WaitForSeconds(.9f);
                Assert.That(seat.Occupant,Is.SameAs(movement),"Walking cadence must not block interaction.");
                Assert.That(sync.RequestInteract(seat),Is.True);yield return new WaitForSeconds(.8f);
                Assert.That(seat.Occupant,Is.Null);
                gaitInput.enabled=true;
                // The dining and salon cabinets require a key. Exercise ordinary opening here.
                var cabinet=Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None)
                    .Single(c=>c.name=="Cabinet" && c.transform.parent.name=="Bathroom");
                Assert.That(cabinet.Locked,Is.False);
                Assert.That(cabinet.IsOpen,Is.False);
                point=cabinet.transform.position+cabinet.transform.forward*.8f;point.y=1.84f;yield return Teleport(movement,point);
                Assert.That(sync.RequestInteract(cabinet),Is.True,"Bathroom cabinet request");
                yield return new WaitForSeconds(.5f);
                Assert.That(cabinet.IsOpen,Is.True,"Bathroom cabinet server state");
                Assert.That(Facilities.Current.TryGetShared(cabinet,0,out var doorValue),Is.True);Assert.That(doorValue.State,Is.EqualTo(1));
                var flower=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                    .Single(p=>p.name=="Flowers" && p.transform.parent.name=="Bathroom");
                point=flower.transform.position+cabinet.transform.forward*.8f;point.y=1.84f;yield return Teleport(movement,point);
                Assert.That(sync.GetComponent<ItemSync>().RequestPickup(flower),Is.True);yield return null;yield return null;
                Assert.That(flower.PickedUpBy,Is.SameAs(movement));Assert.That(flower.GetComponent<HeldItemVisual>().Visual,Is.Not.Null);
                yield return Teleport(movement,new Vector3(0,1.84f,12));
                movement.LookAt(new Vector3(0,2.4f,16));
                var handSync = sync.GetComponent<ItemSync>();
                Assert.That(handSync.RequestPickup(flower), Is.False, "Already carried");
                Assert.That(handSync.RequestDrop(flower, movement.ViewOrigin + Vector3.forward * 5f, Vector3.zero), Is.True);
                yield return null;
                Assert.That(flower.PickedUpBy, Is.SameAs(movement), "Server rejection restores prediction");
                Assert.That(sync.GetComponent<ItemSync>().RequestDrop(flower,movement.transform.position+Vector3.up+Vector3.forward*.6f,Vector3.forward*2+Vector3.up),Is.True);
                yield return null;yield return null;
                Assert.That(flower.IsPickedUp,Is.False);
                Assert.That(Enumerable.Range(0,Facilities.Current.SharedItems.Count).Any(i=>Facilities.Current.SharedItems[i].Mode==ItemSnapshot.Flying && Facilities.Current.SharedItems[i].Simulator==0),Is.True,"Hand-release flight is published by the authority.");
                var bucket=Object.FindFirstObjectByType<Bucket>();
                point=bucket.transform.position+Vector3.forward*.6f;point.y=1.84f;
                yield return Teleport(movement,point);
                Assert.That(sync.GetComponent<ItemSync>().RequestPickup(bucket),Is.True);yield return null;yield return null;
                Assert.That(bucket.PickedUpBy,Is.SameAs(movement));
                yield return Teleport(movement,new Vector3(0,1.84f,12));
                movement.LookAt(new Vector3(0,2.4f,16));
                bucket.SetFilled(true); // Filled-water fixture; selection is validated by the real RPC.
                var waterSink=Object.FindObjectsByType<Sink>(FindObjectsSortMode.None).First(s=>!s.IsBroken);
                point=waterSink.transform.position+waterSink.transform.forward*.65f;point.y=1.84f;
                yield return Teleport(movement,point);
                if(waterSink.SupplySwitch!=null && !waterSink.SupplySwitch.IsOn){sync.RequestInteract(waterSink.SupplySwitch);yield return null;yield return null;}
                bucket.SetFilled(false);
                for(int fill=0;fill<6;fill++){sync.GetComponent<WaterSync>().RequestWater(waterSink,1);yield return new WaitForSeconds(.1f);}
                sync.GetComponent<WaterSync>().RequestWater(waterSink,2);yield return null;
                float stoppedWater=bucket.WaterLitres;
                Assert.That(stoppedWater,Is.InRange(.35f,.85f));
                yield return new WaitForSeconds(.4f);
                Assert.That(bucket.WaterLitres,Is.EqualTo(stoppedWater).Within(.02f),"Cancel stops authority-side filling and retains partial water.");
                bucket.SetFilled(true);
                yield return Teleport(movement,new Vector3(0,1.84f,12));movement.LookAt(new Vector3(0,2.4f,16));
                int messCount=Facilities.Current.SharedMesses.Count;
                Assert.That(sync.GetComponent<WaterSync>().RequestPourBucket(bucket,movement.transform.position+Vector3.forward*4),Is.True);
                yield return null;yield return null;
                Assert.That(bucket.HasWater,Is.True,"The server rejects an unreachable selected surface.");
                Assert.That(Facilities.Current.SharedMesses.Count,Is.EqualTo(messCount));
                var selectedGround=movement.transform.position+Vector3.forward*.75f;
                Assert.That(sync.GetComponent<WaterSync>().RequestPourBucket(bucket,selectedGround),Is.True);yield return null;yield return null;
                Assert.That(bucket.WaterLitres,Is.EqualTo(2).Within(.01f));
                Assert.That(Facilities.Current.SharedMesses.Count,Is.EqualTo(messCount+1));
                Assert.That(Vector3.Distance(Facilities.Current.SharedMesses[messCount].Position,selectedGround),Is.LessThan(.12f));
                int dirty=Facilities.Current.AddMess(MessKind.Backflow,selectedGround);
                bucket.SetFilled(true);
                Assert.That(sync.GetComponent<WaterSync>().RequestPourBucket(bucket,selectedGround),Is.True);yield return null;yield return null;
                Assert.That(Facilities.Current.SharedMesses[dirty].Rinsed,Is.True,"Prewash state is shared, without removing the spill.");
                Assert.That(Facilities.Current.SharedMesses[dirty].Kind,Is.EqualTo(MessKind.Backflow));
                Assert.That(sync.GetComponent<ItemSync>().RequestDrop(bucket,movement.transform.position+Vector3.up+Vector3.forward*.6f),Is.True);
                yield return null;yield return null;
                var reliefInput=avatar.GetComponent<NatureCalls.Input.PlayerInput>();
                reliefInput.enabled=false;
                var toilet=Object.FindFirstObjectByType<Toilet>();
                var aligned=toilet.TargetCenter+Vector3.forward*NeedsRules.ButtOffset;aligned.y=1.84f;
                avatar.GetComponent<Posture>().Set(PostureState.Squatting);
                yield return Teleport(movement,aligned);movement.LookAt(aligned+Vector3.forward*10+Vector3.up);
                Assert.That(sync.GetComponent<ToiletingSync>().RequestSeat(toilet),Is.True);yield return null;yield return null;
                Assert.That(toilet.Occupant,Is.Null,"The server refuses a Palace start without a seat.");
                var front=toilet.TargetCenter+toilet.SittingRotation*Vector3.forward*.8f;front.y=1.84f;
                avatar.GetComponent<Posture>().Set(PostureState.Standing);
                yield return Teleport(movement,front);movement.LookAt(toilet.TargetCenter);
                Assert.That(sync.GetComponent<ToiletingSync>().RequestSit(toilet,false),Is.True);
                yield return new WaitForSeconds(.9f);
                Assert.That(toilet.Seated,Is.True);Assert.That(toilet.Occupant,Is.SameAs(movement));
                Assert.That(Facilities.Current.TryGetShared(toilet,9,out var seatState),Is.True);Assert.That(seatState.State,Is.EqualTo(1));
                
                reliefInput.CaptureMouse=false;reliefInput.enabled=true;
                Transit.Ready(movement);
                Assert.That(sync.GetComponent<ToiletingSync>().RequestSeat(toilet),Is.True);yield return null;yield return null;
                Assert.That(toilet.Occupant,Is.SameAs(movement));
                Assert.That(reliefInput.IsToileting,Is.True);
                sync.GetComponent<ToiletingSync>().ReportResult(1,aligned);yield return null;
                Assert.That(toilet.BowlStools,Is.Zero,"An early completion report is rejected.");
                Assert.That(reliefInput.ReleaseDuration, Is.EqualTo(5f).Within(.01f));
                yield return new WaitForSeconds(reliefInput.ReleaseDuration + .2f);
                Assert.That(toilet.Occupant,Is.SameAs(movement),"Relief does not release a seated player.");
                Assert.That(toilet.BowlStools,Is.EqualTo(1));
                var reliefNeeds=avatar.GetComponent<PlayerNeeds>();
                Assert.That(reliefNeeds.PaperRequired,Is.InRange(2,3));
                reliefInput.enabled=false;
                Assert.That(sync.GetComponent<ToiletingSync>().RequestSit(toilet,true),Is.True);yield return new WaitForSeconds(.8f);
                Assert.That(toilet.IsOccupied,Is.False);Assert.That(movement.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing));
                var paper=Object.FindFirstObjectByType<PaperRoll>();
                point=paper.transform.position+Vector3.forward*.5f;point.y=1.84f;
                yield return Teleport(movement,point);
                Assert.That(sync.GetComponent<ItemSync>().RequestPickup(paper),Is.True);yield return null;yield return null;
                yield return Teleport(movement,aligned);
                int originalPaper=paper.RemainingUses;
                Assert.That(originalPaper,Is.EqualTo(12));
                IEnumerator HoldPaper(float seconds)
                {
                    float until=Time.time+seconds;
                    while(Time.time<until){sync.GetComponent<ToiletingSync>().RequestAutoWipe(true);yield return new WaitForSeconds(.1f);}
                }
                sync.GetComponent<ToiletingSync>().RequestWipe(true);sync.GetComponent<ToiletingSync>().RequestWipe(true);yield return null;yield return null;
                Assert.That(paper.RemainingUses,Is.EqualTo(originalPaper),"The old instant wipe RPC cannot bypass Palace hold timing.");
                sync.GetComponent<ToiletingSync>().RequestAutoWipe(true);yield return new WaitForSeconds(.9f);
                Assert.That(paper.RemainingUses,Is.EqualTo(originalPaper),"A missing heartbeat cancels before a whole wipe completes.");
                yield return HoldPaper(.4f);sync.GetComponent<ToiletingSync>().RequestAutoWipe(false);yield return null;
                Assert.That(paper.RemainingUses,Is.EqualTo(originalPaper));
                yield return HoldPaper(.5f);
                Assert.That(paper.RemainingUses,Is.EqualTo(originalPaper),"A new press starts from zero.");
                yield return HoldPaper(.4f);sync.GetComponent<ToiletingSync>().RequestAutoWipe(false);yield return null;
                Assert.That(paper.RemainingUses,Is.EqualTo(originalPaper-1));
                float wipeDeadline=Time.time+4;
                while(reliefNeeds.Unwiped && Time.time<wipeDeadline){sync.GetComponent<ToiletingSync>().RequestAutoWipe(true);yield return new WaitForSeconds(.1f);}
                sync.GetComponent<ToiletingSync>().RequestAutoWipe(false);yield return null;
                Assert.That(reliefNeeds.Unwiped,Is.False);
                Assert.That(Facilities.Current.TryGetShared(toilet,1,out var bowlPaper),Is.True);
                Assert.That(bowlPaper.State,Is.EqualTo(originalPaper-paper.RemainingUses));
                var flush=Object.FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None).Single(f=>f.Toilet==toilet);
                point=flush.AimPoint+toilet.transform.forward*.55f;point.y=1.84f;yield return Teleport(movement,point);
                Assert.That(sync.RequestInteract(flush),Is.True);yield return null;yield return null;
                Assert.That(toilet.BowlPaper,Is.Zero);Assert.That(toilet.BowlStools,Is.Zero);
                toilet.Water.Tank=6;toilet.Water.Pollution=100;
                toilet.AddBlockage(100);
                for(int charge=0;charge<11;charge++){sync.GetComponent<WaterSync>().RequestWater(flush,1);yield return new WaitForSeconds(.1f);}
                sync.GetComponent<WaterSync>().RequestWater(flush,0);yield return null;yield return null;
                Assert.That(toilet.Water.Load,Is.EqualTo(40));
                Assert.That(Facilities.Current.TryGetShared(toilet,4,out var loadState),Is.True);Assert.That(loadState.State,Is.EqualTo(4000));
                Assert.That(toilet.StrongFlushSerial,Is.GreaterThan(0));
            }
            yield return null;
            if (MapRules.Current.Versus) Assert.That(ClockLabel().enabled, Is.True, "The map HUD shows the round clock.");
            else Assert.That(Object.FindFirstObjectByType<PalaceRoundView>(),Is.Not.Null);
            var needs = avatar.GetComponent<PlayerNeeds>();
            Assert.That(needs.Ticking, Is.True, "The host runs every player's needs.");
            Assert.That(needs.Urgency, Is.EqualTo(Mathf.Min(100, needs.Transit.Urge)));

            // Reaching a need threshold no longer ends an versus match.
            needs.ApplyShared(NatureCalls.Core.NeedsRules.UrgencyMax, 0);
            yield return new WaitForSeconds(.2f);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(mapPath), "A threshold does not end the versus match.");
            Assert.That(room.VersusPhase.Value, Is.EqualTo(MatchPhase.Playing));
            if (MapRules.Current.Palace)
            {
                var round=PalaceRound.Current;
                Assert.That(round.IsAuthority,Is.True);
                Assert.That(MatchDirector.EventSerial,Is.Zero);
                Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Playing));
                Assert.That(Object.FindFirstObjectByType<NatureCalls.Tasks.PalaceTaskView>(),Is.Not.Null);
                round.Advance(5);Facilities.Current.PublishShared();
                Assert.That(Facilities.Current.TryGetShared(round,1,out var elapsed),Is.True);Assert.That(elapsed.State,Is.GreaterThanOrEqualTo(50));
                Assert.That(round.SharedEntryCount, Is.EqualTo(2));
                round.Advance(PalaceRound.Duration);
                Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Succeeded));
                yield return null;room.ReturnFromPalace();
                deadline=Time.realtimeSinceStartup+4;
                while(SceneManager.GetActiveScene().path!=ScenePath && Time.realtimeSinceStartup<deadline)yield return null;
                Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(ScenePath));Assert.That(room.Phase.Value,Is.EqualTo(LobbyPhase.Waiting));yield break;
            }
            // Force the shortened match end, then observe Ended before the 8-second settlement hold.
            LobbyRoom.SettlementDurationSeconds = 0;
            room.EndForTests(MatchWinner.Individual);
            deadline = Time.realtimeSinceStartup + 3;
            while (room.VersusPhase.Value != MatchPhase.Ended && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(room.VersusPhase.Value, Is.EqualTo(MatchPhase.Ended));
            deadline = Time.realtimeSinceStartup + 3;
            while (SceneManager.GetActiveScene().path != ScenePath && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath));
            Assert.That(room.Phase.Value, Is.EqualTo(LobbyPhase.Waiting));
        }

        [UnityTest]
        public IEnumerator OfflineRoundEndsInTheDressingRoomWhenTimeIsUp()
        {
            lobby.OpenLobby();
            lobby.StartOffline();
            ShortenRound(Resources.FindObjectsOfTypeAll<MapCatalog>()[0], 1);
            Match.CleanupDurationSeconds = 0;
            Match.SettlementDurationSeconds = 0;
            lobby.ChooseMap(0);
            Assert.That(lobby.AwaitingMapConfirmation, Is.True);
            lobby.ConfirmMapSelection();
            yield return AwaitPlayableMap("Assets/Scenes/Playground.unity");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo("Assets/Scenes/Playground.unity"));
            float deadline = Time.realtimeSinceStartup + 5;
            while (SceneManager.GetActiveScene().path != ScenePath && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath));
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
        }

        private void ShortenRound(MapCatalog catalog, float seconds, int index = 0)
        {
            timedCatalog = catalog;
            timedMapIndex = index;
            savedRoundSeconds = catalog[index].RoundSeconds;
            catalog[index].RoundSeconds = seconds;
        }

        private static void AssertLocalCamera(Playground map, Movement player)
        {
            // Mirrors render to textures and are separate from the player's screen output.
            var screenCameras = UnityEngine.Camera.allCameras
                .Where(camera => camera.isActiveAndEnabled && camera.targetTexture == null).ToArray();
            Assert.That(screenCameras, Has.Length.EqualTo(1), "Only one camera renders to the player's screen.");
            Assert.That(screenCameras[0], Is.SameAs(map.Camera.Output));
            Assert.That(map.Camera.Target, Is.SameAs(player), "The screen camera follows the local player.");
        }

        private static UnityEngine.UI.Text ClockLabel()
        {
            var clock = Object.FindFirstObjectByType<MatchClock>();
            Assert.That(clock, Is.Not.Null, "The map HUD has a round clock.");
            return clock.transform.Find("MatchClock").GetComponent<UnityEngine.UI.Text>();
        }

        private static void AimAt(Movement player, Component target)
        {
            var interactable = target as NatureCalls.Facility.IInteractable;
            if (interactable != null) { LookAt(player, interactable.AimPoint); return; }
            var colliders = target.GetComponentsInChildren<Collider>();
            var bounds = colliders.Length > 0 ? colliders[0].bounds : new Bounds(target.transform.position, Vector3.zero);
            for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);
            LookAt(player, bounds.center);
        }
        private static void LookAt(Movement player, Vector3 target)
        {
            var angles = Quaternion.LookRotation(target - player.transform.position - Vector3.up * 1.65f).eulerAngles;
            player.Look(new Vector2(Mathf.DeltaAngle(player.transform.eulerAngles.y, angles.y) / player.Sensitivity,
                -Mathf.DeltaAngle(player.Pitch, angles.x) / player.Sensitivity));
        }

        private static IEnumerator AwaitPlayableMap(string path)
        {
            float deadline = Time.realtimeSinceStartup + 40; // a busy machine loads Palace slowly
            while (Time.realtimeSinceStartup < deadline)
            {
                var map = Object.FindFirstObjectByType<Playground>();
                if (SceneManager.GetActiveScene().path == path && map != null && map.Camera.Target != null &&
                    map.Camera.Target.Controlled && Object.FindFirstObjectByType<DepartureFade>() == null) yield break;
                yield return null;
            }
            Assert.Fail("The destination map and local controls did not become ready: " + path);
        }

        private static IEnumerator Teleport(Movement player, Vector3 position)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            controller.enabled = true;
            yield return null;
        }

        private static Color RendererColor(PlayerAppearance appearance)
        {
            var block = new MaterialPropertyBlock();
            appearance.OutfitRenderer.GetPropertyBlock(block, 1);
            return block.GetColor("_BaseColor");
        }
    }
}
