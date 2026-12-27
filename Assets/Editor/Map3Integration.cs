using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Facility;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class Map3Integration
    {
        public const string ScenePath = "Assets/Scenes/Map3.unity";
        private const string ModelPath = "Assets/Art/Map3/Map3_Backrooms.fbx";
        // The FBX is modelled at real-world size, but the player is a 2.05 m CharacterController: stall door
        // openings (1.86 m) blocked it and the 2.6 m ceiling felt low. Scale the whole map uniformly so doors
        // clear 2.2 m and the ceiling sits at ~3.1 m. Everything placed below is measured after scaling.
        public const float MapScale = 1.2f;

        [MenuItem("NatureCalls/Connect Map3 To Lobby")]
        public static void Apply()
        {
            if (!File.Exists(ModelPath)) throw new FileNotFoundException("Map3 FBX is missing", ModelPath);
            ConfigureModelImport();
            var scene = File.Exists(ScenePath) ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Map3_Backrooms");
            if (root == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                root = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                root.name = "Map3_Backrooms";
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            root.transform.localScale = (source != null ? source.transform.localScale : Vector3.one) * MapScale;
            Physics.SyncTransforms();
            ConfigureGeometry(root.transform);
            ConfigureCeilings(root.transform);
            ConfigureWorld(scene, root.transform);
            ConfigureLobby(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save Map3.");
            AssetDatabase.SaveAssets();
            Debug.Log("MAP3_LOBBY_INTEGRATION_OK");
        }

        public static void CaptureCheckScreenshots()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var world = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<NatureCalls.Map.Playground>(true)).FirstOrDefault();
            var camera = world?.Camera?.Output ?? UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            if (camera == null) throw new InvalidOperationException("Map3 has no output camera for screenshots.");
            // Shots borrow the scene's player camera; put it back exactly as it was afterwards.
            camera.transform.GetPositionAndRotation(out var savedPosition, out var savedRotation);
            var directory = Path.Combine(Application.dataPath, "..", "Artifacts", "Map3Check");
            Directory.CreateDirectory(directory);
            RenderShot(camera, directory, "ceiling", Scaled(new Vector3(6, 1.55f, 2.2f)), Scaled(new Vector3(6, 2.6f, 2.2f)));
            RenderShot(camera, directory, "stall", Scaled(new Vector3(6, 1.4f, 1.65f)), Scaled(new Vector3(6, 1.2f, 2.45f)));
            RenderShot(camera, directory, "mirror", Scaled(new Vector3(1.5f, 1.55f, 1.5f)), Scaled(new Vector3(0, 1.2f, 0)));
            var mapRoot = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Map3_Backrooms")?.transform;
            var forward = mapRoot == null ? null : FindNamed(mapRoot, "Portal_Forward");
            var back = mapRoot == null ? null : FindNamed(mapRoot, "Portal_Back");
            var forwardPortal = forward?.GetComponent<Portal>();
            var backPortal = back?.GetComponent<Portal>();
            if (forwardPortal != null)
            {
                var direction = Vector3.right;
                var p = forward.position + Vector3.left * 2f + Vector3.up * 1.55f;
                var rotation = Quaternion.LookRotation(direction, Vector3.up);
                var before = RenderShot(camera, directory, "portal_before", p, p + direction * 4f, rotation);
                var after = RenderShot(camera, directory, "portal_after", p + forwardPortal.Offset, p + forwardPortal.Offset + direction * 4f, rotation);
                var diff = AveragePixelDifference(before, after);
                File.WriteAllText(Path.Combine(directory, "portal_seam_diff.txt"), $"forward={diff:F6}\n");
                Debug.Log($"MAP3_PORTAL_SEAM_DIFF|forward={diff:F6}");
            }
            if (backPortal != null)
            {
                var direction = Vector3.left;
                var p = back.position + Vector3.right * 2f + Vector3.up * 1.55f;
                var rotation = Quaternion.LookRotation(direction, Vector3.up);
                var before = RenderShot(camera, directory, "portal_back_before", p, p + direction * 4f, rotation);
                var after = RenderShot(camera, directory, "portal_back_after", p + backPortal.Offset, p + backPortal.Offset + direction * 4f, rotation);
                var diff = AveragePixelDifference(before, after);
                File.AppendAllText(Path.Combine(directory, "portal_seam_diff.txt"), $"back={diff:F6}\n");
                Debug.Log($"MAP3_PORTAL_SEAM_DIFF|back={diff:F6}");
            }
            // Rendering here used to leave the player camera disabled and moved, and saving the scene stored
            // that: Map3 then rendered black in Player builds. Restore it and do not save.
            camera.transform.SetPositionAndRotation(savedPosition, savedRotation);
            camera.enabled = true;
            Debug.Log($"MAP3_SCREENSHOTS_OK|directory={directory}");
        }

        private static Vector3 Scaled(Vector3 unscaled) => new(unscaled.x * MapScale, unscaled.y, unscaled.z * MapScale);

        private static Color32[] RenderShot(UnityEngine.Camera camera, string directory, string name, Vector3 position, Vector3 target)
        {
            return RenderShot(camera, directory, name, position, target, Quaternion.LookRotation(target - position, Vector3.up));
        }

        private static Color32[] RenderShot(UnityEngine.Camera camera, string directory, string name, Vector3 position, Vector3 target, Quaternion rotation)
        {
            camera.enabled = false;
            camera.transform.SetPositionAndRotation(position, rotation);
            var texture = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            var pixels = image.GetPixels32();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            camera.targetTexture = null;
            RenderTexture.active = previous;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            return pixels;
        }

        private static float AveragePixelDifference(Color32[] a, Color32[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return float.PositiveInfinity;
            double total = 0;
            for (var i = 0; i < a.Length; i++)
                total += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
            return (float)(total / (a.Length * 3.0 * 255.0));
        }

        private static void ConfigureModelImport()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) return;
            importer.bakeAxisConversion = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.SaveAndReimport();
        }

        private static void ConfigureGeometry(Transform root)
        {
            foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                // Structure meshes combine floor, walls and ceiling. A bounds box fills
                // the corridor, so preserve the source triangles as static non-convex
                // collision. Replacing colliders makes this operation idempotent.
                foreach (var collider in mesh.GetComponents<Collider>()) Object.DestroyImmediate(collider);
                // Floor decoration inside stalls (StallProps_*) sat right inside the doorway and blocked entry.
                if (mesh.name.StartsWith("StallProps_", StringComparison.Ordinal)) continue;
                var filter = mesh.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            EnsureWalkableFloorSupport(root);
            foreach (var name in new[] { "Segment_N", "Segment_M" })
            {
                var segment = root.Find(name); if (segment == null) continue;
                var pipe = segment.GetComponent<Pipe>() ?? segment.gameObject.AddComponent<Pipe>();
                foreach (var stall in segment.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Stall_", StringComparison.Ordinal)).ToArray())
                    ConfigureStall(stall, pipe);
            }
            Debug.Log($"MAP3_SOCKET_COUNTS|paper={root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Socket_PaperRoll", StringComparison.Ordinal))}|holder={root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Socket_RollHolder", StringComparison.Ordinal))}|toolbox={root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Socket_Toolbox", StringComparison.Ordinal))}|mop={root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Socket_Mop", StringComparison.Ordinal))}");
            var roomRoot = root.Find("Rooms") ?? root;
            foreach (var mirror in roomRoot.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Mirror_", StringComparison.Ordinal)))
                if (mirror.GetComponent<PlanarMirror>() == null) mirror.gameObject.AddComponent<PlanarMirror>();
            if (root.GetComponent<NearestMirrorSelector>() == null) root.gameObject.AddComponent<NearestMirrorSelector>();
            foreach (var flicker in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Light_Flicker_", StringComparison.Ordinal)))
            {
                var light = flicker.GetComponentInChildren<Light>();
                if (light == null) { light = new GameObject("Realtime light").AddComponent<Light>(); light.type = LightType.Point; light.range = 8; light.intensity = 2.5f; light.transform.SetParent(flicker, false); }
                if (flicker.GetComponent<LightFlicker>() == null) flicker.gameObject.AddComponent<LightFlicker>();
            }
            var r0 = FindNamed(root, "Room_R0");
            var r2 = FindNamed(root, "Room_R2");
            if (r0 == null || r2 == null) throw new InvalidOperationException("Map3 requires Room_R0 and Room_R2 for portal offsets.");
            var offset = r0.position - r2.position;
            ConfigurePortal(root, "Portal_Forward", 1, offset);
            ConfigurePortal(root, "Portal_Back", -1, -offset);
            Debug.Log($"MAP3_PORTAL_LAYOUT|r0={r0.position}|r2={r2.position}|offset={offset}");
        }

        private static void ConfigureStall(Transform stall, Pipe pipe)
        {
            var children = stall.GetComponentsInChildren<Transform>(true).Where(t => t != null).ToArray();
            var cleanup = new List<GameObject>();
            var doorLeaf = children
                .FirstOrDefault(t => t.name == stall.name.Replace("Stall_", "Door_"));
            var door = stall.GetComponent<StallDoor>() ?? stall.gameObject.AddComponent<StallDoor>();
            door.DoorLeaf = door.DoorColliderPivot = doorLeaf ?? stall;
            var kind = GetKind(stall.name);
            var mirrored = stall.GetComponentsInParent<Transform>(true).Any(t => t.name == "Segment_M");
            door.OpenAngle = mirrored ? -95 : 95;
            if (kind == "Ajar") door.OpenAngle = mirrored ? -28 : 28;
            if (kind is "PipeChase" or "Janitor" or "Empty") door.OpenAngle = mirrored ? -80 : 80;
            SetPrivate(door, "initialState", kind is "Engaged" or "OutOfOrder" ? StallDoorState.Locked : StallDoorState.Closed);
            if (kind is "Ajar" or "PipeChase" or "Janitor" or "Empty") SetPrivate(door, "initialState", StallDoorState.Open);
            var toiletVisual = children.FirstOrDefault(t => t.name.StartsWith("Toilet_", StringComparison.Ordinal));
            if (toiletVisual != null && kind is not ("PipeChase" or "Janitor" or "Empty"))
            {
                var toilet = toiletVisual.GetComponent<Toilet>() ?? toiletVisual.gameObject.AddComponent<Toilet>();
                toilet.Interior = toiletVisual;
                toilet.Anchor = Child(toiletVisual, "Posture anchor", Vector3.back * .65f + Vector3.up * .15f);
                var doorDirection = Vector3.ProjectOnPlane(doorLeaf.position - toiletVisual.position, Vector3.up);
                // Stalls are laid out on the world axes; snap so the hinge offset of the door leaf does not skew it.
                doorDirection = Mathf.Abs(doorDirection.x) > Mathf.Abs(doorDirection.z) ? new Vector3(Mathf.Sign(doorDirection.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(doorDirection.z));
                var toiletBody = toiletVisual.GetComponent<Renderer>();
                if (toiletBody != null)
                {
                    // FBX axis conversion differs between the mirrored segments, so work in world space. The
                    // Anchor marks the front of the toilet (the side facing the door): the bowl estimate
                    // (Toilet.EstimatedBowl) and the flush button (tank at the back) are derived from it. It
                    // used to sit behind the toilet against the wall, which put both on the wrong side.
                    var model = toiletBody.bounds;
                    float reach = Mathf.Abs(Vector3.Dot(model.extents, doorDirection));
                    var front = new Vector3(model.center.x, toiletVisual.position.y + .15f, model.center.z) + doorDirection * (reach + .12f);
                    toilet.Anchor.SetPositionAndRotation(front, Quaternion.LookRotation(doorDirection, Vector3.up));
                    ClampAnchorToStall(toilet.Anchor, stall, doorLeaf);
                }
                toilet.SetPipe(pipe);
                var flush = Child(toiletVisual, "Flush handle target", Vector3.up * .8f + Vector3.forward * .2f);
                toilet.SetFlushTarget(flush);
                var button = flush.GetComponent<ToiletFlushButton>();
                if (button == null) button = Undo.AddComponent<ToiletFlushButton>(flush.gameObject);
                button.SetToilet(toilet);
                flush.gameObject.SetActive(true);
                flush.gameObject.layer = 0;
                var flushCollider = flush.GetComponent<BoxCollider>();
                if (flushCollider == null) flushCollider = Undo.AddComponent<BoxCollider>(flush.gameObject);
                if (flushCollider == null) throw new InvalidOperationException("Could not add flush button collider.");
                flushCollider.size = new Vector3(.07f, .07f, .07f);
                foreach (var socket in children.Where(t => t.name.StartsWith("Socket_PaperRoll", StringComparison.Ordinal)).ToArray())
                {
                var rollPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Supplies/Supplies-PaperRoll.fbx");
                if (rollPrefab == null) continue;
                var existingRolls = socket.GetComponentsInChildren<PaperRoll>(true);
                var itemObject = existingRolls.FirstOrDefault()?.gameObject;
                var duplicateObjects = existingRolls.Skip(1).Select(duplicate => duplicate.gameObject).ToArray();
                if (itemObject == null)
                {
                    itemObject = PrefabUtility.InstantiatePrefab(rollPrefab, socket.gameObject.scene) as GameObject;
                    itemObject.transform.SetParent(socket, false);
                }
                itemObject.name = "PaperRoll";
                var item = itemObject.GetComponent<PaperRoll>() ?? itemObject.AddComponent<PaperRoll>();
                item.InteractionDistance = 1.5f;
                if (itemObject.GetComponentInChildren<Collider>(true) == null) itemObject.AddComponent<BoxCollider>();
                // A default BoxCollider is a 1 m cube: an invisible block in every stall that lifted players
                // half a metre off the floor. Fit it to the roll model.
                var rollBox = itemObject.GetComponent<BoxCollider>();
                var rollRenderers = itemObject.GetComponentsInChildren<Renderer>(true);
                if (rollBox != null && rollRenderers.Length > 0)
                {
                    var rollBounds = rollRenderers[0].bounds;
                    foreach (var renderer in rollRenderers) rollBounds.Encapsulate(renderer.bounds);
                    rollBox.center = itemObject.transform.InverseTransformPoint(rollBounds.center);
                    var local = itemObject.transform.InverseTransformVector(rollBounds.size);
                    rollBox.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
                }
                var body = itemObject.GetComponent<Rigidbody>();
                if (body == null) body = Undo.AddComponent<Rigidbody>(itemObject);
                if (body == null) throw new InvalidOperationException($"Could not add Rigidbody to {itemObject.name}.");
                body.isKinematic = true; body.useGravity = false;
                    cleanup.AddRange(duplicateObjects);
                }
            }
            var holderSocket = children.FirstOrDefault(t => t.name.StartsWith("Socket_RollHolder", StringComparison.Ordinal));
            EnsureStaticModel(holderSocket, "Assets/Art/Models/Supplies/Supplies-PaperRollHolder.fbx", "PaperRollHolder");
            var toolboxSocket = children.FirstOrDefault(t => t.name.StartsWith("Socket_Toolbox", StringComparison.Ordinal));
            var mopSocket = children.FirstOrDefault(t => t.name.StartsWith("Socket_Mop", StringComparison.Ordinal));
            if (toolboxSocket != null && mopSocket != null)
            {
                EnsureStaticModel(toolboxSocket, "Assets/Art/Models/Tools/Tools-Toolbox.fbx", "Toolbox");
                EnsureStaticModel(mopSocket, "Assets/Art/Models/Tools/Tools-Mop.fbx", "Mop");
                var box = toolboxSocket.gameObject.GetComponent<Toolbox>() ?? toolboxSocket.gameObject.AddComponent<Toolbox>();
                var mop = mopSocket.gameObject.GetComponent<Mop>() ?? mopSocket.gameObject.AddComponent<Mop>();
                box.Mop = mop;
                if (toolboxSocket.GetComponentInChildren<Collider>(true) == null) toolboxSocket.gameObject.AddComponent<BoxCollider>();
                var body = mopSocket.GetComponent<Rigidbody>();
                if (body == null) body = Undo.AddComponent<Rigidbody>(mopSocket.gameObject);
                if (body == null) throw new InvalidOperationException($"Could not add Rigidbody to {mopSocket.name}.");
                body.isKinematic = true; body.useGravity = false;
            }
            foreach (var duplicate in cleanup) if (duplicate != null) Object.DestroyImmediate(duplicate);
        }

        private static void ClampAnchorToStall(Transform anchor, Transform stall, Transform doorLeaf)
        {
            var bounds = new Bounds();
            var first = true;
            foreach (var renderer in stall.GetComponentsInChildren<Renderer>(true))
            {
                var world = renderer.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var point = stall.InverseTransformPoint(new Vector3(
                        (i & 1) == 0 ? world.min.x : world.max.x,
                        (i & 2) == 0 ? world.min.y : world.max.y,
                        (i & 4) == 0 ? world.min.z : world.max.z));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            if (first) return;
            var local = stall.InverseTransformPoint(anchor.position);
            local.x = Mathf.Clamp(local.x, bounds.min.x + .05f, bounds.max.x - .05f);
            local.y = Mathf.Clamp(local.y, bounds.min.y + .05f, bounds.max.y - .05f);
            local.z = Mathf.Clamp(local.z, bounds.min.z + .05f, bounds.max.z - .05f);
            anchor.position = stall.TransformPoint(local);
            // Stay inside the closed door (anchor.forward points at it): at least 0.15 m short of the door plane.
            float pastDoor = Vector3.Dot(anchor.position - doorLeaf.position, anchor.forward) + .15f;
            if (pastDoor > 0) anchor.position -= anchor.forward * pastDoor;
        }

        private static GameObject EnsureStaticModel(Transform socket, string path, string name)
        {
            if (socket == null) return null;
            var existing = socket.Find(name)?.gameObject;
            if (existing != null) return existing;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var instance = PrefabUtility.InstantiatePrefab(prefab, socket.gameObject.scene) as GameObject;
            instance.name = name;
            instance.transform.SetParent(socket, false);
            return instance;
        }

        private static void EnsureWalkableFloorSupport(Transform root)
        {
            foreach (var section in root.GetComponentsInChildren<Transform>(true)
                         .Where(t => t.name.StartsWith("Corridor_", StringComparison.Ordinal) || t.name.StartsWith("Room_", StringComparison.Ordinal)))
            {
                var renderers = section.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                var bounds = renderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                // Supports live at the scene root (see below), so look for them there; root.Find never matched and
                // every rerun added another set.
                var supportName = $"Map3 Walkable Floor {section.name}";
                var supports = root.gameObject.scene.GetRootGameObjects().Where(o => o.name == supportName).ToArray();
                foreach (var extra in supports.Skip(1)) Object.DestroyImmediate(extra);
                var support = supports.FirstOrDefault();
                if (support == null)
                {
                    support = new GameObject($"Map3 Walkable Floor {section.name}");
                    // Bounds are in Unity world axes; keep the support unrotated because
                    // the FBX root carries the Blender Z-up to Unity Y-up conversion.
                    support.transform.SetParent(null, true);
                    support.AddComponent<BoxCollider>();
                }
                else support.transform.SetParent(null, true);
                support.transform.position = new Vector3(bounds.center.x, bounds.min.y + .025f, bounds.center.z);
                var collider = support.GetComponent<BoxCollider>();
                collider.size = new Vector3(Mathf.Max(.1f, bounds.size.x), .05f, Mathf.Max(.1f, bounds.size.z));
                collider.center = Vector3.zero;
            }
        }

        private static void ConfigurePortal(Transform root, string name, int direction, Vector3 offset)
        {
            var marker = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name); if (marker == null) return;
            var portal = marker.GetComponent<Portal>() ?? marker.gameObject.AddComponent<Portal>();
            portal.CrossingDirectionX = direction; portal.CrossingAxis = Vector3.right; portal.Offset = offset; portal.ZoneSize = new Vector3(4.4f, 2.6f, 6.6f);
        }

        private static void ConfigureWorld(Scene scene, Transform root)
        {
            var world = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Map.Playground>(true)).FirstOrDefault();
            if (world == null) world = new GameObject("Playground").AddComponent<Map.Playground>();
            world.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAppearanceSetup.PlayerPath); world.StartOffline = true;
            if (world.Camera == null)
            {
                var templateScene = EditorSceneManager.OpenScene("Assets/Scenes/Playground.unity", OpenSceneMode.Additive);
                var template = templateScene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Map.Playground>(true)).First();
                var source = new GameObject("Local camera rig");
                SceneManager.MoveGameObjectToScene(source, templateScene);
                foreach (var rootObject in new[] { template.Camera.transform.root, template.Camera.Eye.root,
                    template.Camera.Shoulder.root, template.Camera.FirstPerson.transform.root,
                    template.Camera.ThirdPerson.transform.root }.Distinct()) rootObject.SetParent(source.transform, true);
                SceneManager.SetActiveScene(scene);
                var rig = Object.Instantiate(source, scene) as GameObject;
                rig.name = "Local camera rig";
                world.Camera = rig.GetComponentInChildren<CameraController>(true);
                EditorSceneManager.CloseScene(templateScene, true);
            }
            ConfigureLighting(scene, root);
            ConfigureMirrors(root, world.Camera.Output);
            world.Spawns = Enumerable.Range(1, 4).Select(i => root.GetComponentsInChildren<Transform>(true).First(t => t.name == $"Marker_Spawn_{i:00}")).ToArray();
            Physics.SyncTransforms();
            foreach (var spawn in world.Spawns)
            {
                // Cast from above the whole corridor and choose the highest surface below
                // the marker. A cast starting above a marker can otherwise hit Ceiling_*
                // first and place the player inside the ceiling.
                var hits = Physics.RaycastAll(spawn.position + Vector3.up * 10f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
                var hit = hits.Where(h => !IsCeiling(h.collider.transform)).OrderBy(h => h.point.y).FirstOrDefault();
                if (hit.collider == null) hit = hits.OrderBy(h => h.point.y).FirstOrDefault();
                if (hit.collider != null)
                {
                    var position = spawn.position;
                    // The player's origin is at its feet (CharacterController centre = height / 2), so the
                    // spawn sits just above the floor. (The old +0.8 only matched the pitched Blender rotation.)
                    position.y = hit.point.y + .1f;
                    spawn.position = position;
                }
                // Markers keep the Blender empty's rotation (pitched 90°, forward pointing down). Players are
                // instantiated with the spawn rotation, so stand them upright facing the way the loop runs (+X,
                // the Portal crossing axis) toward the next room.
                spawn.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            }
            // The player camera must be enabled in the saved scene; Player builds render nothing otherwise.
            if (world.Camera.Output != null) world.Camera.Output.enabled = true;
        }

        // Map3 has no baked lighting data. With skybox ambient the Editor shows an
        // auto-generated probe, but a Player build gets black ambient, so the level
        // rendered black outside the few flicker lights. Use flat ambient like Map2 and
        // one shadowless fill light per corridor and room (buffers too, so the portal
        // seam looks the same on both sides).
        private static void ConfigureLighting(Scene scene, Transform root)
        {
            SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.6f, 0.56f);
            RenderSettings.ambientIntensity = 1f;
            var existing = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Map3 Fill Lights");
            if (existing != null) Object.DestroyImmediate(existing);
            var fills = new GameObject("Map3 Fill Lights");
            SceneManager.MoveGameObjectToScene(fills, scene);
            foreach (var section in root.GetComponentsInChildren<Transform>(true)
                         .Where(t => t.name.StartsWith("Corridor_", StringComparison.Ordinal) || t.name.StartsWith("Room_", StringComparison.Ordinal)))
            {
                var renderers = section.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                var bounds = renderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                var light = new GameObject($"Fill {section.name}").AddComponent<Light>();
                light.transform.SetParent(fills.transform, false);
                light.transform.position = new Vector3(bounds.center.x, bounds.max.y - .35f, bounds.center.z); // just under the ceiling
                light.type = LightType.Point;
                light.range = Mathf.Max(bounds.size.x, bounds.size.z) * .75f;
                light.intensity = 1.2f;
                light.color = new Color(1f, .97f, .88f);
                light.shadows = LightShadows.None;
            }
        }

        private static void ConfigureLobby(Scene scene)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(LobbyFlowBuilder.MapCatalogPath); var entries = Enumerable.Range(0, catalog.Count).Select(i => catalog[i]).ToList();
            if (entries.All(e => e.ScenePath != ScenePath)) entries.Add(new MapCatalog.Entry { DisplayName = "后室", ScenePath = ScenePath }); catalog.SetMaps(entries.ToArray()); EditorUtility.SetDirty(catalog);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            LobbyFlowBuilder.AddMatchHud();
        }

        private static string GetKind(string name) => new[] { "Normal", "Ajar", "Engaged", "PipeChase", "Janitor", "StallInStall", "Empty", "OutOfOrder" }.FirstOrDefault(k => name.Contains(k, StringComparison.Ordinal)) ?? "Normal";
        private static Transform FindNamed(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private const string MirrorMaterialPath = "Assets/Art/Map3/Map3MirrorSurface.mat";
        private const string MirrorMeshPath = "Assets/Art/Map3/Map3MirrorSurface.asset";
        private static void ConfigureMirrors(Transform root, UnityEngine.Camera viewer)
        {
            const string texturePath = "Assets/Art/Map3/Map3Mirror.renderTexture";
            var source = AssetDatabase.LoadAssetAtPath<RenderTexture>(texturePath);
            if (source == null)
            {
                source = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { name = "Map3Mirror" };
                AssetDatabase.CreateAsset(source, texturePath);
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MirrorMaterialPath);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(material, MirrorMaterialPath); }
            material.SetTexture("_BaseMap", source); material.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(material);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MirrorMeshPath);
            if (mesh == null) { mesh = new Mesh { name = "Map3 Mirror Surface" }; AssetDatabase.CreateAsset(mesh, MirrorMeshPath); }
            // Unit quad facing -Z with the U reversed (same convention as the dressing-room mirrors); the
            // surface transform's scale carries the glass size, so PlanarMirror.Size stays (1, 1).
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            mesh.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            foreach (var mirror in root.GetComponentsInChildren<PlanarMirror>(true))
            {
                // The FBX glass is the Mirror_* object itself: its pivot is the room centre and its axes are
                // Blender's (forward points down), so reflecting across it never worked and the glass showed
                // its flat base colour. Put a proper reflection quad on the glass, facing into the room.
                var glass = mirror.GetComponent<MeshRenderer>();
                var plane = mirror.transform.Find("Map3 Reflection Surface");
                if (glass == null) continue;
                glass.enabled = true;
                var bounds = glass.bounds;
                bool thinX = bounds.size.x < bounds.size.z;
                var toRoom = mirror.transform.position - bounds.center;
                var normal = thinX ? new Vector3(Mathf.Sign(toRoom.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toRoom.z));
                if (plane == null) { plane = new GameObject("Map3 Reflection Surface").transform; plane.SetParent(mirror.transform, false); }
                plane.SetPositionAndRotation(bounds.center + normal * .004f, Quaternion.LookRotation(-normal, Vector3.up));
                var parentScale = mirror.transform.lossyScale;
                var width = thinX ? bounds.size.z : bounds.size.x;
                plane.localScale = new Vector3(width / parentScale.x, bounds.size.y / parentScale.y, 1);
                var filter = plane.GetComponent<MeshFilter>(); if (filter == null) filter = plane.gameObject.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
                var surface = plane.GetComponent<MeshRenderer>(); if (surface == null) surface = plane.gameObject.AddComponent<MeshRenderer>();
                surface.sharedMaterial = material;
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; surface.receiveShadows = false;
                glass.enabled = false; // scene override only; the FBX keeps its glass
                mirror.Size = Vector2.one;
                var reflection = mirror.transform.Find("Map3 Reflection Camera")?.GetComponent<UnityEngine.Camera>();
                if (reflection == null)
                {
                    var go = new GameObject("Map3 Reflection Camera");
                    go.transform.SetParent(mirror.transform, false);
                    reflection = go.AddComponent<UnityEngine.Camera>();
                }
                reflection.enabled = false;
                reflection.targetTexture = source;
                reflection.cullingMask = ~(1 << 5);
                mirror.ReflectionCamera = reflection;
                mirror.Surface = surface;
                mirror.ViewerCamera = viewer;
            }
        }
        // Each Ceiling_* is a single upward-facing quad with back-face culling, so from inside the corridor
        // (below it) it was invisible and the sky showed. Give ceilings a two-sided copy of their material.
        private const string TwoSidedCeilingPath = "Assets/Art/Map3/CeilingTileTwoSided.mat";
        private static void ConfigureCeilings(Transform root)
        {
            var ceilings = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => IsCeiling(r.transform)).ToArray();
            var source = ceilings.Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && m.name != "CeilingTileTwoSided");
            var twoSided = AssetDatabase.LoadAssetAtPath<Material>(TwoSidedCeilingPath);
            if (twoSided == null)
            {
                if (source == null) throw new InvalidOperationException("Map3 ceilings have no material to copy.");
                twoSided = new Material(source) { name = "CeilingTileTwoSided" };
                AssetDatabase.CreateAsset(twoSided, TwoSidedCeilingPath);
            }
            if (twoSided.HasProperty("_Cull")) twoSided.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            twoSided.doubleSidedGI = true;
            EditorUtility.SetDirty(twoSided);
            foreach (var ceiling in ceilings)
            {
                ceiling.sharedMaterials = ceiling.sharedMaterials.Select(_ => twoSided).ToArray();
                ceiling.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Debug.Log($"MAP3_CEILINGS|count={ceilings.Length}|material={TwoSidedCeilingPath}");
        }

        private static bool IsCeiling(Transform transform) => transform.GetComponentsInParent<Transform>(true)
            .Any(t => t.name.StartsWith("Ceiling_", StringComparison.Ordinal));
        private static Transform Child(Transform parent, string name, Vector3 local) { var t = parent.Find(name) ?? new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = local; return t; }
        private static void SetPrivate<T>(Component target, string name, T value) { var so = new SerializedObject(target); so.FindProperty(name).boxedValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
