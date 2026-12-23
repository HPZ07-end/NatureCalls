using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NatureCalls.Editor
{
    /// <summary>Small fittings must touch what carries them: switches a wall, the flush button its tank, knobs their door.</summary>
    public static class PalaceFittings
    {
        private static readonly string[] WallParts = { "Wall", "Boiserie" };

        [MenuItem("NatureCalls/Layout/Seat Palace Fittings")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Palace.unity", OpenSceneMode.Single);
            Seat(Object.FindFirstObjectByType<PalaceTaskManager>());
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("Palace save failed");
        }

        internal static void Seat(PalaceTaskManager manager)
        {
            var art = manager.transform.Find("Palace art");
            int knobs = SeatKnobs(art);
            SeatFlush(art);
            SeatGrip(manager.transform);
            int moved = MountSwitches(art);
            var fixtures = manager.GetComponentsInChildren<PalaceTaskObject>(true);
            var power = fixtures.Single(f => f.ObjectId == "ha03_switch");
            power.Source = art.Find("Central salon/Chandelier/Light switch");
            power.transform.SetPositionAndRotation(power.Source.position + power.Source.right * .15f, Quaternion.identity);
            // The holder stood free in the room. Its back plate faces local +Z and belongs on the west wall.
            var holder = fixtures.Single(f => f.ObjectId == "ba03_holder");
            holder.transform.SetPositionAndRotation(new Vector3(5.272f, 2.75f, 26.7f), Quaternion.Euler(0, -90, 0));
            Debug.Log($"PALACE_FITTINGS switches={moved} knobs={knobs}");
        }

        private static void SeatFlush(Transform art)
        {
            var button = art.GetComponentsInChildren<ToiletFlushButton>(true).Single().transform;
            button.localPosition = new Vector3(.2f, 1.22f, .19f);
        }

        private static void SeatGrip(Transform palace)
        {
            foreach (var grip in palace.GetComponentsInChildren<Transform>(true))
            {
                if (grip.name != "入口扶手" || grip.position.x < 8) continue;
                grip.position = new Vector3(9.0375f, grip.position.y, grip.position.z);
                grip.localScale = new Vector3(.245f, .14f, .07f);
            }
        }

        private static int MountSwitches(Transform art)
        {
            var temporary = new List<Collider>();
            try
            {
                foreach (var part in art.GetComponentsInChildren<MeshFilter>())
                {
                    if (!Walls(part.transform)) continue;
                    var shape = part.gameObject.AddComponent<MeshCollider>();
                    shape.sharedMesh = part.sharedMesh;
                    temporary.Add(shape);
                }
                Physics.SyncTransforms();
                int count = 0;
                foreach (var row in art.GetComponentsInChildren<FixtureSwitch>(true).Where(s => s.name == "Light switch")
                             .GroupBy(s => s.transform.parent.parent))
                    count += Mount(art, row.Key, row.Select(s => s.transform).OrderBy(t => t.position.z).ThenBy(t => t.position.x).ToArray(), temporary);
                Physics.SyncTransforms();
                return count;
            }
            finally { foreach (var shape in temporary) Object.DestroyImmediate(shape); }
        }

        private static bool Walls(Transform part)
        {
            for (; part; part = part.parent)
            {
                if (part.name == "DoorFrame") return false;
                if (System.Array.IndexOf(WallParts, part.name) >= 0 || part.name == "Wall finish") return true;
            }
            return false;
        }

        private static int Mount(Transform art, Transform room, Transform[] row, List<Collider> walls)
        {
            var slab = room.Find("Floor");
            // The east gallery keeps its split floor in a sibling because of the maintenance opening.
            if (!slab) slab = room.parent.Find(room.name + " stonework/Floor");
            var floor = slab.GetComponent<Renderer>().bounds;
            var origin = Vector3.zero;
            foreach (var node in row) origin += node.position / row.Length;
            var wallSet = new HashSet<Collider>(walls);
            var doors = art.GetComponentsInChildren<Transform>().Where(t => t.name == "Hinge").Select(t => t.position).ToArray();
            var obstacles = art.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && !Walls(r.transform) && !r.GetComponentInParent<FixtureSwitch>() &&
                            r.name is not ("Floor" or "Ceiling") && !r.transform.GetComponentsInParent<Transform>().Any(t => t.name == "Vault"))
                .Select(r => r.bounds).ToArray();
            (float cost, Vector3 normal, Vector3[] hits) best = (float.MaxValue, default, null);
            foreach (var normal in new[] { Vector3.right, Vector3.forward, Vector3.left, Vector3.back })
            {
                var along = new Vector3(Mathf.Abs(normal.z), 0, Mathf.Abs(normal.x));
                float half = Vector3.Dot(floor.extents, along), width = (row.Length - 1) * .24f;
                var face = floor.center - Vector3.Scale(floor.extents, normal);
                for (float u = -half + .35f; u + width < half - .35f; u += .06f)
                    foreach (float height in new[] { 1.2f, 1.3f, 1.4f, 1.1f, 1f })
                    {
                        var hits = new Vector3[row.Length];
                        bool good = true;
                        float near = 9, far = 0;
                        for (int i = 0; i < row.Length && good; i++)
                        {
                            var at = face + along * (u + i * .24f);
                            at.y = floor.max.y + height;
                            float low = 9, high = 0;
                            for (int k = 0; k < 9 && good; k++)
                            {
                                var from = at + normal * .8f + along * ((k % 3 - 1) * .08f) + Vector3.up * ((k / 3 - 1) * .08f);
                                float first = 9;
                                foreach (var hit in Physics.RaycastAll(from, -normal, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                                    if (wallSet.Contains(hit.collider)) first = Mathf.Min(first, hit.distance);
                                if (first > 1) good = false;
                                low = Mathf.Min(low, first);
                                high = Mathf.Max(high, first);
                            }
                            if (high - low > .012f) good = false;
                            hits[i] = at + normal * (.8f - low);
                            near = Mathf.Min(near, low);
                            far = Mathf.Max(far, high);
                        }
                        if (!good || far - near > .02f) continue;
                        var zone = new Bounds(hits[0], Vector3.zero);
                        foreach (var point in hits)
                        {
                            zone.Encapsulate(point + along * .12f + Vector3.up * .12f + normal * .45f);
                            zone.Encapsulate(point - along * .12f - Vector3.up * .12f + normal * .01f);
                        }
                        if (System.Array.Exists(obstacles, b => b.Intersects(zone))) continue;
                        var middle = (hits[0] + hits[^1]) * .5f;
                        // An opened leaf would cover the row.
                        float cost = Vector3.Distance(middle, origin) + Mathf.Abs(height - 1.2f);
                        if (System.Array.Exists(doors, d => Mathf.Abs(d.y - floor.max.y) < 1 && Vector2.Distance(new Vector2(d.x, d.z), new Vector2(middle.x, middle.z)) < 1.45f + width * .5f)) cost += 3;
                        if (cost < best.cost) best = (cost, normal, hits);
                    }
            }
            if (best.hits == null) throw new System.InvalidOperationException("No wall for the switches of " + room.name);
            for (int i = 0; i < row.Length; i++)
            {
                row[i].rotation = Quaternion.LookRotation(Vector3.Cross(best.normal, Vector3.up)); // the button faces local +X
                row[i].position = best.hits[i];
                float back = float.MaxValue;
                foreach (var part in row[i].GetComponentsInChildren<MeshFilter>())
                    foreach (var vertex in part.sharedMesh.vertices)
                        back = Mathf.Min(back, Vector3.Dot(part.transform.TransformPoint(vertex) - best.hits[i], best.normal));
                row[i].position -= best.normal * (back + .01f);
            }
            Debug.Log($"PALACE_SWITCHES {room.name} x{row.Length} {origin:F2} -> {row[0].position:F2} facing {best.normal}");
            return row.Length;
        }

        /// <summary>Moves loose knobs of the shared door and cabinet meshes until they meet the leaf behind them.</summary>
        private static int SeatKnobs(Transform art)
        {
            int count = 0;
            var done = new HashSet<Mesh>();
            foreach (var part in art.GetComponentsInChildren<MeshFilter>(true))
                if (part.name is "Cabinet mesh 0-1" or "Cabinet mesh 0-2" && done.Add(part.sharedMesh))
                    count += SeatKnobs(part, part.sharedMesh);
            var handles = art.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.name.StartsWith("Gilt") && f.GetComponentsInParent<Transform>(true).Any(t => t.name == "Hinge")).ToArray();
            const string path = "Assets/Art/Palace/InteractionMeshes/DoorHandles.asset";
            var seated = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!seated)
            {
                seated = Object.Instantiate(handles[0].sharedMesh);
                seated.name = "DoorHandles";
                AssetDatabase.CreateAsset(seated, path);
            }
            count += SeatKnobs(handles[0], seated);
            foreach (var handle in handles) handle.sharedMesh = seated;
            return count;
        }

        private static int SeatKnobs(MeshFilter part, Mesh mesh)
        {
            var leaf = new List<MeshCollider>();
            foreach (var other in part.transform.parent.GetComponentsInChildren<MeshFilter>(true))
            {
                if (other == part) continue;
                var shape = other.gameObject.AddComponent<MeshCollider>();
                shape.sharedMesh = other.sharedMesh;
                leaf.Add(shape);
            }
            Physics.SyncTransforms();
            try
            {
                var box = leaf[0].sharedMesh.bounds;
                foreach (var shape in leaf) if (shape.sharedMesh.bounds.size.sqrMagnitude > box.size.sqrMagnitude) box = shape.sharedMesh.bounds;
                var size = box.size;
                var axis = size.x < size.y && size.x < size.z ? Vector3.right : size.y < size.z ? Vector3.up : Vector3.forward;
                axis = part.transform.TransformDirection(axis).normalized;
                var vertices = mesh.vertices;
                int count = 0;
                foreach (var knob in Clusters(vertices, mesh.triangles, part.transform))
                {
                    float gap = .05f;
                    var way = Vector3.zero;
                    foreach (var direction in new[] { axis, -axis })
                        foreach (int i in knob)
                            foreach (var shape in leaf)
                                if (shape.Raycast(new Ray(part.transform.TransformPoint(vertices[i]) - direction * .0005f, direction), out var hit, gap))
                                { gap = hit.distance; way = direction; }
                    if (way == Vector3.zero || gap < .004f) continue;
                    Debug.Log($"PALACE_KNOB {mesh.name} {part.transform.TransformPoint(vertices[knob[0]]):F2} gap {gap:F3}");
                    foreach (int i in knob) vertices[i] += part.transform.InverseTransformVector(way * (gap + .004f));
                    count++;
                }
                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                return count;
            }
            finally { foreach (var shape in leaf) Object.DestroyImmediate(shape); }
        }

        /// <summary>Vertex sets of small loose pieces. Pieces that overlap move together.</summary>
        private static List<int[]> Clusters(Vector3[] vertices, int[] triangles, Transform space)
        {
            var root = Enumerable.Range(0, vertices.Length).ToArray();
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 5000);
                if (same.TryGetValue(key, out int first)) root[Find(i)] = Find(first); else same[key] = i;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                root[Find(triangles[i])] = Find(triangles[i + 1]);
                root[Find(triangles[i + 1])] = Find(triangles[i + 2]);
            }
            var pieces = Enumerable.Range(0, vertices.Length).GroupBy(Find).Select(g => (ids: g.ToList(), box: Box(g)))
                .Where(p => Mathf.Max(p.box.size.x, p.box.size.y, p.box.size.z) < .2f).ToList(); // not the mouldings that frame them
            Bounds Box(IEnumerable<int> ids)
            {
                var box = new Bounds(space.TransformPoint(vertices[ids.First()]), Vector3.zero);
                foreach (int i in ids) box.Encapsulate(space.TransformPoint(vertices[i]));
                return box;
            }
            for (int i = 0; i < pieces.Count; i++)
                for (int j = pieces.Count - 1; j > i; j--)
                    if (pieces[i].box.Intersects(pieces[j].box))
                    {
                        pieces[i].ids.AddRange(pieces[j].ids);
                        var box = pieces[i].box; box.Encapsulate(pieces[j].box);
                        pieces[i] = (pieces[i].ids, box);
                        pieces.RemoveAt(j);
                        j = pieces.Count;
                    }
            return pieces.Select(p => p.ids.ToArray()).ToList();
        }
    }
}
