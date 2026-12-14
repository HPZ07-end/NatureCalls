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
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    /// <summary>
    /// Builds a direct-play practice scene for the supplied SpaceMap art. It deliberately stays out of MapCatalog:
    /// the map has not yet received human approval as a Lobby-selectable game map.
    /// </summary>
    public static class SpaceMapPrototypeBuilder
    {
        public const string ScenePath = "Assets/Scenes/SpaceMapPrototype.unity";
        private const string ModelPath = "Assets/Art/SpaceMap/Models/SpaceMap_Main.fbx";
        private const string PlayerPath = "Assets/Prefabs/Characters/Player.prefab";

        // Legacy V1 entry point kept only because V2 uses the shared setup helpers below.
        public static void Build()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("Exit Play Mode before building the SpaceMap prototype.");
            if (!File.Exists(ModelPath))
                throw new FileNotFoundException("Export SpaceMap_Main.fbx before building the prototype.", ModelPath);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ConfigureModelImport();
            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            var root = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "SpaceMap");
            if (root == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if (model == null) throw new InvalidOperationException("Unity could not load SpaceMap_Main.fbx.");
                root = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (root == null) throw new InvalidOperationException("Unity could not instantiate SpaceMap_Main.fbx.");
                root.name = "SpaceMap";
            }

            var interactions = ConfigureStalls(root.transform, scene);
            ConfigureUrinals(root.transform, interactions);
            CreateStaticCollisionGeometry(root.transform, scene);
            ConfigureStaticColliders(interactions);
            ConfigureCabinDoorTransits(root.transform, scene);
            var world = ConfigureWorld(scene, root.transform);
            ConfigureLighting(scene, root.transform);
            ConfigureSpawns(world, root.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save SpaceMapPrototype.");
            AssetDatabase.SaveAssets();
            var roots = scene.GetRootGameObjects();
            Debug.Log($"SPACE_MAP_PROTOTYPE_OK|stalls={roots.Sum(item => item.GetComponentsInChildren<StallDoor>(true).Length)}|toilets={roots.Sum(item => item.GetComponentsInChildren<Toilet>(true).Length)}|urinals={roots.Sum(item => item.GetComponentsInChildren<Urinal>(true).Length)}|spawns={world.Spawns.Length}");
        }

        private static void ConfigureModelImport()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("SpaceMap_Main.fbx has no model importer.");
            if (!importer.bakeAxisConversion)
            {
                importer.bakeAxisConversion = true;
                importer.SaveAndReimport();
            }
        }

        private static Transform ConfigureStalls(Transform root, Scene scene)
        {
            var interactions = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "SpaceMap interactions");
            if (interactions != null) Object.DestroyImmediate(interactions);
            interactions = new GameObject("SpaceMap interactions");
            SceneManager.MoveGameObjectToScene(interactions, scene);
            var stalls = root.GetComponentsInChildren<Transform>(true)
                .Where(node => node.name.StartsWith("Stall_Placement", StringComparison.Ordinal)).OrderBy(node => node.name, StringComparer.Ordinal).ToArray();
            var toilets = root.GetComponentsInChildren<Transform>(true)
                .Where(node => node.name.StartsWith("Toilet_Placement", StringComparison.Ordinal)).OrderBy(node => node.name, StringComparer.Ordinal).ToList();
            if (stalls.Length == 0 || toilets.Count < stalls.Length)
                throw new InvalidOperationException($"SpaceMap needs matching stalls and toilets (stalls={stalls.Length}, toilets={toilets.Count}).");

            for (var index = 0; index < stalls.Length; index++)
            {
                var sourceStall = stalls[index];
                var sourcePivot = Descendant(sourceStall, "Door_Hinge_Pivot");
                if (sourcePivot == null) throw new InvalidOperationException(sourceStall.name + " has no Door_Hinge_Pivot.");
                var sourceToilet = toilets.OrderBy(candidate => HorizontalDistance(candidate.position, sourceStall.position)).First();
                toilets.Remove(sourceToilet);
                // Model-prefab children cannot be reparented or given persistent components. Clone only the
                // facility visuals that need gameplay state, then hide their matching static source instances.
                sourceStall.gameObject.SetActive(true);
                sourceToilet.gameObject.SetActive(true);
                var stallObject = CopyVisualHierarchy(sourceStall, interactions.transform, "Stall " + (index + 1).ToString("00"));
                var stall = stallObject.transform;
                var toiletObject = CopyVisualHierarchy(sourceToilet, stall, "Toilet visual");
                sourceStall.gameObject.SetActive(false);
                sourceToilet.gameObject.SetActive(false);

                var pivot = Descendant(stall, "Door_Hinge_Pivot");
                if (pivot == null) throw new InvalidOperationException(stall.name + " has no Door_Hinge_Pivot.");
                var hinge = new GameObject("Vertical door hinge").transform;
                hinge.SetParent(stall, false);
                hinge.SetPositionAndRotation(pivot.position, Quaternion.identity);
                pivot.SetParent(hinge, true);
                var door = stall.GetComponent<StallDoor>() ?? stall.gameObject.AddComponent<StallDoor>();
                door.DoorLeaf = hinge;
                door.DoorColliderPivot = hinge;
                // The source door leaves were authored with their hinge orientation reversed
                // relative to StallDoor's standard positive rotation.
                door.OpenAngle = -95f;
                SetInitialDoorState(door, StallDoorState.Closed);
                FitBoxCollider(hinge, includeChildren: true, isTrigger: false);

                var toiletVisual = toiletObject.transform;
                var toilet = toiletVisual.GetComponent<Toilet>() ?? toiletVisual.gameObject.AddComponent<Toilet>();
                toilet.Interior = toiletVisual;
                var bounds = RendererBounds(toiletVisual);
                var towardDoor = Vector3.ProjectOnPlane(pivot.position - bounds.center, Vector3.up).normalized;
                if (towardDoor.sqrMagnitude < .001f) towardDoor = stall.forward;
                var anchor = Child(toiletVisual, "Posture anchor");
                var position = bounds.center + towardDoor * Mathf.Min(.55f, bounds.extents.magnitude) + Vector3.up * (.15f - bounds.center.y);
                anchor.SetPositionAndRotation(position, Quaternion.LookRotation(towardDoor, Vector3.up));
                toilet.Anchor = anchor;
            }
            return interactions.transform;
        }

        private static void ConfigureUrinals(Transform root, Transform interactions)
        {
            var sources = root.GetComponentsInChildren<Transform>(true)
                .Where(node => node.name.StartsWith("Urinal_Placement", StringComparison.Ordinal)).ToArray();
            for (var index = 0; index < sources.Length; index++)
            {
                var source = sources[index];
                source.gameObject.SetActive(true);
                var visualObject = CopyVisualHierarchy(source, interactions, "Urinal " + (index + 1).ToString("00"));
                source.gameObject.SetActive(false);
                var visual = visualObject.transform;
                var urinal = visual.GetComponent<Urinal>() ?? visual.gameObject.AddComponent<Urinal>();
                urinal.Center = Vector3.zero;
                // The source assets face local -Y in Blender, which imports as Unity local -Z.
                urinal.Front = Vector3.back * .6f;
            }
        }

        private static void ConfigureCabinDoorTransits(Transform root, Scene scene)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "SpaceMap cabin entrances");
            if (existing != null) Object.DestroyImmediate(existing);
            var entrances = new GameObject("SpaceMap cabin entrances");
            SceneManager.MoveGameObjectToScene(entrances, scene);
            var doors = root.GetComponentsInChildren<Transform>(true)
                .Where(node => node.name.StartsWith("CabinDoor_Placement", StringComparison.Ordinal))
                .OrderBy(node => node.name, StringComparer.Ordinal).ToArray();
            if (doors.Length == 0) throw new InvalidOperationException("SpaceMap has no CabinDoor_Placement objects.");

            foreach (var source in doors)
            {
                var cabin = source.GetComponentsInParent<Transform>(true)
                    .FirstOrDefault(node => node.name.StartsWith("Cabin_", StringComparison.Ordinal));
                if (cabin == null) throw new InvalidOperationException(source.name + " has no Cabin_ parent.");
                source.gameObject.SetActive(true);
                var model = CopyVisualHierarchy(source, entrances.transform, "Cabin door visual");
                var modelHinge = Descendant(model.transform, "HingePivot");
                if (modelHinge == null) throw new InvalidOperationException(source.name + " has no cabin door hinge.");
                modelHinge.rotation = Quaternion.AngleAxis(90f, Vector3.up) * modelHinge.rotation;
                source.gameObject.SetActive(false);
                var doorCenter = source.position;
                var inward = Vector3.ProjectOnPlane(cabin.position - doorCenter, Vector3.up);
                if (inward.sqrMagnitude < .001f) throw new InvalidOperationException(source.name + " has no horizontal cabin direction.");
                inward.Normalize();

                var entrance = new GameObject("Cabin entrance " + (Array.IndexOf(doors, source) + 1).ToString("00"));
                entrance.transform.SetParent(entrances.transform, false);
                entrance.transform.position = doorCenter;
                var panel = entrance.AddComponent<BoxCollider>();
                panel.center = Vector3.zero;
                panel.size = new Vector3(1.8f, 2.6f, 1.8f);
                panel.isTrigger = true;
                var transit = entrance.AddComponent<CabinDoorTransit>();
                transit.Panel = panel;
                transit.Inside = TransitPoint(entrance.transform, "Inside", SnapToFloor(doorCenter + inward * 1.15f), -inward);
                transit.Outside = TransitPoint(entrance.transform, "Outside", SnapToFloor(doorCenter - inward * 1.15f), inward);
            }
        }

        private static Transform TransitPoint(Transform parent, string name, Vector3 position, Vector3 forward)
        {
            var point = Child(parent, name);
            point.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            return point;
        }

        private static Vector3 SnapToFloor(Vector3 position)
        {
            var ray = new Ray(position, Vector3.down);
            var hit = Physics.RaycastAll(ray, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(candidate => candidate.normal.y > .75f).OrderByDescending(candidate => candidate.point.y).FirstOrDefault();
            return hit.collider != null ? hit.point + Vector3.up * .03f : position;
        }

        private static void ConfigureStaticColliders(Transform root)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || IsAnimatedPart(filter.transform)) continue;
                var collider = filter.GetComponent<MeshCollider>();
                if (!collider) collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
            }
        }

        private static void CreateStaticCollisionGeometry(Transform modelRoot, Scene scene)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "SpaceMap collisions");
            if (existing != null) Object.DestroyImmediate(existing);
            var collisions = new GameObject("SpaceMap collisions");
            SceneManager.MoveGameObjectToScene(collisions, scene);
            foreach (var filter in modelRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || IsAnimatedPart(filter.transform) || IsInteractiveSource(filter.transform)) continue;
                var collision = new GameObject(filter.name).transform;
                collision.SetParent(collisions.transform, false);
                collision.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                collision.localScale = filter.transform.lossyScale;
                collision.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
        }

        private static bool IsInteractiveSource(Transform node)
        {
            for (var current = node; current != null; current = current.parent)
                if (current.name.StartsWith("Stall_Placement", StringComparison.Ordinal) ||
                    current.name.StartsWith("Toilet_Placement", StringComparison.Ordinal) ||
                    current.name.StartsWith("Urinal_Placement", StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static bool IsAnimatedPart(Transform node)
        {
            for (var current = node; current != null; current = current.parent)
                if (current.name.StartsWith("Door_Hinge_Pivot", StringComparison.Ordinal) ||
                    current.name.StartsWith("HingePivot", StringComparison.Ordinal) ||
                    current.name.StartsWith("Left_HingePivot", StringComparison.Ordinal) ||
                    current.name.StartsWith("Right_HingePivot", StringComparison.Ordinal))
                    return true;
            return false;
        }

        // Imported FBX children stay read-only even after Instantiate. This copies just their visual
        // hierarchy into ordinary scene objects, so gameplay components can safely be attached.
        private static GameObject CopyVisualHierarchy(Transform source, Transform parent, string name)
        {
            var copy = new GameObject(name);
            copy.transform.SetParent(parent, false);
            copy.transform.SetPositionAndRotation(source.position, source.rotation);
            // A toilet is nested below its stall. Preserve its world scale relative to that
            // parent instead of applying the Blender-import scale a second time.
            copy.transform.localScale = LocalScaleForWorldScale(source.lossyScale, parent.lossyScale);
            CopyVisualNode(source, copy.transform);
            return copy;
        }

        private static Vector3 LocalScaleForWorldScale(Vector3 worldScale, Vector3 parentWorldScale) =>
            new Vector3(
                parentWorldScale.x == 0 ? worldScale.x : worldScale.x / parentWorldScale.x,
                parentWorldScale.y == 0 ? worldScale.y : worldScale.y / parentWorldScale.y,
                parentWorldScale.z == 0 ? worldScale.z : worldScale.z / parentWorldScale.z);

        private static void CopyVisualNode(Transform source, Transform destination)
        {
            destination.gameObject.layer = source.gameObject.layer;
            var filter = source.GetComponent<MeshFilter>();
            if (filter != null)
            {
                var copyFilter = destination.gameObject.AddComponent<MeshFilter>();
                copyFilter.sharedMesh = filter.sharedMesh;
            }
            var renderer = source.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var copyRenderer = destination.gameObject.AddComponent<MeshRenderer>();
                copyRenderer.sharedMaterials = renderer.sharedMaterials;
                copyRenderer.shadowCastingMode = renderer.shadowCastingMode;
                copyRenderer.receiveShadows = renderer.receiveShadows;
            }
            foreach (Transform sourceChild in source)
            {
                var child = new GameObject(sourceChild.name).transform;
                child.SetParent(destination, false);
                child.localPosition = sourceChild.localPosition;
                child.localRotation = sourceChild.localRotation;
                child.localScale = sourceChild.localScale;
                CopyVisualNode(sourceChild, child);
            }
        }

        internal static Map.Playground ConfigureWorld(Scene scene, Transform root)
        {
            var world = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Map.Playground>(true)).FirstOrDefault();
            if (world == null) world = new GameObject("Playground").AddComponent<Map.Playground>();
            world.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (world.PlayerPrefab == null) throw new InvalidOperationException("Player prefab is missing.");
            world.StartOffline = true;
            using (var serialized = new SerializedObject(world))
            {
                serialized.FindProperty("startOfflineRoundOnDirectPlay").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (world.Camera == null) world.Camera = CopyCamera(scene);
            if (world.Camera == null || world.Camera.Output == null)
                throw new InvalidOperationException("Could not copy the local player camera rig.");
            world.Camera.Output.enabled = true;
            foreach (var camera in scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<UnityEngine.Camera>(true)))
                if (camera != world.Camera.Output) camera.enabled = false;
            return world;
        }

        private static CameraController CopyCamera(Scene destination)
        {
            var templateScene = EditorSceneManager.OpenScene(Playground.ScenePath, OpenSceneMode.Additive);
            try
            {
                var template = templateScene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Map.Playground>(true)).FirstOrDefault();
                if (template?.Camera == null) throw new InvalidOperationException("Playground has no camera template.");
                var source = new GameObject("SpaceMap camera source");
                SceneManager.MoveGameObjectToScene(source, templateScene);
                foreach (var item in new[] { template.Camera.transform.root, template.Camera.Eye.root, template.Camera.Shoulder.root,
                             template.Camera.FirstPerson.transform.root, template.Camera.ThirdPerson.transform.root }.Distinct())
                    item.SetParent(source.transform, true);
                SceneManager.SetActiveScene(destination);
                var copy = Object.Instantiate(source, destination) as GameObject;
                copy.name = "Local camera rig";
                return copy.GetComponentInChildren<CameraController>(true);
            }
            finally
            {
                EditorSceneManager.CloseScene(templateScene, true);
            }
        }

        internal static void ConfigureLighting(Scene scene, Transform root)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.52f, .56f, .64f);
            RenderSettings.ambientIntensity = 1f;
            var existing = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "SpaceMap lighting");
            if (existing != null) Object.DestroyImmediate(existing);
            var lighting = new GameObject("SpaceMap lighting");
            SceneManager.MoveGameObjectToScene(lighting, scene);
            var bounds = RendererBounds(root);
            var key = new GameObject("Key light").AddComponent<Light>();
            key.transform.SetParent(lighting.transform, false);
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(48, -35, 0);
            key.intensity = 1.1f;
            key.color = new Color(.78f, .86f, 1f);
            key.shadows = LightShadows.Soft;
            foreach (var position in new[]
                     {
                         bounds.center + new Vector3(-bounds.extents.x * .45f, bounds.extents.y - .3f, 0),
                         bounds.center + new Vector3(bounds.extents.x * .45f, bounds.extents.y - .3f, 0),
                         bounds.center + new Vector3(0, bounds.extents.y - .3f, -bounds.extents.z * .45f),
                         bounds.center + new Vector3(0, bounds.extents.y - .3f, bounds.extents.z * .45f)
                     })
            {
                var fill = new GameObject("Ceiling fill").AddComponent<Light>();
                fill.transform.SetParent(lighting.transform, false);
                fill.transform.position = position;
                fill.type = LightType.Point;
                fill.range = Mathf.Max(5f, Mathf.Max(bounds.size.x, bounds.size.z) * .35f);
                fill.intensity = 2.2f;
                fill.color = new Color(.72f, .80f, 1f);
                fill.shadows = LightShadows.None;
            }
        }

        internal static void ConfigureSpawns(Map.Playground world, Transform root)
        {
            Physics.SyncTransforms();
            var candidates = FindClearFloorPositions(root, 4);
            if (candidates.Count != 4)
                throw new InvalidOperationException("SpaceMap has fewer than four clear floor positions for the player.");
            var holder = world.transform.Find("Spawn points") ?? new GameObject("Spawn points").transform;
            holder.SetParent(world.transform, false);
            world.Spawns = candidates.Select((position, index) =>
            {
                var spawn = Child(holder, "Spawn " + (index + 1));
                spawn.SetPositionAndRotation(position, Quaternion.identity);
                return spawn;
            }).ToArray();
        }

        private static List<Vector3> FindClearFloorPositions(Transform root, int needed)
        {
            var bounds = RendererBounds(root);
            var positions = new List<Vector3>();
            // The imported restroom has a shallow foundation below the walkable tiles;
            // use a small vertical band rather than treating the absolute model bottom as floor level.
            float groundLimit = bounds.min.y + 1.25f;
            for (float z = bounds.min.z + .6f; z <= bounds.max.z - .6f && positions.Count < needed; z += .45f)
            for (float x = bounds.min.x + .6f; x <= bounds.max.x - .6f && positions.Count < needed; x += .45f)
            {
                var ray = new Ray(new Vector3(x, bounds.max.y + 2f, z), Vector3.down);
                var floors = Physics.RaycastAll(ray, bounds.size.y + 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(hit => hit.normal.y > .75f && hit.point.y <= groundLimit)
                    .OrderByDescending(hit => hit.point.y).ToArray();
                if (floors.Length == 0) continue;
                var position = floors[0].point + Vector3.up * .03f;
                if (positions.Any(existing => HorizontalDistance(existing, position) < 2f)) continue;
                if (Physics.CheckCapsule(position + Vector3.up * .34f, position + Vector3.up * 1.71f, .32f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                positions.Add(position);
            }
            return positions;
        }

        private static void FitBoxCollider(Transform target, bool includeChildren, bool isTrigger)
        {
            var oldCollider = target.GetComponent<BoxCollider>();
            if (oldCollider) Object.DestroyImmediate(oldCollider);
            var collider = target.gameObject.AddComponent<BoxCollider>();
            var bounds = RendererBounds(target, includeChildren);
            collider.center = target.InverseTransformPoint(bounds.center);
            var size = target.InverseTransformVector(bounds.size);
            collider.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            collider.isTrigger = isTrigger;
        }

        private static Bounds RendererBounds(Transform root, bool includeChildren = true)
        {
            var renderers = includeChildren ? root.GetComponentsInChildren<Renderer>(true) : root.GetComponents<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException(root.name + " has no renderers.");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0; b.y = 0;
            return Vector3.Distance(a, b);
        }

        private static Transform Descendant(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(node => node.name.StartsWith(name, StringComparison.Ordinal));

        private static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void SetInitialDoorState(StallDoor door, StallDoorState state)
        {
            var serialized = new SerializedObject(door);
            serialized.FindProperty("initialState").enumValueIndex = (int)state;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
