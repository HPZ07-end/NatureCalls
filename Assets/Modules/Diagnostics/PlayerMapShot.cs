using NatureCalls.Core;
using NatureCalls.Player;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Map
{
    /// <summary>
    /// Verification hook for built Players only: <c>-map-shot &lt;scene path&gt; -map-shot-out &lt;png&gt;</c> loads that map
    /// directly (offline practice), waits a few seconds, saves a screenshot of the real Player render and quits.
    /// Used to check lighting that the Editor fakes (e.g. Map3 rendering black in builds). Inert without the flag.
    /// </summary>
    public sealed class PlayerMapShot : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (Application.isEditor || !args.Contains("-map-shot")) return;
            var shot = new GameObject("Player map shot").AddComponent<PlayerMapShot>();
            DontDestroyOnLoad(shot.gameObject);
            shot.scene = Argument(args, "-map-shot"); shot.output = Argument(args, "-map-shot-out");
        }

        private static string Argument(string[] args, string key)
        {
            int index = System.Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "";
        }

        public static void CaptureOutfit(PlayerAppearance appearance, string file)
        {
            var cam=new GameObject("Outfit preview").AddComponent<UnityEngine.Camera>();
            cam.enabled=false;
            var rt=new RenderTexture(480,600,24);
            var old=RenderTexture.active;
            int armsLayer=appearance.Arms ? appearance.Arms.gameObject.layer : 0;
            if(appearance.Arms)appearance.Arms.gameObject.layer=appearance.OutfitRenderer.gameObject.layer;
            var image=new Texture2D(480,600,TextureFormat.RGB24,false);
            try
            {
                var t=appearance.transform;
                var head=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Head);
                var hips=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Hips);
                var target=Vector3.Lerp(hips.position,head.position,.58f);
                cam.transform.SetPositionAndRotation(target+t.forward*1.7f,Quaternion.LookRotation(-t.forward));
                cam.targetTexture=rt;
                cam.nearClipPlane=.04f;
                cam.fieldOfView=57;
                cam.cullingMask=1<<appearance.OutfitRenderer.gameObject.layer;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.36f,.4f,.42f);
                cam.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,480,600),0,0);
                image.Apply();
                System.IO.File.WriteAllBytes(file,image.EncodeToPNG());
            }
            finally
            {
                if(appearance.Arms)appearance.Arms.gameObject.layer=armsLayer;
                RenderTexture.active=old;
                cam.targetTexture=null;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(image);
                Object.Destroy(cam.gameObject);
            }
        }

        /// <summary>Uncapped frame times of this map, then again with one expensive URP feature removed at a time.</summary>
        // Palace spawns are random, and rooms differ more than most changes do: always measure from the same spot.
        private static void Stand(Movement player)
        {
            var floor = FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                .Where(c => c.name == "Floor" && c.enabled && !c.isTrigger)
                .OrderByDescending(c => c.bounds.size.x * c.bounds.size.z).ThenBy(c => c.bounds.center.x).ThenBy(c => c.bounds.center.z).FirstOrDefault();
            if (!floor) return;
            var bounds = floor.bounds;
            for (int i = 0; i < 200; i++)
            {
                var offset = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (.25f * Mathf.Sqrt(i));
                var at = new Vector3(bounds.center.x + offset.x, bounds.max.y + .04f, bounds.center.z + offset.z);
                if (Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * 1.65f, .47f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false; player.transform.position = at; controller.enabled = true;
                Physics.SyncTransforms();
                player.LookAt(at + Vector3.forward * 2.6f);
                break;
            }
            Debug.Log($"MAP_SHOT_STAND|{player.transform.position}|room={bounds.size}");
        }

        // The palace with and without PalaceVisibility: every room and doorway in eight directions must look the same,
        // then the frame time of both, alternating, in a few rooms.
        private static IEnumerator CompareCulling(Playground world, PalaceVisibility visibility, string picture)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var camera = world.Camera.Output;
            var mirrors = FindObjectsByType<Facility.PlanarMirror>(FindObjectsSortMode.None);
            world.Camera.Brain.enabled = false;
            Time.timeScale = 0;
            const int width = 480, height = 300;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            Color32[] Render(bool all)
            {
                PalaceVisibility.Suspended = all;
                visibility.Refresh();
                foreach (var mirror in mirrors) mirror.RenderIfSeen();
                var previous = camera.targetTexture;
                camera.targetTexture = target; camera.Render(); camera.targetTexture = previous;
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                return image.GetPixels32();
            }
            static int Apart(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
            void Save(Color32[] pixels, string file) { image.SetPixels32(pixels); System.IO.File.WriteAllBytes(file, image.EncodeToPNG()); }
            var spots = new System.Collections.Generic.List<(string Name, Vector3 At)>();
            foreach (Transform room in visibility.transform)
                if (room.Find("Floor") is { } floor && room.Find("Ceiling"))
                {
                    var bounds = floor.GetComponent<Renderer>().bounds;
                    for (int i = 0; i < 3; i++)
                        spots.Add(($"{room.name} {i}", new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, .5f + (i - 1) * .32f), bounds.max.y + 1.55f, Mathf.Lerp(bounds.min.z, bounds.max.z, .5f + (i - 1) * .3f))));
                }
            foreach (Transform door in visibility.transform.Find("Door apertures")) spots.Add((door.name, door.position + new Vector3(.2f, 1.55f, .2f)));
            int views = 0, changed = 0, saved = 0;
            float hidden = 0, off = 0;
            foreach (var (name, at) in spots)
            {
                if (Physics.CheckSphere(at, .12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                for (int turn = 0; turn < 8; turn++)
                {
                    camera.transform.SetPositionAndRotation(at, Quaternion.Euler(turn % 2 == 0 ? 8 : -6, turn * 45, 0));
                    Render(true);
                    var before = Render(true);
                    var culled = Render(false);
                    hidden += visibility.HiddenPieces; off += visibility.LampsOff;
                    var again = Render(true);
                    int wrong = 0, worst = 0;
                    for (int i = 0; i < before.Length; i++)
                    {
                        int apart = Apart(before[i], culled[i]);
                        if (apart > 8 && Apart(before[i], again[i]) <= 3) { wrong++; worst = Mathf.Max(worst, apart); }
                    }
                    views++;
                    if (wrong <= 4) continue;
                    changed++;
                    Debug.Log($"MAP_SHOT_CULL|changed|{name}|turn={turn * 45}|pixels={wrong}|worst={worst}|file={saved}");
                    if (saved >= 30) continue;
                    Save(before, picture.Replace(".png", $"-cull{saved:00}-a.png")); Save(culled, picture.Replace(".png", $"-cull{saved++:00}-b.png"));
                }
                yield return null;
            }
            Debug.Log($"MAP_SHOT_CULL|views={views}|changed={changed}|rooms={visibility.RoomCount}|portals={visibility.PortalCount}|pieces={visibility.PieceCount}|hidden={hidden / views:F0}|lamps={visibility.LampCount}|off={off / views:F1}");
            Time.timeScale = 1;
            var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            foreach (var (name, at, yaw) in new[] { ("salon", new Vector3(0, 3.35f, 9), 0f), ("ballroom", new Vector3(0, 3.35f, 34), 0f), ("gallery", new Vector3(9.5f, 3.35f, 8), 0f), ("guest", new Vector3(-25, 3.35f, 10), 90f) })
            {
                camera.transform.SetPositionAndRotation(at, Quaternion.Euler(5, yaw, 0));
                var sums = new[] { new System.Collections.Generic.List<float>(), new System.Collections.Generic.List<float>() };
                var calls = new long[2];
                for (int round = 0; round < 12; round++)
                {
                    int side = round % 2;
                    PalaceVisibility.Suspended = side == 0;
                    for (int i = 0; i < 8; i++) yield return null;
                    for (float t = 0; t < .8f; t += Time.unscaledDeltaTime) { yield return null; sums[side].Add(Time.unscaledDeltaTime * 1000); if (draws.LastValue > 0) calls[side] = draws.LastValue; }
                }
                foreach (var side in sums) side.Sort();
                PalaceVisibility.Suspended = false;
                long heap = System.GC.GetTotalMemory(false);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) visibility.Refresh();
                watch.Stop();
                heap = (System.GC.GetTotalMemory(false) - heap) / 20;
                Debug.Log($"MAP_SHOT_CULL|frame|{name}|all={sums[0][sums[0].Count / 2]:F1}ms|culled={sums[1][sums[1].Count / 2]:F1}ms|draws={calls[0]}>{calls[1]}|hidden={visibility.HiddenPieces}|off={visibility.LampsOff}|refresh={watch.Elapsed.TotalMilliseconds / 20:F2}ms|heap={heap}B");
            }
            draws.Dispose();
        }

        private static IEnumerator MeasureFrames(int messes, string picture)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (FindFirstObjectByType<Playground>() is { } map && map.OfflinePlayer) Stand(map.OfflinePlayer);
            var pipeline = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            int msaa = pipeline.msaaSampleCount;
            float scale = pipeline.renderScale, distance = pipeline.shadowDistance;
            var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type != LightType.Directional && l.shadows != LightShadows.None).ToArray();
            var modes = lamps.Select(l => l.shadows).ToArray();
            void Restore()
            {
                pipeline.msaaSampleCount = msaa; pipeline.renderScale = scale; pipeline.shadowDistance = distance;
                for (int i = 0; i < lamps.Length; i++) lamps[i].shadows = modes[i];
            }
            var cases = new (string Name, System.Action Apply)[]
            {
                ("baseline", () => { }), ("native", () => pipeline.renderScale = 1), ("no-msaa", () => pipeline.msaaSampleCount = 1),
                ("no-lamp-shadows", () => { foreach (var lamp in lamps) lamp.shadows = LightShadows.None; }),
                ("no-shadows", () => pipeline.shadowDistance = 0), ("scale-0.7", () => pipeline.renderScale = .7f),
                ("scale-0.25", () => pipeline.renderScale = .25f), ("baseline-again", () => { })
            };
            var piles = new System.Collections.Generic.List<Facility.MessLook>();
            var shadows = new System.Collections.Generic.List<UnityEngine.Rendering.ShadowCastingMode>();
            if (messes > 0)
            {
                // Another player's deposits in view, then the same pile with one part of its look removed at a time.
                void Show(bool look, bool odor, bool ring, bool shadow)
                {
                    for (int i = 0; i < piles.Count; i++)
                    {
                        piles[i].Look.SetActive(look);
                        if (piles[i].Odor) piles[i].Odor.gameObject.SetActive(odor);
                        foreach (var renderer in piles[i].GetComponentsInChildren<Renderer>(true)) if (renderer.name == "Stool radius") renderer.enabled = ring;
                        piles[i].Look.GetComponent<Renderer>().shadowCastingMode = shadow ? shadows[i] : UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                void Drop()
                {
                    var world = FindFirstObjectByType<Playground>();
                    var player = world.OfflinePlayer;
                    for (int i = 0; i < messes; i++)
                    {
                        var spread = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (1.6f * Mathf.Sqrt((i + .5f) / messes));
                        int index = world.AddPortion(i % 3 == 0 ? MessKind.LooseStool : MessKind.Dropping, player.transform.position + player.transform.forward * 2.4f + spread,
                            -1, player, new Portion(new Author(9), i % 3 == 0 ? StoolKind.Loose : StoolKind.Soft, 12));
                        piles.Add(world.Messes[index].GetComponent<Facility.MessLook>());
                        shadows.Add(piles[^1].Look.GetComponent<Renderer>().shadowCastingMode);
                    }
                    Debug.Log($"MAP_SHOT_MESS|count={piles.Count}|triangles={string.Join(",", piles.Take(4).Select(p => p.Look.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3))}");
                }
                cases = new (string Name, System.Action Apply)[]
                {
                    ("clean", () => { }), ($"mess-{messes}", Drop), ("no-odor", () => Show(true, false, true, true)), ("no-ring", () => Show(true, true, false, true)),
                    ("no-mess-shadow", () => Show(true, true, true, false)),
                    // Alternate, so load from other programs falls on both sides alike.
                    ("hidden", () => Show(false, false, false, false)), ("shown", () => Show(true, true, true, true)),
                    ("hidden", () => Show(false, false, false, false)), ("shown", () => Show(true, true, true, true)),
                    ("hidden", () => Show(false, false, false, false)), ("shown", () => Show(true, true, true, true)),
                    ("hidden", () => Show(false, false, false, false)), ("shown", () => Show(true, true, true, true))
                };
            }
            // Other programs only ever add time, so the fastest tenth of the frames is the fair comparison on a busy machine.
            float Best(System.Collections.Generic.List<float> values) { values.Sort(); return values.Count == 0 ? 0 : values[values.Count / 10]; }
            var scripts = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, "BehaviourUpdate");
            var late = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, "LateBehaviourUpdate");
            var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var passes = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            var triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            var garbage = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            foreach (var (name, apply) in cases)
            {
                Restore(); apply();
                var update = new System.Collections.Generic.List<float>();
                var lateUpdate = new System.Collections.Generic.List<float>();
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime) yield return null;
                var frames = new System.Collections.Generic.List<float>();
                for (float t = 0; t < 4; t += Time.unscaledDeltaTime)
                {
                    yield return null;
                    frames.Add(Time.unscaledDeltaTime * 1000);
                    update.Add(scripts.LastValue / 1e6f);
                    lateUpdate.Add(late.LastValue / 1e6f);
                }
                frames.Sort();
                Debug.Log($"MAP_SHOT_PERF|{name}|{Screen.width}x{Screen.height}|frames={frames.Count}|avg={frames.Average():F1}ms|p50={frames[frames.Count / 2]:F1}ms|p99={frames[frames.Count * 99 / 100]:F1}ms|max={frames[^1]:F1}ms|best={frames[frames.Count / 10]:F1}ms|update={Best(update):F2}ms|late={Best(lateUpdate):F2}ms|draws={draws.LastValue}|setpass={passes.LastValue}|tris={triangles.LastValue}|gc={garbage.LastValue}B|scale={pipeline.renderScale:F2}|msaa={pipeline.msaaSampleCount}|lampShadows={lamps.Length}");
            }
            if (!string.IsNullOrEmpty(picture)) { ScreenCapture.CaptureScreenshot(picture); for (int i = 0; i < 10; i++) yield return null; }
            Restore();
            scripts.Dispose(); late.Dispose(); draws.Dispose(); passes.Dispose(); triangles.Dispose(); garbage.Dispose();
        }

        private string scene, output;

        private IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            for (float t = 0; t < 4f; t += Time.unscaledDeltaTime) yield return null;
            Debug.Log($"MAP_SHOT|scene={scene}|ambientMode={RenderSettings.ambientMode}|ambient={RenderSettings.ambientLight}|lights={FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled)}|camera={(UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.position.ToString() : "none")}");
            foreach (var cam in FindObjectsByType<UnityEngine.Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Debug.Log($"MAP_SHOT_CAM|{cam.name}|enabled={cam.enabled}|active={cam.gameObject.activeInHierarchy}|tag={cam.tag}|target={(cam.targetTexture != null)}|scene={cam.gameObject.scene.name}|depth={cam.depth}|mask={cam.cullingMask}");
            var world = FindFirstObjectByType<Playground>();
            Debug.Log($"MAP_SHOT_WORLD|playground={(world != null)}|player={(world != null && world.OfflinePlayer != null)}|rig={(world != null && world.Camera != null)}|output={(world != null && world.Camera != null && world.Camera.Output != null ? world.Camera.Output.name + ":" + world.Camera.Output.enabled : "none")}|brain={(world != null && world.Camera != null && world.Camera.Brain != null && world.Camera.Brain.enabled)}|bound={(world != null && world.Camera != null && world.Camera.Target != null)}");
            if (world != null && world.OfflinePlayer != null)
                Debug.Log($"MAP_SHOT_PLAYER|pos={world.OfflinePlayer.transform.position}|spawns={string.Join(";", world.Spawns.Select(t => t.position.ToString()))}|grounded={world.OfflinePlayer.GetComponent<CharacterController>().isGrounded}");
            if (args.Contains("-map-shot-perf")) { int.TryParse(Argument(args, "-map-shot-mess"), out int messes); yield return MeasureFrames(messes, output); Application.Quit(); yield break; }
            if (args.Contains("-map-shot-cull") && world && FindFirstObjectByType<PalaceVisibility>() is { } visibility)
            { yield return CompareCulling(world, visibility, output); Application.Quit(); yield break; }
            void Capture(string file)
            {
                if (!args.Contains("-map-shot-offscreen") || !world || !world.Camera.Output)
                {
                    ScreenCapture.CaptureScreenshot(file);
                    return;
                }
                // Hidden windows may skip presenting their backbuffer.
                Canvas.ForceUpdateCanvases();
                var camera = world.Camera.Output;
                var previous = camera.targetTexture;
                var active = RenderTexture.active;
                var target = RenderTexture.GetTemporary(1280, 720, 24);
                var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                try
                {
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    image.Apply();
                    System.IO.File.WriteAllBytes(file, image.EncodeToPNG());
                    Debug.Log("MAP_SHOT_OFFSCREEN|" + file);
                }
                finally
                {
                    camera.targetTexture = previous;
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(target);
                    Destroy(image);
                }
            }

            if (args.Contains("-map-shot-outfits") && world && world.OfflinePlayer)
            {
                var player = world.OfflinePlayer;
                player.GetComponent<Input.PlayerInput>().enabled = false;
                var appearance = player.GetComponent<PlayerAppearance>();
                foreach (var type in new[] { PlayerBodyType.Swift, PlayerBodyType.Balanced, PlayerBodyType.Tall })
                {
                    appearance.SetBodyType(type);
                    for (int i = 0; i < appearance.Catalog.Count; i++)
                    {
                        appearance.ApplyOutfit(i);
                        yield return null;
                        yield return null;
                        CaptureOutfit(appearance, output.Replace(".png", $"-{type}-{i}.png"));
                    }
                }
            }
            else if (args.Contains("-map-shot-tour") && world != null && world.OfflinePlayer != null)
            {
                // A short walk through the map with the real Player camera: each spawn, the ceiling, a toilet, a mirror.
                var player = world.OfflinePlayer; var controller = player.GetComponent<CharacterController>();
                int shot = 0;
                IEnumerator Shoot(Vector3 at, Vector3 look, string label)
                {
                    controller.enabled = false; player.transform.position = at; controller.enabled = true; Physics.SyncTransforms();
                    player.LookAt(look);
                    for (float t = 0; t < .6f; t += Time.unscaledDeltaTime) yield return null;
                    yield return new WaitForEndOfFrame();
                    var file = output.Replace(".png", $"-{shot++:00}-{label}.png");
                    Capture(file);
                    Debug.Log($"MAP_SHOT_VIEW|{label}|{file}|pos={player.transform.position}|grounded={controller.isGrounded}");
                    yield return null; yield return null;
                }
                Vector3 Floor(Vector3 p) => new Vector3(p.x, world.Spawns[0].position.y, p.z);
                foreach (var spawn in world.Spawns) yield return Shoot(spawn.position, spawn.position + spawn.forward * 4f + Vector3.up * .8f, "spawn");
                var first = world.Spawns[0].position;
                if (MapRules.Current.Palace || MapRules.Current.Prison)
                {
                    foreach (var roll in FindObjectsByType<Facility.PaperRoll>(FindObjectsSortMode.None)
                        .Where(r => r.transform.parent && r.transform.parent.Find("Paper stand")).Take(2))
                    {
                        var toiletForRoll = roll.GetComponentInParent<Facility.Toilet>();
                        var at = toiletForRoll ? toiletForRoll.Anchor.position : roll.transform.position +
                            new Vector3(-.9f, 0, 0);
                        at.y = roll.transform.parent.Find("Paper stand").position.y + .025f;
                        yield return Shoot(at, roll.transform.position, "paper");
                    }
                    yield return Shoot(first, first + world.Spawns[0].forward * .25f, "overview");
                }
                yield return Shoot(first, first + Vector3.up * 5f + world.Spawns[0].forward * 1.5f, "ceiling");
                var toilet = FindObjectsByType<Facility.Toilet>(FindObjectsSortMode.None).Where(t => !t.name.Contains("_M_") && (t.GetComponentInParent<Facility.StallDoor>() == null || t.GetComponentInParent<Facility.StallDoor>().State != Facility.StallDoorState.Locked)).OrderBy(t => Vector3.Distance(t.transform.position, first)).FirstOrDefault();
                if (toilet != null)
                {
                    var front = Vector3.ProjectOnPlane(toilet.Anchor.position - toilet.TargetCenter, Vector3.up).normalized;
                    var door = toilet.GetComponentInParent<Facility.StallDoor>(); if (door != null) door.ApplySharedState(Facility.StallDoorState.Open);
                    // Inside the open stall, between the toilet and the door, looking at the bowl and then the flush button.
                    var standAt = MapRules.Current.Palace
                        ? toilet.Anchor.position + toilet.Anchor.forward * .85f
                        : Floor(toilet.Anchor.position + toilet.Anchor.forward * .45f);
                    yield return Shoot(standAt, toilet.TargetCenter, "toilet");
                    var button = toilet.GetComponentInChildren<Facility.ToiletFlushButton>(true);
                    if (button != null)
                    {
                        yield return Shoot(standAt, button.transform.position, "flush");
                        var input = player.GetComponent<Input.PlayerInput>(); input.RefreshFocus();
                        var under = Physics.RaycastAll(player.transform.position + Vector3.up, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Select(h => $"{h.collider.name}@{h.point.y:F2}");
                        var eye = world.Camera != null && world.Camera.Output != null ? world.Camera.Output.transform.position : Vector3.zero;
                        Debug.Log($"MAP_SHOT_UNDER|{string.Join(",", under)}|eye={eye}|toButton={Vector3.Distance(eye, button.transform.position):F2}");
                        Debug.Log($"MAP_SHOT_FLUSH|button={button.transform.position}|toilet={toilet.transform.position}|center={toilet.TargetCenter}|anchor={toilet.Anchor.position}|focus={(input.Focus is Component focused ? focused.name : "none")}");
                    }
                }
                var mirror = FindObjectsByType<Facility.PlanarMirror>(FindObjectsSortMode.None).OrderBy(m => Vector3.Distance(m.transform.position, first)).FirstOrDefault();
                if (mirror != null && mirror.Surface != null)
                {
                    var glass = mirror.Surface.bounds.center; var room = mirror.transform.position;
                    var at = Floor(Vector3.Lerp(glass, room, .6f));
                    if (MapRules.Current.Palace)
                    {
                        at = room + mirror.transform.forward * 1.1f;
                        at.y = FindFirstObjectByType<Facility.Toilet>().Anchor.position.y;
                    }
                    yield return Shoot(at, glass, "mirror");
                }
                var portal = FindObjectsByType<Portal>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Portal_Forward");
                if (portal != null)
                {
                    // Stand in the portal room just before the crossing line, looking on through it.
                    var before = Floor(portal.transform.position - Vector3.right * 1.2f);
                    yield return Shoot(before, before + Vector3.right * 5f + Vector3.up * 1.4f, "portal-room");
                    yield return Shoot(before, before - Vector3.right * 5f + Vector3.up * 1.4f, "portal-back");
                }
                var corridor = world.Spawns[Mathf.Min(2, world.Spawns.Length - 1)].position; // M corridor
                yield return Shoot(corridor, corridor + Vector3.right * 6f + Vector3.up * .8f, "corridor-m");
                Debug.Log($"MAP_SHOT_COUNTS|toilets={FindObjectsByType<Facility.Toilet>(FindObjectsSortMode.None).Length}|mirrors={FindObjectsByType<Facility.PlanarMirror>(FindObjectsSortMode.None).Length}|portals={FindObjectsByType<Portal>(FindObjectsSortMode.None).Length}|ceilingRenderers={FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.name.ToLowerInvariant().Contains("ceiling"))}|ceilingVisible={FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.name.ToLowerInvariant().Contains("ceiling") && r.enabled && r.gameObject.activeInHierarchy)}");
            }
            else
            {
                yield return new WaitForEndOfFrame();
                Capture(output);
            }
            for (int i = 0; i < 10; i++) yield return null;
            Application.Quit();
        }
    }
}
