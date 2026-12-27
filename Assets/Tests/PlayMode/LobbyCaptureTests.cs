using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Avatar = NatureCalls.Network.Avatar;

namespace NatureCalls.Tests
{
    /// <summary>
    /// Captures the shipped lobby from the player's own screen while a host room runs. Requires
    /// NATURECALLS_CAPTURE_PATH; without it the test is ignored, so ordinary regression runs are unaffected.
    /// </summary>
    public sealed class LobbyCaptureTests
    {
        private const string ScenePath = "Assets/Scenes/DressingRoom.unity";

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            LobbyRoom.AllowAllMapsForTests = false;
            // A map tested before this one may leave its world and its own Session, which has no lobby prefab.
            // The world goes first: its player still reports to that Session.
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            if (Session.Instance != null) Object.Destroy(Session.Instance.gameObject);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            LobbyRoom.AllowAllMapsForTests = false;
            Match.End();
            var session = Session.Instance;
            if (session != null)
            {
                if (session.Active)
                {
                    var leaving = session.LeaveAsync();
                    yield return new WaitUntil(() => leaving.IsCompleted);
                }
                Object.Destroy(session.gameObject);
            }
            var empty = SceneManager.CreateScene("LobbyCaptureEmpty" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int index = SceneManager.sceneCount - 1; index >= 0; index--)
            {
                var loaded = SceneManager.GetSceneAt(index);
                if (loaded != empty && loaded.isLoaded && loaded.path == ScenePath)
                    yield return SceneManager.UnloadSceneAsync(loaded);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CaptureTheLobbyFromThePlayersScreen()
        {
            string folder = System.Environment.GetEnvironmentVariable("NATURECALLS_CAPTURE_PATH");
            if (string.IsNullOrWhiteSpace(folder)) Assert.Ignore("Set NATURECALLS_CAPTURE_PATH to capture lobby stills.");
            Directory.CreateDirectory(folder);

            var lobby = Object.FindFirstObjectByType<LobbyController>();
            var world = Object.FindFirstObjectByType<Playground>();
            Assert.That(lobby, Is.Not.Null);
            yield return new WaitForSeconds(.5f);
            yield return Shot(7, "first-entry", folder);
            lobby.OpenCompartmentPanel();
            yield return new WaitForSecondsRealtime(1);
            lobby.PreferLan = true;
            lobby.CreateRoom();
            float deadline = Time.realtimeSinceStartup + 10;
            while (LobbyRoom.Current == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(LobbyRoom.Current, Is.Not.Null);

            Avatar avatar = null;
            deadline = Time.realtimeSinceStartup + 10;
            while (avatar == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                avatar = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClient?.PlayerObject?.GetComponent<Avatar>() : null;
            }
            Assert.That(avatar, Is.Not.Null, "The host avatar spawns in its compartment.");
            var movement = avatar.GetComponent<Movement>();
            yield return new WaitForSeconds(1f);
            lobby.CloseLobby();
            yield return new WaitForSeconds(.5f);
            yield return Shot(0, "compartment-first-person", folder);

            // The compartment door and the room panel above the toilet.
            CameraAim.Aim(movement, new Vector3(movement.transform.position.x, 1.5f, 19.5f));
            yield return Shot(1, "compartment-door-view", folder);
            CameraAim.LookAt(movement, new Vector3(movement.transform.position.x, 1.6f, 22.6f));
            yield return new WaitForSeconds(.2f);
            yield return Shot(2, "compartment-panel", folder);

            var room = LobbyRoom.Current;
            for (int i = 1; i < 4; i++) room.ServerAddMemberForTests((ulong)i + 100, i, ready: true);
            room.SetReady(true);
            room.RequestStart();
            yield return null;
            // The mirror: swatch, mirror prompt and hold ring.
            yield return Teleport(movement, new Vector3(movement.transform.position.x, .08f, 14.6f));
            CameraAim.LookAt(movement, new Vector3(movement.transform.position.x, .95f, 13.7f));
            yield return new WaitForSeconds(.3f);
            yield return Shot(3, "mirror-swatch", folder);

            CameraAim.LookAt(movement, new Vector3(movement.transform.position.x, 1.5f, 13.06f));
            yield return new WaitForSeconds(.3f);
            yield return Shot(4, "mirror-station", folder);

            room.SetMeetingReady(true);
            for (ulong id = 101; id <= 103; id++) room.ServerSetMeetingReady(id, true);
            yield return Shot(8, "mirror-ready", folder);
            // The map door on the east wall.
            yield return Teleport(movement, new Vector3(3.2f, .08f, 15.55f));
            CameraAim.LookAt(movement, new Vector3(5.45f, 1.3f, 15.55f));
            yield return new WaitForSeconds(.3f);
            yield return Shot(5, "map-door", folder);

            // The lobby panel with the room roster. The overlay canvas is captured by routing it
            // through the screen camera for this one still.
            lobby.OpenMapPanel();
            var canvas = lobby.GetComponentInChildren<Canvas>(true);
            RenderMode previousMode = canvas.renderMode;
            UnityEngine.Camera previousWorldCamera = canvas.worldCamera;
            var screenCamera = UnityEngine.Camera.allCameras
                .Where(candidate => candidate.isActiveAndEnabled && candidate.targetTexture == null)
                .OrderBy(candidate => candidate.depth).Last();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = screenCamera;
            canvas.planeDistance = .6f;
            yield return new WaitForSeconds(.2f);
            Assert.That(lobby.IsMapPanelOpen, Is.True);
            Assert.That(lobby.MapButtons.Count(button => button.gameObject.activeInHierarchy), Is.EqualTo(3));
            yield return Shot(9, "map-choices", folder);
            lobby.BackFromMap();
            for (ulong id = 101; id <= 103; id++) room.ServerRemoveMemberForTests(id);
            yield return null;
            for (int i = 1; i < 4; i++) room.ServerAddMemberForTests((ulong)i + 100, i, ready: true);
            if (!lobby.IsLobbyOpen) lobby.OpenLobby();
            yield return Shot(6, "lobby-panel", folder);
            canvas.renderMode = previousMode;
            canvas.worldCamera = previousWorldCamera;
        }

        private static IEnumerator Teleport(Movement player, Vector3 position)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            controller.enabled = true;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ProbeWorldTextRecipes()
        {
            string folder = System.Environment.GetEnvironmentVariable("NATURECALLS_TEXT_PROBE");
            if (string.IsNullOrWhiteSpace(folder)) Assert.Ignore("Set NATURECALLS_TEXT_PROBE to probe text recipes.");
            Directory.CreateDirectory(folder);
            var font = HandwritingFont.Shared;
            Assert.That(font, Is.Not.Null, "The handwriting font loads from Resources.");
            const string text = "玩家 1\n按 E 打开";
            for (int recipe = 0; recipe < 5; recipe++)
            {
                var camera = Object.FindObjectsByType<UnityEngine.Camera>(FindObjectsSortMode.None)
                    .First(candidate => candidate.isActiveAndEnabled && candidate.targetTexture == null);
                var go = new GameObject("TextProbe" + recipe);
                go.transform.position = camera.transform.position + camera.transform.forward * 1.6f;
                go.transform.rotation = Quaternion.LookRotation(camera.transform.position - go.transform.position);
                var mesh = go.AddComponent<TextMesh>();
                mesh.fontSize = 64;
                mesh.characterSize = .03f;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.alignment = TextAlignment.Center;
                mesh.color = Color.white;
                var renderer = go.GetComponent<MeshRenderer>();
                switch (recipe)
                {
                    case 0: // default font, no material assignment
                        mesh.text = text;
                        break;
                    case 1: // shared font + its material, then text
                        mesh.font = font;
                        renderer.sharedMaterial = font.material;
                        mesh.text = text;
                        break;
                    case 2: // plus an explicit atlas request
                        mesh.font = font;
                        renderer.sharedMaterial = font.material;
                        font.RequestCharactersInTexture(text, mesh.fontSize, mesh.fontStyle);
                        mesh.text = text;
                        break;
                    case 3: // plus a rebuild by reassigning the text
                        mesh.font = font;
                        renderer.sharedMaterial = font.material;
                        mesh.text = text;
                        mesh.text = mesh.text;
                        break;
                    case 4: // instance material instead of shared material
                        mesh.font = font;
                        renderer.material = font.material;
                        mesh.text = text;
                        break;
                }
                yield return new WaitForSeconds(.2f);
                yield return Shot(recipe, "recipe-" + recipe, folder);
                Object.Destroy(go);
            }
        }

        private static IEnumerator Shot(int index, string name, string folder)
        {
            yield return new WaitForSeconds(.1f);
            var camera = UnityEngine.Camera.allCameras
                .Where(candidate => candidate.isActiveAndEnabled && candidate.targetTexture == null)
                .OrderBy(candidate => candidate.depth).Last();
            int width = Screen.width, height = Screen.height;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            texture.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"{index}-{name}.png"), texture.EncodeToPNG());
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(texture);
        }

        private static class CameraAim
        {
            public static void LookAt(Movement player, Vector3 target)
            {
                var angles = Quaternion.LookRotation(target - player.transform.position - Vector3.up * 1.65f).eulerAngles;
                player.Look(new Vector2(Mathf.DeltaAngle(player.transform.eulerAngles.y, angles.y) / player.Sensitivity,
                    -Mathf.DeltaAngle(player.Pitch, angles.x) / player.Sensitivity));
            }

            public static void Aim(Movement player, Vector3 target) => LookAt(player, target);
        }
    }
}
