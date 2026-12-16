using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>What a toilet looks like with stool in it, and the straddling look-down, on each map (screenshots).</summary>
    public sealed class BowlViewTests
    {
        [UnityTest] public IEnumerator PlaygroundBowl() => Shoot("Assets/Scenes/Playground.unity", "playground");
        [UnityTest] public IEnumerator Map2Bowl() => Shoot("Assets/Scenes/Map2.unity", "map2");
        [UnityTest] public IEnumerator Map3Bowl() => Shoot("Assets/Scenes/Map3.unity", "map3");

        private Scene scene;
        private Playground world;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (world != null) world.StopPractice();
            Match.End();
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        private IEnumerator Shoot(string path, string tag)
        {
            yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
            yield return null;
            scene = SceneManager.GetSceneByPath(path);
            world = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Playground>(true)).First();
            var toilet = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Toilet>(true))
                .OrderBy(t => t.name.Contains("_M_") ? 1 : 0) // Map3: prefer the walkable N segment over its mirrored twin
                .First(t => t.gameObject.activeInHierarchy && (t.GetComponentInParent<StallDoor>() == null || t.GetComponentInParent<StallDoor>().State != StallDoorState.Locked));
            toilet.AddBowlStool(); toilet.AddBowlStool();
            yield return null;
            Assert.That(toilet.transform.Find("Bowl contents"), Is.Not.Null, tag);
            var center = toilet.TargetCenter;
            Debug.Log($"BOWL_DIAG|{tag}|interior={(toilet.Interior != null)}|center={center}|anchor={toilet.Anchor.position}|toilet={toilet.transform.position}");
            Assert.That(center.y, Is.GreaterThan(toilet.transform.position.y + .15f), tag + ": the bowl water is above the floor.");
            Render(center + Vector3.up * .9f + toilet.Anchor.forward * .35f, center, $"bowl-{tag}.png");

            // Straddle: squat facing out, buttocks shuffled back over the bowl toward the tank, head bowed, pooping.
            var player = world.OfflinePlayer; var input = player.GetComponent<PlayerInput>(); input.enabled = false;
            var stall = toilet.GetComponentInParent<StallDoor>(); if (stall != null) stall.ApplySharedState(StallDoorState.Open);
            // Face away from the toilet: from the bowl toward its front (Anchor), whatever way the Anchor is rotated.
            var facing = Vector3.ProjectOnPlane(toilet.Anchor.position - toilet.TargetCenter, Vector3.up).normalized;
            var stand = toilet.TargetCenter + facing * NatureCalls.Core.NeedsRules.ButtOffset; stand.y = toilet.transform.position.y;
            var controller = player.GetComponent<CharacterController>(); controller.enabled = false;
            player.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(facing)); controller.enabled = true; Physics.SyncTransforms();
            var needs = player.GetComponent<PlayerNeeds>();
            needs.BeginRound(0);
            Assert.That(needs.CanRelease, Is.False);
            float oldScale = Time.timeScale;
            try
            {
                Time.timeScale = 12;
                float deadline = Time.time + 75;
                while (!needs.CanRelease && Time.time < deadline) yield return null;
                Assert.That(needs.CanRelease, Is.True);
            }
            finally { Time.timeScale = oldScale; }
            bool full = MapRules.Current.Full;
            if (full)
            {

                input.CaptureMouse = false;
                input.enabled = true;
                controller.enabled = false;
                var front = center + facing * .7f;
                front.y = toilet.Anchor.position.y;
                player.transform.position = front;
                player.LookAt(center);
                controller.enabled = true;
                Physics.SyncTransforms();
                Assert.That(input.TryToilet(), Is.True, tag + " sit");
                player.GetComponent<PlayerAppearance>().LowerPants();
                yield return new WaitForSeconds(.9f);
                Assert.That(toilet.SeatReady, Is.True);
            }
            else
            {
                Assert.That(input.TryToilet(), Is.True, tag + " squat");
                Assert.That(input.CurrentToilet, Is.SameAs(toilet), tag + " squats on this toilet");
                for (int i = 0; i < 6; i++) { input.Shuffle(new Vector2(0, -1), .05f); yield return null; } // a little back, toward the tank
            }
            player.SetPitch(70);
            PlayerInput.ReleaseScale = 1f;
            try
            {
                Assert.That(input.TryToilet(), Is.True, tag + " poop");
                for (float t = 0; t < 1.2f; t += Time.deltaTime) yield return null;
                world.Camera.UpdateTargets();
                Render(world.Camera.Output, $"straddle-{tag}.png");
                if (full)
                {
                    yield return new WaitForSeconds(PlayerInput.BowelSeconds);
                    Assert.That(input.IsToileting, Is.False);
                    Assert.That(toilet.BowlStools, Is.GreaterThan(2));
                }
                else Assert.That(input.LastDropInBowl, Is.True, tag + ": straddling toward the tank still goes into the bowl.");
                Debug.Log($"BOWL_DIAG|{tag}|straddle|player={player.transform.position}|landing={input.LastDropPoint}|inBowl={input.LastDropInBowl}|eye={world.Camera.Eye.position}|gaze={world.Camera.Gaze}");
            }
            finally { PlayerInput.ReleaseScale = 0f; }
        }

        private static void Render(Vector3 from, Vector3 at, string name)
        {
            var go = new GameObject("Shot"); var camera = go.AddComponent<UnityEngine.Camera>();
            go.transform.position = from; go.transform.LookAt(at); camera.nearClipPlane = .02f; camera.fieldOfView = 60;
            Render(camera, name); Object.Destroy(go);
        }

        private static void Render(UnityEngine.Camera camera, string name)
        {
            var dir = System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if (string.IsNullOrEmpty(dir)) return;
            var texture = new RenderTexture(960, 540, 24); texture.Create();
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture; image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(dir, name), image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; texture.Release(); Object.Destroy(texture); Object.Destroy(image); }
        }
    }
}
