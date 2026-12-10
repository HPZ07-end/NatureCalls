using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Player
{
    internal sealed class PalaceClothing
    {
        private SkinnedMeshRenderer source, legs, trousers;
        private Mesh original, bodyMesh, legMesh, pantsMesh;
        private Material skin, underwear, fabric;
        private Vector3[] vertices, folded, animated;
        private float lastAmount = -1;
        internal Renderer Legs => legs;
        internal Renderer Trousers => trousers;

        internal void Bind(SkinnedMeshRenderer next, Transform leftHip, Transform rightHip, Transform leftFoot, Transform rightFoot)
        {
            if (source == next) return;
            Clear();
            if (next == null || !next.sharedMesh.isReadable || leftHip == null || rightHip == null) return;
            source = next;
            original = next.sharedMesh;
            vertices = original.vertices;
            animated = new Vector3[vertices.Length];
            lastAmount = -1;
            var weights = original.boneWeights;
            var bones = source.bones;
            var bind = original.bindposes;
            int leftIndex = System.Array.IndexOf(bones, leftHip);
            int rightIndex = System.Array.IndexOf(bones, rightHip);
            if (leftIndex < 0 || rightIndex < 0) { Clear(); return; }
            Vector3 left = bind[leftIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 right = bind[rightIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            int footIndex = System.Array.IndexOf(bones, leftFoot);
            int rightFootIndex = System.Array.IndexOf(bones, rightFoot);
            if (footIndex < 0 || rightFootIndex < 0) { Clear(); return; }
            var foot = bind[footIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            var otherFoot = bind[rightFootIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            var up = ((left + right - foot - otherFoot) * .5f).normalized;
            float hipHeight = Vector3.Dot((left + right) * .5f, up);
            float ankle = Vector3.Dot(foot, up);
            float legHeight = Mathf.Max(.1f, hipHeight - ankle);
            float waist = hipHeight + legHeight * .20f;
            float hem = hipHeight - legHeight * .38f;
            float shoe = ankle + legHeight * .07f;
            var isLeg = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                isLeg[i] = bones[i] != null && (bones[i].IsChildOf(leftHip) || bones[i].IsChildOf(rightHip));
            bool Lower(int index)
            {
                var w = weights[index];
                float leg = (isLeg[w.boneIndex0] ? w.weight0 : 0) + (isLeg[w.boneIndex1] ? w.weight1 : 0)
                    + (isLeg[w.boneIndex2] ? w.weight2 : 0) + (isLeg[w.boneIndex3] ? w.weight3 : 0);
                float height = Vector3.Dot(vertices[index], up);
                return height < waist && height > shoe && leg > .15f;
            }
            bodyMesh = Object.Instantiate(original);
            legMesh = Object.Instantiate(original);
            pantsMesh = Object.Instantiate(original);
            var bare = new List<int>();
            var shorts = new List<int>();
            var pants = new List<int>();
            for (int slot = 0; slot < original.subMeshCount; slot++)
            {
                var retained = new List<int>();
                var faces = original.GetTriangles(slot);
                for (int i = 0; i < faces.Length; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    bool lower = Lower(a) || Lower(b) || Lower(c);
                    var target = retained;
                    if (lower)
                    {
                        pants.Add(a); pants.Add(b); pants.Add(c);
                        float height = Vector3.Dot((vertices[a] + vertices[b] + vertices[c]) / 3f, up);
                        target = height >= hem ? shorts : bare;
                    }
                    target.Add(a); target.Add(b); target.Add(c);
                }
                bodyMesh.SetTriangles(retained, slot, false);
            }
            var slim = (Vector3[])vertices.Clone();
            folded = new Vector3[vertices.Length];
            var forward = source.transform.InverseTransformDirection(source.GetComponentInParent<Movement>().transform.forward).normalized;
            for (int i = 0; i < slim.Length; i++)
            {
                var point = vertices[i];
                var hip = Vector3.ProjectOnPlane(point - left, up).sqrMagnitude < Vector3.ProjectOnPlane(point - right, up).sqrMagnitude ? left : right;
                var radial = Vector3.ProjectOnPlane(point - hip, up);
                slim[i] = point - radial * .24f;
                folded[i] = point - up * ((Vector3.Dot(point, up) - shoe) * .91f) + forward * (legHeight * .38f);
            }
            legMesh.vertices = slim;
            legMesh.subMeshCount = 2;
            legMesh.SetTriangles(bare, 0, false);
            legMesh.SetTriangles(shorts, 1, false);
            legMesh.RecalculateNormals();
            pantsMesh.subMeshCount = 1;
            pantsMesh.SetTriangles(pants, 0, false);
            Material Make(Color color)
            {
                var material = new Material(source.sharedMaterials[0]);
                foreach (var property in material.GetTexturePropertyNames()) material.SetTexture(property, null);
                material.color = color;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                return material;
            }
            skin = Make(new Color(.77f, .48f, .29f));
            underwear = Make(new Color(.88f, .89f, .82f));
            fabric = Make(new Color(.17f, .23f, .26f));
            legs = Part("Palace legs and underwear", legMesh, new[] { skin, underwear });
            trousers = Part("Palace removable trousers", pantsMesh, new[] { fabric });
            source.sharedMesh = bodyMesh;
        }

        private SkinnedMeshRenderer Part(string name, Mesh mesh, Material[] materials)
        {
            var part = new GameObject(name);
            part.transform.SetParent(source.transform, false);
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = source.bones;
            renderer.rootBone = source.rootBone;
            renderer.sharedMaterials = materials;
            renderer.localBounds = source.localBounds;
            renderer.updateWhenOffscreen = true;
            return renderer;
        }

        internal void Animate(float amount)
        {
            if (source == null || trousers == null) return;
            legs.gameObject.layer = trousers.gameObject.layer = source.gameObject.layer;
            if (Mathf.Approximately(lastAmount, amount)) return;
            lastAmount = amount;
            for (int i = 0; i < animated.Length; i++) animated[i] = Vector3.Lerp(vertices[i], folded[i], amount);
            pantsMesh.vertices = animated;
            pantsMesh.RecalculateBounds();
        }

        internal void Clear()
        {
            if (source != null) source.sharedMesh = original;
            if (legs != null) Object.Destroy(legs.gameObject);
            if (trousers != null) Object.Destroy(trousers.gameObject);
            foreach (var mesh in new[] { bodyMesh, legMesh, pantsMesh }) if (mesh != null) Object.Destroy(mesh);
            foreach (var material in new[] { skin, underwear, fabric }) if (material != null) Object.Destroy(material);
            source = legs = trousers = null;
            original = bodyMesh = legMesh = pantsMesh = null;
        }
    }
}
