using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Screwdriver : Item
    {
        private static Mesh model;

        protected override void Awake()
        {
            base.Awake();
            // Keep the original cabinet slot, pickup collider, pivot and item identity.
            if (!PickupContainer || !TryGetComponent<MeshFilter>(out var filter) ||
                !filter.sharedMesh || filter.sharedMesh.name != "Cube") return;
            var renderer = GetComponent<MeshRenderer>();
            Material grip = renderer.sharedMaterial, shaft = grip;
            foreach (var part in PickupContainer.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!part.sharedMaterial) continue;
                if (part.sharedMaterial.name == "Ivory") grip = part.sharedMaterial;
                if (part.sharedMaterial.name == "Gilt") shaft = part.sharedMaterial;
            }
            filter.sharedMesh = model ? model : model = BuildModel();
            renderer.sharedMaterials = new[] { grip, shaft };
        }

        private static Mesh BuildModel()
        {
            // A fluted grip, ferrule and flat blade in the original 5 × 5 × 30 cm envelope.
            const int sides = 24;
            var vertices = new List<Vector3>();
            var grip = new List<int>();
            var metal = new List<int>();
            void Ring(float z, float radius, List<int> faces, float flute = 0, float flatten = 1)
            {
                int first = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    float r = radius - (i % 3 == 0 ? flute : 0);
                    vertices.Add(new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * flatten, z));
                    if (first == 0) continue;
                    int a = first + i, b = first + (i + 1) % sides;
                    faces.AddRange(new[] { a - sides, b - sides, a, a, b - sides, b });
                }
            }
            Ring(-.5f, 0, grip);
            Ring(-.49f, .36f, grip);
            Ring(-.46f, .46f, grip);
            Ring(-.43f, .49f, grip, .06f);
            Ring(-.17f, .46f, grip, .06f);
            Ring(-.11f, .32f, grip);
            Ring(-.085f, .4f, grip);
            Ring(-.065f, .4f, metal);
            Ring(-.05f, .14f, metal);
            Ring(.4f, .105f, metal);
            Ring(.48f, .16f, metal, 0, .23f);
            Ring(.5f, .16f, metal, 0, .14f);
            Ring(.5f, 0, metal);
            var mesh = new Mesh { name = "Screwdriver", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(grip, 0);
            mesh.SetTriangles(metal, 1);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
