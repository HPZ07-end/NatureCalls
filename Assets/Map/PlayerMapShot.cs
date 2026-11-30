using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Map
{
    /// <summary>
    /// Verification hook for built Players only: <c>-map-shot &lt;scene path&gt; -map-shot-out &lt;png&gt;</c> loads that map
    /// directly (offline practice), waits a few seconds, saves a screenshot of the real Player render and quits.
    /// Used to check lighting that the Editor fakes (e.g. Map3 rendering black in builds). Inert without the flag.
    /// </summary>
    public sealed class PlayerMapShot : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (Application.isEditor || !args.Contains("-map-shot")) return;
            var shot = new GameObject("Player map shot").AddComponent<PlayerMapShot>();
            DontDestroyOnLoad(shot.gameObject);
            shot.scene = Argument(args, "-map-shot"); shot.output = Argument(args, "-map-shot-out");
        }

        private static string Argument(string[] args, string key)
        {
            int index = System.Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "";
        }

        private string scene, output;

        private IEnumerator Start()
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            for (float t = 0; t < 4f; t += Time.unscaledDeltaTime) yield return null;
            Debug.Log($"MAP_SHOT|scene={scene}|ambientMode={RenderSettings.ambientMode}|ambient={RenderSettings.ambientLight}|lights={FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled)}|camera={(UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.position.ToString() : "none")}");
            foreach (var cam in FindObjectsByType<UnityEngine.Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Debug.Log($"MAP_SHOT_CAM|{cam.name}|enabled={cam.enabled}|active={cam.gameObject.activeInHierarchy}|tag={cam.tag}|target={(cam.targetTexture != null)}|scene={cam.gameObject.scene.name}|depth={cam.depth}|mask={cam.cullingMask}");
            var world = FindFirstObjectByType<Playground>();
            Debug.Log($"MAP_SHOT_WORLD|playground={(world != null)}|player={(world != null && world.OfflinePlayer != null)}|rig={(world != null && world.Camera != null)}|output={(world != null && world.Camera != null && world.Camera.Output != null ? world.Camera.Output.name + ":" + world.Camera.Output.enabled : "none")}|brain={(world != null && world.Camera != null && world.Camera.Brain != null && world.Camera.Brain.enabled)}|bound={(world != null && world.Camera != null && world.Camera.Target != null)}");
            if (world != null && world.OfflinePlayer != null)
                Debug.Log($"MAP_SHOT_PLAYER|pos={world.OfflinePlayer.transform.position}|spawns={string.Join(";", world.Spawns.Select(t => t.position.ToString()))}|grounded={world.OfflinePlayer.GetComponent<CharacterController>().isGrounded}");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(output);
            for (int i = 0; i < 10; i++) yield return null;
            Application.Quit();
        }
    }
}
