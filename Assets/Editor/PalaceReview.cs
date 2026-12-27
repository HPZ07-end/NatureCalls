using System;
using System.IO;
using System.Globalization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        // Fixed player-height views. X, Z, yaw and elevation angle in zone order.
        private static readonly Vector4[] Views =
        {
            new(0,-2.9f,0,4), new(0,.47f,0,22), new(1,7,-7,15),
            new(-9.5f,6.7f,0,6), new(9.5f,15,0,7), new(-12.3f,8.6f,-23,7),
            new(12.6f,9.4f,18,7), new(-11.5f,19.25f,-33,9), new(-3.75f,19.22f,-2,4),
            new(3.9f,22,-37,1), new(5.65f,21.8f,22,-7), new(15.25f,22.43f,177,2),
            new(16.68f,24.18f,-53,3), new(-12.25f,3.68f,-115,2),
            new(-15.5f,31,81,5), new(17.6f,5.32f,-148,6)
        };

        public static void Review()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("palace-review needs UNITY_NOGRAPHICS=0");
            var pass = Environment.GetEnvironmentVariable("PALACE_PASS") ?? "after";
            if (string.IsNullOrWhiteSpace(pass) || pass.Contains("..") || pass.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Use a folder name for PALACE_PASS");
            var folder = Path.Combine("Artifacts/PalaceReview",pass);
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(ScenePath);
            var pipeline = (UniversalRenderPipelineAsset)GameObject.Find("Palace").GetComponent<Map.PalaceLighting>().Pipeline;
            using var lighting = new Map.PalaceLighting.Override(pipeline);
            var old = RenderTexture.active;
            const int w=1280, h=800, sw=416, sh=260;
            var cam = new GameObject("Review").AddComponent<UnityEngine.Camera>();
            cam.enabled=false;
            cam.allowMSAA=true;
            cam.nearClipPlane=.08f;
            cam.farClipPlane=85;
            cam.fieldOfView=67;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.18f,.20f,.23f);
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,pipeline.msaaSampleCount);
            var small=RenderTexture.GetTemporary(sw,sh);
            var shot=new Texture2D(w,h,TextureFormat.RGB24,false);
            var sheet=new Texture2D(sw*3,sh*4,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=rt;
                using var csv=new StreamWriter(Path.Combine(folder,"review.csv"));
                csv.WriteLine("index,room,edgeMean,returnMean,changedOver8,rotatingOutliersPerMillion");
                for(int i=0;i<Zones.Length;i++)
                {
                    var v=Views[i];
                    var position=new Vector3(v.x,Zones[i].Elevation+1.65f,v.y);
                    void Shoot(float yaw)
                    {
                        cam.transform.SetPositionAndRotation(position,Quaternion.Euler(-v.w,v.z+yaw,0));
                        cam.Render();
                        RenderTexture.active=rt;
                        shot.ReadPixels(new Rect(0,0,w,h),0,0);
                    }
                    Shoot(0);
                    if (i == 0)
                    {
                        foreach (var (name, eye, target) in new[]
                        {
                            ("piano",new Vector3(4.4f,3.55f,13.65f),new Vector3(6.28f,2.62f,15.68f)),
                            ("thrones",new Vector3(16.9f,3.48f,1.2f),new Vector3(19.1f,2.78f,2.9f)),
                            ("south-seat",new Vector3(16.9f,3.48f,-1.45f),new Vector3(19.1f,2.78f,-3.5f)),
                            ("stove",new Vector3(13.6f,3.46f,25.8f),new Vector3(12.55f,2.95f,27.38f)),
                            ("cookware",new Vector3(15.2f,3.44f,24.7f),new Vector3(17.24f,2.88f,25.12f))
                        })
                        {
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                            cam.Render();
                            RenderTexture.active=rt;
                            shot.ReadPixels(new Rect(0,0,w,h),0,0);
                            File.WriteAllBytes(Path.Combine(folder,name+".jpg"),shot.EncodeToJPG(94));
                        }
                        Shoot(0);
                    }
                    File.WriteAllBytes(Path.Combine(folder,$"{i:00}.jpg"),shot.EncodeToJPG(94));
                    if (i%12==0) sheet.SetPixels32(new Color32[sw*3*sh*4]);
                    Graphics.Blit(rt,small);
                    RenderTexture.active=small;
                    sheet.ReadPixels(new Rect(0,0,sw,sh),i%3*sw,(3-i%12/3)*sh);
                    if(i%12==11 || i==Zones.Length-1)
                        File.WriteAllBytes(Path.Combine(folder,$"sheet{i/12}.jpg"),sheet.EncodeToJPG(94));
                    var a=shot.GetPixels32();
                    var initial=cam.transform.rotation;
                    long samples=0,outliers=0;
                    foreach(int degree in new[]{1,2,3,2,1,0})
                    {
                        Shoot(degree);
                        if(degree==0)break;
                        // Reproject the original view into the current frame. Ignore occluded edges,
                        // very high spatial gradients and screen borders where SSAO lacks neighbours.
                        var p=shot.GetPixels32();
                        float f=h*.5f/Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad);
                        var transform=Quaternion.Inverse(cam.transform.rotation)*initial;
                        for(int x=32;x<w-32;x+=3)
                        {
                            for(int y=32;y<h-32;y+=3)
                            {
                                int k=y*w+x;
                                var ray=transform*new Vector3(x+.5f-w*.5f,y+.5f-h*.5f,f);
                                float sx=w*.5f-.5f+f*ray.x/ray.z;
                                float sy=h*.5f-.5f+f*ray.y/ray.z;
                                int ix=(int)sx, iy=(int)sy;
                                if(ix<24 || ix>=w-25 || iy<24 || iy>=h-25)continue;
                                int v0=Luma(a[k]);
                                if(Math.Abs(v0-Luma(a[k-1]))+Math.Abs(v0-Luma(a[k+1]))+
                                   Math.Abs(v0-Luma(a[k-w]))+Math.Abs(v0-Luma(a[k+w]))>15)continue;
                                int j=iy*w+ix;
                                float v1=Mathf.Lerp(Mathf.Lerp(Luma(p[j]),Luma(p[j+1]),sx-ix),
                                    Mathf.Lerp(Luma(p[j+w]),Luma(p[j+w+1]),sx-ix),sy-iy);
                                samples++;
                                if(Mathf.Abs(v1-v0)>20)outliers++;
                            }
                        }
                    }
                    var b=shot.GetPixels32();
                    static int Luma(Color32 c) => (54*c.r+183*c.g+19*c.b)>>8;
                    long edges=0, error=0, changed=0;
                    for(int k=1;k<a.Length;k++)
                    {
                        int delta=Math.Abs(Luma(a[k])-Luma(b[k]));
                        if(k%w!=0) edges+=Math.Abs(Luma(a[k])-Luma(a[k-1]));
                        error+=delta;
                        if(delta>8) changed++;
                    }
                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:F4},{3:F4},{4},{5:F1}",i,Zones[i].Name,
                        (double)edges/((w-1)*h),(double)error/a.Length,changed,1e6*outliers/Math.Max(1,samples)));
                    csv.Flush();
                }
            }
            finally
            {
                cam.targetTexture=null;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(small);
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(shot);
                Object.DestroyImmediate(sheet);
            }
            Debug.Log($"PALACE_REVIEW_OK | {Zones.Length} views | {folder}");
        }
    }
}
