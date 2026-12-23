using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NatureCalls.Tests
{
    /// <summary>A switch or knob that hangs in the air reads as a stray ball. Every one must reach what carries it.</summary>
    public sealed class PalaceFittingsTests
    {
        private Transform palace, art;

        [OneTimeSetUp]
        public void Open()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Palace.unity", OpenSceneMode.Single);
            palace = GameObject.Find("Palace").transform;
            art = palace.Find("Palace art");
        }

        [OneTimeTearDown]
        public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static List<MeshCollider> Solid(IEnumerable<MeshFilter> parts)
        {
            var shapes = new List<MeshCollider>();
            foreach (var part in parts)
            {
                var shape = part.gameObject.AddComponent<MeshCollider>();
                shape.sharedMesh = part.sharedMesh;
                shapes.Add(shape);
            }
            Physics.SyncTransforms();
            return shapes;
        }

        // Starts a little in front of each vertex, so a fitting sunk into its support counts too.
        private static bool Touches(IEnumerable<Vector3> points, Vector3 way, List<MeshCollider> support) =>
            points.Any(p => support.Any(s => s.bounds.SqrDistance(p) < .01f && s.Raycast(new Ray(p - way * .05f, way), out _, .056f)));

        private static IEnumerable<Vector3> Points(Component root) => root.GetComponentsInChildren<MeshFilter>()
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)));

        private static bool Under(Transform part, string name) => part.GetComponentsInParent<Transform>(true).Any(t => t.name == name);

        [Test]
        public void SwitchesFlushButtonAndPaperHolderAreMounted()
        {
            var walls = Solid(art.GetComponentsInChildren<MeshFilter>().Where(f => !Under(f.transform, "DoorFrame") &&
                (Under(f.transform, "Wall") || Under(f.transform, "Wall finish") || Under(f.transform, "Boiserie"))));
            var loose = new List<string>();
            try
            {
                var switches = art.GetComponentsInChildren<FixtureSwitch>(true).Where(s => s.name == "Light switch").ToArray();
                Assert.That(switches, Is.Not.Empty);
                foreach (var toggle in switches)
                    if (!Touches(Points(toggle), -toggle.transform.right, walls)) loose.Add(toggle.transform.parent.parent.name + " switch " + toggle.transform.position);
                var holder = palace.GetComponentsInChildren<PalaceTaskObject>(true).Single(f => f.ObjectId == "ba03_holder");
                if (!Touches(Points(holder), holder.transform.forward, walls)) loose.Add("paper holder " + holder.transform.position);
            }
            finally { foreach (var wall in walls) Object.DestroyImmediate(wall); }
            var flush = art.GetComponentsInChildren<ToiletFlushButton>(true).Single();
            var tank = Solid(flush.transform.parent.GetComponentsInChildren<MeshFilter>().Where(f => !f.transform.IsChildOf(flush.transform)));
            if (!Touches(Points(flush), -flush.transform.forward, tank)) loose.Add("flush button " + flush.transform.position);
            foreach (var shape in tank) Object.DestroyImmediate(shape);
            Assert.That(loose, Is.Empty, string.Join("\n", loose));
        }

        [Test]
        public void KnobsReachTheirDoors()
        {
            var loose = new List<string>();
            int seen = 0;
            var knobs = art.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name is "Cabinet mesh 0-1" or "Cabinet mesh 0-2" || f.sharedMesh && f.sharedMesh.name == "DoorHandles")
                .GroupBy(f => f.sharedMesh).Select(g => g.First());
            foreach (var part in knobs)
            {
                var leaf = Solid(part.transform.parent.GetComponentsInChildren<MeshFilter>(true).Where(f => f != part));
                foreach (var piece in Pieces(part))
                {
                    seen++;
                    var ways = new[] { part.transform.right, part.transform.up, part.transform.forward }.SelectMany(a => new[] { a, -a });
                    if (!ways.Any(w => Touches(piece, w, leaf))) loose.Add($"{part.sharedMesh.name} {piece.Length} {piece.Aggregate(Vector3.Min):F3} {piece.Aggregate(Vector3.Max):F3} leaf {string.Join(";", leaf.Select(l => l.bounds.min.ToString("F3") + l.bounds.max.ToString("F3")))}");
                }
                foreach (var shape in leaf) Object.DestroyImmediate(shape);
            }
            Assert.That(seen, Is.GreaterThanOrEqualTo(6));
            Assert.That(loose, Is.Empty, string.Join("\n", loose));
        }

        // Round, knob-sized pieces of a mesh, in world space.
        private static List<Vector3[]> Pieces(MeshFilter part)
        {
            var vertices = part.sharedMesh.vertices;
            var triangles = part.sharedMesh.triangles;
            var root = Enumerable.Range(0, vertices.Length).ToArray();
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            foreach (var same in Enumerable.Range(0, vertices.Length).GroupBy(i => part.transform.TransformPoint(vertices[i]).ToString("F4")))
                foreach (int i in same) root[Find(i)] = Find(same.First());
            for (int i = 0; i < triangles.Length; i++) root[Find(triangles[i])] = Find(triangles[i - i % 3]);
            Bounds Box(Vector3[] points)
            {
                var box = new Bounds(points[0], Vector3.zero);
                foreach (var point in points) box.Encapsulate(point);
                return box;
            }
            var pieces = Enumerable.Range(0, vertices.Length).GroupBy(Find).Select(g => g.Select(i => part.transform.TransformPoint(vertices[i])).ToArray())
                .Where(points => Box(points).size.sqrMagnitude < .05f).ToList();
            // The ribs of a shell handle carry each other.
            for (int i = 0; i < pieces.Count; i++)
                for (int j = pieces.Count - 1; j > i; j--)
                    if (Box(pieces[i]).Intersects(Box(pieces[j])))
                    {
                        pieces[i] = pieces[i].Concat(pieces[j]).ToArray();
                        pieces.RemoveAt(j);
                        j = pieces.Count;
                    }
            // Skip the slivers of frame moulding behind the leaf.
            return pieces.Where(points => { var size = Box(points).size; return (size.x > .03f ? 1 : 0) + (size.y > .03f ? 1 : 0) + (size.z > .03f ? 1 : 0) > 1; }).ToList();
        }
    }
}
