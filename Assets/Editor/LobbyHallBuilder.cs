using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    /// <summary>
    /// Adds the shared lobby hall to the DressingRoom scene: four closed compartments with toilets,
    /// a meeting floor, four mirror stations with color swatches, and the map door on the left.
    /// Additive: the existing wash room, water lobby and their GUIDs stay untouched.
    /// </summary>
    public static class LobbyHallBuilder
    {
        private const string ScenePath = DressingRoomSceneBuilder.ScenePath;
        private const string HallName = "Lobby Hall";
        private const string Materials = "Assets/Materials/Lobby";
        private const string MirrorTexturePath = Materials + "/LobbyMirror.renderTexture";
        private const string MirrorMeshPath = Materials + "/LobbyMirrorSurface.asset";
        private const string SpaceRulesPath = "Assets/Map/Rules/Space.asset";
        private const string SpaceScenePath = "Assets/Scenes/SpaceMapV2Prototype.unity";

        // Hall interior: x [-5.5, 5.5], z [13, 23]; compartments occupy z >= 20.4.
        private const float West = -5.5f, East = 5.5f, South = 13f, North = 23f, CompartmentFront = 20.4f;
        private static readonly float[] CompartmentCenters = { -4.125f, -1.375f, 1.375f, 4.125f };

        private static Material wall, floor, trim, ceramic, door, handle, frame, swatch, glow, voidMaterial, mirrorMaterial;
        private static RenderTexture mirrorTexture;
        private static Mesh mirrorMesh;
        private static Texture2D grain, impression;

        [MenuItem("NatureCalls/Build Lobby Hall")]
        public static void Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/Materials", "Lobby");
            EnsureMaterials();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var previous = scene.GetRootGameObjects().FirstOrDefault(root => root.name == HallName);
            if (previous != null) Object.DestroyImmediate(previous);
            var root = new GameObject(HallName);
            var hall = root.transform;
            var lighting = root.AddComponent<LobbyLighting>();
            lighting.Pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PalacePipeline.asset");
            if (lighting.Pipeline == null)
                throw new FileNotFoundException("PalacePipeline is missing.", "Assets/Settings/PalacePipeline.asset");
            var volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/PalaceVolume.asset");
            if (volume.sharedProfile == null)
                throw new FileNotFoundException("PalaceVolume is missing.", "Assets/Settings/PalaceVolume.asset");

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.56f, .54f, .49f);

            BuildShell(hall);
            BuildCompartments(hall);
            var viewer = Object.FindFirstObjectByType<NatureCalls.Camera.CameraController>(FindObjectsInactive.Include);
            var viewerCamera = viewer != null && viewer.Output != null ? viewer.Output : null;
            for (int slot = 0; slot < CompartmentCenters.Length; slot++)
                BuildMirror(hall, slot, CompartmentCenters[slot], viewerCamera);
            var departure = BuildMapDoor(hall);
            BuildDecor(hall);

            ConfigureMapCatalog();
            ConfigureBuildScenes();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("LOBBY_HALL_BUILT|compartments=4|mirrors=4|map_door=1|space_catalog=1|departure=" +
                (departure != null ? "1" : "0"));
        }

        // ---- Materials ----

        private static void EnsureMaterials()
        {
            grain = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Palace/Textures/PressedClay.png");
            impression = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Palace/Textures/ClayImprint.png");
            if (grain == null || impression == null)
                throw new FileNotFoundException("The Palace clay textures are missing.");
            wall = Material("Wall", new Color(.80f, .77f, .70f), .04f);
            floor = Material("Floor", new Color(.56f, .54f, .48f), .07f);
            trim = Material("Trim", new Color(.31f, .43f, .40f), .06f);
            ceramic = Material("Ceramic", new Color(.86f, .85f, .79f), .12f);
            door = Material("Door", new Color(.48f, .39f, .29f), .06f);
            handle = Material("Handle", new Color(.70f, .61f, .43f), .18f);
            frame = Material("Mirror Frame", new Color(.40f, .47f, .43f), .06f);
            swatch = Material("Swatch", new Color(.72f, .70f, .64f), .09f);
            glow = Material("Glow", new Color(1f, .82f, .50f), .05f, .85f);
            voidMaterial = Material("Void", new Color(.045f, .040f, .035f), .01f);

            // Palace clay baseline: grain + imprint normal, non-metallic, smoothness <= .18.
            Clay(wall, new Vector2(1.6f, 2.2f), .45f);
            Clay(floor, new Vector2(3f, 3f), .38f);
            Clay(trim, new Vector2(1.6f, 1.6f), .35f);
            Clay(door, new Vector2(1f, 1.3f), .5f);
            Clay(frame, new Vector2(1.6f, 1.6f), .4f);
            Clay(swatch, new Vector2(1.2f, 1.2f), .35f);
            Clay(handle, new Vector2(1.2f, 1.2f), .3f);
            handle.SetFloat("_Smoothness", .32f);
            Clay(ceramic, new Vector2(2f, 2f), .25f);
            ceramic.SetFloat("_Smoothness", .14f);

            mirrorTexture = AssetDatabase.LoadAssetAtPath<RenderTexture>(MirrorTexturePath);
            if (mirrorTexture == null)
            {
                mirrorTexture = new RenderTexture(512, 640, 24, RenderTextureFormat.ARGB32) { name = "Lobby Mirror" };
                AssetDatabase.CreateAsset(mirrorTexture, MirrorTexturePath);
            }
            mirrorMaterial = Material("Mirror", new Color(.86f, .87f, .84f), .05f);
            mirrorMaterial.SetTexture("_BaseMap", mirrorTexture);
            EditorUtility.SetDirty(mirrorMaterial);

            mirrorMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MirrorMeshPath);
            if (mirrorMesh == null)
            {
                mirrorMesh = new Mesh { name = "Lobby Mirror Surface" };
                AssetDatabase.CreateAsset(mirrorMesh, MirrorMeshPath);
            }
            float halfWidth = .58f, halfHeight = .88f;
            mirrorMesh.Clear();
            mirrorMesh.vertices = new[]
            {
                new Vector3(-halfWidth, -halfHeight, 0), new Vector3(halfWidth, -halfHeight, 0),
                new Vector3(-halfWidth, halfHeight, 0), new Vector3(halfWidth, halfHeight, 0)
            };
            mirrorMesh.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mirrorMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mirrorMesh.RecalculateNormals();
            mirrorMesh.RecalculateBounds();
            EditorUtility.SetDirty(mirrorMesh);
        }

        private static Material Material(string name, Color color, float smoothness, float emission = 0)
        {
            var path = Materials + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            if (emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The Palace clay recipe: pressed-clay grain under a hand-pinched imprint normal.</summary>
        private static void Clay(Material material, Vector2 repeat, float strength)
        {
            material.SetTexture("_BaseMap", grain);
            material.SetTextureScale("_BaseMap", repeat);
            material.SetTexture("_BumpMap", impression);
            material.SetFloat("_BumpScale", strength);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }

        // ---- Shell ----

        private static void BuildShell(Transform hall)
        {
            Box(hall, "Floor", new Vector3(0, -.1f, 18), new Vector3(11.2f, .2f, 10.2f), floor);
            Box(hall, "Ceiling", new Vector3(0, 3f, 18), new Vector3(11.2f, .2f, 10.2f), wall);
            Box(hall, "South Wall", new Vector3(0, 1.45f, 12.9f), new Vector3(11.2f, 2.9f, .2f), wall);
            Box(hall, "North Wall", new Vector3(0, 1.45f, 23.1f), new Vector3(11.2f, 2.9f, .2f), wall);
            Box(hall, "West Wall", new Vector3(-5.6f, 1.45f, 18), new Vector3(.2f, 2.9f, 10.2f), wall);
            // The east wall leaves a doorway for the map door at z 15.0 .. 16.1.
            Box(hall, "East Wall South", new Vector3(5.6f, 1.45f, 13.95f), new Vector3(.2f, 2.9f, 2.1f), wall);
            Box(hall, "East Wall North", new Vector3(5.6f, 1.45f, 19.55f), new Vector3(.2f, 2.9f, 7.1f), wall);
            Box(hall, "East Wall Header", new Vector3(5.6f, 2.55f, 15.55f), new Vector3(.2f, .7f, 1.1f), wall);
            Box(hall, "Void Behind Map Door", new Vector3(5.72f, 1.1f, 15.55f), new Vector3(.18f, 2.2f, 1.0f), voidMaterial, false);

            // Clay baseboards and simple wall seams keep the flat surfaces from reading as plastic.
            TrimLine(hall, "South Base", new Vector3(0, .09f, 13.02f), new Vector3(11f, .18f, .05f));
            TrimLine(hall, "West Base", new Vector3(-5.48f, .09f, 18f), new Vector3(.05f, .18f, 10f));
            TrimLine(hall, "North Base", new Vector3(0, .09f, 22.98f), new Vector3(11f, .18f, .05f));
            TrimLine(hall, "South Rail", new Vector3(0, 2.62f, 13.02f), new Vector3(9.6f, .06f, .04f));
            for (int x = -4; x <= 4; x += 2)
                TrimLine(hall, "Floor Seam " + x, new Vector3(x, .003f, 18), new Vector3(.015f, .004f, 10f), false);
            for (int z = 14; z <= 22; z += 2)
                TrimLine(hall, "Floor Seam Z " + z, new Vector3(0, .003f, z), new Vector3(11f, .004f, .015f), false);
        }

        // ---- Compartments ----

        private static void BuildCompartments(Transform hall)
        {
            var toiletModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Facilities/Facilities-Toilet.fbx");
            if (toiletModel == null) throw new FileNotFoundException("Missing toilet model.", "Assets/Art/Models/Facilities/Facilities-Toilet.fbx");
            for (int x = 0; x <= 4; x++)
            {
                float at = Mathf.Lerp(West, East, x / 4f);
                Box(hall, "Partition " + x, new Vector3(at, 1.45f, (CompartmentFront + North) / 2f),
                    new Vector3(.12f, 2.9f, North - CompartmentFront), wall);
            }
            for (int slot = 0; slot < CompartmentCenters.Length; slot++)
            {
                float at = CompartmentCenters[slot];
                var stall = new GameObject("Compartment " + (slot + 1)).transform;
                stall.SetParent(hall, false);
                Box(stall, "Door Header", new Vector3(at, 2.6f, CompartmentFront), new Vector3(2.63f, .6f, .12f), wall);
                // Fixed side panels close the space beside the one-metre door, so nobody can slip around it.
                Box(stall, "Door Side Left", new Vector3(at - .94f, 1.15f, CompartmentFront), new Vector3(.75f, 2.3f, .1f), wall);
                Box(stall, "Door Side Right", new Vector3(at + .94f, 1.15f, CompartmentFront), new Vector3(.75f, 2.3f, .1f), wall);

                var spawn = new GameObject("Spawn " + (slot + 1));
                spawn.transform.SetParent(stall, false);
                spawn.transform.position = new Vector3(at, .02f, 20.92f);
                spawn.transform.rotation = Quaternion.identity;
                var point = spawn.AddComponent<LobbySpawnPoint>();
                point.Slot = slot;

                var toilet = (GameObject)PrefabUtility.InstantiatePrefab(toiletModel);
                toilet.name = "Toilet " + (slot + 1);
                toilet.transform.SetParent(stall, false);
                toilet.transform.position = new Vector3(at, 0, 22.28f);
                toilet.transform.rotation = Quaternion.identity;
                var block = Box(stall, "Toilet Collision", new Vector3(at, .3f, 22.28f), new Vector3(.62f, .62f, .82f), ceramic);
                block.GetComponent<Renderer>().enabled = false;

                var panel = new GameObject("Room Panel " + (slot + 1));
                panel.transform.SetParent(stall, false);
                panel.transform.position = new Vector3(at, 1.55f, 22.94f);
                Box(panel.transform, "Screen", Vector3.zero, new Vector3(1.18f, .64f, .06f), voidMaterial);
                var collider = panel.AddComponent<BoxCollider>();
                collider.center = new Vector3(0, 0, -.04f);
                collider.size = new Vector3(1.34f, .82f, .34f);
                collider.isTrigger = true;
                var screen = panel.AddComponent<LobbyCompartmentPanel>();
                screen.Slot = slot;
                screen.InteractionDistance = 2.5f;
                Sign(panel.transform, "<房间>\nE 创建 / 加入", new Vector3(0, 0, -.05f), 0, 46, .020f, new Color(.95f, .82f, .55f));

                BuildCompartmentDoor(stall, slot, at);
            }
        }

        private static void BuildCompartmentDoor(Transform stall, int slot, float center)
        {
            var root = new GameObject("Door " + (slot + 1));
            root.transform.SetParent(stall, false);
            root.transform.position = new Vector3(center, 0, CompartmentFront);
            var trigger = root.AddComponent<BoxCollider>();
            trigger.center = new Vector3(0, 1.1f, 0);
            trigger.size = new Vector3(1.24f, 2.24f, .36f);
            trigger.isTrigger = true;

            var hinge = new GameObject("Hinge");
            hinge.transform.SetParent(root.transform, false);
            hinge.transform.localPosition = new Vector3(-.5f, 0, 0);
            Box(hinge.transform, "Leaf", new Vector3(.5f, 1.05f, 0), new Vector3(1f, 2.1f, .06f), door);
            Box(hinge.transform, "Handle", new Vector3(.84f, 1.02f, .045f), new Vector3(.16f, .06f, .06f), handle);
            var component = root.AddComponent<LobbyCompartmentDoor>();
            component.Slot = slot;
            component.Leaf = hinge.transform;
            component.OpenAngle = 95f;
            Sign(root.transform, (slot + 1).ToString(), new Vector3(0, 2.45f, -.11f), 0, 64, .034f,
                new Color(.30f, .42f, .39f));
        }

        // ---- Mirrors ----

        private static void BuildMirror(Transform hall, int slot, float at, UnityEngine.Camera viewer)
        {
            var station = new GameObject("Mirror " + (slot + 1));
            station.transform.SetParent(hall, false);
            station.transform.position = new Vector3(at, 0, 13.06f);
            var backing = Box(station.transform, "Frame", new Vector3(0, 1.55f, 0), new Vector3(1.36f, 1.96f, .08f), frame);
            var surface = new GameObject("Surface");
            surface.transform.SetParent(station.transform, false);
            surface.transform.localPosition = new Vector3(0, 1.55f, .06f);
            surface.transform.localRotation = Quaternion.Euler(0, 180, 0);
            surface.AddComponent<MeshFilter>().sharedMesh = mirrorMesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mirrorMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var camera = new GameObject("Reflection Camera").AddComponent<UnityEngine.Camera>();
            camera.transform.SetParent(station.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.55f, .24f);
            camera.transform.localRotation = Quaternion.identity;
            camera.targetTexture = mirrorTexture;
            camera.enabled = false;
            camera.depth = -2;
            camera.fieldOfView = 60;
            camera.nearClipPlane = .035f;
            camera.farClipPlane = 40;
            camera.cullingMask = ~(1 << 5);
            camera.allowHDR = false;
            var reflection = surface.AddComponent<PlanarMirror>();
            reflection.ReflectionCamera = camera;
            reflection.Surface = renderer;
            reflection.ViewerCamera = viewer;
            reflection.Size = new Vector2(1.16f, 1.76f);

            var target = station.AddComponent<BoxCollider>();
            target.center = new Vector3(0, 1.55f, -.02f);
            target.size = new Vector3(1.52f, 2.12f, .28f);
            target.isTrigger = true;
            var mirror = station.AddComponent<LobbyMirrorStation>();
            mirror.Slot = slot;
            mirror.Frame = backing.GetComponent<Renderer>();
            mirror.InteractionDistance = 2.25f;
            var standing = new GameObject("Standing Point");
            standing.transform.SetParent(station.transform, false);
            standing.transform.position = new Vector3(at, .02f, 14.15f);
            standing.transform.rotation = Quaternion.Euler(0, 180, 0);
            mirror.StandingPoint = standing.transform;

            var mark = Box(station.transform, "Ready Mark", new Vector3(0, 2.74f, -.02f), new Vector3(.62f, .055f, .045f), glow, false);
            mirror.ReadyMark = mark.transform;
            mirror.ReadyMark.gameObject.SetActive(false);
            BuildMirrorLabel(station.transform, mirror);

            Box(station.transform, "Swatch Stand", new Vector3(.86f, .41f, .66f), new Vector3(.30f, .82f, .30f), trim);
            var cube = Box(station.transform, "Swatch", new Vector3(.86f, .95f, .66f), new Vector3(.26f, .26f, .26f), swatch);
            var cubeCollider = cube.GetComponent<BoxCollider>();
            cubeCollider.size = Vector3.one * 1.5f;
            cubeCollider.isTrigger = true;
            var swatchComponent = cube.AddComponent<LobbyMirrorSwatch>();
            swatchComponent.Station = mirror;
            swatchComponent.Swatch = cube.GetComponent<Renderer>();
            swatchComponent.InteractionDistance = 2.3f;
        }

        private static void BuildMirrorLabel(Transform parent, LobbyMirrorStation mirror)
        {
            var label = Sign(parent, "未占用", new Vector3(0, 2.60f, -.035f), 180, 48, .024f,
                new Color(.78f, .76f, .70f));
            mirror.Label = label;
        }

        // ---- Map door ----

        private static LobbyDeparture BuildMapDoor(Transform hall)
        {
            var root = new GameObject("Map Door");
            root.transform.SetParent(hall, false);
            root.transform.position = new Vector3(5.45f, 0, 15f);
            var trigger = root.AddComponent<BoxCollider>();
            trigger.center = new Vector3(0, 1.1f, .55f);
            trigger.size = new Vector3(.34f, 2.2f, 1.4f);
            trigger.isTrigger = true;

            var hinge = new GameObject("Hinge");
            hinge.transform.SetParent(root.transform, false);
            Box(hinge.transform, "Leaf", new Vector3(0, 1.1f, .55f), new Vector3(.06f, 2.16f, 1.04f), door);
            var handlePivot = new GameObject("Handle Pivot");
            handlePivot.transform.SetParent(hinge.transform, false);
            handlePivot.transform.localPosition = new Vector3(-.06f, 1.08f, 1.0f);
            Box(handlePivot.transform, "Lever", new Vector3(-.13f, 0, 0), new Vector3(.26f, .045f, .045f), handle);
            Box(handlePivot.transform, "Rose", Vector3.zero, new Vector3(.07f, .10f, .10f), handle);

            var doorComponent = root.AddComponent<LobbyMapDoor>();
            doorComponent.Leaf = hinge.transform;
            doorComponent.Handle = handlePivot.transform;
            doorComponent.OpenAngle = -100f;
            doorComponent.HandleAngle = 95f;
            doorComponent.InteractionDistance = 2.4f;

            var departure = new GameObject("Lobby Departure").AddComponent<LobbyDeparture>();
            departure.transform.SetParent(hall, false);
            departure.Leaf = hinge.transform;
            departure.OpenAngle = -100f;

            Sign(root.transform, "地图门", new Vector3(0, 2.36f, .5f), 90, 56, .028f,
                new Color(.90f, .78f, .52f));
            Sign(root.transform, "长按 E 拧动把手", new Vector3(-.05f, 1.92f, .55f), 90, 36, .016f,
                new Color(.82f, .79f, .70f));

            var light = new GameObject("Map Door Light").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(-.7f, 2.2f, .55f);
            light.type = LightType.Point;
            light.range = 3.4f;
            light.intensity = 1.4f;
            light.color = new Color(1f, .88f, .70f);
            light.shadows = LightShadows.None;
            return departure;
        }

        // ---- Decor and light ----

        private static void BuildDecor(Transform hall)
        {
            Box(hall, "Mirror Rug", new Vector3(0, .012f, 14.55f), new Vector3(9.8f, .024f, 1.7f),
                Material("Rug", new Color(.34f, .45f, .42f), .02f), false);
            var bench = new GameObject("Bench").transform;
            bench.SetParent(hall, false);
            bench.localPosition = new Vector3(-4.95f, 0, 18.2f);
            Box(bench, "Seat", new Vector3(0, .34f, 0), new Vector3(.55f, .68f, 2.1f), trim);
            Box(bench, "Cushion A", new Vector3(0, .72f, -.55f), new Vector3(.5f, .12f, .7f), door, false);
            Box(bench, "Cushion B", new Vector3(0, .72f, .45f), new Vector3(.5f, .12f, .7f), door, false);
            Box(bench, "Bench Leg A", new Vector3(0, .12f, -.85f), new Vector3(.42f, .24f, .18f), trim);
            Box(bench, "Bench Leg B", new Vector3(0, .12f, .85f), new Vector3(.42f, .24f, .18f), trim);

            for (int index = 0; index < 2; index++)
            {
                float z = index == 0 ? 16.1f : 19.9f;
                Box(hall, "Ceiling Lamp " + index, new Vector3(0, 2.865f, z), new Vector3(1.1f, .05f, .30f), glow, false);
                var light = new GameObject("Hall Light " + index).AddComponent<Light>();
                light.transform.SetParent(hall, false);
                light.transform.position = new Vector3(0, 2.55f, z);
                light.type = LightType.Point;
                light.range = 8.5f;
                light.intensity = 2.2f;
                light.color = new Color(1f, .91f, .79f);
                light.shadows = LightShadows.Soft;
            }
            // The mirror wall is the meeting area; it needs its own warm light so the volume's
            // neutral tonemapping does not render it cold.
            for (int side = 0; side < 4; side++)
            {
                float x = new[] { -5.1f, -2.75f, 2.75f, 5.1f }[side];
                var light = new GameObject("Mirror Wall Light " + side).AddComponent<Light>();
                light.transform.SetParent(hall, false);
                light.transform.position = new Vector3(x, 2.35f, 13.55f);
                light.type = LightType.Point;
                light.range = 5.5f;
                light.intensity = 1.5f;
                light.color = new Color(1f, .9f, .78f);
                light.shadows = LightShadows.Soft;
                Box(hall, "Mirror Wall Lamp " + side, new Vector3(x, 2.7f, 13.45f),
                    new Vector3(.8f, .04f, .3f), glow, false);
            }
            for (int slot = 0; slot < CompartmentCenters.Length; slot++)
            {
                var light = new GameObject("Compartment Light " + (slot + 1)).AddComponent<Light>();
                light.transform.SetParent(hall, false);
                light.transform.position = new Vector3(CompartmentCenters[slot], 2.5f, 21.8f);
                light.type = LightType.Point;
                light.range = 4.2f;
                light.intensity = 1.55f;
                light.color = new Color(1f, .93f, .84f);
                light.shadows = LightShadows.None;
                Box(hall, "Compartment Lamp " + (slot + 1), new Vector3(CompartmentCenters[slot], 2.86f, 21.8f),
                    new Vector3(.55f, .04f, .55f), glow, false);
            }

            Sign(hall, "汇合大厅\n镜子前长按 E 准备", new Vector3(-5.48f, 2.05f, 18.2f), -90, 42, .023f,
                new Color(.86f, .82f, .71f));
        }

        // ---- Catalog and build settings ----

        private static void ConfigureMapCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>("Assets/Resources/MapCatalog.asset");
            if (catalog == null) throw new FileNotFoundException("MapCatalog is missing.", "Assets/Resources/MapCatalog.asset");
            var rules = AssetDatabase.LoadAssetAtPath<MapRules>(SpaceRulesPath);
            if (rules == null)
            {
                rules = ScriptableObject.CreateInstance<MapRules>();
                rules.name = "Space";
                rules.BodyControl = BodyControl.Classic;
                rules.GaitDifficulty = 1;
                rules.OverviewCamera = false;
                rules.Toileting = ToiletingMode.Simple;
                rules.Plumbing = PlumbingMode.Legacy;
                rules.Round = RoundMode.None;
                rules.Roles = false;
                rules.UrgeWaves = false;
                rules.RandomEvents = false;
                rules.InteractionChoices = false;
                rules.InteractionAudio = false;
                rules.NeedsRateScale = 1;
                AssetDatabase.CreateAsset(rules, SpaceRulesPath);
            }
            var entries = new List<MapCatalog.Entry>();
            for (int index = 0; index < catalog.Count; index++)
            {
                var source = catalog[index];
                entries.Add(new MapCatalog.Entry
                {
                    Rules = source.Rules, DisplayName = Chinese(source.ScenePath, source.DisplayName),
                    ScenePath = source.ScenePath, RoundSeconds = source.RoundSeconds
                });
            }
            if (entries.All(entry => entry.ScenePath != SpaceScenePath))
                entries.Add(new MapCatalog.Entry
                {
                    Rules = rules, DisplayName = "太空", ScenePath = SpaceScenePath, RoundSeconds = 180
                });
            catalog.SetMaps(entries.ToArray());
            EditorUtility.SetDirty(catalog);
        }

        private static string Chinese(string scenePath, string fallback)
        {
            if (scenePath == "Assets/Scenes/Palace.unity") return "白金汉宫";
            if (scenePath == "Assets/Scenes/Prison.unity") return "监狱";
            if (scenePath == SpaceScenePath) return "太空";
            return fallback;
        }

        private static void ConfigureBuildScenes()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(scene => scene.path != SpaceScenePath))
                scenes.Add(new EditorBuildSettingsScene(SpaceScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---- Small builders ----

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            bool collision = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        private static void TrimLine(Transform parent, string name, Vector3 position, Vector3 size, bool collision = true) =>
            Box(parent, name, position, size, trim, collision);

        private static TextMesh Sign(Transform parent, string text, Vector3 position, float yaw, int fontSize,
            float characterSize, Color color)
        {
            var label = new GameObject(text.Split('\n')[0]).AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            label.text = text;
            label.font = HandwritingFont.Shared;
            label.fontSize = fontSize;
            label.characterSize = characterSize;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            return label;
        }
    }
}
