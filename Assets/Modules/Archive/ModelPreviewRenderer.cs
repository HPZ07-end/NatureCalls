using System.Collections.Generic;
using NatureCalls.Map;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NatureCalls.Archive
{
    // Only geometry is copied. No model prefab is instantiated.
    internal sealed partial class ModelPreviewRenderer : System.IDisposable
    {
        readonly GameObject stage;
        readonly UnityEngine.Camera camera;
        readonly List<Mesh> baked=new();
        SpaceCleaningModel generated;
        GameObject model;
        Transform pivot;
        internal string Id {get;private set;}
        internal float Yaw,Pitch,Zoom;
        internal RenderTexture Image { get; private set; }
        public ModelPreviewRenderer()
        {
            stage=new GameObject("Annals studio");
            stage.transform.position=new Vector3(0,-8000,0);
            camera=stage.AddComponent<UnityEngine.Camera>();
            camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(0,0,0,0); camera.cullingMask=1<<31;
            camera.nearClipPlane=.05f;camera.farClipPlane=12;camera.allowHDR=false;
            camera.targetTexture=Image=new RenderTexture(600,600,24,RenderTextureFormat.ARGB32);
            camera.targetTexture.Create();
            pivot=new GameObject("Turntable").transform;
            pivot.SetParent(stage.transform,false);pivot.localPosition=Vector3.forward*5;
            for(int i=0;i<3;i++)
            {
                var light=new GameObject("Print light").AddComponent<Light>();
                light.transform.SetParent(stage.transform,false);
                light.transform.localPosition=i==0?new Vector3(-2,2,3):i==1?new Vector3(2,1,4):new Vector3(0,2,7);
                light.type=LightType.Point;light.range=6;light.intensity=i==0?6:3;light.cullingMask=1<<31;
            }
        }
        internal void Magnify(float amount)=>Zoom=Mathf.Clamp(Zoom+amount*.1f,.65f,2.25f);
        internal void Turn(Vector2 delta)
        {
            Yaw-=delta.x*.55f;
            Pitch=Mathf.Clamp(Pitch+delta.y*.45f,-80,80);
        }
        internal void Reset(){Yaw=Id=="portrait"?180:30;Pitch=Id=="portrait"?0:14;Zoom=1;}
        internal void Show(string id,Transform person)
        {
            if(Id==id)return;
            Clear(); Id=id;Reset();pivot.localRotation=Quaternion.identity;
            model=ArchiveModels.Model(id,pivot);
            if(id=="SpaceVacuum" || id=="SpaceBrush") generated=new SpaceCleaningModel(model.transform,id=="SpaceBrush");
            if(id=="portrait")
            {
                foreach(var r in person.GetComponentsInChildren<Renderer>())
                {
                    Mesh mesh=null;
                    if(r is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        mesh=new Mesh();skin.BakeMesh(mesh);baked.Add(mesh);
                    }
                    else if(r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh=mf.sharedMesh;
                    if(!mesh)continue;
                    var part=new GameObject("Portrait",typeof(MeshFilter),typeof(MeshRenderer));
                    part.transform.SetParent(model.transform,false);
                    part.transform.localPosition=person.InverseTransformPoint(r.transform.position);
                    part.transform.localRotation=Quaternion.Inverse(person.rotation)*r.transform.rotation;
                    part.transform.localScale=r.transform.lossyScale;
                    part.GetComponent<MeshFilter>().sharedMesh=mesh;
                    part.GetComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                }
            }
            var parts=model.GetComponentsInChildren<Renderer>();
            if(parts.Length==0){camera.enabled=false;return;}
            camera.enabled=true;
            var b=parts[0].bounds;
            foreach(var part in parts){part.gameObject.layer=31;b.Encapsulate(part.bounds);}
            float scale=1.08f/Mathf.Max(.0001f,b.extents.magnitude);
            model.transform.localPosition=(pivot.position-b.center)*scale;
            model.transform.localScale=Vector3.one*scale;
            Update();
        }
        internal void Update()
        {
            camera.orthographicSize=1.14f/Zoom;
            pivot.localRotation=Quaternion.Euler(Pitch,Yaw,0);
        }
        void Clear()
        {
            generated?.Release();generated=null;
            foreach(var m in baked) Object.Destroy(m);
            baked.Clear();
            if(model){model.SetActive(false);Object.Destroy(model);}
        }
        public void Dispose()
        {
            ClearScene();Clear();
            if(camera){camera.enabled=false;camera.targetTexture=null;}
            if(Image){Image.Release();Object.Destroy(Image);Image=null;}
            if(stage)Object.Destroy(stage);
        }
    }
}
