using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Player
{
    // Keep the arm triangles on their own renderer so the same skinned arms draw in the view and in mirrors.
    internal sealed class PalaceArmMeshes
    {
        private SkinnedMeshRenderer source;
        private Mesh original, bodyMesh, armMesh;
        internal SkinnedMeshRenderer Arms { get; private set; }

        internal void SetSource(SkinnedMeshRenderer renderer, Transform left, Transform right)
        {
            if (renderer == source) return;
            Clear();
            if (renderer == null || renderer.sharedMesh == null || !renderer.sharedMesh.isReadable || left == null || right == null) return;
            source = renderer;
            original = source.sharedMesh;
            var bones = source.bones;
            var weights = original.boneWeights;
            if (bones.Length == 0 || weights.Length != original.vertexCount) return;

            var armBones = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                armBones[i] = bones[i] != null && (bones[i].IsChildOf(left) || bones[i].IsChildOf(right));
            var armVertices = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                var skin = weights[i];
                var weight = (armBones[skin.boneIndex0] ? skin.weight0 : 0f)
                    + (armBones[skin.boneIndex1] ? skin.weight1 : 0f)
                    + (armBones[skin.boneIndex2] ? skin.weight2 : 0f)
                    + (armBones[skin.boneIndex3] ? skin.weight3 : 0f);
                armVertices[i] = weight >= .5f;
            }

            bodyMesh = Object.Instantiate(original);
            bodyMesh.name = original.name + " without arms";
            armMesh = Object.Instantiate(original);
            armMesh.name = original.name + " arms";
            int triangleCount = 0;
            for (int subMesh = 0; subMesh < original.subMeshCount; subMesh++)
            {
                var triangles = original.GetTriangles(subMesh);
                var armTriangles = new List<int>(triangles.Length);
                var bodyTriangles = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int count = (armVertices[a] ? 1 : 0) + (armVertices[b] ? 1 : 0) + (armVertices[c] ? 1 : 0);
                    var target = count >= 2 ? armTriangles : bodyTriangles;
                    target.Add(a);
                    target.Add(b);
                    target.Add(c);
                }
                triangleCount += armTriangles.Count / 3;
                armMesh.SetTriangles(armTriangles, subMesh, false);
                bodyMesh.SetTriangles(bodyTriangles, subMesh, false);
            }
            if (triangleCount == 0) { Clear(); return; }

            var part = new GameObject("Palace player arms");
            part.transform.SetParent(source.transform, false);
            Arms = part.AddComponent<SkinnedMeshRenderer>();
            Arms.sharedMesh = armMesh;
            Arms.bones = bones;
            Arms.rootBone = source.rootBone;
            Arms.sharedMaterials = source.sharedMaterials;
            Arms.localBounds = source.localBounds;
            Arms.quality = source.quality;
            Arms.shadowCastingMode = source.shadowCastingMode;
            Arms.receiveShadows = source.receiveShadows;
            Arms.updateWhenOffscreen = true;
            var properties = new MaterialPropertyBlock();
            for (int i = 0; i < Arms.sharedMaterials.Length; i++)
            {
                source.GetPropertyBlock(properties, i);
                Arms.SetPropertyBlock(properties, i);
            }
            source.sharedMesh = bodyMesh;
        }

        internal void Clear()
        {
            if (source != null && bodyMesh != null) source.sharedMesh = original;
            if (Arms != null) { Arms.enabled = false; Object.Destroy(Arms.gameObject); }
            if (bodyMesh != null) Object.Destroy(bodyMesh);
            if (armMesh != null) Object.Destroy(armMesh);
            Arms = null;
            source = null;
            original = bodyMesh = armMesh = null;
        }
    }
}
