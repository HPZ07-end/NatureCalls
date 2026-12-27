using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NatureCalls.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.Editor
{
    public static class ClayImport
    {
        const string Folder = "Assets/Art/Models/Characters/Clay/";
        static readonly List<Color> Palette = new();
        static string directory;

        static T Save<T>(T data, string file) where T : UnityEngine.Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(Folder + file);
            data.name = Path.GetFileNameWithoutExtension(file);
            if (!existing)
            {
                AssetDatabase.CreateAsset(data, Folder + file);
                return data;
            }
            EditorUtility.CopySerialized(data, existing);
            UnityEngine.Object.DestroyImmediate(data);
            return existing;
        }

        static Mesh Read(string name, SkinnedMeshRenderer skin, Matrix4x4[] bind)
        {
            using var input = new BinaryReader(File.OpenRead(Path.Combine(directory, name + ".bin")));
            string Bone() => Encoding.ASCII.GetString(input.ReadBytes(32)).TrimEnd('\0');
            Vector3 Point() => new(input.ReadSingle(), input.ReadSingle(), -input.ReadSingle());
            var indices = skin.bones.Select((b,i) => (b.name,i)).ToDictionary(b => b.name,b => b.i);
            var sign = Mathf.Sign(bind[indices["UpperArm.R"]].inverse.m03);
            Vector3 Convert(Vector3 v) => new(v.x * sign, v.y, v.z);
            for (int i=0; i<indices.Count; i++)
            {
                var key = Bone();
                var pivot = Convert(Point());
                var expected = bind[indices[key]].inverse.MultiplyPoint3x4(Vector3.zero);
                if (Vector3.Distance(pivot, expected) > .001f)
                    throw new InvalidDataException($"{name} {key} {pivot} != {expected}");
            }
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var uv = new List<Vector2>();
            var triangles = new[] {new List<int>(), new List<int>(), new List<int>()};
            var cache = new Dictionary<(Vector3,Vector3,Vector2,int),int>();
            while (input.BaseStream.Position < input.BaseStream.Length)
            {
                int bone = indices[Bone()];
                int slot = input.ReadByte();
                var pigment = new Color(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                int tile = Palette.IndexOf(pigment);
                if (tile < 0) { tile=Palette.Count; Palette.Add(pigment); }
                var faces = triangles[slot==3 ? 1 : slot];
                for (int corner=0; corner<3; corner++)
                {
                    var point = Convert(Point());
                    var normal = Convert(Point());
                    var coords = new Vector2(input.ReadSingle(),input.ReadSingle());
                    if (slot==0) coords = new Vector2(tile%16+.5f,tile/16+.5f)/16f;
                    if (slot==1) coords = new Vector2(.75f,.25f);
                    var key = (point,normal,coords,bone);
                    if (!cache.TryGetValue(key, out int index))
                    {
                        index = vertices.Count;
                        cache.Add(key,index);
                        vertices.Add(point);
                        normals.Add(normal);
                        uv.Add(coords);
                        weights.Add(new BoneWeight { boneIndex0=bone, weight0=1 });
                    }
                    faces.Add(index);
                }
                if (sign>0)
                {
                    int end = faces.Count-1;
                    (faces[end],faces[end-1])=(faces[end-1],faces[end]);
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.bindposes=bind;
            mesh.boneWeights=weights.ToArray();
            mesh.subMeshCount=triangles[2].Count>0 ? 3 : 2;
            for(int i=0;i<mesh.subMeshCount;i++)
            {
                if (triangles[i].Count==0) throw new InvalidDataException(name+" empty slot "+i);
                mesh.SetTriangles(triangles[i],i);
            }
            Debug.Log($"CLAY {name} bones={indices.Count} vertices={vertices.Count} bounds={mesh.bounds} sign={sign}");
            return Save(mesh,name+".asset");
        }

        // Blender diffuse_color is scene-linear. Store sRGB bytes so Gamma players
        // sample display values and Linear players decode them exactly once.
        static Texture2D Pigments(IReadOnlyList<Color> linear)
        {
            if (linear.Count > 256) throw new InvalidDataException("Palette overflow");
            var atlas = new Texture2D(16, 16, TextureFormat.RGBA32, false, false)
                { filterMode = FilterMode.Point };
            var pixels = new Color32[256];
            for (int i = 0; i < linear.Count; i++) pixels[i] = linear[i].gamma;
            atlas.SetPixels32(pixels);
            atlas.Apply();
            return Save(atlas, "Pigments.asset");
        }

        public static void Import()
        {
            directory=Environment.GetEnvironmentVariable("CLAY_INPUT");
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Art/Models/Characters","Clay");
            Palette.Clear();
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            var paint=Save(new Material(shader),"Clay.mat");
            paint.SetFloat("_Smoothness",.25f);
            var glass=Save(new Material(shader),"Helmet.mat");
            glass.SetFloat("_Surface",1);
            glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite",0);
            glass.SetFloat("_Smoothness",.74f);
            glass.SetColor("_BaseColor",new Color(.56f,.78f,.93f,.2f));
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetOverrideTag("RenderType","Transparent");
            glass.SetShaderPassEnabled("ShadowCaster",false);
            glass.renderQueue=3000;
            EditorUtility.SetDirty(glass);
            foreach(string body in new[]{"Swift","Balanced","Tall"})
            {
                var path="Assets/Art/Prefabs/Characters/Characters-"+body+".prefab";
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var skin=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    var bind=skin.sharedMesh.bindposes;
                    var wardrobe=root.GetComponent<MapOutfit>() ?? root.AddComponent<MapOutfit>();
                    wardrobe.Daily=Read(body+"-Daily",skin,bind);
                    wardrobe.Palace=Read(body+"-Palace",skin,bind);
                    wardrobe.Prison=Read(body+"-Prison",skin,bind);
                    wardrobe.Space=Read(body+"-Space",skin,bind);
                    wardrobe.Paint=paint;
                    wardrobe.Visor=glass;
                    var cloth=new Material(shader);
                    cloth.SetFloat("_Smoothness",.18f);
                    cloth.SetColor("_BaseColor",body=="Swift"?new Color(.94f,.48f,.2f):
                        body=="Balanced"?new Color(.22f,.72f,.61f):new Color(.34f,.55f,.91f));
                    wardrobe.Fabric=Save(cloth,body+"-Fabric.mat");
                    skin.sharedMesh=wardrobe.Daily;
                    skin.sharedMaterials=new[]{paint,wardrobe.Fabric};
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                    PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);
                    if(!ok) throw new IOException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            paint.SetTexture("_BaseMap",Pigments(Palette));
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssets();
            Debug.Log("CLAY_IMPORT_OK");
        }
    }
}
