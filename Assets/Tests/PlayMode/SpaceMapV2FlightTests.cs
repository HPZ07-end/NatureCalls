#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Collections.Generic;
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
    public sealed class SpaceCollisionTrace : MonoBehaviour
    {
        public readonly List<string> Hits = new();
        private void OnControllerColliderHit(ControllerColliderHit hit) => Hits.Add(hit.collider.name + ":" + hit.normal.ToString("F2"));
    }
    public sealed class SpaceMapV2FlightTests
    {
        [UnityTest]
        public IEnumerator VerticalDriftMovesArmsInOppositeDirectionsAndSettles()
        {
            foreach (var direction in new[] { 1f, -1f })
            {
                Match.End();
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
                var appearance = player.GetComponent<PlayerAppearance>();
                Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.LeftUpperArm), Is.Not.Null);
                Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.RightUpperArm), Is.Not.Null);
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false; player.transform.SetPositionAndRotation(new Vector3(0, 2, 0), Quaternion.identity); controller.enabled = true;
                yield return null;
                var pose = player.GetComponent<SpaceDriftPose>();
                var view = player.ViewRotation;
                for (int i = 0; i < 12; i++) { player.MoveZeroGravity(Vector2.zero, direction, .025f); yield return null; }
                Assert.That(pose.DebugStroke * direction, Is.GreaterThan(.1f), "The initial arm stroke should reverse for downward movement.");
                Assert.That(Quaternion.Angle(view, player.ViewRotation), Is.LessThan(.01f));
                yield return new WaitForSeconds(1f);
                Assert.That(Mathf.Abs(pose.DebugStroke), Is.LessThan(.5f), "Arms should settle after movement stops.");
            }
            Match.End();
        }

        [UnityTest]
        public IEnumerator DriftLeansVisibleBodyAndSettlesWithoutTiltingTheView()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var appearance = player.GetComponent<PlayerAppearance>();
            Assert.That(player.GetComponent<SpaceDriftPose>(), Is.Not.Null);
            Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.Chest), Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.SetPositionAndRotation(new Vector3(0, 2, 0), Quaternion.identity); controller.enabled = true;
            yield return null;
            var view = player.ViewRotation;
            var head = PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.Head);
            var foot = PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.LeftFoot);
            var pose = player.GetComponent<SpaceDriftPose>();
            Assert.That(head, Is.Not.Null);
            Assert.That(foot, Is.Not.Null);
            var originalHead = head.position - player.transform.position;
            var originalFoot = foot.position - player.transform.position;
            for (int i = 0; i < 12; i++) { player.MoveZeroGravity(Vector2.right, 0, .025f); yield return null; }
            Assert.That(Vector3.Dot(pose.DebugBodyUp, player.transform.right), Is.GreaterThan(.01f), "Moving right should lean the visible body right.");
            Assert.That(Mathf.Abs(pose.DebugHeadOffset.x - originalHead.x), Is.LessThan(.04f), "The head should follow the moving player rather than swing sideways.");
            Assert.That(pose.DebugFootOffset.x, Is.LessThan(originalFoot.x - .02f), "The feet should trail behind the head when moving right.");
            Assert.That(Quaternion.Angle(view, player.ViewRotation), Is.LessThan(.01f), "The first-person view must stay level.");
            yield return new WaitForSeconds(1f);
            Assert.That(Vector3.Angle(player.transform.up, pose.DebugBodyUp), Is.LessThan(1f), "The body should settle after stopping.");
            Match.End();
        }

        [UnityTest]
        public IEnumerator LocalPracticeDoesNotStartLegacyRoundOrNeeds()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            var needs = player.GetComponent<PlayerNeeds>();
            var spaceNeeds = player.GetComponent<SpacePracticeNeeds>();
            Assert.That(spaceNeeds, Is.Not.Null);
            Assert.That(needs.Ticking, Is.False);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
            yield return new WaitForSeconds(2f);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
            Assert.That(needs.Urgency, Is.GreaterThan(0));
            Assert.That(needs.Vomiting || needs.InEndurance || needs.IsOutOfControl, Is.False);
            var hud = Object.FindFirstObjectByType<VersusHud>();
            Assert.That(hud, Is.Not.Null);
            Assert.That(hud.GetComponent<Canvas>().enabled, Is.True);
            Match.End();
        }

        [UnityTest]
        public IEnumerator DiagnoseCabinWallEdges()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var controller = player.GetComponent<CharacterController>();
            var trace = player.gameObject.AddComponent<SpaceCollisionTrace>();
            var root = GameObject.Find("Cabin collisions").transform;
            var failures = new List<string>();
            foreach (var name in new[] { "A_Rectangular_Bottom", "C_Rectangular_Bottom", "D_Rectangular_Bottom" })
            {
                var floor = root.GetComponentsInChildren<MeshCollider>().Single(c => c.name == name);
                var bounds = floor.bounds;
                foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    var reach = Mathf.Abs(direction.x) > 0 ? bounds.extents.x : bounds.extents.z;
                    var start = bounds.center + direction * (reach - .75f);
                    start.y = bounds.max.y + .04f;
                    controller.enabled = false;
                    player.transform.SetPositionAndRotation(start, Quaternion.identity);
                    controller.enabled = true;
                    Physics.SyncTransforms();
                    trace.Hits.Clear();
                    var input = new Vector2(direction.x, direction.z);
                    for (int i = 0; i < 12; i++) player.MoveZeroGravity(input, 0, .04f);
                    var edge = player.transform.position;
                    for (int i = 0; i < 12; i++) player.MoveZeroGravity(-input, 0, .04f);
                    float distance = Vector3.Dot(edge - player.transform.position, direction);
                    Debug.Log($"SPACE_EDGE_DIAG|floor={name}|direction={direction}|back={distance:F3}|hits={string.Join(",", trace.Hits.Distinct())}");
                    if (distance < .2f) failures.Add(name + " " + direction + " hits=" + string.Join(",", trace.Hits.Distinct()));
                }
            }
            Match.End();
            Assert.That(failures, Is.Empty, string.Join("; ", failures));
        }
        [UnityTest]
        public IEnumerator FlightStopsAndCannotPassThroughCeiling()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            var start = player.transform.position;
            player.MoveZeroGravity(Vector2.zero, 1f, .2f);
            var raised = player.transform.position;
            Assert.That(raised.y, Is.GreaterThan(start.y + .1f));
            player.MoveZeroGravity(Vector2.zero, 0f, .2f);
            Assert.That(player.transform.position.y, Is.EqualTo(raised.y).Within(.01f));
            player.MoveZeroGravity(Vector2.zero, -1f, .1f);
            Assert.That(player.transform.position.y, Is.LessThan(raised.y - .1f));
            for (var i = 0; i < 40; i++) player.MoveZeroGravity(Vector2.zero, 1f, .1f);
            Assert.That(player.transform.position.y, Is.LessThan(6f));
            Match.End();
        }

    }
}
#endif
