using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    /// <summary>
    /// Builds all 37 palace task stations using existing Palace/Gallery model assets (never primitive blocks)
    /// and invisible trigger volumes for hand-only interaction. Re-running replaces only the task root and catalog.
    /// </summary>
    public static class PalaceTaskSetup
    {
        private const string RootName = "Palace task stations";
        private const string CatalogFolder = "Assets/Settings/PalaceTasks";
        private const string CatalogPath = CatalogFolder + "/PalaceTaskCatalog.asset";
        private const string P = "Assets/Art/Palace/Prefabs/";
        private const string G = "Assets/Art/Gallery/Props/";
        private const string M = "Assets/Art/Models/";
        private static Material fallbackMaterial;

        private static readonly HashSet<string> FloorObjects = new HashSet<string>
        {
            "ba01_toilet", "ba02_toilet", "ba04_bucket", "ba04_floor", "ba08_bin", "ba08_disposal", "ba09_tub",
            "ba10_drain", "ki01_sink", "ki01_dishes", "ki02_stove", "ki03_cabinet", "ki04_sink", "ki05_stove",
            "ki06_floor", "ki07_tea", "di01_table", "di02_table", "di04_cabinet", "di04_table", "di05_cart",
            "di06_table", "di07_cabinet", "di07_table", "be01_bed", "be02_wardrobe", "be05_fireplace",
            "ha04_floor", "ha07_vase", "ha07_waste"
        };

        [MenuItem("NatureCalls/Configure Palace Tasks")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PalaceBuilder.ScenePath);
            Physics.SyncTransforms();
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder(CatalogFolder)) AssetDatabase.CreateFolder("Assets/Settings", "PalaceTasks");
            fallbackMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Ivory.mat");
            if (fallbackMaterial == null) fallbackMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Porcelain.mat");

            var palace = GameObject.Find("Palace").transform;
            var old = palace.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform;
            root.SetParent(palace, false);

            var specs = PalaceTaskSpecs.Build();
            if (specs.Count != 37) throw new InvalidOperationException("Expected 37 palace tasks, got " + specs.Count);
            var definitions = new List<TaskDefinitionData>();
            var roomGroups = new Dictionary<string, Transform>();
            int toolSerial = 0;
            foreach (var spec in specs)
            {
                if (!roomGroups.TryGetValue(spec.Room, out var roomGroup))
                {
                    roomGroup = new GameObject(spec.Room).transform;
                    roomGroup.SetParent(root, false);
                    roomGroups[spec.Room] = roomGroup;
                }
                var station = new GameObject(spec.TaskId + " " + spec.TaskName + " station").transform;
                station.SetParent(roomGroup, false);
                station.position = spec.Position;
                var marker = station.gameObject.AddComponent<PalaceTaskStation>();
                marker.TaskId = spec.TaskId;
                marker.Room = spec.Room;
                marker.FloorY = spec.Position.y;

                foreach (var objectSpec in spec.Objects)
                {
                    var floor = FloorObjects.Contains(objectSpec.ObjectId);
                    var go = new GameObject(objectSpec.MeshName);
                    go.transform.SetParent(station, false);
                    go.transform.localPosition = floor
                        ? new Vector3(objectSpec.LocalPosition.x, 0f, objectSpec.LocalPosition.z)
                        : objectSpec.LocalPosition;
                    var visual = SpawnModel(ModelForObject(objectSpec.ObjectId), "Model", go.transform, Vector3.zero, objectSpec.Size, floor);
                    var bounds = Measure(visual.transform, go.transform);
                    var collider = go.AddComponent<BoxCollider>();
                    collider.isTrigger = true;
                    var objectSize = Vector3.Max(bounds.size, new Vector3(.16f, .16f, .16f));
                    collider.size = objectSize;
                    collider.center = floor
                        ? new Vector3(bounds.center.x, Mathf.Max(bounds.center.y, objectSize.y * .5f), bounds.center.z)
                        : bounds.center;
                    var taskObject = go.AddComponent<PalaceTaskObject>();
                    taskObject.ObjectId = objectSpec.ObjectId;
                    taskObject.DisplayName = objectSpec.DisplayName;
                    taskObject.OwnerTaskIds = new[] { spec.TaskId };
                    taskObject.InteractionDistance = 2.1f;
                    taskObject.Fields = CloneFields(objectSpec.Fields);
                    taskObject.Rules = CloneRules(objectSpec.Rules);
                    taskObject.AutoChanges = CloneAutos(objectSpec.AutoChanges);
                    if (objectSpec.HasVisual)
                    {
                        var visualModel = VisualModelFor(objectSpec.VisualField);
                        if (!string.IsNullOrEmpty(visualModel))
                        {
                            var visualChild = SpawnModel(visualModel, "Visual", go.transform,
                                objectSpec.VisualLocalPosition, objectSpec.VisualScale, false);
                            taskObject.Visuals = new[]
                            {
                                new TaskVisual
                                {
                                    Target = visualChild,
                                    Field = objectSpec.VisualField,
                                    Threshold = objectSpec.VisualThreshold,
                                    VisibleWhenAbove = objectSpec.VisualVisibleWhenAbove
                                }
                            };
                        }
                    }
                }

                foreach (var toolSpec in spec.Tools)
                {
                    var go = new GameObject(toolSpec.ToolId + " " + (++toolSerial));
                    go.transform.SetParent(station, false);
                    go.transform.localPosition = new Vector3(toolSpec.LocalPosition.x, 0f, toolSpec.LocalPosition.z);
                    var visual = SpawnModel(ModelForTool(toolSpec.ToolId), "Model", go.transform, Vector3.zero, toolSpec.Scale, true);
                    var bounds = Measure(visual.transform, go.transform);
                    var collider = go.AddComponent<BoxCollider>();
                    collider.isTrigger = true;
                    var toolSize = Vector3.Max(bounds.size, new Vector3(.12f, .12f, .12f));
                    collider.size = toolSize;
                    collider.center = new Vector3(bounds.center.x, Mathf.Max(bounds.center.y, toolSize.y * .5f), bounds.center.z);
                    var tool = go.AddComponent<PalaceTaskTool>();
                    tool.ObjectId = toolSpec.ObjectId;
                    tool.ToolId = toolSpec.ToolId;
                    tool.DisplayName = toolSpec.DisplayName;
                    tool.PromptLabel = toolSpec.DisplayName;
                    tool.OwnerTaskIds = new[] { spec.TaskId };
                    tool.FloorY = spec.Position.y;
                    tool.InteractionDistance = 2.1f;
                    tool.HomePosition = go.transform.position;
                    tool.HomeRotation = go.transform.rotation;
                    tool.HasHome = true;
                }

                foreach (var movableSpec in spec.Movables)
                {
                    var go = new GameObject(movableSpec.DisplayName);
                    go.transform.SetParent(station, false);
                    go.transform.localPosition = movableSpec.HomeLocal;
                    go.transform.localRotation = Quaternion.Euler(0, movableSpec.HomeYaw, 0);
                    var visual = SpawnModel(ModelForMovable(movableSpec.ObjectId), "Model", go.transform, Vector3.zero, movableSpec.Size, true);
                    var bounds = Measure(visual.transform, go.transform);
                    var collider = go.AddComponent<BoxCollider>();
                    collider.isTrigger = true;
                    var movableSize = Vector3.Max(bounds.size, new Vector3(.16f, .16f, .16f));
                    collider.size = movableSize;
                    collider.center = new Vector3(bounds.center.x, Mathf.Max(bounds.center.y, movableSize.y * .5f), bounds.center.z);
                    var movable = go.AddComponent<PalaceTaskMovable>();
                    movable.ObjectId = movableSpec.ObjectId;
                    movable.DisplayName = movableSpec.DisplayName;
                    movable.PromptLabel = movableSpec.DisplayName;
                    movable.OwnerTaskIds = new[] { spec.TaskId };
                    movable.FloorY = spec.Position.y;
                    movable.InteractionDistance = 2.2f;
                    movable.HomePosition = go.transform.position;
                    movable.HomeRotation = go.transform.rotation;
                    movable.HasHome = true;
                    movable.TargetPosition = station.TransformPoint(movableSpec.TargetLocal);
                    movable.TargetRotation = Quaternion.Euler(0, movableSpec.TargetYaw, 0);
                    movable.PositionTolerance = movableSpec.PositionTolerance;
                    movable.RotationTolerance = movableSpec.RotationTolerance;
                    movable.FloorOnly = movableSpec.FloorOnly;
                    movable.InitialFoldLevel = movableSpec.InitialFoldLevel;
                    movable.FoldThreshold = movableSpec.FoldThreshold;
                }

                var targetIds = spec.Objects.Select(value => value.ObjectId)
                    .Concat(spec.Movables.Select(value => value.ObjectId))
                    .ToArray();
                definitions.Add(new TaskDefinitionData
                {
                    TaskId = spec.TaskId,
                    TaskName = spec.TaskName,
                    Area = spec.Area,
                    Description = spec.Description,
                    TaskType = spec.TaskType,
                    TargetObjectIds = targetIds,
                    Conditions = CloneConditions(spec.Conditions.ToArray()),
                    Steps = CloneSteps(spec.Steps.ToArray())
                });
            }

            var catalog = AssetDatabase.LoadAssetAtPath<PalaceTaskCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PalaceTaskCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.Definitions = definitions.ToArray();
            EditorUtility.SetDirty(catalog);

            var manager = palace.GetComponent<PalaceTaskManager>();
            if (manager == null) manager = palace.gameObject.AddComponent<PalaceTaskManager>();
            manager.Catalog = catalog;
            EditorUtility.SetDirty(manager);
            if (palace.GetComponent<PalaceTaskView>() == null) palace.gameObject.AddComponent<PalaceTaskView>();

            EditorUtility.SetDirty(root.gameObject);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, PalaceBuilder.ScenePath)) throw new IOException("Could not save Palace");
            Debug.Log("PALACE_TASKS_OK | 37 tasks | " + definitions.Count + " definitions | " + root.GetComponentsInChildren<PalaceTaskObject>(true).Length + " task objects | " + root.GetComponentsInChildren<PalaceTaskTool>(true).Length + " tools | " + root.GetComponentsInChildren<PalaceTaskMovable>(true).Length + " movable props | model visuals only");
        }

        private static string ModelForObject(string id)
        {
            switch (id)
            {
                case "ba01_toilet": case "ba02_toilet": return P + "Toilet.prefab";
                case "ba03_holder": return M + "Supplies/Supplies-PaperRollHolder.fbx";
                case "ba04_bucket": return G + "Tools-Bucket.prefab";
                case "ba04_floor": return M + "Mess/Mess-Puddle.fbx";
                case "ba05_valve": case "ki04_valve": return M + "Systems/Systems-WaterValve.fbx";
                case "ba05_faucet": return P + "Sink.prefab";
                case "ba06_bottle": return M + "Facilities/Facilities-SoapDispenser.fbx";
                case "ba07_mirror": case "be03_mirror": return P + "Mirror.prefab";
                case "ba08_bin": case "ba08_disposal": case "ha07_waste": return M + "Facilities/Facilities-WasteBin.fbx";
                case "ba09_tub": return P + "Bath.prefab";
                case "ba10_drain": return M + "Structure/Structure-Manhole.fbx";
                case "ba10_tap": case "ki01_sink": case "ki04_sink": return P + "Sink.prefab";
                case "ki01_dishes": case "ki07_tea": return P + "Service.prefab";
                case "ki02_stove": case "ki05_stove": case "be05_fireplace": return P + "Fireplace.prefab";
                case "ki03_cabinet": case "di04_cabinet": case "di07_cabinet": return P + "Cabinet.prefab";
                case "ki06_floor": case "ha04_floor": return M + "Mess/Mess-FloorGrime.fbx";
                case "di01_table": case "di02_table": case "di04_table": case "di06_table": case "di07_table": return P + "DiningTable.prefab";
                case "di05_cart": return P + "Worktable.prefab";
                case "be01_bed": return P + "Bed.prefab";
                case "be02_wardrobe": return P + "Wardrobe.prefab";
                case "be04_curtain": case "ha05_window": return P + "Window.prefab";
                case "ha01_painting": return P + "ClayLandscape.prefab";
                case "ha03_chandelier": return P + "Chandelier.prefab";
                case "ha03_switch": return P + "PorcelainButton.prefab";
                case "ha07_vase": return P + "OrangeryPot.prefab";
                default: throw new InvalidOperationException("No model mapping for Palace task object " + id);
            }
        }

        private static string ModelForTool(string toolId)
        {
            switch (toolId)
            {
                case "cloth": case "sponge": case "napkin": case "new_tablecloth": case "tieback":
                case "bag_full": case "new_bag": case "hanging_clothes": case "folded_clothes":
                    return G + "FoldedLinen.prefab";
                case "detergent": case "dish_soap": case "soap_refill":
                    return M + "Supplies/Supplies-CleanerBottle.fbx";
                case "spray_bottle": return G + "RococoVioletSerum.prefab";
                case "toilet_brush": case "bathtub_brush": return "Assets/WC/models/props/SM_brush.fbx";
                case "plunger": case "drain_tool": case "drain_auger": return G + "Tools-DrainAuger.prefab";
                case "mop": case "broom": return G + "Tools-Mop.prefab";
                case "wrench": case "fire_tongs": return G + "Tools-Wrench.prefab";
                case "paper_roll": return G + "Paper roll.prefab";
                case "seal_ring": case "drain_plug": return M + "Systems/Systems-PipeCoupler.fbx";
                case "pot": case "kettle": return P + "Cookware.prefab";
                case "ingredient_flour": case "ingredient_sugar": return G + "RococoIvoryCream.prefab";
                case "tea_leaves": return G + "RococoJadeJar.prefab";
                case "plate": case "crockery": case "cutlery": case "dirty_plate": case "dirty_cutlery": case "tableware_set":
                    return P + "Service.prefab";
                case "cup": case "glass": return P + "Teacup.prefab";
                case "bottle": return G + "RococoAmberPerfume.prefab";
                case "new_bulb": return P + "PorcelainButton.prefab";
                case "water_can": return G + "Tools-Bucket.prefab";
                case "fresh_bouquet": return P + "Flowers.prefab";
                default: throw new InvalidOperationException("No model mapping for Palace task tool " + toolId);
            }
        }

        private static string ModelForMovable(string id)
        {
            switch (id)
            {
                case "di03_chair_a": case "di03_chair_b": return P + "Chair.prefab";
                case "be06_carpet": case "ha02_carpet": return P + "Rug.prefab";
                case "ha06_vase": return P + "OrangeryPot.prefab";
                case "ha06_candle": return P + "Candelabrum.prefab";
                default: throw new InvalidOperationException("No model mapping for Palace task movable " + id);
            }
        }

        private static string VisualModelFor(string field)
        {
            if (string.IsNullOrEmpty(field)) return null;
            if (field.Contains("Puddle") || field.Contains("Water") || field.Contains("Leak"))
                return M + "Mess/Mess-Puddle.fbx";
            if (field.Contains("Dirt") || field.Contains("Debris") || field.Contains("Dirty") || field.Contains("Blockage"))
                return field == "DirtLevel" ? M + "Mess/Mess-DirtyToilet.fbx" : M + "Mess/Mess-FloorGrime.fbx";
            return null;
        }

        private static GameObject SpawnModel(string path, string name, Transform parent, Vector3 localPosition, Vector3 targetSize, bool bottomAnchor)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new InvalidOperationException("Missing Palace task model: " + path);
            var instance = Object.Instantiate(asset, parent);
            instance.name = name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            foreach (var component in instance.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
                if (component is Transform || component is MeshFilter || component is MeshRenderer ||
                    component is SkinnedMeshRenderer || component is LODGroup) continue;
                Object.DestroyImmediate(component);
            }
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0) continue;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] == null) { materials[i] = fallbackMaterial; changed = true; }
                if (changed) renderer.sharedMaterials = materials;
            }
            var bounds = Measure(instance.transform, parent);
            float targetMax = Mathf.Max(targetSize.x, Mathf.Max(targetSize.y, targetSize.z));
            float currentMax = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (currentMax > .0001f && targetMax > .0001f)
                instance.transform.localScale *= targetMax / currentMax;
            bounds = Measure(instance.transform, parent);
            if (bottomAnchor)
                instance.transform.localPosition += localPosition - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            else
                instance.transform.localPosition += localPosition - bounds.center;
            return instance;
        }

        private static Bounds Measure(Transform root, Transform space)
        {
            var result = new Bounds();
            bool first = true;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer is TrailRenderer || renderer is LineRenderer) continue;
                Bounds local;
                if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null) local = skinned.sharedMesh.bounds;
                else if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null) local = filter.sharedMesh.bounds;
                else local = renderer.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y,
                        (i & 4) == 0 ? local.min.z : local.max.z);
                    var point = space.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                    else result.Encapsulate(point);
                }
            }
            if (first) return new Bounds(Vector3.zero, Vector3.one * .1f);
            return result;
        }

        private static TaskField[] CloneFields(TaskField[] fields)
            => (fields ?? Array.Empty<TaskField>()).Select(field => new TaskField { Name = field.Name, Initial = field.Initial, Min = field.Min, Max = field.Max }).ToArray();

        private static TaskRequirement[] CloneRequirements(TaskRequirement[] requirements)
            => (requirements ?? Array.Empty<TaskRequirement>()).Select(req => new TaskRequirement { ObjectId = req.ObjectId, Field = req.Field, Compare = req.Compare, Value = req.Value }).ToArray();

        private static TaskRuleChange[] CloneChanges(TaskRuleChange[] changes)
            => (changes ?? Array.Empty<TaskRuleChange>()).Select(change => new TaskRuleChange { Field = change.Field, Set = change.Set, Value = change.Value }).ToArray();

        private static TaskRule[] CloneRules(TaskRule[] rules)
            => (rules ?? Array.Empty<TaskRule>()).Select(rule => new TaskRule
            {
                RuleId = rule.RuleId,
                Prompt = rule.Prompt,
                RequiredToolId = rule.RequiredToolId,
                ConsumeTool = rule.ConsumeTool,
                ReleaseHeld = rule.ReleaseHeld,
                Requirements = CloneRequirements(rule.Requirements),
                Changes = CloneChanges(rule.Changes)
            }).ToArray();

        private static TaskAutoChange[] CloneAutos(TaskAutoChange[] autos)
            => (autos ?? Array.Empty<TaskAutoChange>()).Select(auto => new TaskAutoChange
            {
                Field = auto.Field,
                RatePerSecond = auto.RatePerSecond,
                Min = auto.Min,
                Max = auto.Max,
                While = CloneRequirements(auto.While)
            }).ToArray();

        private static TaskCondition[] CloneConditions(TaskCondition[] conditions)
            => (conditions ?? Array.Empty<TaskCondition>()).Select(condition => new TaskCondition
            {
                Label = condition.Label,
                ObjectId = condition.ObjectId,
                Field = condition.Field,
                Compare = condition.Compare,
                Value = condition.Value
            }).ToArray();

        private static TaskStep[] CloneSteps(TaskStep[] steps)
            => (steps ?? Array.Empty<TaskStep>()).Select(step => new TaskStep
            {
                Kind = step.Kind,
                ObjectId = step.ObjectId,
                RuleId = step.RuleId,
                ToolId = step.ToolId,
                WaitSeconds = step.WaitSeconds
            }).ToArray();
    }
}
