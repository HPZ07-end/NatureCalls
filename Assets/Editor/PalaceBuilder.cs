using System;
using System.IO;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    // Static authoring geometry and route markers.
    public static partial class PalaceBuilder
    {
        public const string ScenePath = "Assets/Scenes/Palace.unity";
        private const string MaterialsPath = "Assets/Materials/Palace";
        private const float Wall = .24f, DoorHeight = 2.8f;
        public const float UpperLevel = 1.8f;
        private const float StairStart = 2f, StairEnd = 5.6f;
        private readonly struct Zone
        {
            public readonly string Name, Color;
            public readonly Rect Bounds;
            public readonly float Suspension;
            public bool Domed => Name == "Central salon";
            public float Height => Name switch
            {
                "State dining" => 9.6f,
                "Central salon" or "Entrance hall" => 9f,
                "Royal suite" or "Bedchamber" or "Winter garden" => 7.4f,
                "Dining room" => 7f,
                _ => Bounds.width>=7 && Bounds.height>=7 ? 6.6f : 5.4f
            };
            public float Rise => Domed ? Height*.37f : Mathf.Min(Height*.26f,Mathf.Min(Bounds.width,Bounds.height)*.32f);
            public float Spring => Height-Rise;
            public float Elevation => Name is "Entrance hall" or "Entrance porch" ? 0 : UpperLevel;
            public Zone(string name,float x,float z,float w,float d,float h,string color)
            { Name=name;Bounds=new Rect(x,z,w,d);Suspension=h;Color=color; }
        }
        private readonly struct Opening
        {
            public readonly string Name;
            public readonly bool AlongX;
            public readonly float Line,Center,Width;
            public Opening(string name,bool along,float line,float center,float width=1.8f)
            {Name=name;AlongX=along;Line=line;Center=center;Width=width;}
            public Vector3 Position => AlongX?new Vector3(Center,Line==0?0:UpperLevel,Line):new Vector3(Line,UpperLevel,Center);
        }
        private static readonly Zone[] Zones = {
            new("Entrance porch",-3,-3.6f,6,3.6f,4.2f,"#B5ADA0"),
            new("Entrance hall",-11,0,22,6,5.4f,"#B5ADA0"),
            new("Central salon",-8,6,16,12,5.4f,"#CBC1AF"),
            new("West gallery",-11,6,3,12,4.2f,"#A8ADB2"),
            new("East gallery",8,6,3,22,4.2f,"#A8ADB2"),
            new("Royal suite",-20,6,9,12,4.6f,"#ABA896"),
            new("Dining room",11,6,7,12,4.6f,"#B6A49B"),
            new("Bedchamber",-18,18,11,10,4.6f,"#BAA9AE"),
            new("Wardrobe",-7,18,6,10,4.2f,"#ABA99D"),
            new("Bathroom",-1,18,6,10,4.2f,"#9EAFB3"),
            new("WC",5,18,3,10,4.2f,"#A3B5A9"),
            new("Pantry",11,18,7,5,4.2f,"#B4AA98"),
            new("Kitchen",11,23,7,5,4.2f,"#A2ACAA"),
            new("Store room",-20,0,9,6,4.2f,"#B49B80"),
            new("Winter garden",-18,28,36,7,5.4f,"#94AE82"),
            new("State dining",11,-5,9,11,5.2f,"#BD9655")
        };
        private static readonly Opening[] Openings = {
            new("Front entry",true,0,0,2.24f),
            new("Gallery west",true,6,-3,2.7f),new("Gallery east",true,6,3,2.7f),
            new("West passage",false,-8,8,2.2f),new("East passage",false,8,8,2.2f),
            new("Salon west",false,-8,11,2.4f),new("Salon east",false,8,11,2.4f),
            new("Suite platform",false,-11,8,2),new("Dining platform",false,11,8,2),
            new("Suite gallery",false,-11,14,2),new("Dining gallery",false,11,14,2),
            new("Stores",true,6,-17,2.1f),new("Formal dining",true,6,17,2.1f),
            new("Bedroom south",true,18,-13,2),new("Wardrobe south",true,18,-4),
            new("Bath south",true,18,2),new("WC south",true,18,6.5f,1.4f),
            new("Bedroom wardrobe",false,-7,23,1.6f),new("Wardrobe bath",false,-1,23,1.6f),
            new("Bath WC",false,5,23,1.4f),new("Pantry gallery",false,11,20.5f),
            new("Pantry kitchen",true,23,15),new("Kitchen gallery",false,11,24,1.65f),
            new("Garden west",true,28,-13,2.2f),new("Garden dressing",true,28,-3.7f,2),
            new("Garden gallery",true,28,9.5f,2.2f),new("Garden east",true,28,15,2),
            new("Dining pantry",true,18,15,1.7f)
        };

        [MenuItem("NatureCalls/Build Palace")]
        public static void Build()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!AssetDatabase.IsValidFolder(MaterialsPath))AssetDatabase.CreateFolder("Assets/Materials","Palace");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Palace").transform;
            var walls=Node(root,"Walls",Vector3.zero);
            var wallMat=Mat("Walls","#C4C1BA");var roofMat=Mat("Ceiling","#C6C7C5");
            foreach(var zone in Zones)
            {
                var room=Node(root,zone.Name,Vector3.zero);var r=zone.Bounds;
                Box(room,"Floor",new Vector3(r.center.x,zone.Elevation-.15f,r.center.y),new Vector3(r.width,.3f,r.height),Mat(zone.Name,zone.Color));
                Box(room,"Ceiling",new Vector3(r.center.x,zone.Elevation+zone.Height+.12f,r.center.y),new Vector3(r.width,.24f,r.height),roofMat);
                Label(room,zone.Name+$"  {r.width:0.#} x {r.height:0.#} m",new Vector3(r.center.x,zone.Elevation+.025f,r.center.y),true);
                for(float z=r.yMin+2;z<r.yMax;z+=5)
                for(float x=r.xMin+2;x<r.xMax;x+=6)
                {
                    var light=Node(room,"Ceiling bounce",new Vector3(x,zone.Elevation+zone.Spring-.65f,z)).gameObject.AddComponent<Light>();
                    light.type=LightType.Spot;light.spotAngle=145;light.innerSpotAngle=95;light.transform.rotation=Quaternion.Euler(90,0,0);light.range=zone.Spring+4;light.intensity=zone.Name.Contains("corridor") ? 1.02f : zone.Spring*.47f;light.color=new Color(1,.95f,.85f);
                }
            }
            // Union shared boundaries, then cut real apertures instead of overlapping wall boxes.
            foreach(bool along in new[]{true,false})
            foreach(float line in Zones.SelectMany(z=>along?new[]{z.Bounds.yMin,z.Bounds.yMax}:new[]{z.Bounds.xMin,z.Bounds.xMax}).Distinct())
            {
                var breaks=Zones.SelectMany(z=>along?new[]{z.Bounds.xMin,z.Bounds.xMax}:new[]{z.Bounds.yMin,z.Bounds.yMax})
                    .Concat(Openings.Where(o=>o.AlongX==along&&o.Line==line).SelectMany(o=>new[]{o.Center-o.Width/2,o.Center+o.Width/2})).Distinct().OrderBy(x=>x).ToArray();
                for(int i=0;i<breaks.Length-1;i++)
                {
                    float a=breaks[i],b=breaks[i+1],mid=(a+b)/2;
                    var touching=Zones.Where(z=>along?(z.Bounds.yMin==line||z.Bounds.yMax==line)&&mid>z.Bounds.xMin&&mid<z.Bounds.xMax:(z.Bounds.xMin==line||z.Bounds.xMax==line)&&mid>z.Bounds.yMin&&mid<z.Bounds.yMax).ToArray();
                    if(touching.Length==0)continue;
                    float h=touching.Max(z=>z.Elevation+z.Height);
                    float bottom=touching.Min(z=>z.Elevation);
                    float floor=touching.Max(z=>z.Elevation);
                    bool door=Openings.Any(o=>o.AlongX==along&&o.Line==line&&mid>o.Center-o.Width/2&&mid<o.Center+o.Width/2);
                    float low=door?floor+DoorHeight:bottom;
                    if(door&&floor>bottom)
                        Box(walls,"Raised threshold support",along?new Vector3(mid,(floor+bottom)/2,line):new Vector3(line,(floor+bottom)/2,mid),along?new Vector3(b-a,floor-bottom,Wall):new Vector3(Wall,floor-bottom,b-a),wallMat);
                    Box(walls,door?"Door lintel":"Wall",along?new Vector3(mid,(low+h)/2,line):new Vector3(line,(low+h)/2,mid),along?new Vector3(b-a,h-low,Wall):new Vector3(Wall,h-low,b-a),wallMat);
                }
            }
            BuildEntranceStairs(root);
            var doors=Node(root,"Door apertures",Vector3.zero);
            foreach(var o in Openings)Node(doors,o.Name+$" ({o.Width:0.#} m)",o.Position);
            PrepareArt();
            Furnish(root);
            PalaceRepairSetup.ConfigureScene(scene);
            var spawns=Node(root,"Spawn points",Vector3.zero);
            var world=new GameObject("Playground").AddComponent<Map.Playground>();
            world.PlayerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAppearanceSetup.PlayerPath);
            world.Spawns=Enumerable.Range(0,4).Select(i=>Node(spawns,"Spawn "+(i+1),new Vector3(-2.25f+i*1.5f,.04f,.9f))).ToArray();
            world.StartOffline=true; // Direct play remains a layout practice; catalog entry uses the existing match flow.
            world.Camera=CopyCamera(scene);
            RenderSettings.fog=false;
            LobbyFlowBuilder.AddMatchHud();
            PalacePropSetup.ConfigureScene(scene);
            PalaceLayoutCorrections.AlignFurniture(root.Find("Palace art"));
            ConfigureClayProps(root);
            const string pipelinePath="Assets/Settings/PalacePipeline.asset";
            var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(pipelinePath);
            if(pipeline==null)
            {
                pipeline=Object.Instantiate(UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline);
                pipeline.name="PalacePipeline";
                AssetDatabase.CreateAsset(pipeline,pipelinePath);
            }
            var settings=new SerializedObject(pipeline);
            settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue=true;
            settings.FindProperty("m_SoftShadowsSupported").boolValue=true;
            settings.FindProperty("m_AdditionalLightsPerObjectLimit").intValue=8;
            settings.FindProperty("m_AdditionalLightsShadowmapResolution").intValue=4096;
            settings.FindProperty("m_AdditionalLightsShadowResolutionTierMedium").intValue=512;
            settings.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue=512;
            settings.FindProperty("m_ShadowDistance").floatValue=20;
            ConfigureRendering(root,world.Camera.Output,settings);
            root.gameObject.AddComponent<Map.PalaceLighting>().Pipeline=pipeline;
            CheckDoorSwings(root);
            Verify();
            using(new Map.PalaceLighting.Override(pipeline)) RoomReflections(root);
            RegisterMap();
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Could not save Palace");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                using(new Map.PalaceLighting.Override(pipeline)) Capture(root,world.Camera.Output);
            }
            PalacePlumbingSetup.Apply();
            PalaceTaskSetup.Apply();
            PalaceLayoutCorrections.Apply();
            Debug.Log($"PALACE_ART_SCENE_OK | {Zones.Length} zones | {Openings.Length} apertures | ceilings | no route markers | four practice spawns");
        }
        public static void Verify()
        {
            Physics.SyncTransforms();
            foreach(var zone in Zones)
            {
                var p=new Vector3(zone.Bounds.center.x,zone.Elevation+1,zone.Name=="Entrance hall"?1.2f:zone.Bounds.center.y);
                var room=GameObject.Find("Palace").transform.Find(zone.Name);
                if(!room.Find("Floor").GetComponent<Collider>().Raycast(new Ray(p,Vector3.down),out _,1.2f))throw new Exception(zone.Name+" floor missing");
                if(!room.Find("Ceiling").GetComponent<Collider>().Raycast(new Ray(p,Vector3.up),out _,zone.Height))throw new Exception(zone.Name+" ceiling missing");
            }
            // Inspect the clear opening behind the normally closed pair, then restore the authored pose.
            var closed=GameObject.Find("Palace").GetComponentsInChildren<NatureCalls.Facility.Door>()
                .Where(d=>!d.InitiallyOpen).ToArray();
            foreach(var door in closed)door.Leaf.localRotation=Quaternion.Euler(0,door.OpenAngle,0);
            Physics.SyncTransforms();
            var blocked = Openings.SelectMany(o => Physics.OverlapCapsule(o.Position+Vector3.up*.4f,
                o.Position+Vector3.up*1.95f,.32f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Select(c => $"{o.Name}: {c.transform.parent?.name}/{c.name} {c.bounds}")).ToArray();
            foreach(var door in closed)door.Leaf.localRotation=Quaternion.identity;
            Physics.SyncTransforms();
            if(blocked.Length>0) throw new Exception("Blocked apertures: "+string.Join(" | ",blocked));
        }
        private static void CheckDoorSwings(Transform root)
        {
            Physics.SyncTransforms();
            foreach(var door in root.GetComponentsInChildren<NatureCalls.Facility.Door>())
            {
                var box=door.Panel;
                var t=door.transform;
                var hits=new System.Collections.Generic.HashSet<string>();
                for(int i=0;i<=45;i++)
                {
                    var rotation=t.rotation*Quaternion.Euler(0,door.OpenAngle*i/45,0);
                    var center=t.position+rotation*box.center;
                    foreach(var other in Physics.OverlapBox(center,box.size*.5f-Vector3.one*.005f,
                        rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {
                        if(other==box)continue;
                        hits.Add(other.transform.parent.name+"/"+other.name+" "+other.bounds.center.ToString("F1"));
                    }
                }
                Debug.Log("PALACE_SWEEP "+door.name+" | "+string.Join(", ",hits));
                if(hits.Count>0)throw new InvalidOperationException("Obstructed "+door.name+": "+string.Join(", ",hits));
            }
        }

        private static void RegisterMap()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<MapCatalog>(LobbyFlowBuilder.MapCatalogPath);
            var entries=Enumerable.Range(0,catalog.Count).Select(i=>catalog[i]).ToList();
            var entry=entries.SingleOrDefault(e=>e.ScenePath==ScenePath);
            if(entry==null){entry=new MapCatalog.Entry{ScenePath=ScenePath};entries.Add(entry);}
            entry.DisplayName="白金汉宫";
            entry.RoundSeconds=Map.PalaceRound.Duration;
            catalog.SetMaps(entries.ToArray());EditorUtility.SetDirty(catalog);
            var scenes=EditorBuildSettings.scenes.ToList();
            int index=scenes.FindIndex(s=>s.path==ScenePath);
            if(index<0)scenes.Add(new EditorBuildSettingsScene(ScenePath,true));
            else scenes[index].enabled=true;
            EditorBuildSettings.scenes=scenes.ToArray();
        }
        private static void BuildEntranceStairs(Transform root)
        {
            var stairs=Node(root,"Entrance stairs",Vector3.zero);
            var material=Mat("Stair treads","#BEB7A8");var rails=Mat("Stair rails","#8F969D");
            foreach(int side in new[]{-1,1})
            {
                var flight=Node(stairs,side<0?"West stair":"East stair",Vector3.zero);
                // A continuous curve through the tread centres, with overlapping inner edges.
                Vector3 PathPoint(float t) => new(side*(3+1.32f*Mathf.Sin(Mathf.PI*t)),
                    UpperLevel*t,Mathf.Lerp(StairStart,StairEnd,t));
                for(int i=0;i<12;i++)
                {
                    var start=PathPoint(i/12f);
                    var end=PathPoint((i+1)/12f);
                    var mid=(start+end)*.5f;
                    Box(flight,$"Step {i+1:00}",new Vector3(mid.x,end.y/2,mid.z),
                        new Vector3(2.28f,end.y,.30f),material);
                    foreach(int edge in new[]{-1,1})
                    {
                        var offset=new Vector3(edge*1.12f,.96f,0);
                        Box(flight,"Rail post",mid+offset-Vector3.up*.44f,new Vector3(.085f,.98f,.085f),rails);
                        Box(flight,"Handrail",mid+offset,new Vector3(.12f,.12f,(end-start).magnitude+.045f),rails);
                        flight.GetChild(flight.childCount-1).rotation=Quaternion.LookRotation(end-start);
                    }
                }
                Box(flight,"Upper landing",new Vector3(side*3,UpperLevel-.15f,5.86f),new Vector3(2.42f,.3f,.52f),material);
            }
        }
        private static CameraController CopyCamera(Scene scene)
        {
            var template=EditorSceneManager.OpenScene(Playground.ScenePath,OpenSceneMode.Additive);
            var source=template.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Map.Playground>(true)).Single().Camera;
            var rig=new GameObject("Local camera rig");SceneManager.MoveGameObjectToScene(rig,template);
            foreach(var r in new[]{source.transform.root,source.Eye.root,source.Shoulder.root,source.FirstPerson.transform.root,source.ThirdPerson.transform.root}.Distinct())r.SetParent(rig.transform,true);
            SceneManager.SetActiveScene(scene);var copy=Object.Instantiate(rig);copy.name=rig.name;
            EditorSceneManager.CloseScene(template,true);var camera=copy.GetComponentInChildren<CameraController>(true);camera.Output.enabled=true;return camera;
        }
        private static Transform Node(Transform parent,string name,Vector3 p)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=p;return t;}
        private static void Box(Transform parent,string name,Vector3 p,Vector3 size,Material mat)
        {var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;t.name=name;t.SetParent(parent,false);t.localPosition=p;t.localScale=size;t.GetComponent<Renderer>().sharedMaterial=mat;}
        private static Material Mat(string name,string color)
        {
            var path=MaterialsPath+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            ColorUtility.TryParseHtmlString(color,out var c);m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.05f);EditorUtility.SetDirty(m);return m;
        }
        private static void Label(Transform parent,string text,Vector3 p,bool floor)
        {
            var t=Node(parent,"Label",p);if(floor)t.localRotation=Quaternion.Euler(90,0,0);
            var label=t.gameObject.AddComponent<TextMesh>();label.text=text;label.characterSize=.16f;label.fontSize=40;label.anchor=TextAnchor.MiddleCenter;label.color=new Color(.12f,.13f,.15f);
            if((parent.name.Contains("corridor")&&!parent.name.StartsWith("North"))||parent.name.EndsWith("gallery"))t.localRotation=Quaternion.Euler(90,0,90);
            if(parent.name=="WC")label.characterSize=.10f;
            t.gameObject.SetActive(false); // Default font is an overlay shader; use labels only in plan previews.
        }
        private static void Capture(Transform root,UnityEngine.Camera source)
        {
            Directory.CreateDirectory("Artifacts/PalacePreview");var temp=new GameObject("Preview camera");
            var camera=temp.AddComponent<UnityEngine.Camera>();camera.CopyFrom(source);camera.enabled=false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.18f,.20f,.23f);
            var roofs=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Ceiling")
                .Concat(root.Find("Palace art").Cast<Transform>().Select(room=>room.Find("Vault"))
                    .Where(v=>v!=null).SelectMany(v=>v.GetComponentsInChildren<MeshRenderer>())).ToArray();
            var lintels=root.Find("Palace art").Cast<Transform>().Where(t=>t.name=="Door lintel finish")
                .SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>()).ToArray();
            var labels=root.GetComponentsInChildren<TextMesh>(true);
            try
            {
                foreach(var r in roofs)r.enabled=false;
                foreach(var r in lintels)r.enabled=false;
                foreach(var label in labels)label.gameObject.SetActive(true);
                camera.transform.SetPositionAndRotation(new Vector3(0,65,15),Quaternion.Euler(90,0,0));camera.orthographic=true;camera.orthographicSize=21;Shot(camera,"layout");
                foreach(var label in labels)label.gameObject.SetActive(false);
                foreach(var zone in Zones)
                {
                    var b=zone.Bounds;
                    camera.transform.position=new Vector3(b.center.x,45,b.center.y);
                    camera.orthographicSize=Mathf.Max(b.height,b.width/1.4f)*.55f;
                    Shot(camera,"plan-"+zone.Name);
                }
                foreach(var r in lintels)r.enabled=true;
                foreach(var r in roofs)r.enabled=true;camera.orthographic=false;camera.fieldOfView=75;
                foreach(var door in root.GetComponentsInChildren<NatureCalls.Facility.Door>())
                {
                    var old=door.Leaf.localRotation;
                    var t=door.transform;
                    var at=t.TransformPoint(new Vector3(door.Panel.size.x*.5f,1.25f,0));
                    var eye=at+t.forward*Mathf.Sign(door.OpenAngle)*1.9f+Vector3.up*.5f;
                    if(!door.InitiallyOpen)eye=at+Vector3.forward*2.36f+Vector3.up*.4f;
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
                    foreach(int angle in new[]{0,45,90})
                    {
                        door.Leaf.localRotation=Quaternion.Euler(0,angle*Mathf.Sign(door.OpenAngle),0);
                        Shot(camera,"swing-"+door.name+"-"+angle);
                    }
                    door.Leaf.localRotation=old;
                }
                camera.transform.SetPositionAndRotation(new Vector3(-16,3.45f,30.6f),Quaternion.Euler(-6,80,0));Shot(camera,"garden");
                camera.transform.SetPositionAndRotation(new Vector3(15,3.45f,30.65f),Quaternion.Euler(-3,-56,0));Shot(camera,"garden-east");
                camera.transform.SetPositionAndRotation(new Vector3(17.6f,3.6f,5.32f),Quaternion.Euler(-6,-148,0));Shot(camera,"state-dining");
                camera.transform.SetPositionAndRotation(new Vector3(-12.1f,3.45f,7.5f),Quaternion.Euler(-5,-37,0));Shot(camera,"royal-suite");
                camera.transform.SetPositionAndRotation(new Vector3(-12.25f,3.68f,3.96f),Quaternion.Euler(9,-119,0));Shot(camera,"supplies");
                camera.transform.SetPositionAndRotation(new Vector3(4,3.45f,8),Quaternion.Euler(-6,128,0));Shot(camera,"shelf");
                camera.transform.SetPositionAndRotation(new Vector3(0,2.8f,.42f),Quaternion.Euler(10,0,0));camera.fieldOfView=98;Shot(camera,"foyer");camera.fieldOfView=75;
                camera.transform.SetPositionAndRotation(new Vector3(0,1.65f,1.2f),Quaternion.identity);Shot(camera,"entrance");
                camera.transform.SetPositionAndRotation(new Vector3(0,3.8f,1),Quaternion.Euler(12,-45,0));Shot(camera,"west-stairs");
                camera.transform.SetPositionAndRotation(new Vector3(0,3.8f,1),Quaternion.Euler(12,45,0));Shot(camera,"east-stairs");
                camera.transform.SetPositionAndRotation(new Vector3(0,UpperLevel+1.65f,8),Quaternion.Euler(-12,0,0));Shot(camera,"salon");
                camera.transform.SetPositionAndRotation(new Vector3(6.5f,UpperLevel+1.65f,19.5f),Quaternion.identity);Shot(camera,"wc");
                camera.transform.SetPositionAndRotation(new Vector3(14f,UpperLevel+1.65f,9.5f),Quaternion.Euler(0,4,0));Shot(camera,"dining");
                camera.transform.SetPositionAndRotation(new Vector3(-11.9f,UpperLevel+1.65f,19.3f),Quaternion.Euler(0,-25,0));Shot(camera,"bedchamber");
                camera.transform.SetPositionAndRotation(new Vector3(2,UpperLevel+1.65f,22.4f),Quaternion.Euler(0,-22,0));Shot(camera,"bath");
                camera.transform.SetPositionAndRotation(new Vector3(14.5f,UpperLevel+1.65f,23.7f),Quaternion.Euler(0,-23,0));Shot(camera,"kitchen");
                camera.transform.SetPositionAndRotation(new Vector3(15f,UpperLevel+1.65f,21.65f),Quaternion.Euler(0,145,0));Shot(camera,"pantry");
                camera.transform.SetPositionAndRotation(new Vector3(-4.2f,UpperLevel+1.65f,20f),Quaternion.Euler(0,0,0));Shot(camera,"wardrobe");
            }
            finally{foreach(var r in roofs)r.enabled=true;foreach(var r in lintels)r.enabled=true;foreach(var label in labels)label.gameObject.SetActive(false);
                Object.DestroyImmediate(temp);}
        }
        private static void Shot(UnityEngine.Camera camera,string name)
        {
            var rt=RenderTexture.GetTemporary(1400,1000,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);var old=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var texture=new Texture2D(1400,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1400,1000),0,0);texture.Apply();
            File.WriteAllBytes("Artifacts/PalacePreview/"+name+".png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
            camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
