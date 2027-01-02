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
            public string[] palaceTasks;
            public string[] wateredPlants;
            public bool clientStunSynced, hostStunSynced;
            public int hostStunEvents, clientStunEvents;
            public int hostTrail, clientTrail, sealedPatches, turtlePatches;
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
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-space-probe") || args.Contains("-prison-probe") || args.Contains("-palace-probe"))
            {
                yield return LobbyProbe(args.Contains("-space-probe") ? Map.RoundMode.Space :
                    args.Contains("-palace-probe") ? Map.RoundMode.Palace : Map.RoundMode.Prison);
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
                var input = own.GetComponent<Input.PlayerInput>();
                int messIndex = Facilities.Current.SharedMesses.Count;
                input.CaptureMouse = false;
                if (acting)
                {
                    movement.transform.position = session.World.Spawns[0].position;
                    input.enabled = true;
                    float until = Time.realtimeSinceStartup + 35;
                    while (!movement.GetComponent<Player.PlayerNeeds>().CanRelease && Time.realtimeSinceStartup < until) yield return null;
                    if (!input.TryToilet()) { Finish("Squat rejected."); yield break; }
                    until = Time.realtimeSinceStartup + 3;
                    while (!input.IsToileting && Time.realtimeSinceStartup < until) yield return null;
                    if (!input.TryToilet()) { Finish("Release rejected."); yield break; }
                }
                yield return FacilityStep(actor + "-portion", false, null, () => Facilities.Current.SharedMesses.Count > messIndex &&
                    Facilities.Current.SharedMesses[messIndex].Portion.Present &&
                    Facilities.Current.SharedMesses[messIndex].Portion.Author.Id == carrier.OwnerClientId && session.World.Messes[messIndex] != null);
                if (finished) yield break;
                input.enabled = false;
                var box = FindFirstObjectByType<Toolbox>();
                if (acting) movement.transform.position = box.transform.position;
                yield return new WaitForSecondsRealtime(.5f);
                yield return FacilityStep(actor + "-mop-take", acting, () => own.GetComponent<DoorSync>().RequestToolbox(box), () => box.Mop.PickedUpBy == carrier.GetComponent<Movement>());
                if (finished) yield break;
                if (acting)
                {
                    var deposit = session.World.Messes[messIndex].transform.position;
                    deposit.y = movement.transform.position.y;
                    movement.transform.SetPositionAndRotation(deposit, Quaternion.identity);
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

        private IEnumerator SpaceProbe(LobbyRoom room, bool host)
        {
            yield return new WaitUntil(() => room.RoundRemaining > 0 && Map.MapRules.Current.Space && !FindFirstObjectByType<UI.DepartureFade>() &&
                FindObjectsByType<Avatar>(FindObjectsSortMode.None).Count(a => a.IsSpawned) == 2);
            report.twoPlayers = true;
            var avatars = FindObjectsByType<Avatar>(FindObjectsSortMode.None).Where(a => a.IsSpawned);
            var own = avatars.Single(a => a.IsOwner);
            var peer = avatars.Single(a => !a.IsOwner);
            var pilot = own.GetComponent<Movement>();
            report.ownership = pilot.Controlled && !peer.GetComponent<Movement>().Controlled &&
                own.GetComponent<Input.PlayerInput>().enabled && !peer.GetComponent<Input.PlayerInput>().enabled;
            report.singleCamera = ScreenCameras() == 1 && FindFirstObjectByType<Map.Playground>().Camera.Target == pilot;
            report.localSpawn = own.transform.position;
            report.remoteSpawn = peer.transform.position;
            report.distinctSpawns = Vector3.Distance(report.localSpawn, report.remoteSpawn) > 1;
            yield return FacilityStep("space-ready", false, null, () =>
                report.ownership && report.singleCamera && report.distinctSpawns);
            if (finished) yield break;
            foreach (var avatar in avatars)
            {
                var appearance = avatar.GetComponent<PlayerAppearance>();
                var skin = appearance.OutfitRenderer as SkinnedMeshRenderer;
                var wardrobe = skin ? skin.GetComponentInParent<MapOutfit>() : null;
                if (!wardrobe || !wardrobe.Space || skin.sharedMesh != wardrobe.Space ||
                    skin.sharedMaterials.Length != 3 || skin.sharedMaterials[2] != wardrobe.Visor)
                {
                    Finish($"Missing space suit or visor for player {avatar.OwnerClientId}");
                    yield break;
                }
            }
            if (Map.Match.Frozen || room.VersusPhase.Value == MatchPhase.Ended)
            {
                Finish($"Space reentry: published={room.VersusPhase.Value}, frozen={Map.Match.Frozen}");
                yield break;
            }
            pilot.MoveZeroGravity(Vector2.zero, 1, .15f);
            report.localDistance = own.transform.position.y - report.localSpawn.y;
            yield return FacilityStep("space-motion", false, null, () =>
                report.localDistance > .1f && peer.transform.position.y > report.remoteSpawn.y + .1f);
            if (finished) yield break;
            report.remoteDistance = peer.transform.position.y - report.remoteSpawn.y;
            report.remoteMoved = true;
            var localVitals = own.GetComponent<NeedsSync>();
            var remoteVitals = peer.GetComponent<NeedsSync>();
            var guest = host ? peer : own;
            var guestVitals = guest.GetComponent<NeedsSync>();
            if (host)
            {
                var needs = guest.GetComponent<PlayerNeeds>();
                for (int step = 0; step < 4000 && !needs.CanRelease; step++) needs.Advance(.05f);
                var capsuleNeeds = guest.GetComponent<Map.SpacePracticeNeeds>();
                capsuleNeeds.Advance((100 - capsuleNeeds.Bladder) * Map.SpacePracticeNeeds.BladderFullSeconds / 100 + 10.1f);
            }
            yield return FacilityStep("space-vitals", false, null, () =>
                room.SpaceAir < 100 && room.SpaceAir > 97 && guestVitals.SharedUrgency.Value > 0 &&
                localVitals.SpaceHealth == (host ? 100 : 90) && remoteVitals.SpaceHealth == (host ? 90 : 100));
            if (finished) yield break;
            // Separate the stool from the three urine drops. The vacuum accepts both,
            // so overlapping targets would make the later volume check ambiguous.
            var stoolOrigin = report.localSpawn + Vector3.up * 1.8f;
            if (!host)
                guest.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(
                    stoolOrigin, guest.transform.rotation, guest.transform.localScale);
            yield return FacilityStep("space-separate", false, null, () =>
                Vector3.Distance(guest.transform.position, (host ? report.remoteSpawn : report.localSpawn) + Vector3.up * 1.8f) < .2f);
            if (finished) yield break;
            yield return FacilityStep("space-bowel", !host, () => localVitals.RequestSpaceRelief(false),
                () => guestVitals.SharedUrgency.Value < 5 &&
                    FindObjectsByType<Map.SpaceWaste>(FindObjectsSortMode.None).Any(w => !w.IsUrine &&
                        w.Portion.Present && w.Portion.Author.Equals(StoolOutput.AuthorOf(guest.GetComponent<Movement>()))));
            if (finished) yield break;
            var door = GameObject.Find("Toilet capsules").GetComponentInChildren<Door>();
            var shell = door.GetComponentsInChildren<MeshCollider>().First(c => c.name.StartsWith("Capsule_HollowShell"));
            var guestPilot = guest.GetComponent<Movement>();
            var direction = Vector3.ProjectOnPlane(door.AimPoint - shell.bounds.center, Vector3.up).normalized;
            void PlaceGuest(Vector3 eye)
            {
                var target = guest.transform.position + eye - guestPilot.ViewOrigin;
                guest.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(target,
                    Quaternion.LookRotation(-direction), guest.transform.localScale);
                Physics.SyncTransforms();
            }
            if (!host) PlaceGuest(door.AimPoint + direction * .85f);
            yield return FacilityStep("space-approach", false, null, () => Vector3.Distance(door.AimPoint, guestPilot.ViewOrigin) < 1.1f);
            if (finished) yield break;
            yield return FacilityStep("space-open", !host, () => own.GetComponent<Input.PlayerInput>().TryInteract(), () => door.IsOpen);
            if (finished) yield break;
            if (!host) PlaceGuest(shell.bounds.center);
            yield return FacilityStep("space-inside", false, null, () => guest.GetComponent<Map.SpacePracticeNeeds>().InsideCapsule());
            if (finished) yield break;
            if (host) guest.GetComponent<Map.SpacePracticeNeeds>().Advance(.4f * Map.SpacePracticeNeeds.BladderFullSeconds);
            yield return FacilityStep("space-fill", false, null, () => guestVitals.SpaceBladder.Value >= 40);
            if (finished) yield break;
            yield return FacilityStep("space-urine", !host, () => localVitals.RequestSpaceRelief(true),
                () => guestVitals.SpaceBladder.Value < 5 &&
                    guestVitals.SpaceHealth == 90 && GameObject.Find("Space capsule suction effect") != null);
            if (finished) yield break;
            if (!host) PlaceGuest(door.AimPoint + direction * .6f);
            yield return FacilityStep("space-close-range", false, null, () => Vector3.Distance(door.AimPoint, guestPilot.ViewOrigin) < 1);
            if (finished) yield break;
            yield return FacilityStep("space-close", !host, () => own.GetComponent<DoorSync>().RequestInteract(door), () => !door.IsOpen);
            if (finished) yield break;
            yield return SpaceCleaningProbe(host, guest, guestPilot);
            if (finished) yield break;
            if (finished) yield break;
            // The hazard checks below assume a fixed pollution baseline. The guest's bowel
            // clock was advanced to the outlet threshold before the manual relief check.
            if (host)
            {
                own.GetComponent<PlayerNeeds>().StopRound();
                peer.GetComponent<PlayerNeeds>().StopRound();
            }
            yield return SpaceRepairProbe(host, guest, host ? own : peer);
            if (finished) yield break;
            yield return new WaitUntil(() => room.RoundRemaining <= 0 || Facilities.Current.Result.Ended);
            yield return FacilityStep("space-settlement", false, null, () =>
                Facilities.Current.Result.Outcome == Map.SpaceOutcome.Survived &&
                Facilities.Current.Result.Active == 2 && Facilities.Current.Result.Total == 2 &&
                room.Results.Count == 2 && room.Results[0].Tiles <= room.Results[1].Tiles &&
                Facilities.Current.Result.Air > 0 && pilot.Immobile);
            if (finished) yield break;
            yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.Waiting && Map.Match.Mode == Map.MatchMode.None);
            yield return FacilityStep("space-return", false, null, () => !Facilities.Current &&
                SceneManager.GetActiveScene().path == "Assets/Scenes/DressingRoom.unity" && room.Members.Count == 2);
            if (finished) yield break;
            report.cleanup = true;
            if (host) yield return new WaitForSeconds(.5f);
            Finish(null);
        }

        private IEnumerator SpaceCleaningProbe(bool host, Avatar guest, Movement pilot)
        {
            var shared = Facilities.Current;
            var vacuum = shared.Vacuum;
            var cabinet = vacuum.PickupContainer;
            var items = guest.GetComponent<ItemSync>();
            void Position(Vector3 eye, Vector3 direction)
            {
                if (host) return;
                pilot.LookAt(pilot.ViewOrigin + direction);
                guest.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(
                    guest.transform.position + eye - pilot.ViewOrigin, guest.transform.rotation, guest.transform.localScale);
                Physics.SyncTransforms();
            }
            yield return FacilityStep("pollution", false, null, () => shared.SpacePollution >= 4 && shared.SpaceUrine >= 40);
            if (finished) yield break;
            float before = shared.SpaceAir;
            yield return new WaitForSeconds(.75f);
            if (before - shared.SpaceAir < .25f) { Finish("Pollution did not accelerate air loss"); yield break; }
            var pickup = vacuum.AimPoint + Vector3.up * .5f;
            Position(pickup, Vector3.forward);
            yield return FacilityStep("vacuum-range", false, null, () => Vector3.Distance(pilot.ViewOrigin, pickup) < .2f);
            if (finished) yield break;
            yield return FacilityStep("cabinet", !host, () => guest.GetComponent<DoorSync>().RequestInteract(cabinet), () => cabinet.IsOpen);
            if (finished) yield break;
            yield return FacilityStep("vacuum", !host, () => items.RequestPickup(vacuum), () => vacuum.PickedUpBy == pilot);
            if (finished) yield break;
            float stock = shared.SpaceUrine;
            int initial = shared.SpacePollution;
            const int droplets = 3;
            for (int i = 0; i < droplets; i++)
            {
                var piece = FindObjectsByType<Map.SpaceWaste>(FindObjectsSortMode.None)
                    .Where(w => w.IsUrine)
                    .SelectMany(w => w.GetComponentsInChildren<Rigidbody>())
                    .Where(b => b.GetComponent<Collider>().enabled).OrderBy(b => b.position.x).First();
                Position(piece.position - Vector3.forward * .95f, Vector3.forward);
                yield return new WaitForSeconds(.32f);
                yield return FacilityStep("suction-" + i, !host, () => { items.UseSpaceVacuum(); return true; },
                    () => shared.SpacePollution == initial - i - 1);
                if (finished) yield break;
            }
            if (Mathf.Abs(shared.SpaceUrine - stock - 100) > .1f) { Finish($"Incorrect recycled amount: {shared.SpaceUrine - stock}"); yield break; }
            var stationEffects = FindFirstObjectByType<Map.SpaceEventEffects>();
            var console = Map.SpacePowerConsole.Current;
            Position(console.transform.position - Vector3.forward, Vector3.forward);
            yield return new WaitForSeconds(.4f);
            yield return FacilityStep("oxygen-power", !host, () => { items.RoutePowerRpc(Map.SpaceDevice.D, Map.SpaceDevice.Oxygen); return true; },
                () => shared.Power.On(Map.SpaceDevice.Oxygen));
            if (finished) yield break;
            var panel = shared.Station.AimPoint;
            Position(panel, Vector3.forward);
            yield return FacilityStep("oxygen-range", false, null, () => Vector3.Distance(pilot.ViewOrigin, panel) < 1);
            if (finished) yield break;
            yield return FacilityStep("oxygen-start", !host, () => { items.RequestSpaceOxygen(); return true; },
                () => shared.SpaceProcessing > 0 && stationEffects.Producing);
            if (finished) yield break;
            yield return FacilityStep("oxygen-done", false, null, () => shared.SpaceProcessing == 0 && !stationEffects.Producing &&
                shared.SpaceAir > 99.8f && shared.SpaceUrine > 0 && shared.SpaceUrine < stock + 100);
        }

        private IEnumerator SpaceRepairProbe(bool host, Avatar guest, Avatar leader)
        {
            var shared = Facilities.Current;
            var guestTools = guest.GetComponent<ItemSync>();
            var hostTools = leader.GetComponent<ItemSync>();
            var pilot = guest.GetComponent<Movement>();
            void MoveEye(Avatar actor, Vector3 eye, Vector3 forward)
            {
                if (!actor.IsOwner) return;
                var mover = actor.GetComponent<Movement>();
                mover.LookAt(mover.ViewOrigin + forward);
                actor.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(
                    actor.transform.position + eye - mover.ViewOrigin, actor.transform.rotation, actor.transform.localScale);
                Physics.SyncTransforms();
            }
            var start = FindFirstObjectByType<Map.Playground>().Spawns[1].position + Vector3.up * 2;
            MoveEye(guest, start, Vector3.forward);
            yield return FacilityStep("throw-ready", false, null, () => Vector3.Distance(start, pilot.ViewOrigin) < .2f);
            if (finished) yield break;
            if (!host) guestTools.ReleaseSpaceTool(shared.Vacuum, .5f);
            yield return FacilityStep("throw-finished", false, null, () => !shared.Vacuum.IsPickedUp &&
                !shared.Vacuum.InFlight && Vector3.Distance(start, shared.Vacuum.transform.position) > 1.1f &&
                Vector3.Distance(start, shared.Vacuum.transform.position) < 3.5f);
            if (finished) yield break;
            var aed = shared.AED;
            if (!aed || !aed.PickupContainer) { Finish("AED cabinet missing"); yield break; }
            var cabinet = aed.PickupContainer;
            var eye = aed.AimPoint + Vector3.up * .5f;
            MoveEye(guest, eye, Vector3.forward);
            yield return FacilityStep("aed-range", false, null, () => Vector3.Distance(pilot.ViewOrigin, eye) < .2f);
            if (finished) yield break;
            if (cabinet.IsOpen || aed.CanPickup(pilot)) { Finish("AED accessible through closed door"); yield break; }
            yield return FacilityStep("aed-open", !host, () => guest.GetComponent<DoorSync>().RequestInteract(cabinet), () => cabinet.IsOpen);
            if (finished) yield break;
            yield return FacilityStep("aed-take", !host, () => guestTools.RequestPickup(aed), () => aed.PickedUpBy == pilot);
            if (finished) yield break;
            MoveEye(guest, start, Vector3.forward);
            yield return FacilityStep("aed-ready", false, null, () => Vector3.Distance(start, pilot.ViewOrigin) < .2f);
            if (finished) yield break;
            var placementAudio = FindFirstObjectByType<Map.SpaceAudio>();
            int placements = placementAudio.PlacementCount;
            yield return FacilityStep("aed-drop", !host, () => { guestTools.ReleaseSpaceTool(aed, 0); return true; }, () =>
                !aed.IsPickedUp && placementAudio.PlacementCount == placements + (host ? 0 : 1) && Vector3.Distance(start, aed.transform.position) < 1.5f);
            if (finished) yield break;
            var shelter = shared.ShelterDoor;
            MoveEye(guest, shelter.transform.TransformPoint(new Vector3(0, 1.65f, -.35f)), Vector3.back);
            yield return FacilityStep("protected", false, null, () => Map.SpacePracticeRound.IsSheltered(pilot, shelter));
            if (finished) yield break;
            var audio = FindFirstObjectByType<Map.SpaceAudio>();
            var effects = FindFirstObjectByType<Map.SpaceEventEffects>();
            var inside = guest.GetComponent<NeedsSync>();
            var outside = leader.GetComponent<NeedsSync>();
            // Move the simulated start time without changing the test deadline or firing events directly.
            if (host) Map.Match.RoundSecondsOverrideForTests = (float)LobbyRoom.Current.RoundRemaining + 89.5f;
            yield return FacilityStep("storm-warning", false, null, () => shared.Warning && audio.Current == Map.SpaceAudio.Phase.Warning);
            if (finished) yield break;
            yield return new WaitWhile(() => shared.Warning && audio.Current == Map.SpaceAudio.Phase.Warning);
            yield return FacilityStep("storm-damage", false, null, () => outside.SpaceHealth < 98 && inside.SpaceHealth == 90 &&
                effects.Protected == !host && effects.Interference == (host ? 1f : .12f));
            if (finished) yield break;
            int doorSounds = audio.DoorCount;
            yield return FacilityStep("shelter-open", !host, () => guest.GetComponent<DoorSync>().RequestInteract(shelter),
                () => shelter.IsOpen && audio.DoorCount > doorSounds && inside.SpaceHealth < 89 && !effects.Protected);
            if (finished) yield break;
            yield return FacilityStep("shelter-close", !host, () => guest.GetComponent<DoorSync>().RequestInteract(shelter),
                () => !shelter.IsOpen);
            if (finished) yield break;
            yield return new WaitWhile(() => shared.CurrentHazard != Facilities.Hazard.None);
            yield return FacilityStep("storm-end", false, null, () => Mathf.Abs(outside.SpaceHealth - 80) < .1f);
            if (finished) yield break;
            float protectedHealth = inside.SpaceHealth;
            if (host) Map.Match.RoundSecondsOverrideForTests = (float)LobbyRoom.Current.RoundRemaining + 239.5f;
            yield return FacilityStep("meteor-warning", false, null, () => shared.Warning && audio.Current == Map.SpaceAudio.Phase.Warning);
            if (finished) yield break;
            yield return new WaitWhile(() => shared.Warning && audio.Current == Map.SpaceAudio.Phase.Warning);
            yield return FacilityStep("impact", false, null, () => outside.SpaceHealth < 78 && !shared.LeakingWall && effects.Shake > 0 && !effects.Leaking &&
                inside.SpaceHealth == protectedHealth);
            if (finished) yield break;
            yield return FacilityStep("leak", false, null, () => shared.CurrentHazard == Facilities.Hazard.None &&
                effects.Leaking && shared.LeakingWall != null && Mathf.Abs(outside.SpaceHealth - 65) < .1f &&
                inside.SpaceHealth == protectedHealth && shared.EventText(pilot).Contains(shared.LeakingWall.name.Substring(0, 1)));
            if (finished) yield break;
            var wall = shared.LeakingWall;
            var plate = wall.Plate;
            var hammer = wall.Hammer;
            var leaderPilot = leader.GetComponent<Movement>();
            var firstAir = shared.SpaceAir;
            MoveEye(leader, plate.AimPoint + Vector3.up * .5f, Vector3.forward);
            MoveEye(guest, hammer.AimPoint + Vector3.up * .5f, Vector3.forward);
            yield return FacilityStep("tools-range", false, null, () => plate.CanPickup(leaderPilot) && hammer.CanPickup(pilot));
            if (finished) yield break;
            yield return FacilityStep("plate", host, () => hostTools.RequestPickup(plate), () => plate.PickedUpBy == leaderPilot);
            if (finished) yield break;
            yield return FacilityStep("hammer", !host, () => guestTools.RequestPickup(hammer), () => hammer.PickedUpBy == pilot);
            if (finished) yield break;
            var target = wall.AimPoint;
            MoveEye(leader, target + Vector3.right, Vector3.left);
            yield return FacilityStep("align-range", false, null, () => Vector3.Distance(target, leaderPilot.ViewOrigin) < 1.5f);
            if (finished) yield break;
            if (host) hostTools.RequestSpaceRepair(wall, true, true);
            yield return FacilityStep("aligned", false, null, () => wall.PlateAligned && wall.InstalledPatch.activeSelf && plate.Stored);
            if (finished) yield break;
            MoveEye(leader, start, Vector3.forward);
            MoveEye(guest, target + Vector3.right, Vector3.left);
            yield return FacilityStep("repair-range", false, null, () => Vector3.Distance(target, pilot.ViewOrigin) < 1.5f);
            if (finished) yield break;
            float until = Time.time + 1;
            while (Time.time < until)
            {
                if (!host) guestTools.RequestSpaceRepair(wall, false, true);
                yield return null;
            }
            if (!host) guestTools.RequestSpaceRepair(null, false, false);
            yield return FacilityStep("interrupted", false, null, () => wall.Leaking && wall.Progress == 0 && audio.StrikeCount > 0 &&
                firstAir - shared.SpaceAir > .45f);
            if (finished) yield break;
            until = Time.time + 5;
            while (wall.Leaking && Time.time < until)
            {
                if (!host) guestTools.RequestSpaceRepair(wall, false, true);
                yield return null;
            }
            yield return FacilityStep("repaired", false, null, () => !shared.LeakingWall && !effects.Leaking && wall.InstalledPatch.activeSelf &&
                plate.Stored && hammer.PickedUpBy == pilot);
            if (finished) yield break;
            yield return new WaitForSeconds(.25f);
            float air = shared.SpaceAir;
            yield return new WaitForSeconds(.8f);
            float expectedAirLoss = .8f * (Map.SpacePracticeRound.BaseAirPerSecond +
                shared.PollutionWeight * Map.SpacePracticeRound.WasteAirPerSecond);
            if (air - shared.SpaceAir > expectedAirLoss + .12f) { Finish("Breach still consuming air after repair"); yield break; }
            MoveEye(leader, aed.AimPoint + Vector3.up * .5f, Vector3.forward);
            yield return FacilityStep("aed-transfer-range", false, null, () => aed.CanPickup(leaderPilot));
            if (finished) yield break;
            yield return FacilityStep("aed-transfer", host, () => hostTools.RequestPickup(aed),
                () => aed.PickedUpBy == leaderPilot && !aed.CanPickup(pilot));
            if (finished) yield break;
            float hostHealth = outside.SpaceHealth;
            yield return FacilityStep("space-incapacitated", host, () => { inside.ApplySpaceDamage(Map.SpacePracticeNeeds.MaximumHealth); return true; },
                () => inside.SpaceHealth == 0 && pilot.Immobile && outside.SpaceHealth == hostHealth);
            if (finished) yield break;
            float bladderWhenDown = inside.SpaceBladder.Value;
            yield return FacilityStep("space-down-needs", false, null, () =>
                inside.SpaceHealth == 0 && inside.SpaceBladder.Value > bladderWhenDown + .5f);
            if (finished) yield break;
            MoveEye(guest, start, Vector3.forward);
            MoveEye(leader, start - Vector3.right * 1.4f, Vector3.right);
            yield return FacilityStep("rescue-range", false, null, () => Vector3.Distance(start, pilot.ViewOrigin) < .2f &&
                Vector3.Distance(start - Vector3.right * 1.4f, leaderPilot.ViewOrigin) < .2f);
            if (finished) yield break;
            var input = leader.GetComponent<NatureCalls.Input.PlayerInput>();

            yield return FacilityStep("rescue-focus", host, () =>
            {
                leaderPilot.LookAt(pilot.transform.position + Vector3.up);
                Physics.SyncTransforms();
                bool acted = input.TryInteract();
                return acted && input.RescueTarget == pilot.GetComponent<Map.SpacePracticeNeeds>() &&
                    input.Rescue != null;
            }, () => inside.SpaceHealth == 0);
            if (finished) yield break;
            void Place(int pad, int slot)
            {
                input.Rescue.Drag(Map.SpaceRescuePanel.Pad(pad).center, true, false);
                input.Rescue.Drag(Map.SpaceRescuePanel.Socket(slot).center, false, true);
            }
            bool cues = true;
            if (host)
            {
                Place(0, 1);
                cues = audio.LastPadCue && audio.LastPadCue.name == "PadMiss";
                Place(1, 1);
                cues &= audio.LastPadCue && audio.LastPadCue.name == "PadConnect";
            }
            yield return new WaitForSeconds(.25f);
            yield return FacilityStep("rescue-partial", false, null, () => inside.SpaceHealth == 0 && pilot.Immobile);
            if (finished) yield break;
            if (host) Place(0, 0);
            yield return new WaitForSeconds(.4f);
            yield return FacilityStep("rescue-await-confirm", false, null, () => inside.SpaceHealth == 0 && pilot.Immobile &&
                (!host || cues && audio.LastPadCue && audio.LastPadCue.name == "PadReady" && input.Rescue is { Ready: true }));
            if (finished) yield break;
            yield return FacilityStep("rescue-complete", host, () =>
            {
                var button = Map.SpaceRescuePanel.Confirm.center;
                input.Rescue.Drag(button, true, false);
                input.Rescue.Drag(button, false, true);
                return true;
            },
                () => Mathf.Abs(inside.SpaceHealth - 30) < .01f && !pilot.Immobile &&
                    !pilot.transform.Find("Space emergency marker") && outside.SpaceHealth == hostHealth &&
                    (!host || input.Rescue is { Stable: true }));
            if (finished) yield break;
            yield return FacilityStep("monitor-exit", host, () =>
            {
                var button = Map.SpaceRescuePanel.Confirm.center;
                input.Rescue.Drag(button, true, false);
                input.Rescue.Drag(button, false, true);
                return true;
            }, () => !host || input.Rescue == null);
        }

        // Run after verifying the original random assignment on both peers. Give each
        // player the same plants in a different order to detect leaked progress.
        private IEnumerator GardenProbe(bool host, Avatar own, Avatar peer, Tasks.PalaceTaskView view)
        {
            var manager = view.Manager;
            var player = own.GetComponent<Movement>();
            var assignment = manager.BeginRoundWithTasks(Tasks.PalaceTaskManager.LocalPlayerId, player,
                new[] { "WG-01", "BA-01", "BA-05", "DI-06", "HA-07" }, 55);
            var task = assignment.GetTask("WG-01");
            var plants = task.Definition.Steps.Select(s => (Tasks.PalaceTaskObject)manager.GetObject(s.ObjectId)).ToArray();
            var context = new InteractionContext(player, own.OwnerClientId, true, own.GetComponent<DoorSync>());
            var network = own.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            report.wateredPlants = new string[plants.Length];
            for (int i = 0; i < plants.Length; i++)
            {
                int next = (i + plants.Length - 1) % plants.Length;
                var plant = plants[host ? i : next];
                var other = plants[host ? next : i];
                var feet = plant.AimPoint - Vector3.forward * .95f;
                feet.y = plant.GetComponentInParent<Tasks.PalaceTaskStation>().FloorY + .04f;
                network.Teleport(feet, Quaternion.identity, own.transform.localScale);
                Physics.SyncTransforms();
                yield return FacilityStep("palace-garden-arrival-" + i, false, null, () =>
                    Vector3.Distance(peer.transform.position, other.AimPoint - Vector3.forward * .95f) < .85f &&
                    Vector3.Distance(own.transform.position, feet) < .25f);
                if (finished) yield break;
                player.LookAt(plant.AimPoint);
                if (plant.Value("Watered") != 0 || !plant.Perform(context) || plant.Perform(context))
                {
                    Finish("Unexpected watering state at " + plant.ObjectId);
                    yield break;
                }
                report.wateredPlants[i] = plant.ObjectId;
                manager.Refresh();
                view.Refresh();
                yield return FacilityStep("palace-garden-progress-" + i, false, null, () =>
                    plants.Count(p => p.Value("Watered") == 1) == i + 1 &&
                    task.CompletionEvents == (i == plants.Length - 1 ? 1 : 0) &&
                    view.Rows.Single(r => r.TaskId == "WG-01").Checked == task.Completed);
                if (finished) yield break;
            }
        }

        private static IEnumerator Press(ItemSync sync, PalaceItem item)
        {
            for (int i = 1; i <= 8 && item.IsPickedUp; i++)
            {
                Debug.Log($"Bell probe: press {i} on {item.Spec.model}");
                sync.UsePalaceItem(item, null);
                yield return new WaitForSeconds(1);
            }
        }

        // Both have done one task, so the second bell catches both. Then the client is paid its other rewards and uses two.
        private IEnumerator BellProbe(bool host, Map.PalaceRound round, Avatar hostAvatar, Avatar clientAvatar)
        {
            var world = FindFirstObjectByType<Map.Playground>();
            var sprays = new[] { hostAvatar.GetComponent<Spray>(), clientAvatar.GetComponent<Spray>() };
            var client = clientAvatar.GetComponent<Movement>();
            Core.Author Of(Component player) => StoolOutput.AuthorOf(player.GetComponent<Movement>());
            Mess[] Trail(Avatar of) => world.Messes.Where(m => m && m.Portion.Trail && m.Portion.Author.Equals(Of(of))).ToArray();
            if (host) round.Advance(2 * Map.PalaceRound.BellInterval - round.Elapsed + .1f);
            yield return FacilityStep("palace-bell", false, null, () =>
                sprays.All(s => s.Phase != SprayPhase.None && Mathf.Approximately(s.Seconds, Spray.BaseSeconds)));
            if (finished)
            {
                Debug.Log($"Bell probe: elapsed {round.Elapsed:0}, bells {round.BellsRung}, " + string.Join(", ", sprays.Select(s =>
                    $"{s.name} {s.Seconds} s, paid {s.GetComponent<ItemSync>().RewardsGranted}")) + ", own tasks done " +
                    string.Join(" ", Tasks.PalaceTaskManager.Current.LocalAssignment.Tasks.Where(t => t.Completed).Select(t => t.Definition.TaskId)));
                yield break;
            }
            yield return FacilityStep("palace-spray", false, null, () =>
                sprays.All(s => s.Phase == SprayPhase.Spraying) && Trail(hostAvatar).Length > 5 && Trail(clientAvatar).Length > 5);
            if (finished) yield break;
            yield return FacilityStep("palace-spray-over", false, null, () => sprays.All(s => s.Phase == SprayPhase.None));
            if (finished) yield break;
            report.hostTrail = Trail(hostAvatar).Length;
            report.clientTrail = Trail(clientAvatar).Length;
            var sync = clientAvatar.GetComponent<ItemSync>();
            if (!host)
            {
                var feet = Trail(clientAvatar)[0].transform.position + Vector3.up * .04f;
                clientAvatar.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(feet, Quaternion.identity, clientAvatar.transform.localScale);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.5f);
                for (int i = 1; i < Tasks.PalaceTaskManager.TasksPerPlayer; i++) sync.RequestPalaceReward(i);
            }
            PalaceItem Prize(string model) => FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .FirstOrDefault(i => i.Reward && !i.Stored && i.Spec.model == model);
            yield return FacilityStep("palace-rewards", false, null, () =>
                new[] { "Sprayer", "Turtle", "WideMop", "Stamp" }.All(model => Prize(model)));
            if (finished) yield break;
            var seal = Prize("Stamp");
            var turtle = Prize("Turtle");
            if (!host) sync.RequestPickup(seal);
            yield return FacilityStep("palace-seal-held", false, null, () => seal.PickedUpBy == client);
            if (finished) yield break;
            // A stunned or fallen player cannot use anything. Press again, as a person would.
            Debug.Log($"Bell probe: seal held, fallen {client.GaitFalling}, stunned {client.Stunned}, traversing {client.IsTraversing}");
            if (!host) StartCoroutine(Press(sync, seal));
            yield return FacilityStep("palace-seal-used", false, null, () => seal.Stored &&
                Trail(hostAvatar).Length > report.hostTrail && Trail(clientAvatar).Length < report.clientTrail &&
                Trail(hostAvatar).Length + Trail(clientAvatar).Length == report.hostTrail + report.clientTrail);
            if (finished) yield break;
            report.sealedPatches = Trail(hostAvatar).Length - report.hostTrail;
            int left = Trail(clientAvatar).Length;
            if (!host) sync.RequestPickup(turtle);
            yield return FacilityStep("palace-turtle-held", false, null, () => turtle.PickedUpBy == client);
            if (finished) yield break;
            if (!host) StartCoroutine(Press(sync, turtle));
            yield return FacilityStep("palace-turtle", false, null, () => !turtle.IsPickedUp &&
                Trail(clientAvatar).Length <= left - 4 && Trail(hostAvatar).Length == report.hostTrail + report.sealedPatches);
            if (finished) yield break;
            report.turtlePatches = left - Trail(clientAvatar).Length;
            yield return FacilityStep("palace-turtle-spent", false, null, () => turtle.Stored);
        }

        private IEnumerator PalaceProbe(bool host)
        {
            yield return new WaitUntil(() => Map.PalaceRound.Current &&
                Map.PalaceRound.Current.Phase == Map.PalaceRoundPhase.Playing &&
                FindObjectsByType<Avatar>(FindObjectsSortMode.None).Count(a => a.IsSpawned) == 2);
            report.twoPlayers = true;
            var round = Map.PalaceRound.Current;
            var view = FindFirstObjectByType<Tasks.PalaceTaskView>();
            yield return FacilityStep("palace-tasks", false, null, () =>
                view && view.HasAssignment && view.RowCount == Tasks.PalaceTaskManager.TasksPerPlayer);
            if (finished) yield break;
            var assignment = view.Manager.LocalAssignment;
            report.palaceTasks = view.Rows.Select(row => row.TaskId).ToArray();
            var ownAvatar = FindObjectsByType<Avatar>(FindObjectsSortMode.None).Single(a => a.IsOwner);
            var peerAvatar = FindObjectsByType<Avatar>(FindObjectsSortMode.None).Single(a => !a.IsOwner);
            var clientAvatar = host ? peerAvatar : ownAvatar;
            var hostAvatar = host ? ownAvatar : peerAvatar;
            if (host)
            {
                // Host-simulated moving item -> remote client victim; duplicate report must not re-trigger.
                peerAvatar.ReportIncomingImpact(5.2f);
                peerAvatar.ReportIncomingImpact(8f);
            }
            yield return FacilityStep("stun-client", false, null, () =>
                clientAvatar.IsStunned && clientAvatar.StunEvents == 1 && clientAvatar.StunFeedbackPlays == 1);
            if (finished) yield break;
            report.clientStunSynced = clientAvatar.IsStunned && clientAvatar.StunEvents == 1;
            yield return FacilityStep("stun-client-recovered", false, null, () => !clientAvatar.IsStunned &&
                !clientAvatar.GetComponent<Movement>().Stunned && clientAvatar.StunEvents == 1);
            if (finished) yield break;
            // The opposite peer simulates the item and reports the host through the non-owner server RPC path.
            yield return new WaitForSeconds(Avatar.StunGraceSeconds + .15f);
            if (!host) peerAvatar.ReportIncomingImpact(5.2f);
            yield return FacilityStep("stun-host", false, null, () =>
                hostAvatar.IsStunned && hostAvatar.StunEvents == 1 && hostAvatar.StunFeedbackPlays == 1);
            if (finished) yield break;
            report.hostStunSynced = hostAvatar.IsStunned && hostAvatar.StunEvents == 1;
            report.hostStunEvents = hostAvatar.StunEvents;
            report.clientStunEvents = clientAvatar.StunEvents;
            yield return FacilityStep("stun-host-recovered", false, null, () => !hostAvatar.IsStunned &&
                !hostAvatar.GetComponent<Movement>().Stunned && hostAvatar.StunEvents == 1);
            if (finished) yield break;
            report.ownership = assignment.Owner && assignment.Owner.Controlled && round.IsAuthority == host;
            var elapsed = round.Elapsed;
            yield return FacilityStep("palace-stable", false, null, () =>
                report.ownership && round.Elapsed > elapsed + 1 && view.Manager.LocalAssignment == assignment &&
                report.palaceTasks.Distinct().Count() == Tasks.PalaceTaskManager.TasksPerPlayer &&
                report.palaceTasks.SequenceEqual(assignment.Tasks.Select(task => task.Definition.TaskId)) &&
                report.palaceTasks.SequenceEqual(view.Rows.Select(row => row.TaskId)));
            if (finished) yield break;
            yield return GardenProbe(host, ownAvatar, peerAvatar, view);
            if (finished) yield break;
            yield return BellProbe(host, round, hostAvatar, clientAvatar);
            if (finished) yield break;
            var room = LobbyRoom.Current;
            if (host) round.Advance(Map.PalaceRound.Duration);
            yield return FacilityStep("palace-results", false, null, () =>
                round.Ended && Map.Match.Frozen && room.Results.Count == 2);
            if (finished) yield break;
            if (!host) room.ReturnFromPalace();
            yield return FacilityStep("palace-return", false, null, () =>
                room && room.Phase.Value == LobbyPhase.Waiting && !Facilities.Current &&
                !Map.PalaceRound.Current && Map.Match.Mode == Map.MatchMode.None);
            if (finished) yield break;
            report.cleanup = true;
            if (host) yield return new WaitForSeconds(.5f);
            Finish(null);
        }

        private IEnumerator LobbyProbe(Map.RoundMode mode)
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
            if (mode == Map.RoundMode.Space)
            {
                yield return Depart(room, host, Map.RoundMode.Prison);
                yield return new WaitUntil(() => Map.Prison.Current && Map.Prison.Current.Total == 2 && Map.Prison.Current.Day.Running);
                if (host) Map.Prison.Current.Advance(Map.Prison.Current.Config.Duration);
                yield return FacilityStep("previous-ended", false, null, () => Map.Prison.Current.Ended && room.Results.Count == 2);
                if (finished) yield break;
                if (!host) room.ReturnFromPrisonRpc();
                yield return FacilityStep("previous-return", false, null, () => room.Phase.Value == LobbyPhase.Waiting &&
                    !Facilities.Current && !Map.Prison.Current && SceneManager.GetActiveScene().path == Map.Match.DressingRoomScenePath);
                if (finished) yield break;
            }
            yield return Depart(room, host, mode);
            if (mode == Map.RoundMode.Space)
            {
                yield return SpaceProbe(room, host);
                yield break;
            }
            if (mode == Map.RoundMode.Palace)
            {
                yield return PalaceProbe(host);
                yield break;
            }
            yield return PrisonProbe(room, host);
        }

        private IEnumerator Depart(LobbyRoom room, bool host, Map.RoundMode mode)
        {
            // The host must ready in the compartment as well as at the mirror.
            room.SetReady(true);
            if (host)
            {
                yield return new WaitUntil(() => room.CanStart);
                room.RequestStart();
            }
            yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.Meeting);
            // Second preparation: every player readies at their own mirror, which unlocks the map door.
            room.SetMeetingReady(true);
            if (host)
            {
                // Clients may receive the selection in the same network tick as the unlock.
                yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.MapDoorUnlocked);
                int index = Enumerable.Range(0, room.Maps.Count).Single(i =>
                    room.Maps[i].Rules.Round == mode);
                if (mode == Map.RoundMode.Space) room.Maps[index].RoundSeconds = 78;
                room.ChooseMap(index);
                yield return new WaitUntil(() => room.Phase.Value == LobbyPhase.MapSelected);
                room.ConfirmMap();
            }
        }

        private IEnumerator PrisonProbe(LobbyRoom room, bool host)
        {
            yield return new WaitUntil(() => Map.Prison.Current && Map.Prison.Current.Total == 2 && Map.Prison.Current.Day.Running);
            report.twoPlayers = true;
            var prison = Map.Prison.Current;
            var world = prison.GetComponent<Map.Playground>();
            var own = prison.Find(world.Camera.Target);
            if (own == null) { Finish("The local inmate is not registered"); yield break; }
            report.ownership = own.Player.Controlled;
            own.Player.GetComponent<Input.PlayerInput>().enabled = false;
            // Two people are one Lifer and one Condemned.
            yield return FacilityStep("ranks", false, null, () => prison.Day.Find(Core.Rank.Lifer) >= 0 && prison.Day.Find(Core.Rank.Condemned) >= 0);
            if (finished) yield break;
            bool condemned = own.Rank == Core.Rank.Condemned;
            yield return FacilityStep("locked", false, null, () => prison.Day.CellLocked(Core.PrisonDay.DeathCell) && prison.Doors[Core.PrisonDay.DeathCell].Solid.enabled);
            if (finished) yield break;
            // Whichever peer is Condemned digs through the ordinary request path.
            var dig = FindFirstObjectByType<Map.PrisonDig>();
            var requests = own.Player.GetComponent<IFacilityRequests>();
            float deadline = Time.realtimeSinceStartup + 60;
            if (condemned) own.Player.Place(new Vector3(3.5f, .025f, 9.51f), 90);
            while (!prison.Day.TunnelOpen && Time.realtimeSinceStartup < deadline)
            {
                if (condemned) dig.Perform(new InteractionContext(own.Player, 0, true, requests));
                yield return new WaitForSeconds(.25f);
            }
            yield return FacilityStep("tunnel", false, null, () => prison.Day.TunnelOpen || prison.Day.Informer >= 0);
            if (finished) yield break;
            if (host) while (prison.Day.Informer < 0) { prison.Advance(1); yield return null; }
            yield return FacilityStep("found", false, null, () => !prison.Day.TunnelOpen && prison.Day.Informer >= 0);
            if (finished) yield break;
            if (condemned) PrisonSync.Name(prison, own, prison.Day.Find(Core.Rank.Lifer));
            yield return FacilityStep("named", false, null, () => own.Rank == (condemned ? Core.Rank.Lifer : Core.Rank.Condemned));
            if (finished) yield break;
            if (host) prison.Advance(prison.Config.Duration);
            yield return FacilityStep("lights-out", false, null, () => prison.Ended && room.Results.Count == 2);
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
            float deadline = Time.realtimeSinceStartup + (label.EndsWith("-portion") || label.StartsWith("palace-") ? 45 : 8);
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
            if (!finished && Time.realtimeSinceStartup > (System.Environment.GetCommandLineArgs().Contains("-palace-probe") ? 175 : 120))
            {
                var room = LobbyRoom.Current;
                Finish(room ? $"Probe timed out in {room.Phase.Value} with {room.Members.Count} members, map {room.SelectedMap.Value}." :
                    "Probe timed out without a lobby room.");
            }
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
