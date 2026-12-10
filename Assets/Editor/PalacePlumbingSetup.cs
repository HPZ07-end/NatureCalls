using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class PalacePlumbingSetup
    {
        [MenuItem("NatureCalls/Configure Palace Plumbing")]
        public static void Apply()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(PalaceBuilder.ScenePath);
            var root=GameObject.Find("Palace").transform;
            foreach(var flush in root.GetComponentsInChildren<ToiletFlushButton>()){var marker=flush.transform.Find("Control");if(marker!=null)Object.DestroyImmediate(marker.gameObject);}
            foreach(var repair in root.GetComponentsInChildren<RepairPoint>())
                foreach(var visual in new[]{repair.CompletionVisual,repair.NormalVisual,repair.FaultVisual})
                    if(visual!=null)foreach(var mesh in visual.GetComponentsInChildren<MeshRenderer>())mesh.enabled=false;
            PalaceMaintenanceGeometry.Restore(root);
            PalaceBuilder.RestoreMaintenanceFloors();
            var old=root.Find("Plumbing");if(old!=null)Object.DestroyImmediate(old.gameObject);
            if(root.GetComponent<NatureCalls.Audio.PalaceInteractionAudio>()==null)root.gameObject.AddComponent<NatureCalls.Audio.PalaceInteractionAudio>();
            var system=new GameObject("Plumbing").transform;system.SetParent(root,false);system.gameObject.AddComponent<PalacePlumbing>();
            var main=Node(system,"公共主管",null,0,new Vector3(8.8f,.8f,22),8,8);
            var wet=Node(system,"浴室厕所支管",main,1,new Vector3(8.8f,.8f,24.75f),8,6);
            var kitchen=Node(system,"厨房支管",main,1,new Vector3(8.8f,.8f,20),8,6);
            Port(main,PalacePipeAction.Valve,new Vector3(9,3.9f,21),1);
            Port(wet,PalacePipeAction.Valve,new Vector3(9,3.9f,24),1);
            Port(kitchen,PalacePipeAction.Valve,new Vector3(9,3.9f,20),1);
            foreach(var branch in new[]{wet,kitchen,main})
            {
                var outer=branch.transform.position;outer.y=2.45f;
                // Visible service riser gives the exterior controls a physical mounting surface.
                var riser=GameObject.CreatePrimitive(PrimitiveType.Cylinder);riser.name="供排水检修立管";riser.transform.SetParent(branch.transform,false);
                riser.transform.position=new Vector3(8.8f,2.85f,outer.z+.08f);riser.transform.localScale=new Vector3(.09f,1.05f,.09f);riser.GetComponent<Collider>().isTrigger=true;branch.InteractionSurface=riser.transform;
                riser.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Copper.mat");
                var board=Cube(branch.transform,"检修立管背板",new Vector3(8.9f,2.85f,outer.z+.14f),new Vector3(.5f,2.15f,.035f));Object.DestroyImmediate(board.GetComponent<Collider>());
                board.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Walnut.mat");
                Port(branch,PalacePipeAction.Cover,outer,4);
                Port(branch,PalacePipeAction.Clear,outer+Vector3.right*.24f,branch==main?12:8,false,true);
                Port(branch,PalacePipeAction.Cover,branch.transform.position+Vector3.up*.35f,1,true);
                Port(branch,PalacePipeAction.Clear,branch.transform.position+new Vector3(.24f,.35f,0),branch==main?12:8,true,true);
                var regulator=Fault(branch,"Regulator",5,RepairToolKind.Wrench);
                branch.RegulatorRepair=regulator;
                branch.DrainRepair=Fault(branch,branch==main?"MainDrain":"BranchDrain",branch==main?12:8,RepairToolKind.Plunger);
                Port(branch,PalacePipeAction.Regulator,outer+Vector3.up*1.45f,5);
                Ladder(system,new Vector3(9,1.8f,outer.z-.6f),new Vector3(9,2.5f,outer.z-.6f));
            }
            foreach(var sink in root.GetComponentsInChildren<Sink>())
            {
                var pos=sink.transform.position;
                var p=Node(system,"洗手台-"+sink.transform.parent.name,sink.transform.parent.name=="Kitchen"?kitchen:wet,2,pos,2,1.2f);
                p.SpillPoint.position=pos+new Vector3(0,.95f,.4f);p.InteractionSurface=sink.transform;p.Sink=sink;p.Tap=sink.SupplySwitch;sink.Plumbing=p;
                var visual=new GameObject("Basin water");visual.transform.SetParent(p.transform,false);visual.transform.position=pos+Vector3.up*.8f;visual.AddComponent<PalacePipeView>().Pipe=p;
                p.InletRepair=sink.GetComponentInChildren<RepairPoint>();if(p.InletRepair!=null)p.InletRepair.AffectedSink=sink;Bind(p,p.InletRepair);
                FixturePorts(p,pos+new Vector3(.5f,.65f,0));
            }
            foreach(var t in root.GetComponentsInChildren<Toilet>())
            {
                var p=Node(system,"马桶局部管",wet,2,t.transform.position,4,4);p.InteractionSurface=t.transform;p.Toilet=t;t.Plumbing=p;p.SpillPoint.position=t.transform.position+new Vector3(0,.45f,.5f);
                var points=t.GetComponentsInChildren<RepairPoint>();
                p.HandleRepair=points.FirstOrDefault(x=>x.name=="FlushHandlePoint");
                p.DrainRepair=points.FirstOrDefault(x=>x.name=="DrainPipePoint");
                p.FloatRepair=points.FirstOrDefault(x=>x.name=="WaterTankPoint");
                foreach(var r in points){r.AffectedToilet=t;Bind(p,r);}
                p.InletRepair=Fault(p,"Inlet",5,RepairToolKind.Wrench);
                Port(p,PalacePipeAction.Handle,t.transform.position+new Vector3(.3f,.9f,0),5);
                Port(p,PalacePipeAction.Inspect,t.AimPoint,1);
                FixturePorts(p,t.transform.position+new Vector3(-.55f,.65f,0));
                Port(p,PalacePipeAction.Cover,new Vector3(8.65f,2.7f,24.75f),4);
                Port(p,PalacePipeAction.Float,new Vector3(8.65f,2.7f,25),2,false,true);
                Port(p,PalacePipeAction.Float,new Vector3(8.65f,1.15f,24.75f),2,true);
            }
            var bath=root.GetComponentsInChildren<Transform>().First(t=>t.name=="Bath" && t.parent.name=="Bathroom");
            var b=Node(system,"浴缸局部管",wet,2,bath.position,20,2);b.SpillPoint.position=bath.position+new Vector3(0,.35f,.5f);b.InteractionSurface=bath;b.Bath=true;bath.GetComponent<FurnitureSeat>().BathPipe=b;var bathVisual=new GameObject("Bath water");bathVisual.transform.SetParent(b.transform,false);bathVisual.transform.position=bath.position+Vector3.up*.25f;var bv=bathVisual.AddComponent<PalacePipeView>();bv.Pipe=b;bv.BasinSize=new Vector3(1,.3f,1.7f);
            
            var tapObject=new GameObject("浴缸水龙头");tapObject.transform.SetParent(system,false);tapObject.transform.position=bath.position+new Vector3(-.5f,.7f,0);
            var tapShape=tapObject.AddComponent<BoxCollider>();tapShape.size=Vector3.one*.16f;tapShape.isTrigger=true;
            foreach(bool spout in new[]{false,true}){var part=GameObject.CreatePrimitive(PrimitiveType.Cylinder);part.name="龙头金属管";part.transform.SetParent(tapObject.transform,false);part.transform.localPosition=spout?new Vector3(0,.09f,-.06f):Vector3.zero;part.transform.localScale=new Vector3(.04f,.07f,.04f);if(spout)part.transform.localRotation=Quaternion.Euler(90,0,0);Object.DestroyImmediate(part.GetComponent<Collider>());part.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Copper.mat");}
            b.Tap=tapObject.AddComponent<FixtureSwitch>();b.Tap.Shape=tapObject.GetComponent<Collider>();b.Tap.Label="浴缸水龙头";
            b.InletRepair=Fault(b,"Inlet",5,RepairToolKind.Wrench);FixturePorts(b,bath.position+new Vector3(.5f,.45f,.5f));
            Passage(system);
            PalaceMaintenanceGeometry.Prune(root);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);Preview(system);SurfacePreview("corridor-floor",new Vector3(9.65f,3.25f,22.3f),new Vector3(9,1.9f,26.4f));SurfacePreview("toilet-panel",new Vector3(6.7f,2.9f,26.2f),new Vector3(7.95f,2.15f,26.2f));Automation.Validate();Debug.Log("PALACE_PLUMBING_OK");
        }
        private static PalacePipe Node(Transform root,string name,PalacePipe parent,int level,Vector3 pos,float capacity,float rate)
        {
            var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.position=pos;
            var p=go.AddComponent<PalacePipe>();p.Parent=parent;p.Level=level;p.Capacity=capacity;p.DrainRate=rate;
            var spill=new GameObject("溢出口").transform;spill.SetParent(go.transform,false);spill.position=pos+new Vector3(0,.03f,.7f);p.SpillPoint=spill;
            return p;
        }
        private static RepairPoint Fault(PalacePipe p,string name,float seconds,RepairToolKind tool)
        {
            string path="Assets/Settings/Repair/Plumbing-"+name+".asset";
            var config=AssetDatabase.LoadAssetAtPath<RepairConfig>(path);
            if(config==null){config=ScriptableObject.CreateInstance<RepairConfig>();config.Duration=seconds;config.RequiredTool=tool;config.ActionLabel=name;AssetDatabase.CreateAsset(config,path);}
            var go=new GameObject(name+" fault");go.transform.SetParent(p.transform,false);
            var point=go.AddComponent<RepairPoint>();point.Config=config;point.HitArea=go.AddComponent<BoxCollider>();point.HitArea.isTrigger=true;
            // Hidden fault source: visible service controls provide the interaction and server checks.
            point.HitArea.enabled=false;Bind(p,point);return point;
        }
        private static void Bind(PalacePipe p,RepairPoint r){if(r==null)return;r.Plumbing=p;EditorUtility.SetDirty(r);}
        private static void FixturePorts(PalacePipe p,Vector3 at)
        {
            Port(p,PalacePipeAction.Valve,at,1);
            Port(p,PalacePipeAction.Inlet,at+Vector3.up*.2f,5);
            if(p.Toilet==null){Port(p,PalacePipeAction.DrainStopper,at+Vector3.forward*.25f,1);Port(p,PalacePipeAction.Filter,at+Vector3.right*.25f,2);}
        }
        private static PalacePipeControl Port(PalacePipe p,PalacePipeAction action,Vector3 at,float seconds,bool inside=false,bool cover=false)
        {
            var go=new GameObject((inside?"内部":"外部")+action);go.transform.SetParent(p.transform,false);go.transform.position=at;
            var shape=go.AddComponent<BoxCollider>();shape.size=Vector3.one*.18f;shape.isTrigger=true;
            var c=go.AddComponent<PalacePipeControl>();c.Pipe=p;c.Action=action;c.Duration=seconds;c.Internal=inside;c.NeedsCover=cover;c.Shape=go.GetComponent<Collider>();c.Shape.isTrigger=true;
            return c;
        }
        private static GameObject Cube(Transform parent,string name,Vector3 position,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.position=position;go.transform.localScale=size;
            string material=name.Contains("检修地板")?"Stone":name.Contains("顶板")||name.Contains("侧墙")||name.Contains("端墙")?"Cream plaster":name.Contains("盖")?"Walnut":"Copper";
            go.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/"+material+".mat");return go;
        }
        private static void Passage(Transform parent)
        {
            // Non-overlapping cells of one closed enclosure; exactly one side-panel entrance.
            var rects=new[]{new Rect(-2.4f,19.6f,11.6f,.8f),new Rect(3.6f,20.4f,.8f,5.2f),
                new Rect(8.4f,20.4f,.8f,5.2f),new Rect(3.6f,25.6f,5.6f,.8f),new Rect(8.12f,25.8f,1.08f,.8f)};
            var xs=rects.SelectMany(r=>new[]{r.xMin,r.xMax}).Select(v=>Mathf.Round(v*1000)/1000).Distinct().OrderBy(v=>v).ToArray();
            var zs=rects.SelectMany(r=>new[]{r.yMin,r.yMax}).Select(v=>Mathf.Round(v*1000)/1000).Distinct().OrderBy(v=>v).ToArray();
            bool Inside(float x,float z)=>rects.Any(r=>r.Contains(new Vector2(x,z)));
            float Roof(float x,float z)=>new Rect(8.12f,25.8f,1.08f,.8f).Contains(new Vector2(x,z))?2.6f:1.4f;
            for(int i=0;i+1<xs.Length;i++)for(int j=0;j+1<zs.Length;j++)
            {
                float x=(xs[i]+xs[i+1])/2,z=(zs[j]+zs[j+1])/2,dx=xs[i+1]-xs[i],dz=zs[j+1]-zs[j];
                if(!Inside(x,z))continue;float roof=Roof(x,z);
                Cube(parent,"检修地板",new Vector3(x,.75f,z),new Vector3(dx,.1f,dz));
                Cube(parent,"检修顶板",new Vector3(x,roof+.05f,z),new Vector3(dx,.1f,dz));
                var area=new GameObject("矮人爬行区");area.transform.SetParent(parent,false);area.transform.position=new Vector3(x,(.8f+roof)/2,z);
                var box=area.AddComponent<BoxCollider>();box.size=new Vector3(dx,roof-.8f,dz);box.isTrigger=true;area.AddComponent<PalaceMaintenancePassage>().Area=box;
                for(int side=0;side<4;side++)
                {
                    bool vertical=side<2;float edge=side==0?xs[i]:side==1?xs[i+1]:side==2?zs[j]:zs[j+1];float sign=side%2==0?-1:1;
                    float nx=vertical?edge+sign*.01f:x,nz=vertical?z:edge+sign*.01f;
                    bool neighbour=Inside(nx,nz);float bottom=neighbour?Roof(nx,nz):.8f;
                    if(bottom>=roof-.001f)continue;
                    void Wall(float low,float high){if(high-low>.001f)Cube(parent,"检修侧墙",new Vector3(vertical?edge:x,(low+high)/2,vertical?z:edge),new Vector3(vertical?.08f:dx,high-low,vertical?dz:.08f));}
                    bool entry=vertical && Mathf.Abs(edge-8.12f)<.001f && z>25.8f && z<26.6f && roof>2;
                    if(entry){Wall(bottom,1.8f);Wall(2.5f,roof);}else Wall(bottom,roof);
                }
            }
            foreach(var at in new[]{new Vector3(1,1.15f,20),new Vector3(4,1.15f,23),new Vector3(7,1.15f,26),new Vector3(8.8f,1.4f,26.1f)})
            {
                var lamp=new GameObject("检修灯");lamp.transform.SetParent(parent,false);lamp.transform.position=at;var light=lamp.AddComponent<Light>();light.range=4;light.intensity=.35f;light.shadows=LightShadows.Soft;
            }
            var root=GameObject.Find("Palace").transform;
            // Cutting only the enclosed entry well leaves every public floor intact.
            EditorSceneManager.SaveScene(root.gameObject.scene);
            PalaceMaintenanceGeometry.Cut(root,new Bounds(new Vector3(8.66f,1.65f,26.2f),new Vector3(1.08f,.4f,.8f)),parent);
            PalaceMaintenanceGeometry.Cut(root,new Bounds(new Vector3(8,2.15f,26.2f),new Vector3(.34f,.7f,.8f)),parent);
            var go=new GameObject("厕所旁唯一检修入口");go.transform.SetParent(parent,false);
            var access=go.AddComponent<PalaceMaintenanceAccess>();access.ManualPanel=true;
            access.Upper=Mark(go.transform,new Vector3(7.48f,1.84f,26.2f));access.Lower=Mark(go.transform,new Vector3(8.65f,.84f,26.2f));
            access.Mouth=Mark(go.transform,new Vector3(8.05f,1.84f,26.2f));
            var hinge=new GameObject("入口板铰链").transform;hinge.SetParent(go.transform,false);hinge.position=new Vector3(7.85f,1.8f,25.8f);access.Lid=hinge;access.OpenRotation=new Vector3(0,-105,0);
            var panel=Cube(hinge,"封闭入口板",new Vector3(7.85f,2.15f,26.2f),new Vector3(.045f,.7f,.8f));access.ClosedPanel=panel.GetComponent<Collider>();
            panel.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Walnut.mat");
            var handle=Cube(panel.transform,"入口板拉手",new Vector3(7.8f,2.2f,26.45f),new Vector3(.06f,.04f,.1f));Object.DestroyImmediate(handle.GetComponent<Collider>());
            foreach(var position in new[]{new Vector3(7.78f,2.45f,26.5f),new Vector3(8.95f,1.2f,26.2f)})
            {
                var grip=Cube(go.transform,"入口扶手",position,new Vector3(.07f,.14f,.07f));grip.GetComponent<Collider>().isTrigger=true;
                grip.AddComponent<PalaceMaintenanceHandle>().Access=access;if(position.x<8)access.PanelGrip=grip.transform;
            }
            // A frame, not a second wall skin: the opening has one opaque panel and a real collider.
            foreach(float z in new[]{25.77f,26.63f})Cube(go.transform,"入口边框",new Vector3(7.84f,2.15f,z),new Vector3(.07f,.78f,.05f));
            foreach(float y in new[]{1.77f,2.53f})Cube(go.transform,"入口边框",new Vector3(7.84f,y,26.2f),new Vector3(.07f,.04f,.88f));
        }
        private static void Preview(Transform root)
        {
            System.IO.Directory.CreateDirectory("Artifacts/PalacePlumbing");
            var hidden=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled && (!r.transform.IsChildOf(root)||r.name.Contains("顶板"))).ToArray();
            foreach(var r in hidden)r.enabled=false;
            var go=new GameObject("Maintenance preview");var camera=go.AddComponent<UnityEngine.Camera>();camera.transform.position=new Vector3(3.4f,12,23);camera.transform.LookAt(new Vector3(3.4f,.8f,23));camera.orthographic=true;camera.orthographicSize=7.5f;camera.backgroundColor=new Color(.08f,.09f,.11f);camera.clearFlags=CameraClearFlags.SolidColor;
            var target=RenderTexture.GetTemporary(1200,800,24);var previous=RenderTexture.active;
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;var image=new Texture2D(1200,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,800),0,0);image.Apply();System.IO.File.WriteAllBytes("Artifacts/PalacePlumbing/maintenance-layout.png",image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(go);foreach(var r in hidden)if(r!=null)r.enabled=true;}
        }
        private static void SurfacePreview(string name,Vector3 eye,Vector3 at)
        {
            var go=new GameObject("Surface preview");var camera=go.AddComponent<UnityEngine.Camera>();camera.transform.position=eye;camera.transform.LookAt(at);camera.nearClipPlane=.03f;camera.fieldOfView=70;
            var target=RenderTexture.GetTemporary(1200,800,24);var previous=RenderTexture.active;
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;var image=new Texture2D(1200,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,800),0,0);image.Apply();System.IO.File.WriteAllBytes("Artifacts/PalacePlumbing/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(go);}
        }
        private static Transform Mark(Transform parent,Vector3 at){var t=new GameObject("Landing").transform;t.SetParent(parent,false);t.position=at;return t;}
        private static void Ladder(Transform parent,Vector3 bottom,Vector3 upper)
        {
            var go=new GameObject("固定折叠检修梯");go.transform.SetParent(parent,false);
            var access=go.AddComponent<PalaceMaintenanceAccess>();access.DwarfOnly=false;access.Upper=Mark(go.transform,upper);access.Lower=Mark(go.transform,bottom);
            access.Platform=Cube(go.transform,"检修梯台",upper-Vector3.up*.06f,new Vector3(.7f,.1f,.7f)).GetComponent<Collider>();access.Platform.enabled=false;
            for(int i=0;i<4;i++)Cube(go.transform,"梯级",Vector3.Lerp(bottom,upper,i/4f)+Vector3.back*.4f,new Vector3(.6f,.04f,.12f)).GetComponent<Collider>().isTrigger=true;
            access.UnfoldedVisuals=go.GetComponentsInChildren<Renderer>();foreach(var renderer in access.UnfoldedVisuals)renderer.enabled=false;
            access.FoldedVisual=new GameObject("折叠检修梯");access.FoldedVisual.transform.SetParent(go.transform,false);
            var mount=bottom+new Vector3(0,.5f,.6f);
            foreach(float side in new[]{-1f,1f})Cube(access.FoldedVisual.transform,"折叠梯侧轨",mount+Vector3.right*(side*.14f),new Vector3(.025f,.7f,.035f)).GetComponent<Collider>().isTrigger=true;
            for(int i=0;i<4;i++)Cube(access.FoldedVisual.transform,"折叠梯横档",mount+Vector3.up*(-.27f+i*.18f),new Vector3(.28f,.025f,.035f)).GetComponent<Collider>().isTrigger=true;
        }
    }
}
