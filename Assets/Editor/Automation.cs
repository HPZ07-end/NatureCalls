using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static class Automation
    {
        private const string SmokeScene = "Assets/Scenes/Smoke.unity";

        [MenuItem("NatureCalls/Setup")]
        public static void Setup()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            // Add a camera/light validation scene only when absent; preserve existing scenes.
            if (!File.Exists(SmokeScene))
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    throw new OperationCanceledException("Setup cancelled; scene changes were not saved.");
                if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                    AssetDatabase.CreateFolder("Assets", "Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
                try
                {
                    if (!EditorSceneManager.SaveScene(scene, SmokeScene))
                        throw new IOException("Failed to save " + SmokeScene);
                }
                finally
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(scene => scene.path == SmokeScene))
            {
                scenes.Add(new EditorBuildSettingsScene(SmokeScene, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Validate();
        }

        public static void DressingRoom() { DressingRoomSceneBuilder.Build(); Validate(); }
        public static void DressingRoomUI() { FloatingOutfitSetup.Configure(); Validate(); }
        public static void Annals() { AnnalsSetup.Build(); Validate(); }
        public static void ToiletLobby() { ToiletLobbySetup.Build(); Validate(); }
        public static void ServerLobbyControls() { ServerLobbyControlsSetup.Configure(); Validate(); }

        public static void Toileting() => ToiletingSetup.Configure();
        public static void MapIntegration() => MapLayoutIntegration.Configure();
        public static void Map2Integration() { NatureCalls.Editor.Map2Integration.Apply(); Validate(); }
        public static void Map2OccupancySigns() { NatureCalls.Editor.Map2Integration.ApplyToiletOccupancySigns(); Validate(); }
        public static void Map2Stall003Sign() { NatureCalls.Editor.Map2Integration.ResizeStall003Sign(); Validate(); }
        public static void Map3Integration() { NatureCalls.Editor.Map3Integration.Apply(); Validate(); }
        public static void Map3Screenshots() { NatureCalls.Editor.Map3Integration.CaptureCheckScreenshots(); Validate(); }
        public static void PalaceRepairs() => PalaceRepairSetup.Apply();
        public static void SetupPalacePlumbing() => PalacePlumbingSetup.Apply();
        public static void PalaceProps() => PalacePropSetup.Apply();
        public static void PalaceLayout() { PalaceLayoutCorrections.Apply(); Validate(); }
        public static void PalaceFittings() { Editor.PalaceFittings.Apply(); Validate(); }
        public static void PalaceTasks() { PalaceTaskSetup.Apply(); Validate(); }
        public static void PalaceReview() { PalaceBuilder.Review(); Validate(); }
        public static void Palace() { PalaceBuilder.Build(); Validate(); }
        public static void Prison() { PrisonBuilder.Build(); }
        public static void ArtPreview() { ArtStudy.Render(); }
        public static void Gallery() { GalleryBuilder.Apply(); Validate(); }
        public static void GalleryPalace() { GalleryBuilder.UpdatePalace(); Validate(); }
        public static void GalleryToilets() { GalleryBuilder.UpdateToilets(); Validate(); }
        public static void Plumbing() { NatureCalls.Editor.PlumbingIntegration.Apply(); Validate(); }
        public static void MessArt() { NatureCalls.Editor.MessArtSetup.Apply(); Validate(); }

        public static void Sync()
        {
            const string path = "Assets/Prefabs/Characters/Player.prefab";
            var player = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!player.GetComponent<Network.DoorSync>()) player.AddComponent<Network.DoorSync>();
                if (!player.GetComponent<Network.ItemSync>()) player.AddComponent<Network.ItemSync>();
                if (!player.GetComponent<Network.WaterSync>()) player.AddComponent<Network.WaterSync>();
                if (!player.GetComponent<Network.CleaningSync>()) player.AddComponent<Network.CleaningSync>();
                if (!player.GetComponent<Network.GaitSync>()) player.AddComponent<Network.GaitSync>();
                if (!player.GetComponent<Network.ToiletingSync>()) player.AddComponent<Network.ToiletingSync>();
                // Preserve the existing MonoScript GUID and component file ID on previously generated players.
                var door = new SerializedObject(player.GetComponent<Network.DoorSync>());
                var identifier = door.FindProperty("m_EditorClassIdentifier");
                if (identifier != null)
                {
                    var type = typeof(Network.DoorSync);
                    identifier.stringValue = $"{type.Assembly.GetName().Name}::{type.FullName}";
                    door.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(player, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            LobbyFlowBuilder.StripDressingRoomPlayerNetwork();
            Validate();
        }

        public static void Gait()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<Map.MapCatalog>("Assets/Resources/MapCatalog.asset");
            void Apply(Map.MapRules rules, bool full)
            {
                rules.BodyControl = Map.BodyControl.Gait;
                rules.OverviewCamera = true;
                if (full)
                {
                    rules.Toileting = Map.ToiletingMode.Full;
                }
                EditorUtility.SetDirty(rules);
                AssetDatabase.SaveAssetIfDirty(rules);
            }
            Apply(catalog.Default, false);
            Apply(catalog.DressingRoom, false);
            for (int i = 0; i < catalog.Count; i++)
            {
                var entry = catalog[i];
                if (!entry.Rules.Palace) Apply(entry.Rules, Path.GetFileNameWithoutExtension(entry.ScenePath) == "Map3");
            }
            Validate();
        }

        public static void Rules()
        {
            const string path = "Assets/Resources/MapCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<Map.MapCatalog>(path);
            if (!AssetDatabase.IsValidFolder("Assets/Map/Rules")) AssetDatabase.CreateFolder("Assets/Map", "Rules");
            Map.MapRules Ensure(string name)
            {
                string file = $"Assets/Map/Rules/{name}.asset";
                var rules = AssetDatabase.LoadAssetAtPath<Map.MapRules>(file);
                if (rules) return rules;
                rules = ScriptableObject.CreateInstance<Map.MapRules>();
                rules.BodyControl = Map.BodyControl.Gait;
                rules.OverviewCamera = true;
                if (name == "Map3")
                {
                    rules.Toileting = Map.ToiletingMode.Full;
                }
                if (name == "Palace")
                {
                    rules.InteractionChoices = rules.InteractionAudio = true;
                    rules.Toileting = Map.ToiletingMode.Full;
                    rules.Plumbing = Map.PlumbingMode.Network;
                    rules.Round = Map.RoundMode.Palace;
                    rules.Roles = rules.UrgeWaves = rules.RandomEvents = false;
                }
                AssetDatabase.CreateAsset(rules, file);
                return rules;
            }
            catalog.Default = Ensure("Default");
            catalog.DressingRoom = Ensure("DressingRoom");
            for (int i = 0; i < catalog.Count; i++)
            {
                var entry = catalog[i];
                var rules = entry.Rules = Ensure(entry.ScenePath == Map.MapCatalog.SpaceScene
                    ? "Space" : Path.GetFileNameWithoutExtension(entry.ScenePath));
                if (!rules.Palace && !rules.Prison && !rules.Space) continue;
                // The prison day has its own length. The other timed maps share one.
                entry.RoundSeconds = rules.Prison ? rules.PrisonSettings.Duration : Core.RoundClock.MapSeconds;
                if (rules.Palace || rules.Prison ||
                    rules.Space && rules.OverviewCamera) continue;
                if (rules.Space) rules.OverviewCamera = true;
                EditorUtility.SetDirty(rules);
                AssetDatabase.SaveAssetIfDirty(rules);
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Validate();
        }

        public static void Facilities()
        {
            const string path = "Assets/Prefabs/Network/Facilities.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = existing != null ? PrefabUtility.LoadPrefabContents(path) : new GameObject("Facilities");
            try
            {
                if (root.GetComponent<Network.Facilities>() == null) root.AddComponent<Network.Facilities>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var list = AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (!list.Contains(prefab)) list.Add(new Unity.Netcode.NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            var network = PrefabUtility.LoadPrefabContents(LobbyFlowBuilder.NetworkPrefabPath);
            try
            {
                network.GetComponent<Network.Session>().FacilitiesPrefab = prefab;
                PrefabUtility.SaveAsPrefabAsset(network, LobbyFlowBuilder.NetworkPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(network); }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Playground.unity", OpenSceneMode.Single);
            foreach (var session in UnityEngine.Object.FindObjectsByType<Network.Session>(FindObjectsSortMode.None))
            {
                session.FacilitiesPrefab = prefab;
                var config = session.Manager.NetworkConfig;
                if (!config.Prefabs.NetworkPrefabsLists.Contains(list)) config.Prefabs.NetworkPrefabsLists.Add(list);
                EditorUtility.SetDirty(session);
                EditorUtility.SetDirty(session.Manager);
            }
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate();
        }

        public static void Playground()
        {
            NatureCalls.Editor.Playground.Create();
            Validate();
        }

        public static void ToiletAnchors()
        {
            ToiletAnchorSetup.Configure();
            Validate();
        }

        public static void SpawnPoints()
        {
            SpawnPointSetup.Configure();
            Validate();
        }

        public static void MatchFlow()
        {
            LobbyFlowBuilder.ConfigureMatchFlow();
            Validate();
        }

        public static void LobbyFlow()
        {
            LobbyFlowBuilder.Build();
            Validate();
        }

        public static void LobbyHall()
        {
            LobbyHallBuilder.Build();
            Validate();
        }

        public static void LobbyReview()
        {
            NatureCalls.Editor.LobbyReview.Review();
            Validate();
        }

        public static void Camera()
        {
            NatureCalls.Editor.Playground.CenterCamera();
            Validate();
        }

        [MenuItem("NatureCalls/Validate")]
        public static void Validate()
        {
            if (EditorSettings.serializationMode != SerializationMode.ForceText)
                throw new InvalidOperationException("Serialization must be Force Text. Run setup.");
            if (VersionControlSettings.mode != "Visible Meta Files")
                throw new InvalidOperationException("Version control must use Visible Meta Files. Run setup.");
            if (EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Script compilation failed.");
            Debug.Log("NatureCalls validation passed: " + Application.unityVersion);
            WriteReceipt("validate");
        }

        public static void ValidatePlayer()
        {
            var target = Application.platform == RuntimePlatform.OSXEditor ? BuildTarget.StandaloneOSX
                : Application.platform == RuntimePlatform.WindowsEditor ? BuildTarget.StandaloneWindows64
                : BuildTarget.StandaloneLinux64;
            if (EditorUserBuildSettings.activeBuildTarget != target ||
                EditorUserBuildSettings.standaloneBuildSubtarget != StandaloneBuildSubtarget.Player)
                throw new InvalidOperationException("Editor must use the native desktop Player target.");
#if UNITY_SERVER
            throw new InvalidOperationException("Editor still compiled with UNITY_SERVER.");
#else
            Debug.Log($"NatureCalls Editor restored: {target}, Player; UNITY_SERVER disabled.");
            Validate();
#endif
        }

        public static void BuildMac()
        {
#if UNITY_STANDALONE_OSX
            Validate();
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes.Any(scene => !File.Exists(scene)))
                throw new InvalidOperationException("Build needs existing enabled scenes. Run setup.");
            var output = System.Environment.GetEnvironmentVariable("NATURECALLS_BUILD_PATH");
            if (string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Use scripts/unity.py build-macos to provide a fresh output path.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var previous = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            var previousMicrophone = PlayerSettings.iOS.microphoneUsageDescription;
            try
            {
                PlayerSettings.iOS.microphoneUsageDescription = "用于联机房间内与队友实时语音交流。";
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.Development
                });
                Debug.Log($"NatureCalls build: {report.summary.result}; errors={report.summary.totalErrors}; bytes={report.summary.totalSize}");
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("macOS build failed: " + report.summary.result);
                WriteReceipt("build");
            }
            finally
            {
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = previous;
                PlayerSettings.iOS.microphoneUsageDescription = previousMicrophone;
            }
#else
            throw new InvalidOperationException("Run with -buildTarget osxuniversal and install Mac Build Support.");
#endif
        }

        public static void BuildWindows()
        {
            Validate();
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes.Any(scene => !File.Exists(scene)))
                throw new InvalidOperationException("Build needs existing enabled scenes.");
            var output = System.Environment.GetEnvironmentVariable("NATURECALLS_BUILD_PATH");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Use scripts/unity.py build-windows.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = output,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            Debug.Log($"NatureCalls build: {report.summary.result}; errors={report.summary.totalErrors}; bytes={report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            WriteReceipt("build");
        }

        public static void BuildServer()
        {
            Validate();
            var output = System.Environment.GetEnvironmentVariable("NATURECALLS_BUILD_PATH");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Use scripts/unity.py build-server.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneLinux64,
                subtarget = (int)StandaloneBuildSubtarget.Server,
                options = BuildOptions.Development
            });
            Debug.Log($"NatureCalls server build: {report.summary.result}; errors={report.summary.totalErrors}; bytes={report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Linux server build failed.");
            WriteReceipt("build");
        }

        private static void WriteReceipt(string action)
        {
            var directory = System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if (string.IsNullOrEmpty(directory)) return;
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, action + ".ok"), Application.unityVersion + "\n");
        }
    }
}
