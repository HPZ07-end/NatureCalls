using System;
using System.Collections.Generic;
using UnityEngine;
namespace NatureCalls.Archive
{
    public sealed class ArchiveModels : ScriptableObject
    {
        [Serializable] public class Part
        {
            public string id, name;
            public Mesh mesh;
            public Material[] materials;
            public Vector3 position, scale;
            public Quaternion rotation;
        }
        public List<Part> parts = new();
        public static ArchiveModels Library => Resources.Load<ArchiveModels>("AnnalsModels");
        public static GameObject Model(string id, Transform parent)
        {
            var node=new GameObject(id);
            node.transform.SetParent(parent,false);
            var lib=Library;
            if(lib) foreach(var p in lib.parts)
            {
                if(p.id!=id || !p.mesh) continue;
                var go=new GameObject(p.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(node.transform,false);
                go.transform.SetLocalPositionAndRotation(p.position,p.rotation);
                go.transform.localScale=p.scale;
                go.GetComponent<MeshFilter>().sharedMesh=p.mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials=p.materials;
            }
            return node;
        }
    }
}
