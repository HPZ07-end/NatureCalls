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
    /// Adds all 37 task stations (props, tools, physical movables, task boards and catalog data)
    /// to the existing Palace scene through the Unity API. Re-running replaces only the task root
    /// and the task catalog asset; the authored Palace rooms and existing interactions stay intact.
    /// </summary>
    public static class PalaceTaskSetup
    {
        private const string RootName = "Palace task stations";
        private const string MaterialFolder = "Assets/Materials/Palace/Tasks";
        private const string CatalogFolder = "Assets/Settings/PalaceTasks";
        private const string CatalogPath = CatalogFolder + "/PalaceTaskCatalog.asset";
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("NatureCalls/Configure Palace Tasks")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PalaceBuilder.ScenePath);
            Physics.SyncTransforms();
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials/Palace", "Tasks");
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder(CatalogFolder)) AssetDatabase.CreateFolder("Assets/Settings", "PalaceTasks");
            Materials.Clear();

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
                    var go = Shape(objectSpec.Shape, objectSpec.MeshName, station, objectSpec.LocalPosition, objectSpec.Size, objectSpec.Color);
                    var collider = go.GetComponent<Collider>();
                    if (collider != null) collider.isTrigger = true;
                    var taskObject = go.AddComponent<PalaceTaskObject>();
                    PropSupportReview.SupportStation(taskObject, spec.Position.y);
                    taskObject.ObjectId = objectSpec.ObjectId;
                    taskObject.DisplayName = objectSpec.DisplayName;
                    taskObject.OwnerTaskIds = new[] { spec.TaskId };
                    taskObject.InteractionDistance = 2.1f;
                    taskObject.HoldDuration = .45f;
                    taskObject.Fields = CloneFields(objectSpec.Fields);
                    taskObject.Rules = CloneRules(objectSpec.Rules);
                    taskObject.AutoChanges = CloneAutos(objectSpec.AutoChanges);
                    if (objectSpec.HasVisual)
                    {
                        var visual = Shape(objectSpec.VisualShape, "Visual", station,
                            objectSpec.LocalPosition + objectSpec.VisualLocalPosition, objectSpec.VisualScale, objectSpec.VisualColor);
                        var visualCollider = visual.GetComponent<Collider>();
                        if (visualCollider != null) Object.DestroyImmediate(visualCollider);
                        taskObject.Visuals = new[]
                        {
                            new TaskVisual
                            {
                                Target = visual,
                                Field = objectSpec.VisualField,
                                Threshold = objectSpec.VisualThreshold,
                                VisibleWhenAbove = objectSpec.VisualVisibleWhenAbove
                            }
                        };
                    }
                }

                foreach (var toolSpec in spec.Tools)
                {
                    var go = Shape(toolSpec.Shape, toolSpec.ToolId + " " + (++toolSerial), station, toolSpec.LocalPosition, toolSpec.Scale, toolSpec.Color);
                    var collider = go.GetComponent<Collider>();
                    if (collider != null) collider.isTrigger = true;
                    var tool = go.AddComponent<PalaceTaskTool>();
                    tool.ObjectId = toolSpec.ObjectId;
                    tool.ToolId = toolSpec.ToolId;
                    tool.DisplayName = toolSpec.DisplayName;
                    tool.PromptLabel = "拾取" + toolSpec.DisplayName;
                    tool.OwnerTaskIds = new[] { spec.TaskId };
                    tool.FloorY = spec.Position.y;
                    tool.InteractionDistance = 2.1f;
                    PropSupportReview.Ground(go.transform, tool.FloorY);
                    tool.HomePosition = go.transform.position;
                    tool.HomeRotation = go.transform.rotation;
                    tool.HasHome = true;
                }

                foreach (var movableSpec in spec.Movables)
                {
                    var halfHeight = movableSpec.Size.y * .5f;
                    var go = Shape(movableSpec.Shape, movableSpec.DisplayName, station,
                        movableSpec.HomeLocal + Vector3.up * halfHeight, movableSpec.Size, movableSpec.Color);
                    go.transform.localRotation = Quaternion.Euler(0, movableSpec.HomeYaw, 0);
                    var collider = go.GetComponent<BoxCollider>();
                    if (collider != null) collider.isTrigger = true;
                    var movable = go.AddComponent<PalaceTaskMovable>();
                    movable.ObjectId = movableSpec.ObjectId;
                    movable.DisplayName = movableSpec.DisplayName;
                    movable.PromptLabel = "搬起" + movableSpec.DisplayName;
                    movable.OwnerTaskIds = new[] { spec.TaskId };
                    movable.FloorY = spec.Position.y;
                    movable.InteractionDistance = 2.2f;
                    movable.HomePosition = go.transform.position;
                    movable.HomeRotation = go.transform.rotation;
                    movable.HasHome = true;
                    movable.TargetPosition = station.TransformPoint(movableSpec.TargetLocal + Vector3.up * halfHeight);
                    movable.TargetRotation = Quaternion.Euler(0, movableSpec.TargetYaw, 0);
                    movable.PositionTolerance = movableSpec.PositionTolerance;
                    movable.RotationTolerance = movableSpec.RotationTolerance;
                    movable.FloorOnly = movableSpec.FloorOnly;
                    movable.InitialFoldLevel = movableSpec.InitialFoldLevel;
                    movable.FoldThreshold = movableSpec.FoldThreshold;
                }

                // Small visible task id sign near the station, using the default 3D font and no collider.
                var labelObject = new GameObject("Task id " + spec.TaskId);
                labelObject.transform.SetParent(station, false);
                labelObject.transform.localPosition = new Vector3(0, 1.72f, 0);
                labelObject.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var label = labelObject.AddComponent<TextMesh>();
                label.text = spec.TaskId;
                label.characterSize = .045f;
                label.fontSize = 32;
                label.anchor = TextAnchor.MiddleCenter;
                label.color = new Color(.12f, .13f, .15f);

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
            Debug.Log("PALACE_TASKS_OK | 37 tasks | " + definitions.Count + " definitions | " + root.GetComponentsInChildren<PalaceTaskObject>(true).Length + " task objects | " + root.GetComponentsInChildren<PalaceTaskTool>(true).Length + " tools | " + root.GetComponentsInChildren<PalaceTaskMovable>(true).Length + " movable props");
        }

        private static GameObject Shape(int shape, string name, Transform parent, Vector3 localPosition, Vector3 size, Color color)
        {
            PrimitiveType primitive = shape == 1 ? PrimitiveType.Cylinder : shape == 2 ? PrimitiveType.Sphere : PrimitiveType.Cube;
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
            return go;
        }

        private static Material MaterialFor(Color color)
        {
            string hex = ColorUtility.ToHtmlStringRGB(color);
            if (Materials.TryGetValue(hex, out var cached)) return cached;
            string path = MaterialFolder + "/Task " + hex + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.name = "Task " + hex;
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", .18f);
                AssetDatabase.CreateAsset(material, path);
            }
            Materials[hex] = material;
            return material;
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
