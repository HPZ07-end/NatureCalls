#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using NatureCalls.Player;
using NatureCalls.Facility;

namespace NatureCalls.Network
{
    // Explicit development-build probe only. No test controller exists in normal play or release builds.
    public sealed class Probe : MonoBehaviour
    {
        private const string PlaygroundScene = "Assets/Scenes/Playground.unity";
        [Serializable]
        private sealed class Report
        {
            public string role, status, error;
            public float localDistance, remoteDistance;
            public int localColor, remoteColor;
            public Vector3 localSpawn, remoteSpawn;
            public bool twoPlayers, ownership, singleCamera, independentCamera, remoteMoved,
                remoteRotated, remoteSquatted, remoteStoodAgain, remoteVisible, distinctSpawns, cleanup;
            public bool hostFacilities, clientFacilities;
            public int alert, wall, rubble;
        }
        private string reportPath;
        private Report report;
        private bool finished;
        private Session session;
        private static string Argument(string key)
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "";
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-m1-probe")) return;
            var probe = new GameObject("Explicit multiplayer verification").AddComponent<Probe>();
            DontDestroyOnLoad(probe.gameObject);
            probe.reportPath = Argument("-m1-report");
            probe.report = new Report { role = Argument("-m1-role"), status = "running" };
        }
        private IEnumerator Start()
        {
            yield return null;
            if (Environment.GetCommandLineArgs().Contains("-prison-probe"))
            {
                yield return PrisonProbe();
                yield break;
            }
            // The build opens on the DressingRoom; the probe exercises direct play on the Playground map.
            if (SceneManager.GetActiveScene().path != PlaygroundScene)
            {
                SceneManager.LoadScene(PlaygroundScene, LoadSceneMode.Single);
                yield return null;
                yield return null;
            }
            session = Session.Instance;
            if (session == null || string.IsNullOrEmpty(reportPath)) { Finish("Missing probe arguments or Session."); yield break; }
            if (ushort.TryParse(Argument("-m1-port"), out var port)) session.Port = port;
            if (!session.StartDirect(report.role == "host")) { Finish(session.Status); yield break; }
            float deadline = Time.realtimeSinceStartup + 40;
            Avatar[] avatars;
            do
            {
                avatars = FindObjectsByType<Avatar>(FindObjectsSortMode.None).Where(a => a.IsSpawned).ToArray();
                if (avatars.Length == 2) break;
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
            if (avatars.Length != 2) { Finish("Two network players did not spawn: " + session.Status); yield break; }
            report.twoPlayers = true;
            var own = avatars.SingleOrDefault(a => a.IsOwner);
            var peer = avatars.SingleOrDefault(a => !a.IsOwner);
            if (own == null || peer == null) { Finish("Ownership did not identify one local and one remote player."); yield break; }
            // Server-assigned NetworkVariables may arrive on the next network tick.
            deadline = Time.realtimeSinceStartup + 2;
            while ((own.GetComponent<AvatarAppearance>().ColorIndex.Value == peer.GetComponent<AvatarAppearance>().ColorIndex.Value || Vector3.Distance(own.transform.position, peer.transform.position) <= 1) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            var movement = own.GetComponent<Movement>();
            var posture = own.GetComponent<Posture>();
            own.GetComponent<NatureCalls.Input.PlayerInput>().enabled = false; // Deterministic input drives the same public abilities.
            report.ownership = movement.Controlled && !peer.GetComponent<Movement>().Controlled &&
                !peer.GetComponent<NatureCalls.Input.PlayerInput>().enabled;
            report.singleCamera = ScreenCameras() == 1 && session.World.Camera.Target == movement;
            Vector3 ownStart = own.transform.position;
            Vector3 peerStart = peer.transform.position;
            report.localColor = own.GetComponent<AvatarAppearance>().ColorIndex.Value;
            report.remoteColor = peer.GetComponent<AvatarAppearance>().ColorIndex.Value;
            report.localSpawn = ownStart;
            report.remoteSpawn = peerStart;
            Quaternion peerRotation = peer.transform.rotation;
            report.distinctSpawns = Vector3.Distance(own.transform.position, peer.transform.position) > 1 && own.GetComponent<AvatarAppearance>().ColorIndex.Value != peer.GetComponent<AvatarAppearance>().ColorIndex.Value;
            report.remoteVisible = true;
            bool turned = false;
            float started = Time.realtimeSinceStartup;
            bool captured = false;
            while (Time.realtimeSinceStartup - started < 18)
            {
                float elapsed = Time.realtimeSinceStartup - started;
                if (!turned && elapsed > 3.2f)
                {
                    movement.Look(new Vector2(report.role == "host" ? 250 : -350, 0));
                    turned = true;
                }
                // Allow both processes to finish initial scene/shader work before motion.
                if (elapsed >= 3 && elapsed < 6) movement.Move(Vector2.right * .25f, Time.unscaledDeltaTime);
                else movement.Move(Vector2.zero, Time.unscaledDeltaTime);
                float squatAt = report.role == "host" ? 7 : 10;
                posture.Set(elapsed >= squatAt && elapsed < squatAt + 2 ? PostureState.Squatting : PostureState.Standing);
                if (peer != null && peer.IsSpawned)
                {
                    report.localDistance = Mathf.Max(report.localDistance, Vector3.Distance(ownStart, own.transform.position));
                    report.remoteDistance = Mathf.Max(report.remoteDistance, Vector3.Distance(peerStart, peer.transform.position));
                    report.remoteMoved |= report.remoteDistance > .25f;
                    report.remoteRotated |= Quaternion.Angle(peerRotation, peer.transform.rotation) > 5;
                    report.remoteSquatted |= peer.GetComponent<Posture>().IsSquatting;
                    report.remoteStoodAgain |= report.remoteSquatted && !peer.GetComponent<Posture>().IsSquatting;
                    if (peer.GetComponent<Posture>().IsSquatting && !posture.IsSquatting)
                        report.independentCamera |= session.World.Camera.Target == movement &&
                            session.World.Camera.FirstPerson.Priority.Value > session.World.Camera.ThirdPerson.Priority.Value;
                    report.ownership &= !peer.GetComponent<Movement>().Controlled;
                    report.remoteVisible &= peer.GetComponent<Movement>().Body.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff);
                    report.singleCamera &= ScreenCameras() == 1 && session.World.Camera.Target == movement;
                    if (!captured && elapsed > 16)
                    {
                        var direction = peer.transform.position - own.transform.position;
                        float yaw = Vector3.SignedAngle(own.transform.forward, direction, Vector3.up);
                        movement.Look(new Vector2(yaw / movement.Sensitivity, 0));
                        captured = true;
                    }
                    if (elapsed > 17 && !File.Exists(reportPath + ".png")) Capture(session.World.Camera.Output, reportPath + ".png");
                }
                else if (report.role == "host")
                {
                    report.cleanup = session.Manager.ConnectedClients.Count == 1 &&
                        FindObjectsByType<Avatar>(FindObjectsSortMode.None).Count(a => a.IsSpawned) == 1;
                    if (report.cleanup) break;
                }
                yield return null;
            }
            yield return VerifyFacilities(own);
            if (finished) yield break;
            if (report.role == "host")
            {
                deadline = Time.realtimeSinceStartup + 10;
                while (peer != null && peer.IsSpawned && Time.realtimeSinceStartup < deadline) yield return null;
                report.cleanup = session.Manager.ConnectedClients.Count == 1 &&
                    FindObjectsByType<Avatar>(FindObjectsSortMode.None).Count(a => a.IsSpawned) == 1;
            }
            if (report.role == "client")
            {
                var leaving = session.LeaveAsync();
                while (!leaving.IsCompleted) yield return null;
                float cleanupDeadline = Time.realtimeSinceStartup + 5;
                while (FindObjectsByType<Avatar>(FindObjectsSortMode.None).Length != 0 && Time.realtimeSinceStartup < cleanupDeadline) yield return null;
                report.cleanup = !session.Manager.IsListening && session.World.Camera.Target == null &&
                    FindObjectsByType<Avatar>(FindObjectsSortMode.None).Length == 0;
            }
            bool passed = report.localDistance > .25f && report.twoPlayers && report.ownership && report.singleCamera && report.independentCamera &&
                report.remoteMoved && report.remoteRotated && report.remoteSquatted && report.remoteStoodAgain && report.remoteVisible && report.distinctSpawns &&
                report.hostFacilities && report.clientFacilities && report.cleanup;
            Finish(passed ? "" : "One or more multiplayer assertions failed; inspect report fields.");
        }

        // Files coordinate the two local test processes only. All facility state changes use
        // the production request/RPC path; both processes independently inspect their scene.
        private IEnumerator VerifyFacilities(Avatar own)
        {
            var door = FindObjectsByType<StallDoor>(FindObjectsSortMode.None).OrderBy(d => ScenePath(d.transform), StringComparer.Ordinal).FirstOrDefault();
            var roll = FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).OrderBy(r => ScenePath(r.transform), StringComparer.Ordinal).FirstOrDefault();
            if (door == null || roll == null) { Finish("Missing door or paper roll for facility verification."); yield break; }
            var movement = own.GetComponent<Movement>();
            var controller = own.GetComponent<CharacterController>();
            if (session.Manager.IsServer) foreach (var state in FindObjectsByType<NeedsSync>(FindObjectsSortMode.None)) state.BeginNeeds();
            own.GetComponent<Posture>().Set(PostureState.Standing);
            foreach (var actor in new[] { "host", "client" })
            {
                bool acting = actor == report.role;
                var carrier = FindObjectsByType<Avatar>(FindObjectsSortMode.None)
                    .Single(a => a.IsSpawned && (a.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId) == (actor == "host"));
                // Keep the controller disabled while positioning this explicit test actor;
                // otherwise a collision may move it out of interaction range before the RPC.
                if (acting)
                {
                    controller.enabled = false;
                    var position = door.DoorColliderPivot.position - door.transform.forward * .35f;
                    position.y = door.DoorColliderPivot.position.y;
                    movement.transform.position = position;
                }
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-door-open", acting, () => own.GetComponent<DoorSync>().RequestDoor(door), () => door.State == StallDoorState.Open);
                if (finished) yield break;
                yield return FacilityStep(actor + "-door-close", acting, () => own.GetComponent<DoorSync>().RequestDoor(door), () => door.State == StallDoorState.Closed);
                if (finished) yield break;
                if (acting) movement.transform.position = door.DoorColliderPivot.position + door.transform.forward * .35f;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-door-lock", acting, () => own.GetComponent<DoorSync>().RequestDoor(door), () => door.State == StallDoorState.Locked);
                if (finished) yield break;
                yield return FacilityStep(actor + "-door-unlock", acting, () => own.GetComponent<DoorSync>().RequestDoor(door), () => door.State == StallDoorState.Open);
                if (finished) yield break;
                yield return FacilityStep(actor + "-door-reset", acting, () => own.GetComponent<DoorSync>().RequestDoor(door), () => door.State == StallDoorState.Closed);
                if (finished) yield break;
                if (acting) movement.transform.position = roll.transform.position + Vector3.right * .3f;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-pickup", acting, () => own.GetComponent<ItemSync>().RequestPickup(roll),
                    () => roll.PickedUpBy == carrier.GetComponent<Movement>() &&
                        roll.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled) &&
                        roll.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
                if (finished) yield break;
                // Throw toward the room from an open floor position, independently of the shelf.
                if (acting) movement.transform.position = session.World.Spawns[0].position;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-throw", acting, () => own.GetComponent<ItemSync>().RequestThrow(roll, Vector3.forward),
                    () => !roll.IsPickedUp && roll.GetComponentsInChildren<Renderer>(true).All(r => r.enabled) &&
                        roll.GetComponentsInChildren<Collider>(true).All(c => c.enabled) && roll.GetComponent<Rigidbody>() != null);
                if (finished) yield break;
                // Compare the settled actual scene position in both processes, rather than
                // checking only that a NetworkList field was written on the host.
                yield return new WaitForSecondsRealtime(4);
                var landing = Marker(actor + "-landing");
                if (report.role == "host") File.WriteAllText(landing, JsonUtility.ToJson(roll.transform.position));
                yield return FacilityStep(actor + "-landed", false, null, () => File.Exists(landing) &&
                    Vector3.Distance(roll.transform.position, JsonUtility.FromJson<Vector3>(File.ReadAllText(landing))) < .15f);
                if (finished) yield break;
                var urinal = FindObjectsByType<Urinal>(FindObjectsSortMode.None).OrderBy(u => u.name).First();
                var input = own.GetComponent<Input.PlayerInput>();
                int messIndex = Facilities.Current.SharedMesses.Count;
                input.CaptureMouse = false;
                if (acting) { movement.transform.position = urinal.FrontPosition; input.enabled = true; }
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-urinal", acting, () => input.TryUrinate(), () => urinal.Occupant == carrier.GetComponent<Movement>());
                if (finished) yield break;
                if (acting)
                {
                    float grantDeadline = Time.realtimeSinceStartup + 2;
                    while (input.Phase != Input.PlayerInput.Stage.Urinating && Time.realtimeSinceStartup < grantDeadline) yield return null;
                    if (input.Phase != Input.PlayerInput.Stage.Urinating) { Finish("Urinal grant missing."); yield break; }
                    movement.LookAt(movement.transform.position + movement.transform.right * .8f);
                    if (!input.TryUrinate()) { Finish("Stream rejected."); yield break; }
                }
                yield return FacilityStep(actor + "-puddle", false, null, () => urinal.Occupant == null && Facilities.Current.SharedMesses.Count > messIndex &&
                    Facilities.Current.SharedMesses[messIndex].Kind == Core.MessKind.Puddle && session.World.Messes[messIndex] != null);
                if (finished) yield break;
                input.enabled = false;
                var box = FindFirstObjectByType<Toolbox>();
                if (acting) movement.transform.position = box.transform.position;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-mop-take", acting, () => own.GetComponent<DoorSync>().RequestToolbox(box), () => box.Mop.PickedUpBy == carrier.GetComponent<Movement>());
                if (finished) yield break;
                if (acting)
                {
                    var puddle = session.World.Messes[messIndex].transform.position;
                    puddle.y = movement.transform.position.y;
                    movement.transform.SetPositionAndRotation(puddle, Quaternion.identity);
                    yield return new WaitForSecondsRealtime(.5f);
                    float cleanUntil = Time.realtimeSinceStartup + 3.4f;
                    while (Time.realtimeSinceStartup < cleanUntil)
                    { own.GetComponent<CleaningSync>().RequestClean(messIndex, true); yield return new WaitForSecondsRealtime(.1f); }
                    own.GetComponent<CleaningSync>().RequestClean(-1, false);
                }
                yield return FacilityStep(actor + "-clean", false, null, () => Facilities.Current.SharedMesses[messIndex].Kind == Core.MessKind.None && session.World.Messes[messIndex] == null);
                if (finished) yield break;
                if (acting) movement.transform.position = box.transform.position;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-mop-return", acting, () => own.GetComponent<DoorSync>().RequestToolbox(box), () => box.Mop.Stored && box.Mop.PickedUpBy == null);
                if (finished) yield break;
                if (acting) controller.enabled = true;
                if (actor == "host") report.hostFacilities = true;
                else report.clientFacilities = true;
            }
        }

        private IEnumerator PrisonProbe()
        {
            bool host = report.role == "host";
            var lobby = FindFirstObjectByType<UI.LobbyController>();
            lobby.OpenLobby();
            lobby.PreferLan = true;
            if (host) lobby.CreateRoom();
            else
            {
                lobby.GetComponent<UI.LobbyView>().CodeInput.text = "127.0.0.1:" + Argument("-m1-port");
                lobby.JoinRoom();
            }
            session = Session.Instance;
            if (!session || !session.Manager.IsListening) { Finish("Lobby failed to connect"); yield break; }
            yield return new WaitUntil(() => LobbyRoom.Current && LobbyRoom.Current.Members.Count == 2);
            var room = LobbyRoom.Current;
            if (!host) room.SetReady(true);
            else
            {
                yield return new WaitUntil(() => room.CanStart);
                room.RequestStart();
            }
            yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.Meeting);
            // Second preparation: every player readies at their own mirror, which unlocks the map door.
            room.SetMeetingReady(true);
            yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.MapDoorUnlocked);
            if (host)
            {
                var prisonMap = Enumerable.Range(0, room.Maps.Count).Single(i => room.Maps[i].Rules.Prison);
                room.ChooseMap(prisonMap);
                yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.MapSelected);
                room.ConfirmMap();
            }
            yield return new WaitUntil(() => Map.Prison.Current && Map.Prison.Current.Total == 2 &&
                Map.Prison.Current.State.Result == Core.Escape.Playing);
            report.twoPlayers = true;
            var prison = Map.Prison.Current;
            var cell = prison.At(1);
            var player = cell.Player;
            var sync = player.GetComponent<PrisonSync>();
            if (sync.IsOwner == host) { Finish("Unexpected cell assignment"); yield break; }
            report.ownership = true;
            var world = prison.GetComponent<Map.Playground>();
            world.Camera.Target.GetComponent<Input.PlayerInput>().enabled = false;
            if (!host)
            {
                player.transform.SetPositionAndRotation(new Vector3(-2.2f,.025f,4.65f),Quaternion.identity);
                yield return new WaitForSeconds(.6f);
                sync.Send(true,false);
            }
            yield return FacilityStep("spoon",false,null,() => cell.Spoon);
            if (finished) yield break;
            if (!host)
            {
                player.transform.SetPositionAndRotation(new Vector3(-3,.025f,4.63f),Quaternion.LookRotation(Vector3.left));
                yield return new WaitForSeconds(.6f);
                sync.Send(true,false);
            }
            yield return FacilityStep("poster",false,null,() => cell.Exposed);
            if (finished) yield break;
            float deadline = Time.realtimeSinceStartup + 15;
            while (cell.Wall.Progress.Hits < 5 && Time.realtimeSinceStartup < deadline)
            {
                if (!host) sync.Send(false,true);
                yield return null;
            }
            if (!host) sync.Send(false,false);
            yield return FacilityStep("dig",false,null,() => cell.Wall.Progress.Hits == 5 &&
                world.Messes.Count(m => m && m.Kind == Core.MessKind.Rubble) == 1);
            if (finished) yield break;
            if (host)
            {
                yield return new WaitForSeconds(.4f);
                prison.Advance(prison.State.Next + prison.Config.Grace - prison.State.Elapsed + .01f);
            }
            yield return FacilityStep("inspection",false,null,() => prison.State.Alert == 70);
            if (finished) yield break;
            report.alert = prison.State.Alert;
            report.wall = cell.Wall.Progress.Hits;
            report.rubble = world.Messes.Count(m => m && m.Kind == Core.MessKind.Rubble);
            if (report.alert != 70 || report.wall != 5 || report.rubble != 1)
            { Finish("Prison state diverged"); yield break; }
            yield return FacilityStep("snapshot",false,null,() => report.alert == 70);
            if (finished) yield break;
            if (host) prison.Advance(prison.Config.Interval);
            yield return FacilityStep("lockdown",false,null,() => prison.State.Alert == 100 && prison.State.Result == Core.Escape.Failed);
            if (finished) yield break;
            if (!host) room.ReturnFromPrisonRpc();
            yield return FacilityStep("return",false,null,() => room && room.Phase.Value == LobbyPhase.Waiting &&
                !Facilities.Current && !Map.Prison.Current && Map.Match.Mode == Map.MatchMode.None);
            if (finished) yield break;
            report.cleanup = true;
            if (host) yield return new WaitForSeconds(.5f);
            Finish(null);
        }

        private string Marker(string label) => Path.Combine(Path.GetDirectoryName(reportPath), "facility-" + label + ".json");

        private static string ScenePath(Transform node) => node == null ? "" :
            ScenePath(node.parent) + "/" + node.name + "[" + node.GetSiblingIndex() + "]";

        private IEnumerator FacilityStep(string label, bool acting, Func<bool> request, Func<bool> observed)
        {
            if (acting)
            {
                if (!request()) { Finish("Facility request rejected locally: " + label); yield break; }
                File.WriteAllText(Marker(label + "-issued"), "issued");
            }
            float deadline = Time.realtimeSinceStartup + 8;
            while (Time.realtimeSinceStartup < deadline &&
                ((request != null && !File.Exists(Marker(label + "-issued"))) || !observed())) yield return null;
            if (!observed() || (request != null && !File.Exists(Marker(label + "-issued"))))
            { Finish("Facility scene state did not synchronize: " + label); yield break; }
            File.WriteAllText(Marker(label + "-" + report.role), "passed");
            var peerRole = report.role == "host" ? "client" : "host";
            while (!File.Exists(Marker(label + "-" + peerRole)) && Time.realtimeSinceStartup < deadline) yield return null;
            if (!File.Exists(Marker(label + "-" + peerRole))) Finish("Peer did not verify facility state: " + label);
        }
        // Mirror cameras render to textures; only one camera may render to the screen.
        private static int ScreenCameras() => UnityEngine.Camera.allCameras.Count(camera => camera.targetTexture == null);
        private void Finish(string error)
        {
            if (finished) return;
            finished = true;
            report.error = error;
            report.status = string.IsNullOrEmpty(error) ? "passed" : "failed";
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("NatureCalls multiplayer probe: " + report.status);
            Application.Quit(string.IsNullOrEmpty(error) ? 0 : 1);
        }
        private void Update()
        {
            if (!finished && Time.realtimeSinceStartup > 120) Finish("Probe timed out.");
        }
        private static void Capture(UnityEngine.Camera camera, string path)
        {
            var texture = new RenderTexture(1100, 760, 24);
            texture.Create();
            var previous = RenderTexture.active;
            var image = new Texture2D(1100, 760, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1100, 760), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; texture.Release(); Destroy(texture); Destroy(image); }
        }
    }
}
#endif
