using System.Collections.Generic;
using System.Linq;
using NatureCalls.Map;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class PalaceMaintenanceGeometry
    {
        private const string Folder = "Assets/Art/Palace/InteractionMeshes";
        public static void Restore(Transform root)
        {
            foreach(var surface in root.GetComponentsInChildren<PalaceMaintenanceSurface>(true))
            {
                var filter=surface.GetComponent<MeshFilter>();if(filter!=null)filter.sharedMesh=surface.OriginalMesh;
                var meshCollider=surface.GetComponent<MeshCollider>();if(meshCollider!=null)meshCollider.sharedMesh=surface.OriginalMesh;
                var box=surface.GetComponent<BoxCollider>();if(box!=null)box.enabled=surface.OriginalBoxEnabled;
                var pieces=surface.transform.Find("Maintenance collider cut");if(pieces!=null)Object.DestroyImmediate(pieces.gameObject);
                Object.DestroyImmediate(surface);
            }
        }
        public static void Cut(Transform root, Bounds hole, Transform excluded)
        {
            Physics.SyncTransforms();
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(filter.sharedMesh==null || filter.transform.IsChildOf(excluded))continue;
                var renderer=filter.GetComponent<Renderer>();if(renderer==null || !renderer.bounds.Intersects(hole))continue;
                var marker=filter.GetComponent<PalaceMaintenanceSurface>()??filter.gameObject.AddComponent<PalaceMaintenanceSurface>();
                if(marker.OriginalMesh==null){marker.OriginalMesh=filter.sharedMesh;var box=filter.GetComponent<BoxCollider>();marker.OriginalBoxEnabled=box!=null&&box.enabled;}
                var mesh=Subtract(filter.sharedMesh,filter.transform,hole);
                string key="";for(var node=filter.transform;node!=null;node=node.parent)key="/"+node.name+"["+node.GetSiblingIndex()+"]"+key;
                key=System.BitConverter.ToString(System.Security.Cryptography.MD5.Create().ComputeHash(System.Text.Encoding.UTF8.GetBytes(key))).Replace("-","");
                string path=Folder+"/Maintenance-"+key+".asset";
                var asset=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(asset==null){AssetDatabase.CreateAsset(mesh,path);asset=mesh;}else{EditorUtility.CopySerialized(mesh,asset);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(asset);}
                filter.sharedMesh=asset;
                var mc=filter.GetComponent<MeshCollider>();if(mc!=null)mc.sharedMesh=asset;
                var collider=filter.GetComponent<BoxCollider>();
                if(collider!=null && collider.enabled && !collider.isTrigger)
                {
                    var b=collider.bounds;collider.enabled=false;
                    var group=new GameObject("Maintenance collider cut").transform;group.SetParent(filter.transform,false);
                    foreach(var piece in OutsideBoxes(b,hole))
                    {
                        var child=new GameObject("Solid wall").transform;child.SetParent(group,false);child.position=piece.center;child.rotation=Quaternion.identity;
                        var c=child.gameObject.AddComponent<BoxCollider>();var size=child.InverseTransformVector(piece.size);c.size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
                    }
                }
            }
        }
        public static void Prune(Transform root)
        {
            var used=root.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).Concat(root.GetComponentsInChildren<PalaceMaintenanceSurface>(true).Select(s=>s.OriginalMesh)).ToHashSet();
            foreach(var guid in AssetDatabase.FindAssets("t:Mesh",new[]{Folder}))
            {var path=AssetDatabase.GUIDToAssetPath(guid);if(System.IO.Path.GetFileName(path).StartsWith("Maintenance-") && !used.Contains(AssetDatabase.LoadAssetAtPath<Mesh>(path)))AssetDatabase.DeleteAsset(path);}
        }
        private static IEnumerable<Bounds> OutsideBoxes(Bounds b,Bounds h)
        {
            var lo=Vector3.Max(b.min,h.min);var hi=Vector3.Min(b.max,h.max);
            var min=b.min;var max=b.max;
            var candidates=new[]{Box(min,new Vector3(lo.x,max.y,max.z)),Box(new Vector3(hi.x,min.y,min.z),max),
                Box(new Vector3(lo.x,min.y,min.z),new Vector3(hi.x,lo.y,max.z)),Box(new Vector3(lo.x,hi.y,min.z),new Vector3(hi.x,max.y,max.z)),
                Box(new Vector3(lo.x,lo.y,min.z),new Vector3(hi.x,hi.y,lo.z)),Box(new Vector3(lo.x,lo.y,hi.z),new Vector3(hi.x,hi.y,max.z))};
            return candidates.Where(p=>p.size.x>.0001f && p.size.y>.0001f && p.size.z>.0001f);
        }
        private static Bounds Box(Vector3 min,Vector3 max)=>new((min+max)/2,max-min);
        private readonly struct Vertex
        {
            public readonly Vector3 P,N;public readonly Vector2 UV;
            public Vertex(Vector3 p,Vector3 n,Vector2 uv){P=p;N=n;UV=uv;}
            public static Vertex Lerp(Vertex a,Vertex b,float t)=>new(Vector3.Lerp(a.P,b.P,t),Vector3.Lerp(a.N,b.N,t),Vector2.Lerp(a.UV,b.UV,t));
        }
        private static Mesh Subtract(Mesh source,Transform transform,Bounds hole)
        {
            var positions=source.vertices;var normals=source.normals;var uv=source.uv;
            var output=new List<Vertex>();var submeshes=new List<int[]>();
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var indices=new List<int>();var triangles=source.GetTriangles(sub);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var rest=new List<Vertex>();for(int j=0;j<3;j++){int k=triangles[i+j];rest.Add(new Vertex(positions[k],normals.Length>k?normals[k]:Vector3.up,uv.Length>k?uv[k]:Vector2.zero));}
                    // Emit the outside of each plane, then continue clipping the remaining inside polygon.
                    for(int axis=0;axis<3 && rest.Count>0;axis++)for(int side=0;side<2 && rest.Count>0;side++)
                    {
                        float boundary=side==0?hole.min[axis]:hole.max[axis];
                        var outside=Clip(rest,axis,boundary,side==0,transform);
                        for(int n=1;n+1<outside.Count;n++){indices.Add(output.Count);output.Add(outside[0]);indices.Add(output.Count);output.Add(outside[n]);indices.Add(output.Count);output.Add(outside[n+1]);}
                        rest=Clip(rest,axis,boundary,side!=0,transform);
                    }
                }
                submeshes.Add(indices.ToArray());
            }
            var mesh=new Mesh{name=source.name+" maintenance opening",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(output.Select(v=>v.P).ToList());mesh.SetNormals(output.Select(v=>v.N.normalized).ToList());mesh.SetUVs(0,output.Select(v=>v.UV).ToList());mesh.subMeshCount=submeshes.Count;
            for(int i=0;i<submeshes.Count;i++)mesh.SetTriangles(submeshes[i],i);mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
        private static List<Vertex> Clip(List<Vertex> poly,int axis,float boundary,bool less,Transform transform)
        {
            var result=new List<Vertex>();if(poly.Count==0)return result;
            var a=poly[poly.Count-1];float da=transform.TransformPoint(a.P)[axis]-boundary;bool ia=less?da<=0:da>=0;
            foreach(var b in poly){float db=transform.TransformPoint(b.P)[axis]-boundary;bool ib=less?db<=0:db>=0;
                if(ia!=ib)result.Add(Vertex.Lerp(a,b,da/(da-db)));if(ib)result.Add(b);a=b;da=db;ia=ib;}
            return result;
        }
    }
    public static partial class PalaceBuilder
    {
        public static void RestoreMaintenanceFloors()
        {
            var root=GameObject.Find("Palace").transform;
            foreach(var zone in Zones)
            {
                var room=root.Find(zone.Name);if(room==null)continue;
                var floors=room.Cast<Transform>().Where(t=>t.name=="Floor").ToArray();
                var material=floors.FirstOrDefault()?.GetComponent<Renderer>()?.sharedMaterial;
                foreach(var floor in floors)Object.DestroyImmediate(floor.gameObject);
                var r=zone.Bounds;Box(room,"Floor",new Vector3(r.center.x,zone.Elevation-.15f,r.center.y),new Vector3(r.width,.3f,r.height),material??Mat(zone.Name,zone.Color));
                room.Find("Floor").GetComponent<Renderer>().enabled=false;
            }
        }
    }
}
