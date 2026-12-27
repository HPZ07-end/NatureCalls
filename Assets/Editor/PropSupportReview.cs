using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static class PropSupportReview
    {
        internal static void SupportStation(Tasks.PalaceTaskObject fixture, float floor)
        {
            if (fixture.transform.Find("Station base")) return;
            var mesh = fixture.GetComponent<MeshRenderer>();
            var bounds = mesh.bounds;
            float height = bounds.min.y - floor;
            if (height < .002f) return;

            // The interaction volume and its state visuals stay at their authored height.
            // Use a recessed plinth, leaving the same approach and hand ray clear.
            var support = GameObject.CreatePrimitive(PrimitiveType.Cube);
            support.name = "Station base";
            Object.DestroyImmediate(support.GetComponent<Collider>());
            support.transform.position = new Vector3(bounds.center.x, floor + height * .5f, bounds.center.z);
            var size = bounds.size;
            bool low = height < .3f;
            float inset = low ? .93f : .76f;
            support.transform.localScale = new Vector3(size.x * inset, height, size.z * inset);
            support.transform.SetParent(fixture.transform, true);
            support.GetComponent<MeshRenderer>().sharedMaterial = low ? mesh.sharedMaterial :
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Walnut.mat");
        }

        public static void AddStationBases()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Palace.unity");
            foreach (var fixture in Object.FindObjectsByType<Tasks.PalaceTaskObject>(FindObjectsSortMode.None))
                SupportStation(fixture, fixture.GetComponentInParent<Tasks.PalaceTaskStation>().FloorY);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        internal static void Ground(Transform prop, float floor)
        {
            var bottom = prop.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y);
            prop.position += Vector3.up * (floor - bottom);
            if (PrefabUtility.IsPartOfPrefabInstance(prop))
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
        }

        internal static void RollStand(Transform roll, float floor)
        {
            var parent = roll.parent;
            if (parent.Find("Paper stand")) return;
            var bounds = roll.GetComponentsInChildren<MeshRenderer>().First().bounds;
            foreach (var mesh in roll.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(mesh.bounds);
            var height = bounds.min.y - floor;
            var stand = new GameObject("Paper stand").transform;
            stand.SetParent(parent, false);
            stand.position = new Vector3(bounds.center.x, floor, bounds.center.z);
            var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Metal-Brushed.mat");
            void Disc(string name, float diameter, float y, float thickness)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                part.name = name;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(stand, false);
                part.transform.localPosition = Vector3.up * y;
                part.transform.localScale = new Vector3(diameter, thickness * .5f, diameter);
                part.GetComponent<MeshRenderer>().sharedMaterial = metal;
            }
            Disc("Base", .19f, .01f, .02f);
            Disc("Stem", .028f, height * .5f, height - .03f);
            Disc("Tray", .165f, height - .01f, .02f);
        }
    }
}
