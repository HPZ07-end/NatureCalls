using System.IO;
using NatureCalls.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.Editor
{
    public static partial class GalleryBuilder
    {
        private static Material BrushFinish(Material material, string stroke, float relief,
            float smoothness, float metallic = 0)
        {
            material.SetTexture("_BumpMap", PalaceStroke(stroke, true));
            material.SetFloat("_BumpScale", relief);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D PalaceStroke(string name, bool normalMap)
        {
            var suffix = normalMap ? " Relief" : " Height";
            var path = Art + "Textures/Palace " + name + suffix + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var (angle, length, width) = name switch
            {
                "Plaster" => (.40f, 12f, 53f),
                "Walnut" => (1.52f, 8f, 71f),
                "Stone" => (-.27f, 9f, 38f),
                "Silk" => (1.54f, 33f, 105f),
                "Glaze" => (.12f, 7f, 51f),
                "Gold" => (-.14f, 15f, 73f),
                "Wet pigment" => (.11f, 9f, 42f),
                _ => (.64f, 15f, 54f)
            };
            const int resolution = 256;
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            var pixels = new Color32[resolution*resolution];
            for (int y=0; y<resolution; y++)
            for (int x=0; x<resolution; x++)
            {
                float u = (x*cosine+y*sine)/resolution;
                float v = (y*cosine-x*sine)/resolution;
                float paint = Mathf.PerlinNoise(u*length+12.5f,v*width+12.5f);
                float drag = Mathf.PerlinNoise(u*length*.58f+44f,v*width*1.38f+44f);
                float ridge = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.74f,paint*.69f+drag*.31f));
                float falloff = Mathf.Clamp01(Mathf.Min(Mathf.Min(x,y),Mathf.Min(resolution-1-x,resolution-1-y))/8f);
                byte height = (byte)Mathf.RoundToInt(Mathf.Lerp(.5f,ridge,falloff)*255f);
                pixels[y*resolution+x] = new Color32(height,height,height,255);
            }
            var source = new Texture2D(resolution,resolution,TextureFormat.RGB24,false,true);
            source.SetPixels32(pixels);
            source.Apply();
            File.WriteAllBytes(path,source.EncodeToPNG());
            Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.sRGBTexture = false;
            if (normalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.convertToNormalmap = true;
                importer.heightmapScale = .105f;
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void PalaceMessFinish(Transform room)
        {
            var finish = room.gameObject.AddComponent<PaintedMessAppearance>();
            finish.Areas = new[]
            {
                new Bounds(new Vector3(0,1.02f,4),new Vector3(8,2.36f,8)),
                new Bounds(new Vector3(-5.13f,1.02f,PalaceStallZ),new Vector3(2.44f,2.36f,2.20f)),
                new Bounds(new Vector3(0,1.02f,8.73f),new Vector3(2.85f,2.36f,1.47f))
            };
            finish.DryPigment = PalacePigment("Palace thick dry pigment","#7D4628", "Dry pigment",.92f,.13f,1);
            finish.WetPigment = PalacePigment("Palace heavy wet pigment","#9B622F", "Wet pigment",1.04f,.60f,1);
            finish.PuddlePigment = PalacePigment("Palace painted wet trace","#C49C48", "Wet pigment",.50f,.78f,.70f);
        }

        private static Material PalacePigment(string name, string color, string stroke, float relief, float glaze, float alpha)
        {
            var path = Art+"Materials/"+name+".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("NatureCalls/Gallery/Painted Pigment");
                if (shader == null) throw new System.InvalidOperationException("The painted pigment shader was not imported.");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material,path);
            }
            var pigment = ColorOf(color);
            pigment.a = alpha;
            material.SetColor("_BaseColor",pigment);
            material.SetTexture("_BrushMap",PalaceStroke(stroke,false));
            material.SetVector("_Density",new Vector4(1.4f,2.2f,0,0));
            material.SetFloat("_Relief",relief);
            material.SetFloat("_Glaze",glaze);
            bool opaque = alpha >= 1;
            material.SetFloat("_SrcBlend",(float)(opaque ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend",(float)(opaque ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite",opaque ? 1 : 0);
            material.renderQueue = opaque ? (int)RenderQueue.Geometry : (int)RenderQueue.Transparent;
            material.SetOverrideTag("RenderType",opaque ? "Opaque" : "Transparent");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void PalaceSpot(Transform room, string name, Vector3 at, Vector3 target,
            string color, float intensity, float range, float angle)
        {
            var fixture = Node(room,name,at);
            fixture.LookAt(room.TransformPoint(target));
            var light = fixture.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = ColorOf(color);
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle*.52f;
        }
    }
}
