using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NatureCalls.Editor
{
    /// <summary>Small, repeatable authoring corrections for decorative Palace props that drifted into their supports.</summary>
    public static class PalaceLayoutCorrections
    {
        [MenuItem("NatureCalls/Layout/Correct Palace Prop Supports")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Palace.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();
            int moved = 0, total = 0;
            foreach (var item in Object.FindObjectsByType<Item>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Only the decorative flowers were sinking into the cabinet tops; functional paper rolls, tools,
                // trays and furniture must keep their authored coordinates.
                if (item.name != "Flowers" || item is IPalaceTaskObject) continue;
                total++;
                if (SnapToSupport(item)) moved++;
            }
            if (moved > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"PALACE_LAYOUT_CORRECTIONS total={total} moved={moved}");
        }

        internal static bool SnapToSupport(Item item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var origin = new Vector3(bounds.center.x, bounds.min.y + .25f, bounds.center.z);
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(new Ray(origin, Vector3.down), .55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.transform.IsChildOf(item.transform) || hit.normal.y < .9f) continue;
                if (hit.point.y < bounds.min.y - .15f || hit.point.y > bounds.min.y + .15f) continue;
                top = Mathf.Max(top, hit.point.y);
            }
            if (float.IsNegativeInfinity(top)) return false;
            float shift = top + .002f - bounds.min.y;
            if (Mathf.Abs(shift) <= .0015f) return false;
            item.transform.position += Vector3.up * shift;
            Physics.SyncTransforms();
            return true;
        }
    }
}
