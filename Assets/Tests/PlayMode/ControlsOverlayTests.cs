#if UNITY_EDITOR
using System.Collections;
using NatureCalls.Map;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace NatureCalls.Tests
{
    public sealed class ControlsOverlayTests
    {
        static readonly string[] Maps = { "Palace", "Prison", "SpaceMapV2Prototype" };

        [UnityTearDown]
        public IEnumerator Unload()
        {
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("ControlsTestEmpty" + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator EscapeCoversHudAndRestoresIt([ValueSource(nameof(Maps))] string scene)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/"+scene+".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var input = Hud.World.Camera.Target.GetComponent<Input.PlayerInput>();
            input.CaptureMouse = false;
            var settings = InputSystem.settings;
            var prior = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            var mode = settings.updateMode;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator Tap(Key key)
            {
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(key));
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState());
                yield return null;
            }
            try
            {
                settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Assert.IsFalse(Hud.ControlsOpen);
                yield return Tap(Key.Escape);
                Assert.IsTrue(Hud.ControlsOpen,scene);
                var menu = GameObject.Find("Controls/操作").GetComponentInParent<Canvas>();
                var cover = menu.transform.Find("Backdrop").GetComponent<Image>();
                Assert.AreEqual(1f,cover.color.a);
                Assert.AreEqual(Vector2.zero,cover.rectTransform.anchorMin);
                Assert.AreEqual(Vector2.one,cover.rectTransform.anchorMax);
                foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas != menu && canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                        Assert.Less(canvas.sortingOrder,menu.sortingOrder,canvas.name);
                Assert.IsTrue(menu.transform.Find(scene == "SpaceMapV2Prototype" ? "排尿" : "憋便"));
                yield return Tap(Key.Escape);
                Assert.IsFalse(Hud.ControlsOpen);
                Assert.IsFalse(menu.gameObject.activeInHierarchy);
                Assert.IsTrue(input.isActiveAndEnabled && Hud.World.Camera.Target.Controlled);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = prior;
                Match.End();
            }
        }
    }
}
#endif
