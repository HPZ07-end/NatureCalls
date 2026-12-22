#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Audio;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class LobbyWaterTests
    {
        private const string Palace = "Assets/Scenes/Palace.unity";

        private static IEnumerator Load(string path)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (RoomLoading.Current) Object.Destroy(RoomLoading.Current.gameObject);
            Match.End();
            yield return null;
        }

        [UnityTest]
        public IEnumerator LetteringOnTheWaterSplashesWhenPressed()
        {
            yield return Load(Match.DressingRoomScenePath);
            var audio = GameAudio.Current;
            float effects = audio.Effects;
            bool muted = audio.Muted;
            audio.Effects = .5f;
            audio.Muted = false;
            try
            {
                Object.FindFirstObjectByType<ToiletLobby>().FocusCompartment();
                yield return new WaitForSecondsRealtime(1.5f);
                var view = Object.FindFirstObjectByType<LobbyView>();
                // A press without its action: only the sound that the audio layer attaches is under test.
                var button = Object.Instantiate(view.CreateButton, view.CreateButton.transform.parent);
                button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                audio.Wire(button);
                yield return null;
                button.onClick.Invoke();
                yield return null;
                var playing = audio.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying && s.clip).Select(s => s.clip.name).ToArray();
                Assert.That(playing, Does.Contain("Ripple"));
                Assert.That(playing, Does.Not.Contain("Confirm").And.Not.Contain("Click"));
            }
            finally { audio.Effects = effects; audio.Muted = muted; }
        }

        [UnityTest]
        public IEnumerator BowlFillsWaitsForTheTeamThenFlushesIntoTheMap()
        {
            yield return Load(Match.DressingRoomScenePath);
            RoomLoading.Show();
            var loading = RoomLoading.Current;
            yield return null;
            Assert.That(loading.Status, Is.EqualTo("等待队友"));
            Assert.That(loading.Level, Is.Zero);
            Capture(loading, "waiting");
            loading.Load(Palace);
            float last = 0, deadline = Time.unscaledTime + 30;
            bool half = false;
            while (loading && Time.unscaledTime < deadline)
            {
                Assert.That(loading.Level, Is.GreaterThanOrEqualTo(last), "Water never sinks while loading.");
                last = loading.Level;
                if (!half && last > .4f) { half = true; Capture(loading, "filling"); }
                yield return null;
            }
            Assert.That(last, Is.EqualTo(1));
            Assert.That(loading == null, Is.True, "The bowl must not outlive the flush.");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(Palace));
        }

        [TestCase(1280, 720, 1)]
        [TestCase(1920, 1080, 1)]
        [TestCase(1920, 1200, 1)]
        [TestCase(2940, 1846, .692f)]
        [TestCase(3840, 2160, .560f)]
        [TestCase(0, 0, 1)]
        public void OnlyHighResolutionWindowsDrawTheSceneSmaller(int width, int height, float expected) =>
            Assert.That(NatureCalls.Camera.RenderBudget.Scale(width, height), Is.EqualTo(expected).Within(.001f));

        [UnityTest]
        public IEnumerator LoweredTrousersSlowWalkingUntilRaised()
        {
            yield return Load(Palace);
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var needs = player.GetComponent<PlayerNeeds>();
            var appearance = player.GetComponent<PlayerAppearance>();
            float before = needs.GetModifier(player).SpeedMultiplier;
            appearance.SetPants(true);
            yield return new WaitForSeconds(.8f);
            Assert.That(needs.GetModifier(player).SpeedMultiplier, Is.EqualTo(before * PlayerNeeds.TrousersDownSpeed).Within(.001f));
            appearance.SetPants(false);
            yield return new WaitForSeconds(.8f);
            Assert.That(needs.GetModifier(player).SpeedMultiplier, Is.EqualTo(before).Within(.001f));
        }

        private static void Capture(RoomLoading loading, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = new GameObject("Bowl capture").AddComponent<UnityEngine.Camera>();
            camera.transform.position = Vector3.down * 5000; // Nothing of the lobby behind the page.
            camera.cullingMask = 1 << loading.gameObject.layer;
            var canvas = loading.GetComponent<Canvas>();
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            Directory.CreateDirectory("Artifacts/LobbyWater");
            File.WriteAllBytes("Artifacts/LobbyWater/" + name + ".png", image.EncodeToPNG());
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
            Object.Destroy(camera.gameObject);
        }
    }
}
#endif
