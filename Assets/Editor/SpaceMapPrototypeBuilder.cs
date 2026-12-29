using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class SpaceMapPrototypeBuilder
    {
        private const string PlayerPath = "Assets/Prefabs/Characters/Player.prefab";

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

        private static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

    }
}
