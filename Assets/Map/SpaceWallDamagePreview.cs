using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.Map
{
    /// <summary>Local, temporary visual test for a single damage point; not a repair mechanic.</summary>
    public sealed class SpaceWallDamagePreview : MonoBehaviour
    {
        public GameObject Intact;
        public GameObject Broken;
        private string notice;
        private float noticeUntil;
        private void Update()
        {
            // One coordinator handles debug keys for the whole map.
            if (gameObject.name != "C high wall preview") return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f7Key.wasPressedThisFrame)
            {
                foreach (var point in FindObjectsByType<SpaceWallDamagePreview>(FindObjectsSortMode.None)) point.SetBroken(false);
                ShowNotice("已恢复完整墙面");
            }
            if (keyboard.f8Key.wasPressedThisFrame)
            {
                if (TryTriggerRandom(out var cabin)) ShowNotice(cabin + " 舱出现破洞！");
                else ShowNotice("已有破洞，或钢板已消耗；重新进入 Play 可重置");
            }
        }
        public static bool TryTriggerRandom(out string cabin)
        {
            cabin = null;
            var repairs = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            if (repairs.Length != 3 || repairs.Any(item => item.Preview.Broken.activeInHierarchy) || repairs.Any(item => item.Plate == null || item.Plate.Stored)) return false;
            var selected = repairs[Random.Range(0, repairs.Length)];
            selected.Preview.SetBroken(true);
            cabin = selected.gameObject.name.Substring(0, 1);
            return true;
        }
        private void ShowNotice(string text) { notice = text; noticeUntil = Time.unscaledTime + 5f; }
        private void OnGUI()
        {
            if (gameObject.name == "C high wall preview" && !string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil)
                GUI.Box(new Rect(Screen.width * .5f - 180, 30, 360, 30), notice);
        }
        public void SetBroken(bool value)
        {
            if (value) GetComponent<SpaceWallRepair>()?.ResetPatch();
            Intact.SetActive(!value);
            Broken.SetActive(value);
            Physics.SyncTransforms();
        }
    }
}
