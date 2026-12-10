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
            var old=root.Find("Plumbing");if(old!=null)Object.DestroyImmediate(old.gameObject);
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
                riser.transform.position=new Vector3(8.8f,2.85f,outer.z+.08f);riser.transform.localScale=new Vector3(.09f,1.05f,.09f);Object.DestroyImmediate(riser.GetComponent<Collider>());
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
                p.SpillPoint.position=pos+new Vector3(0,.95f,.4f);p.Sink=sink;p.Tap=sink.SupplySwitch;sink.Plumbing=p;
                var visual=new GameObject("Basin water");visual.transform.SetParent(p.transform,false);visual.transform.position=pos+Vector3.up*.8f;visual.AddComponent<PalacePipeView>().Pipe=p;
                p.InletRepair=sink.GetComponentInChildren<RepairPoint>();if(p.InletRepair!=null)p.InletRepair.AffectedSink=sink;Bind(p,p.InletRepair);
                FixturePorts(p,pos+new Vector3(.5f,.65f,0));
            }
            foreach(var t in root.GetComponentsInChildren<Toilet>())
            {
                var p=Node(system,"马桶局部管",wet,2,t.transform.position,4,4);p.Toilet=t;t.Plumbing=p;p.SpillPoint.position=t.transform.position+new Vector3(0,.45f,.5f);
                var points=t.GetComponentsInChildren<RepairPoint>();
                p.HandleRepair=points.FirstOrDefault(x=>x.name=="FlushHandlePoint");
                p.DrainRepair=points.FirstOrDefault(x=>x.name=="DrainPipePoint");
                p.FloatRepair=points.FirstOrDefault(x=>x.name=="WaterTankPoint");
                foreach(var r in points){r.AffectedToilet=t;Bind(p,r);}
                p.InletRepair=Fault(p,"Inlet",5,RepairToolKind.Wrench);
                Port(p,PalacePipeAction.Handle,t.transform.position+new Vector3(.3f,.9f,0),5);
                FixturePorts(p,t.transform.position+new Vector3(-.55f,.65f,0));
                Port(p,PalacePipeAction.Cover,new Vector3(8.65f,2.7f,24.75f),4);
                Port(p,PalacePipeAction.Float,new Vector3(8.65f,2.7f,25),2,false,true);
                Port(p,PalacePipeAction.Float,new Vector3(8.65f,1.15f,24.75f),2,true);
            }
            var bath=root.GetComponentsInChildren<Transform>().First(t=>t.name=="Bath" && t.parent.name=="Bathroom");
            var b=Node(system,"浴缸局部管",wet,2,bath.position,20,2);b.SpillPoint.position=bath.position+new Vector3(0,.35f,.5f);b.Bath=true;bath.GetComponent<FurnitureSeat>().BathPipe=b;var bathVisual=new GameObject("Bath water");bathVisual.transform.SetParent(b.transform,false);bathVisual.transform.position=bath.position+Vector3.up*.25f;var bv=bathVisual.AddComponent<PalacePipeView>();bv.Pipe=b;bv.BasinSize=new Vector3(1,.3f,1.7f);
            
            var tapObject=Cube(system,"浴缸水龙头",bath.position+new Vector3(-.5f,.7f,0),Vector3.one*.14f);
            b.Tap=tapObject.AddComponent<FixtureSwitch>();b.Tap.Shape=tapObject.GetComponent<Collider>();b.Tap.Label="浴缸水龙头";
            b.InletRepair=Fault(b,"Inlet",5,RepairToolKind.Wrench);FixturePorts(b,bath.position+new Vector3(.5f,.45f,.5f));
            Passage(system);
            Ladder(system,new Vector3(9,1.8f,23),new Vector3(9,2.5f,23));
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);Preview(system);Automation.Validate();Debug.Log("PALACE_PLUMBING_OK");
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
            var go=Cube(p.transform,(inside?"内部":"外部")+action,at,Vector3.one*.12f);
            var c=go.AddComponent<PalacePipeControl>();c.Pipe=p;c.Action=action;c.Duration=seconds;c.Internal=inside;c.NeedsCover=cover;c.Shape=go.GetComponent<Collider>();c.Shape.isTrigger=true;
            var handle=Cube(go.transform,"动作指示",at+Vector3.up*.06f,new Vector3(.18f,.035f,.035f));Object.DestroyImmediate(handle.GetComponent<Collider>());c.Lever=handle.transform;
            // Interaction text belongs to the hand prompt; no floating debug labels in the room.
            go.GetComponent<Renderer>().enabled=false;
            var plate=Cube(go.transform,"检修面板",at,new Vector3(.15f,.15f,.025f));Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.localScale=new Vector3(1.25f,1.25f,.2f);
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
            Segment(parent,new Vector3(-2,1.1f,20),new Vector3(8.8f,1.1f,20));
            Segment(parent,new Vector3(8.8f,1.1f,20.8f),new Vector3(8.8f,1.1f,25.2f));
            Segment(parent,new Vector3(4,1.1f,20.8f),new Vector3(4,1.1f,25.2f));
            Segment(parent,new Vector3(4,1.1f,26),new Vector3(8.8f,1.1f,26));
            // Bound corridor edges while leaving the four junctions open.
            foreach(float z in new[]{19.55f,20.45f})foreach(var range in new[]{new Vector2(-2.4f,3.55f),new Vector2(4.45f,8.35f)})
                Cube(parent,"检修侧墙",new Vector3((range.x+range.y)/2,1.1f,z),new Vector3(range.y-range.x,.6f,.1f));
            foreach(float x in new[]{3.55f,4.45f,8.35f,9.25f})Cube(parent,"检修侧墙",new Vector3(x,1.1f,23),new Vector3(.1f,.6f,5.1f));
            foreach(float z in new[]{25.55f,26.45f})Cube(parent,"检修侧墙",new Vector3(6.4f,1.1f,z),new Vector3(3.9f,.6f,.1f));
            Cube(parent,"通道端墙",new Vector3(-2.45f,1.1f,20),new Vector3(.1f,.6f,.8f));
            Hatch(parent,new Vector3(-2,1.8f,20));Hatch(parent,new Vector3(8.8f,1.8f,26));
        }
        private static void Segment(Transform parent,Vector3 a,Vector3 b)
        {
            Vector3 size=new Vector3(Mathf.Abs(a.x-b.x)+.8f,.6f,Mathf.Abs(a.z-b.z)+.8f),center=(a+b)/2;
            Cube(parent,"检修地板",center+Vector3.down*.35f,new Vector3(size.x,.1f,size.z));
            var ceiling=Cube(parent,"检修顶板",center+Vector3.up*.35f,new Vector3(size.x,.1f,size.z));
            var volume=new GameObject("矮人爬行区");volume.transform.SetParent(parent,false);volume.transform.position=center;
            var area=volume.AddComponent<BoxCollider>();area.size=size+new Vector3(.4f,.3f,.4f);area.isTrigger=true;volume.AddComponent<PalaceMaintenancePassage>().Area=area;
            // Low roof gives the tall body a physical clearance limit; open sides allow retreat at junctions.
            var light=volume.AddComponent<Light>();light.type=LightType.Point;light.range=5;light.intensity=1.5f;
        }
        private static void Hatch(Transform parent,Vector3 top)
        {
            // Split only axis-aligned authored floor slabs overlapping this opening, through Unity APIs.
            var rect=new Bounds(top,new Vector3(.9f,1,.9f));
            foreach(var floor in GameObject.Find("Palace").GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="Floor" && c.bounds.Intersects(rect)).ToArray())
            {
                var bb=floor.bounds;var mat=floor.GetComponent<Renderer>().sharedMaterial;
                var strips=new[]{new Bounds(new Vector3((bb.min.x+rect.min.x)/2,bb.center.y,bb.center.z),new Vector3(rect.min.x-bb.min.x,bb.size.y,bb.size.z)),
                    new Bounds(new Vector3((bb.max.x+rect.max.x)/2,bb.center.y,bb.center.z),new Vector3(bb.max.x-rect.max.x,bb.size.y,bb.size.z)),
                    new Bounds(new Vector3(top.x,bb.center.y,(bb.min.z+rect.min.z)/2),new Vector3(.9f,bb.size.y,rect.min.z-bb.min.z)),
                    new Bounds(new Vector3(top.x,bb.center.y,(bb.max.z+rect.max.z)/2),new Vector3(.9f,bb.size.y,bb.max.z-rect.max.z))};
                foreach(var strip in strips)if(strip.size.x>.01f && strip.size.z>.01f)Cube(floor.transform.parent,"Floor",strip.center,strip.size).GetComponent<Renderer>().sharedMaterial=mat;
                Object.DestroyImmediate(floor.gameObject);
            }
            var go=new GameObject("检修入口");go.transform.SetParent(parent,false);
            var access=go.AddComponent<PalaceMaintenanceAccess>();access.Upper=Mark(go.transform,top+Vector3.forward*.8f+Vector3.up*.04f);access.Lower=Mark(go.transform,new Vector3(top.x,.84f,top.z));
            var hinge=new GameObject("检修盖铰链").transform;hinge.SetParent(go.transform,false);hinge.position=top+Vector3.back*.43f;access.Lid=hinge;
            var panel=Cube(hinge,"检修盖",top,new Vector3(.82f,.035f,.82f));Object.DestroyImmediate(panel.GetComponent<Collider>());
            foreach(float sign in new[]{-1f,1f})
            {
                Cube(go.transform,"盖口边框",top+Vector3.right*sign*.46f,new Vector3(.06f,.025f,.98f));
                Cube(go.transform,"盖口边框",top+Vector3.forward*sign*.46f,new Vector3(.86f,.025f,.06f));
            }
            var guard=Cube(go.transform,"检修口防坠格栅",top-Vector3.up*.04f,new Vector3(.9f,.04f,.9f));guard.GetComponent<Renderer>().enabled=false;
            // Opening is occupied by the traversal; roof opening admits the body at its destination.
            foreach(var roof in parent.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="检修顶板" && c.bounds.Intersects(rect)).ToArray())
                Cut(roof,rect);
        }
        private static void Cut(BoxCollider slab,Bounds hole)
        {
            var bb=slab.bounds;float x0=Mathf.Max(bb.min.x,hole.min.x),x1=Mathf.Min(bb.max.x,hole.max.x),z0=Mathf.Max(bb.min.z,hole.min.z),z1=Mathf.Min(bb.max.z,hole.max.z);
            void Piece(float xa,float xb,float za,float zb){if(xb-xa>.01f && zb-za>.01f)Cube(slab.transform.parent,slab.name,new Vector3((xa+xb)/2,bb.center.y,(za+zb)/2),new Vector3(xb-xa,bb.size.y,zb-za));}
            Piece(bb.min.x,x0,bb.min.z,bb.max.z);Piece(x1,bb.max.x,bb.min.z,bb.max.z);Piece(x0,x1,bb.min.z,z0);Piece(x0,x1,z1,bb.max.z);
            Object.DestroyImmediate(slab.gameObject);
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
        private static Transform Mark(Transform parent,Vector3 at){var t=new GameObject("Landing").transform;t.SetParent(parent,false);t.position=at;return t;}
        private static void Ladder(Transform parent,Vector3 bottom,Vector3 upper)
        {
            var go=new GameObject("固定折叠检修梯");go.transform.SetParent(parent,false);
            var access=go.AddComponent<PalaceMaintenanceAccess>();access.DwarfOnly=false;access.Upper=Mark(go.transform,upper);access.Lower=Mark(go.transform,bottom);
            access.Platform=Cube(go.transform,"检修梯台",upper-Vector3.up*.06f,new Vector3(.7f,.1f,.7f)).GetComponent<Collider>();access.Platform.enabled=false;
            for(int i=0;i<4;i++)Cube(go.transform,"梯级",Vector3.Lerp(bottom,upper,i/4f)+Vector3.back*.4f,new Vector3(.6f,.04f,.12f)).GetComponent<Collider>().isTrigger=true;
        }
    }
}
